// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.PodManager.FileSystem
{
    public interface IFileSystemMonitor
    {
        string Path { get; }

        void Cancel();

        Task ProcessAsync(CancellationToken cancellationToken);
    }
}
