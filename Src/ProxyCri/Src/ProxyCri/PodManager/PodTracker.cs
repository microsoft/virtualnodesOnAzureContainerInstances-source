// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.PodManager
{
    using ProxyCri.Model;
    using ProxyCri.PodManager.FileSystem;
    using ProxyCri.PodManager.Logs;
    using Runtime.V1;
    using System.Collections.Concurrent;
    using System.IO;
    using System.Text;
    using System.Threading;
    using System.Timers;
    using VirtualCriClient.Common.Extensions;
    using VirtualCriClient.Exceptions;
    using Vn2.V1;

    class PodTracker
    {
        private readonly object stateLock = new object();
        private readonly object controlLock = new object();

        private readonly FileUploadStager fileUploadStager;
        private readonly CancellationTokenSource cancellationTokenSource = new CancellationTokenSource();
        public SandboxId SandboxId { get; }

        private List<Runtime.V1.Container> containers_ = new List<Runtime.V1.Container>();
        private Dictionary<string, ContainerStats> containerStats = new Dictionary<string, ContainerStats>();
        private PodSandboxStats podStats;
        private PodSandbox podSandbox_;
        private readonly SemaphoreSlim semaphore = new SemaphoreSlim(1);
        private readonly ConcurrentDictionary<string, ContainerLogReader> logReaders = new ConcurrentDictionary<string, ContainerLogReader>();
        private readonly FileSystemMonitorProvider fileSystemMonitorProvider;
        public IReadOnlyList<Runtime.V1.Container> Containers
        {
            get
            {
                return this.containers_;
            }
            set
            {
                var current = this.containers_.CoalesceEnumerable();
                var nextContainers = value.CoalesceEnumerable().OrderBy(v => v.Id).ToList();
                foreach (var container in nextContainers)
                {
                    var matchingContainer = current.FirstOrDefault(c => c.Id == container.Id);
                    if (matchingContainer == null)
                    {
                        ServiceContext.Instance.TraceEvents.Trace("PodTracker.ContainerStatusChanged", $"ADDED - {container.Id} - {container}");
                    }
                    else if (matchingContainer.ToString() != container.ToString())
                    {
                        ServiceContext.Instance.TraceEvents.Trace("PodTracker.ContainerStatusChanged", $"UPDATED - {container.Id} - {container}");
                    }
                }

                foreach (var container in current)
                {
                    var matchingContainer = nextContainers.FirstOrDefault(c => c.Id == container.Id);
                    if (matchingContainer == null)
                    {
                        ServiceContext.Instance.TraceEvents.Trace("PodTracker.ContainerStatusChanged", $"REMOVED - {container.Id} - {container}");
                    }
                }

                this.containers_ = nextContainers;
            }
        }

        public Dictionary<string, ContainerStats> ContainerStats => containerStats;
        public PodSandboxStats PodStats => podStats;
        public PodSandbox PodSandbox
        {
            get
            {
                lock (this.stateLock)
                {
                    // ServiceContext.Instance.TraceEvents.Trace("PodTracker.GetPod", $"{this.SandboxId} - {this.podSandbox_}");
                    return podSandbox_;
                }
            }
            set
            {
                if (podSandbox_?.ToString() != value?.ToString())
                {
                    ServiceContext.Instance.TraceEvents.Trace("PodTracker.PodStatusChanged", $"{this.SandboxId} - {value}");
                }

                lock (this.stateLock)
                {
                    // ServiceContext.Instance.TraceEvents.Trace("PodTracker.SetPod", $"{this.SandboxId} - {this.podSandbox_}");
                    podSandbox_ = value;
                }
            }
        }

        public PodTracker(SandboxId sandboxId)
        {
            SandboxId = sandboxId;
            fileSystemMonitorProvider = new FileSystemMonitorProvider(cancellationTokenSource.Token);
            fileSystemMonitorProvider.FileChanged = DataFileChanged;
            fileUploadStager = new FileUploadStager(sandboxId, cancellationTokenSource.Token);
        }

        private Task task;

        public void Start()
        {
            lock (this.controlLock)
            {
                if (task != null)
                {
                    return;
                }

                task = RunAsync(cancellationTokenSource.Token);
            }
        }

        public void Stop()
        {
            lock (this.controlLock)
            {
                Cancel();
                if (task != null)
                {

                    try
                    {
                        task.Wait();
                    }
                    catch { }
                }
            }
        }

        public bool IsStopped => cancellationTokenSource.IsCancellationRequested;

        private async Task DataFileChanged(string path, CancellationToken cancellationToken)
        {
            if (System.IO.Path.GetFileName(path) == "virtual-csi-volume-publish-request.bin")
            {
                var publishVolumeRequest = Csi.V1.NodePublishVolumeRequest.Parser.ParseFrom(File.ReadAllBytes(path));
                await ServiceContext.Instance.CSIUnwrapper.PublishVolumeAsync(sandboxId: this.SandboxId, request: publishVolumeRequest, cancellationToken: cancellationToken);
                return;
            }

            var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(SandboxId.ContainerGroupId);

            var data = File.ReadAllBytes(path);
            if (path == $"/var/lib/kubelet/pods/{SandboxId.Uid}/etc-hosts")
            {
                var text = File.ReadAllText(path);

                ServiceContext.Instance.TraceEvents.Trace("PodTracker.DataFileChanged.ProcessEtcHosts", $"Original: '{text}'");
                var sandboxStatus = await client
                    .PodSandboxStatus(request: new PodSandboxStatusRequest { PodSandboxId = this.SandboxId.RemoteSandboxId, Verbose = true },
                    cancellationToken: cancellationToken);

                var hostInfo = await client
                    .GetHostInfo(request: new GetHostInfoRequest { },
                    cancellationToken: cancellationToken);
                var lineToAdd = $"{sandboxStatus.Status.Network.Ip}\t{hostInfo.HostName}\n";

                if (!text.Contains(lineToAdd))
                {
                    text += lineToAdd;
                    ServiceContext.Instance.TraceEvents.Trace("PodTracker.DataFileChanged.ProcessEtcHosts", $"Modified: '{text}'");

                    data = UTF8Encoding.UTF8.GetBytes(text);
                    await File.WriteAllBytesAsync($"/var/lib/kubelet/pods/{SandboxId.Uid}/etc-hosts", data);
                }
            }

            this.fileUploadStager.AddFile(path);

            ServiceContext.Instance.TraceEvents.Trace(operationName: "PodTracker.DataFileChanged.AddFile", message: $"path: '{path}'");
        }

        private void Cancel()
        {
            lock (this.stateLock)
            {
                try
                {
                    cancellationTokenSource.Cancel();
                    PodSandbox = null;
                    this.Containers = null;
                    containerStats.Clear();
                    podStats = null;
                }
                catch { }
            }
        }

        public async Task RunAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    await RefreshAsync(cancellationToken);
                }
                catch (SandboxNotFoundException)
                {
                    ServiceContext.Instance.TraceEvents.Error(operationName: "PodTracker.RunAsync", message: "Sandbox not found => Stop tracker");
                    Cancel();
                    return;
                }
                catch (Exception ex)
                {
                    ServiceContext.Instance.TraceEvents.Error(operationName: "PodTracker.RunAsync", message: ex.ToString());
                }
                finally
                {
                    try
                    {
                        await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken)
                            .ConfigureAwait(continueOnCapturedContext: false);
                    }
                    catch (TaskCanceledException) { }
                }
            }
        }

        public async Task RunContainerLogger(ContainerId containerId, string logPath)
        {
            ServiceContext.Instance.TraceEvents.Trace("PodTracker.RunContainerLogger", $"containerId:' {containerId}', logPath: '{logPath}'");

            await logReaders.GetOrAdd(containerId.ToString(), k => new ContainerLogReader(containerId, logPath, cancellationTokenSource.Token))
                .Start();
        }

        public async Task WaitContainerLogger(ContainerId containerId, string logPath)
        {
            ServiceContext.Instance.TraceEvents.Trace("PodTracker.RunContainerLogger", $"containerId:' {containerId}', logPath: '{logPath}'");

            await logReaders.GetOrAdd(containerId.ToString(), k => new ContainerLogReader(containerId, logPath, cancellationTokenSource.Token))
                .Start();
        }

        public async Task TrackMountAsync(string hostPath, CancellationToken cancellationToken)
        {
            ServiceContext.Instance.TraceEvents.Trace("PodTracker.MonitorForFileChanges", $"{hostPath}");
            var monitor = fileSystemMonitorProvider.Track(Path.GetFullPath(hostPath));
            if (monitor != null)
            {
                await monitor.ProcessAsync(cancellationToken)
                 .ConfigureAwait(continueOnCapturedContext: false);
            }
        }

        public async Task ReopenContainerLogs(ContainerId containerId)
        {
            await logReaders[containerId.ToString()].ReopenContainerLogs();
        }

        public async Task RefreshAsync(CancellationToken cancellationToken)
        {
            await semaphore.WaitAsync(cancellationToken);
            try
            {
                var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(SandboxId.ContainerGroupId);
                var podSandboxList = await client.ListPodSandbox(new ListPodSandboxRequest { }, cancellationToken);
                var podSandboxTemp = podSandboxList.Items.SingleOrDefault();
                if (podSandboxTemp != null)
                {
                    podSandboxTemp.Id = SandboxId.ToString();
                    PodSandbox = podSandboxTemp;
                }

                var containersResponse = await client.ListContainers(new ListContainersRequest { }, cancellationToken);
                var containersList = containersResponse.Containers.ToList();
                foreach (var container in containersList)
                {
                    container.PodSandboxId = SandboxId.ToString();
                    container.Id = SandboxId.CreateContainerId(container.Id).ToString();
                }

                Containers = containersList;

                var tempContainerStats = new Dictionary<string, ContainerStats>();

                foreach (var container in Containers)
                {
                    try
                    {
                        var request = new ContainerStatsRequest { ContainerId = SandboxId.ParseContainerId(container.Id).Container };
                        var containerStats = await client.ContainerStats(request, cancellationToken);

                        if (containerStats == null)
                        {
                            continue;
                        }

                        if (containerStats.Stats == null)
                        {
                            containerStats.Stats = new ContainerStats
                            {
                                Attributes = new ContainerAttributes
                                {
                                    Metadata = new ContainerMetadata
                                    {
                                        Name = container.Metadata.Name
                                    }
                                }
                            };
                        }
                        else if (containerStats.Stats.Attributes == null)
                        {
                            containerStats.Stats.Attributes = new ContainerAttributes
                            {
                                Metadata = new ContainerMetadata
                                {
                                    Name = container.Metadata.Name
                                }
                            };
                        }
                        else if (containerStats.Stats.Attributes.Metadata == null)
                        {
                            containerStats.Stats.Attributes.Metadata = new ContainerMetadata
                            {
                                Name = container.Metadata.Name
                            };
                        }
                        else // containerStats.Stats.Attributes.Metadata.Name all exist
                        {
                            containerStats.Stats.Attributes.Metadata.Name = container.Metadata.Name;
                        }

                        containerStats.Stats.Attributes.Id = container.Id;
                        tempContainerStats[container.Id] = containerStats.Stats;

                        var current = this.containerStats.GetValueOrDefault(container.Id);
                        if (current?.Cpu != null && containerStats?.Stats?.Cpu != null)
                        {
                            ulong deltaTime = (ulong)Math.Max(0, containerStats.Stats.Cpu.Timestamp - current.Cpu.Timestamp);
                            if (deltaTime > 0)
                            {
                                ulong deltaUsage = Math.Max(0, (containerStats.Stats.Cpu.UsageCoreNanoSeconds?.Value ?? 0) - (current.Cpu.UsageCoreNanoSeconds?.Value ?? 0));
                                var usageNanoCores = (ulong)((decimal)deltaUsage * 1_000_000_000m / (decimal)deltaTime);
                                ServiceContext.Instance.TraceEvents.Trace("PodTracker.RefreshAsync", $"Container: {container.Id}, DeltaTime: {deltaTime}, DeltaUsage: {deltaUsage}, UsageNanoCores: {usageNanoCores}, Current {current.Cpu}, Next: {containerStats.Stats.Cpu}");
                                containerStats.Stats.Cpu.UsageNanoCores = new UInt64Value
                                {
                                    Value = usageNanoCores
                                };
                            }
                        }
                    }
                    catch { }
                }

                containerStats = tempContainerStats;

                // podStats is only eventually used by RuntimeServices.ListPodSandboxStats... which I don't see any usage of. Leaving as is for now with this empty implementation. 
                var listPodSandboxStatsResponse = new ListPodSandboxStatsResponse();
                //var ListPodSandboxStatsResponse = await client.ListPodSandboxStats(new Runtime.V1.ListPodSandboxStatsRequest { }, cancellationToken);
                podStats = listPodSandboxStatsResponse.Stats.SingleOrDefault();
            }
            finally
            {
                semaphore.Release();
            }
        }

        public async Task<PodSnapshot> CreateSnapshotAsync(CancellationToken cancellationToken)
        {
            var result = new PodSnapshot();
            var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(SandboxId.ContainerGroupId);
            var podSandboxList = await client.ListPodSandbox(new ListPodSandboxRequest { }, cancellationToken);
            var podSandboxTemp = podSandboxList.Items.SingleOrDefault();
            if (podSandboxTemp != null)
            {
                podSandboxTemp.Id = SandboxId.ToString();
                result.PodSandbox = podSandboxTemp;
            }

            var containersResponse = await client.ListContainers(new ListContainersRequest { }, cancellationToken);
            var containersList = containersResponse.Containers.ToList();
            foreach (var container in containersList)
            {
                container.PodSandboxId = SandboxId.ToString();
                container.Id = SandboxId.CreateContainerId(container.Id).ToString();
            }

            result.Containers = containersList;

            var tempContainerStatus = new List<ContainerStatusResponse>();
            result.ContainerStatus = tempContainerStatus;

            result.SandboxId = SandboxId;
            result.PodSandboxStatus = await client.PodSandboxStatus(new PodSandboxStatusRequest { PodSandboxId = SandboxId.RemoteSandboxId, Verbose = true }, cancellationToken);
            result.PodSandboxStatus.Status.Id = SandboxId.ToString();
            foreach (var container in result.PodSandboxStatus.ContainersStatuses)
            {
                container.Id = SandboxId.CreateContainerId(container.Id).ToString();
            }

            var getLogsTasks = new List<Task>();
            foreach (var container in Containers)
            {
                try
                {
                    var request = new ContainerStatusRequest { ContainerId = SandboxId.ParseContainerId(container.Id).Container };
                    var containerStatus = await client.ContainerStatus(request, cancellationToken);
                    containerStatus.Status.Id = container.Id;
                    getLogsTasks.Add(WaitContainerLogger(ContainerId.Parse(container.Id), containerStatus.Status.LogPath));
                    tempContainerStatus.Add(containerStatus);
                }
                catch { }
            }

            try
            {
                await Task.WhenAll(getLogsTasks).ConfigureAwait(continueOnCapturedContext: false);
            }
            catch
            {
            }

            return result;
        }

        public async Task FlushStagedFilesAsync(CancellationToken cancellationToken)
        {
            await fileUploadStager.UploadAsync(cancellationToken)
                .ConfigureAwait(continueOnCapturedContext: false);
        }

        public void StartFileStagerSync()
        {
            fileUploadStager.Start();
        }
    }
}
