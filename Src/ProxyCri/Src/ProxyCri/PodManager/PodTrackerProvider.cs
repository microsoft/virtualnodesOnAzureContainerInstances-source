// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.PodManager
{
    using ProxyCri.Extensions;
    using ProxyCri.Model;
    using Runtime.V1;
    using System.Collections.Concurrent;
    using VirtualCriClient.Common.Extensions;

    class PodTrackerProvider : IPodTrackerProvider
    {
        private readonly CancellationTokenSource cancellationTokenSource = new CancellationTokenSource();
        private readonly ConcurrentDictionary<string, PodTracker> trackers = new ConcurrentDictionary<string, PodTracker>(StringComparer.InvariantCultureIgnoreCase);

        public void TrackPod(SandboxId sandboxId)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "PodTrackerProvider.TrackPod", message: sandboxId.ToString());
            var podTracker = trackers.AddOrUpdate(sandboxId.ToString(), k => new PodTracker(sandboxId), (k, c) => c.IsStopped ? new PodTracker(sandboxId) : c);
            podTracker.Start();

            // Tracks the token and ca.crt files from the ProcyCRI file system. These correspond to the VN2 infra service account that gets mounted in all infra containers.
            // Needed to handle it separately because previously only the files in /var/lib/kubelet were tracked, but the token and ca.crt files are not in that directory.
            TrackKubeProxyCredFilesAsync(sandboxId, cancellationTokenSource.Token).GetAwaiter().GetResult();
        }

        public async Task<PodSnapshot> CreateSnapshotAsync(SandboxId sandboxId, CancellationToken cancellationToken)
        {
            ServiceContext.Instance.TraceEvents.Trace("PodTrackerProvider.CreateSnapshotAsync", $"sandboxId:' {sandboxId}'");
            var podTracker = trackers.GetValueOrDefault(sandboxId.ToString());
            return await podTracker.CreateSnapshotAsync(cancellationToken);
        }

        public void UntrackPod(SandboxId sandboxId)
        {
            ServiceContext.Instance.TraceEvents.Error(operationName: "PodTrackerProvider.UntrackPod", message: sandboxId.ToString());
            trackers.GetValueOrDefault(sandboxId.ToString())?.Stop();
            trackers.TryRemove(sandboxId.ToString(), out var podTracker);
        }

        public async Task RunContainerLogger(ContainerId containerId, string logPath)
        {
            ServiceContext.Instance.TraceEvents.Trace("PodTrackerProvider.RunContainerLogger", $"containerId:' {containerId}', logPath: '{logPath}'");
            var podTracker = trackers.GetValueOrDefault(containerId.SandboxId.ToString());
            await podTracker.RunContainerLogger(containerId, logPath);
        }

        public async Task TrackMountAsync(SandboxId sandboxId, string hostPath, CancellationToken cancellationToken)
        {
            ServiceContext.Instance.TraceEvents.Trace("PodTrackerProvider.MonitorForFileChanges", $"sandboxId:' {sandboxId}', hostPath: '{hostPath}'");
            var podTracker = trackers.GetValueOrDefault(sandboxId.ToString());
            await podTracker.TrackMountAsync(hostPath, cancellationToken);
        }

        public async Task FlushStagedFilesAsync(SandboxId sandboxId, CancellationToken cancellationToken)
        {
            ServiceContext.Instance.TraceEvents.Trace("PodTrackerProvider.FlushStagedFilesAsync", $"sandboxId:' {sandboxId}'");
            var podTracker = trackers.GetValueOrDefault(sandboxId.ToString());
            await podTracker.FlushStagedFilesAsync(cancellationToken);
        }

        public void StartBackgroundMonitors(SandboxId sandboxId)
        {
            ServiceContext.Instance.TraceEvents.Trace("PodTrackerProvider.StartFileStagerSync", $"sandboxId:' {sandboxId}'");
            var podTracker = trackers.GetValueOrDefault(sandboxId.ToString());
            podTracker.StartFileStagerSync();
        }

        public async Task ReopenContainerLogs(ContainerId containerId)
        {
            var podTracker = trackers.GetValueOrDefault(containerId.SandboxId.ToString());
            await podTracker.ReopenContainerLogs(containerId);
        }

        public IReadOnlyList<Container> Containers => trackers.Values.SelectMany(p => p.Containers)
            .Where(c => c != null)
            .ToList();

        public IReadOnlyDictionary<string, ContainerStats> ContainerStats()
        {
            return trackers.Values.SelectMany(p => p.ContainerStats).ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
        }

        public IReadOnlyDictionary<string, PodSandboxStats> PodSandboxStats()
        {
            return trackers
                .Values
                .ToDictionary(t => t.SandboxId.ToString(), t => t.PodStats)
                .Where(kvp => kvp.Value != null)
                .ToDictionary(kvp => kvp.Key, kvp => kvp.Value);
        }

        public IReadOnlyList<PodSandbox> Pods => 
            trackers
            .Values
            .Select(t => t.PodSandbox)
            .Where(p => p != null)
            .ToList();

        public int ActiveTrackersCount => this.trackers.Count;

        public async Task RefreshAsync(SandboxId sandboxId, CancellationToken cancellationToken)
        {
            var podTracker = trackers.GetOrAdd(sandboxId.ToString(), k => new PodTracker(sandboxId));
            await podTracker.RefreshAsync(cancellationToken);
        }

        public IReadOnlyList<ContainerStats> ContainerStats(ContainerStatsFilter filter)
        {
            var containers = Containers.FilterContainers(filter);
            var containerStats = ContainerStats();
            // ServiceContext.Instance.TraceEvents.Trace("PodTrackerProvider.ContainerStats", $"{containerStats.Values.Select(v => v.ToString()).ConcatStrings(", ")}");

            var result = new List<ContainerStats>();
            foreach (var container in containers)
            {
                // ServiceContext.Instance.TraceEvents.Trace("PodTrackerProvider.ContainerStats", $"containerId: {container.Id}");
                var containerStat = containerStats.GetValueOrDefault(container.Id);
                if (containerStat == null)
                {
                    continue;
                }

                result.Add(containerStat);
            }

            return result;
        }

        public IReadOnlyList<PodSandboxStats> PodSandboxStats(PodSandboxStatsFilter filter)
        {
            var pods = Pods.FilterPodSandboxes(filter);
            var podStats = PodSandboxStats();
            var result = new List<PodSandboxStats>();
            foreach (var pod in pods)
            {
                var podStat = podStats.GetValueOrDefault(pod.Id);
                if (podStat == null)
                {
                    continue;
                }

                result.Add(podStat);
            }

            return result;
        }
        
        private async Task TrackKubeProxyCredFilesAsync(SandboxId sandboxId, CancellationToken cancellationToken)
        {
            bool hasKubeProxyContainer = false;
            try
            {
                hasKubeProxyContainer = await ServiceContext.Instance.SandboxProvider.HasKubeProxyContainer(sandboxId.ContainerGroupId, cancellationToken);
            }
            catch (Exception ex)
            {
                ServiceContext.Instance.TraceEvents.Trace("TrackKubeProxyCredFilesAsync", $"Failed to check kube-proxy container: {ex.Message}");
            }

            if (hasKubeProxyContainer)
            {
                try
                {
                    await TrackMountAsync(sandboxId, "/var/run/secrets/kubernetes.io/serviceaccount/token", cancellationToken);
                    await TrackMountAsync(sandboxId, "/var/run/secrets/kubernetes.io/serviceaccount/ca.crt", cancellationToken);
                }
                catch (Exception ex)
                {
                    ServiceContext.Instance.TraceEvents.Trace("TrackKubeProxyCredFilesAsync", $"Failed to track mount: {ex.Message}");
                }
            }
        }
    }
}
