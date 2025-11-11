// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.PodManager.FileSystem
{
    using System.Diagnostics;
    using System.Security.Cryptography;
    using System.Threading;
    using VirtualCriClient.Common.Extensions;

    public class FileMonitor : IFileSystemMonitor
    {
        private readonly CancellationTokenSource cancellationTokenSource = new CancellationTokenSource();
        private readonly SemaphoreSlim semaphoreSlim = new SemaphoreSlim(1);
        private readonly IFileSystemMonitorProvider fileSystemMonitorProvider;
        private readonly Task task;
        private string hash;

        public string Path { get; }

        public FileMonitor(string path, IFileSystemMonitorProvider fileSystemMonitorProvider, CancellationToken cancellationToken)
        {
            var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, cancellationTokenSource.Token);
            this.fileSystemMonitorProvider = fileSystemMonitorProvider;
            Path = System.IO.Path.GetFullPath(path);
            task = Task.Run(() => RunAsync(cts.Token));
        }

        private async Task RunAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);
                }
                catch
                {
                    continue; 
                }

                var activity = Activity
                    .Current
                    .SpinNewActivity(tagsToUpdate: [new KeyValuePair<string, string>(Constants.ActivityTags.ActivityId, Guid.NewGuid().ToString())])
                    .Start();
                try
                {
                    await this.ProcessAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
                }
                catch (DirectoryNotFoundException)
                {
                    ServiceContext.Instance.TraceEvents.Error(operationName: "FileMonitor.RunAsync", message: $"Directory not found.");
                    break;
                }
                catch (FileNotFoundException)
                {
                    ServiceContext.Instance.TraceEvents.Error(operationName: "FileMonitor.RunAsync", message: $"File not found.");
                    break;
                }
                catch (Exception ex)
                {
                    ServiceContext.Instance.TraceEvents.Error(operationName: "FileMonitor.RunAsync", message: ex.ToString());
                }
                finally
                {
                    activity.Stop();
                }
            }

            Cancel();
        }

        public void Cancel()
        {
            cancellationTokenSource.Cancel();
            fileSystemMonitorProvider.Untrack(this);
        }

        public async Task ProcessAsync(CancellationToken cancellationToken)
        {
            var lockAcquired = await semaphoreSlim.WaitAsync(0, cancellationToken);
            if (!lockAcquired)
            {
                throw new MonitorBusyException(this.Path);
            }

            try
            {
                var data = File.ReadAllBytes(Path);
                var currentHash = Convert.ToBase64String(SHA256.HashData(data));
                if (currentHash == hash)
                {
                    return;
                }

                await fileSystemMonitorProvider.FileChangedAsync(Path, cancellationToken)
                    .ConfigureAwait(continueOnCapturedContext: false);
                this.hash = currentHash;
            }
            finally
            {
                semaphoreSlim.Release();
            }
        }
    }
}
