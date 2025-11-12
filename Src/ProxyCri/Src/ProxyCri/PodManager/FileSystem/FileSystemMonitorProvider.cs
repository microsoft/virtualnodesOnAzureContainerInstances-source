// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.PodManager.FileSystem
{
    using System.Collections.Concurrent;
    using System.IO;
    using System.Threading;

    class FileSystemMonitorProvider : IFileSystemMonitorProvider
    {
        private readonly ConcurrentDictionary<string, DirectoryMonitor> directoryMonitors = new ConcurrentDictionary<string, DirectoryMonitor>();
        private readonly ConcurrentDictionary<string, FileMonitor> fileMonitors = new ConcurrentDictionary<string, FileMonitor>();
        private readonly CancellationToken cancellationToken;

        public FileSystemMonitorProvider(CancellationToken cancellationToken)
        {
            this.cancellationToken = cancellationToken;
        }

        public async Task FileChangedAsync(string path, CancellationToken cancellationToken)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "FileSystemMonitorProvider.FileChangedAsync", message: path);
            if (FileChanged == null)
            {
                return;
            }

            await FileChanged(path, cancellationToken);
        }

        public delegate Task OnFileChanged(string path, CancellationToken cancellationToken);

        public OnFileChanged FileChanged { get; set; }

        public IFileSystemMonitor Track(string path)
        {
            lock (this)
            {
                try
                {
                    if (File.GetAttributes(path).HasFlag(FileAttributes.Directory))
                    {
                        return directoryMonitors.GetOrAdd(path, (k) => 
                        {
                            ServiceContext.Instance.TraceEvents.Trace(operationName: "FileSystemMonitorProvider.Track", $"Create DirectoryMonitor '{path}'");
                            return new DirectoryMonitor(path, this, cancellationToken);
                        }); 
                    }
                    else
                    {
                        return fileMonitors.GetOrAdd(path, (k) =>
                        {
                            ServiceContext.Instance.TraceEvents.Trace(operationName: "FileSystemMonitorProvider.Track", $"Create FileMonitor '{path}'");
                            return new FileMonitor(path, this, cancellationToken);
                        });
                    }
                }
                catch (FileNotFoundException)
                {
                }
                catch (DirectoryNotFoundException)
                {
                }

                return null;
            }
        }

        public void Untrack(IFileSystemMonitor targetMonitor)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "FileSystemMonitorProvider.Untrack", message: targetMonitor.Path);

            lock (this)
            {
                var currentDirectoryMonitor = directoryMonitors.GetValueOrDefault(targetMonitor.Path);
                if (currentDirectoryMonitor == targetMonitor)
                {
                    directoryMonitors.Remove(targetMonitor.Path, out currentDirectoryMonitor);
                    currentDirectoryMonitor.Cancel();
                }

                var currentFileMonitor = fileMonitors.GetValueOrDefault(targetMonitor.Path);
                if (currentFileMonitor == targetMonitor)
                {
                    fileMonitors.Remove(targetMonitor.Path, out currentFileMonitor);
                    currentFileMonitor.Cancel();
                }
            }
        }
    }
}
