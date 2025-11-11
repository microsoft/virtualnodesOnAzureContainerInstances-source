// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri
{
    using Google.Protobuf;
    using ProxyCri.Model;
    using ProxyCri.Utility;
    using System.Diagnostics;
    using System.IO;
    using VirtualCriClient.Common.Extensions;
    using Vn2.V1;

    public class FileUploadStager
    {
        private readonly object _lock = new object();
        private readonly SemaphoreSlim semaphore = new SemaphoreSlim(1);
        private readonly SandboxId sandboxId;
        private readonly CancellationToken cancellationToken;
        private Task task;

        private List<string> pending = new List<string>();

        private List<string> staging = new List<string>();

        public FileUploadStager(SandboxId sandboxId, CancellationToken cancellationToken)
        {
            this.sandboxId = sandboxId;
            this.cancellationToken = cancellationToken;
        }

        public void AddFile(string filePath)
        {
            lock (_lock)
            {
                if (this.pending.Contains(filePath))
                {
                    return;
                }

                this.pending.Add(filePath);
            }
        }

        private void CutOff()
        {
            lock (_lock)
            {
                foreach (var file in this.pending)
                {
                    if (this.staging.Contains(file))
                    {
                        continue;
                    }

                    this.staging.Add(file);
                }

                this.pending.Clear();
            }
        }

        public void Start()
        {
            if (this.task != null)
            {
                return;
            }

            lock (this._lock)
            {
                if (this.task != null)
                {
                    return;
                }

                this.task = this.RunAsync(this.cancellationToken);
            }
        }

        private async Task RunAsync(CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    var activity = Activity
                        .Current
                        .SpinNewActivity(tagsToUpdate: [new KeyValuePair<string, string>(Constants.ActivityTags.ActivityId, Guid.NewGuid().ToString())])
                        .Start();
                    try
                    {
                        await this.UploadAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
                    }
                    catch (Exception ex)
                    {
                        ServiceContext.Instance.TraceEvents.Error(operationName: "FileUploadStager.RunAsync", message: ex.ToString());
                    }
                    finally
                    {
                        await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken)
                            .ConfigureAwait(continueOnCapturedContext: false);

                        activity?.Stop();
                    }
                }
            }
            catch (TaskCanceledException)
            {

            }
        }

        public async Task UploadAsync(CancellationToken cancellationToken)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "FileUploadStager.UploadAsync", message: $"Start");
            await semaphore.WaitAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
            try
            {
                this.CutOff();
                var files = new List<FileInfo>();
                foreach (var file in this.staging)
                {
                    try
                    {
                        var fileInfo = new FileInfo
                        {
                            FilePath = file,
                            Content = await File.ReadAllBytesAsync(file)
                        };

                        files.Add(fileInfo);
                    }
                    catch (FileNotFoundException)
                    {

                    }
                    catch (DirectoryNotFoundException)
                    {

                    }
                }

                files = files.OrderBy(f => f.Content.Length).ToList();

                var requests = new List<WriteFilesRequest>();

                WriteFilesRequest request = new WriteFilesRequest();

                foreach (var file in files)
                {
                    // Limit request to 1 MB
                    if (request.Files.Sum(f => f.Content.Length) + file.Content.Length > 1048576 && request.Files.Any())
                    {
                        requests.Add(request);
                        request = new WriteFilesRequest();
                    }

                    // The case for handling regenerating kubeconfig file for the kube-proxy container with newest token and CA cert
                    // The token and CA cert are taken from the ProxyCRI file system and are then mounted in the kube-proxy container by using a shared volume between mounthost and kube-proxy named "vol1"
                    if (file.FilePath == "/var/run/secrets/kubernetes.io/serviceaccount/token" || file.FilePath == "/var/run/secrets/kubernetes.io/serviceaccount/ca.crt")
                    {
                        var clusterMasterUri = ServiceContext.GetClusterMasterUri();
                        var kubeConfig = ServiceContext.GenerateKubeConfig(clusterMasterUri);

                        string newFilePath = "/mnt/kubeproxyconfig/kubeconfig";
                        string newDirectory = "/mnt/kubeproxyconfig";

                        request.Files.Add(new WriteFileRequest
                        {
                            Directory = $"sandbox://{newDirectory}",
                            Filename = $"sandbox://{newFilePath}",
                            Content = ByteString.CopyFrom(System.Text.Encoding.UTF8.GetBytes(kubeConfig)),
                            FileMode = UnixHelper.GetFileMode(file.FilePath)
                        });
                    }
                    else
                    {
                        request.Files.Add(new WriteFileRequest
                        {
                            Directory = $"sandbox://{Path.GetDirectoryName(file.FilePath)}",
                            Filename = $"sandbox://{file.FilePath}",
                            Content = ByteString.CopyFrom(file.Content),
                            FileMode = UnixHelper.GetFileMode(file.FilePath)
                        });
                    }

                }

                if (request.Files.Any())
                {
                    requests.Add(request);
                }

                var tasks = new List<Task>();
                var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(this.sandboxId.ContainerGroupId);
                foreach (var r in requests)
                {
                    tasks.Add(client.WriteFiles(request: request, cancellationToken: cancellationToken));
                }

                await Task.WhenAll(tasks).ConfigureAwait(continueOnCapturedContext: false);
                this.staging.Clear();
                ServiceContext.Instance.TraceEvents.Trace(operationName: "FileUploadStager.UploadAsync", message: "Done");
            }
            finally
            {
                this.semaphore.Release();
            }
        }

        class FileInfo
        {
            public string FilePath { get; set; }

            public byte[] Content { get; set; }
        }
    }
}
