// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.PodManager.FileSystem
{
    using System.Diagnostics;
    using System.IO;
    using System.Threading;
    using VirtualCriClient.Common.Extensions;
    class DirectoryMonitor : IFileSystemMonitor
    {
        private readonly CancellationTokenSource cancellationTokenSource = new CancellationTokenSource();
        private readonly Task task;
        private readonly IFileSystemMonitorProvider fileSystemMonitorProvider;
        private readonly SemaphoreSlim semaphoreSlim = new SemaphoreSlim(1);

        public string Path { get; }

        public DirectoryMonitor(string path, IFileSystemMonitorProvider fileSystemMonitorProvider, CancellationToken cancellationToken)
        {
            var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, cancellationTokenSource.Token);

            var normalizedPath = System.IO.Path.GetFullPath(path);
            if (!System.IO.Path.EndsInDirectorySeparator(normalizedPath))
            {
                normalizedPath += System.IO.Path.DirectorySeparatorChar;
            }

            Path = normalizedPath;
            this.fileSystemMonitorProvider = fileSystemMonitorProvider;
            task = Task.Run(() => RunAsync(cts.Token));
        }

        public void Cancel()
        {
            cancellationTokenSource.Cancel();
            fileSystemMonitorProvider.Untrack(this);
        }

        private async Task RunAsync(CancellationToken cancellationToken)
        {
            var initialFiles = Directory.GetFiles(Path, "*", SearchOption.AllDirectories);
            bool initialUploadComplete = false;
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
                    await this.ProcessAsync(cancellationToken)
                        .ConfigureAwait(continueOnCapturedContext: false);
                }
                catch (DirectoryNotFoundException)
                {
                    ServiceContext.Instance.TraceEvents.Error(operationName: "DirectoryMonitor.RunAsync", message: $"Directory not found.");
                    break;
                }
                catch (FileNotFoundException)
                {
                    ServiceContext.Instance.TraceEvents.Error(operationName: "DirectoryMonitor.RunAsync", message: $"File not found.");
                    break;
                }
                catch (Exception ex)
                {
                    ServiceContext.Instance.TraceEvents.Error(operationName: "DirectoryMonitor.RunAsync", message: ex.ToString());
                }
                finally
                {
                    activity.Stop();
                }
            }

            Cancel();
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

                var tasks = new List<Task>();
                var files = Directory.GetFiles(Path, "*", SearchOption.AllDirectories);
                foreach (var file in files)
                {
                    if (File.GetAttributes(file).HasFlag(FileAttributes.Hidden))
                    {
                        continue;
                    }

                    var monitor = fileSystemMonitorProvider.Track(file);
                    tasks.Add(monitor.ProcessAsync(cancellationToken));
                }

                await Task.WhenAll(tasks);
            }
            finally
            {
                this.semaphoreSlim.Release();
            }
        }
    }
}
