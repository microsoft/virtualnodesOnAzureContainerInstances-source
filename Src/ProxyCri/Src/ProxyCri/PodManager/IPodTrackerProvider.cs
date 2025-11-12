// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.PodManager
{
    using ProxyCri.Model;
    using Runtime.V1;

    public interface IPodTrackerProvider
    {
        IReadOnlyList<PodSandbox> Pods { get; }

        IReadOnlyList<Container> Containers { get; }

        int ActiveTrackersCount { get; }

        IReadOnlyDictionary<string, ContainerStats> ContainerStats();

        IReadOnlyDictionary<string, PodSandboxStats> PodSandboxStats();

        IReadOnlyList<ContainerStats> ContainerStats(ContainerStatsFilter filter);

        IReadOnlyList<PodSandboxStats> PodSandboxStats(PodSandboxStatsFilter filter);

        void TrackPod(SandboxId sandboxId);

        void UntrackPod(SandboxId sandboxId);

        Task RefreshAsync(SandboxId sandboxId, CancellationToken cancellationToken);

        Task RunContainerLogger(ContainerId containerId, string logPath);

        Task TrackMountAsync(SandboxId sandboxId, string hostPath, CancellationToken cancellationToken);

        /// <summary>
        /// Trigger upload of all pending files
        /// </summary>
        Task FlushStagedFilesAsync(SandboxId sandboxId, CancellationToken cancellationToken);

        /// <summary>
        /// Idempotent operation - makes sure all required background tasks are active
        /// </summary>
        void StartBackgroundMonitors(SandboxId sandboxId);

        Task ReopenContainerLogs(ContainerId containerId);

        Task<PodSnapshot> CreateSnapshotAsync(SandboxId sandboxId, CancellationToken cancellationToken);
    }
}
