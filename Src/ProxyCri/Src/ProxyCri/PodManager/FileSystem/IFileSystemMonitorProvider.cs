// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.PodManager.FileSystem
{
    using System.Threading;

    public interface IFileSystemMonitorProvider
    {
        Task FileChangedAsync(string path, CancellationToken cancellationToken);
        IFileSystemMonitor Track(string file);
        void Untrack(IFileSystemMonitor targetMonitor);
    }
}
