// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

 namespace ProxyCri.Grpc.Services
{
    using global::Grpc.Core;
    using Google.Protobuf;
    using Microsoft.IdentityModel.Tokens;
    using ProxyCri.Extensions;
    using ProxyCri.Model;
    using ProxyCri.PodManager;
    using Runtime.V1;
    using System.Collections.Concurrent;
    using System.Text;
    using VirtualCriClient.Common.Extensions;
    using VirtualCriClient.Exceptions;
    using ProxyCri.Utility;

    class RuntimeService : Runtime.V1.RuntimeService.RuntimeServiceBase
    {
        private const int RemoteCommandCompatPort = 1337;
        private static ConcurrentDictionary<string, PodSnapshot> stoppedPods = new ConcurrentDictionary<string, PodSnapshot>();

        public override Task<VersionResponse> Version(VersionRequest request, ServerCallContext context)
        {
            var result = new VersionResponse();
            result.RuntimeApiVersion = "v1";
            result.Version = request.Version;
            result.RuntimeVersion = "0.0.7";
            result.RuntimeName = "virtualcri";
            return Task.FromResult(result);
        }

        public override Task<StatusResponse> Status(StatusRequest request, ServerCallContext context)
        {
            var result = new StatusResponse
            {
                Status = new RuntimeStatus()
            };

            result.Status.Conditions.Add(new RuntimeCondition
            {
                Type = "RuntimeReady",
                Status = true
            });

            result.Status.Conditions.Add(new RuntimeCondition
            {
                Type = "NetworkReady",
                Status = true
            });

            return Task.FromResult(result); ;
        }

        public override async Task<RunPodSandboxResponse> RunPodSandbox(RunPodSandboxRequest request, ServerCallContext context)
        {
            if (ServiceContext.Instance.ImageCacheManager.IsImageCacheResource(request.Config))
            {
                return ServiceContext.Instance.ImageCacheManager.RunPodSandbox(request);
            }

            var sandboxId = SandboxId.Create(uid: request.Config.Metadata.Uid, attempt: request.Config.Metadata.Attempt.ToString(), remoteSandboxId: "unknown");
            if (request.Config.Metadata.Namespace == "kube-system" || request.Config.Metadata.Namespace == "calico-system")
            {
                if (!request.Config.Annotations.GetValueOrDefault("microsoft.containerinstance.virtualnode.kubesystem", defaultValue: "disabled").EqualsInsensitively("enabled"))
                {
                    ServiceContext.Instance.TraceEvents.Trace(operationName: "RunPodSandbox", "Unsupported namespace");
                    throw new RpcException(new global::Grpc.Core.Status(StatusCode.InvalidArgument, detail: $"Unsupported namespace '{request.Config.Metadata.Namespace}'"));
                }
            }

            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.RunPodSandbox", sandboxId.ContainerGroupId);

            var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(sandboxId.ContainerGroupId);
            var createSandboxContext = new Dictionary<string, string>();
            foreach (var kvp in request.Config.Annotations)
            {
                createSandboxContext[kvp.Key] = kvp.Value;
            }
            
            createSandboxContext["virtualnode.pods.namespace"] = request.Config.Metadata.Namespace;
            createSandboxContext["virtualnode.pods.name"] = request.Config.Metadata.Name;

            var result = await client.RunPodSandbox(
                request: request,
                createSandboxContext: createSandboxContext,
                cancellationToken: context.CancellationToken)
                .ConfigureAwait(continueOnCapturedContext: false);

            var writeFilesRequest = new Vn2.V1.WriteFilesRequest();
            writeFilesRequest.Files.Add(new Vn2.V1.WriteFileRequest
            {
                Directory = "/proc/sys/kernel/",
                Filename = "/proc/sys/kernel/hostname",
                Content = ByteString.CopyFrom(UTF8Encoding.UTF8.GetBytes(request.Config.Hostname)),
                FileMode = "DEFAULT"
            });

            await client.WriteFiles(writeFilesRequest, cancellationToken: context.CancellationToken);

            sandboxId = SandboxId.Create(
                uid: request.Config.Metadata.Uid,
                attempt: request.Config.Metadata.Attempt.ToString(),
                remoteSandboxId: result.PodSandboxId);

            ServiceContext.Instance.PodTrackerProvider.TrackPod(sandboxId);
            await ServiceContext.Instance.PodTrackerProvider.RefreshAsync(sandboxId, context.CancellationToken);

            return new RunPodSandboxResponse
            {
                PodSandboxId = sandboxId.ToString()
            };
        }

        public override async Task<StopPodSandboxResponse> StopPodSandbox(StopPodSandboxRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.StopPodSandbox", $"{request.PodSandboxId}");

            using (var cts = new CancellationTokenSource(TimeSpan.FromSeconds(45)))
            {
                using (var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cts.Token, context.CancellationToken))
                {
                    if (ServiceContext.Instance.ImageCacheManager.IsImageCacheResource(request.PodSandboxId))
                    {
                        return ServiceContext.Instance.ImageCacheManager.StopPodSandbox(request);
                    }

                    var sandboxId = SandboxId.Parse(request.PodSandboxId);
                    request.PodSandboxId = sandboxId.RemoteSandboxId;

                    try
                    {
                        var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(sandboxId.ContainerGroupId);
                        var containers = await client.ListContainers(request: new ListContainersRequest { }, cancellationToken: linkedCts.Token)
                            .ConfigureAwait(continueOnCapturedContext: false);

                        ServiceContext.Instance.TraceEvents.Trace(operationName: "StopPodSandbox.ListContainers", containers.ToString());

                        foreach (var container in containers.Containers)
                        {
                            ServiceContext.Instance.TraceEvents.Trace(operationName: "StopPodSandbox.ContainerStopAndSnapshot", container.Id);

                            await client.StopContainer(request: new StopContainerRequest { ContainerId = container.Id }, cancellationToken: linkedCts.Token)
                                    .ConfigureAwait(continueOnCapturedContext: false);

                            ServiceContext.Instance.TraceEvents.Trace(operationName: "StopPodSandbox.ContainerStopped", container.Id);
                        }

                        var snapshot = await ServiceContext.Instance.PodTrackerProvider.CreateSnapshotAsync(sandboxId, linkedCts.Token);
                        snapshot.PodSandbox.State = PodSandboxState.SandboxNotready;
                        snapshot.PodSandboxStatus.Status.State = PodSandboxState.SandboxNotready;
                        stoppedPods[sandboxId.ToString()] = snapshot;

                        await client.StopPodSandbox(request, linkedCts.Token);
                        ServiceContext.Instance.PodTrackerProvider.UntrackPod(sandboxId);
                        return new StopPodSandboxResponse();
                    }
                    catch (SandboxNotFoundException)
                    {
                        ServiceContext.Instance.PodTrackerProvider.UntrackPod(sandboxId);
                        return new StopPodSandboxResponse();
                    }
                }
            }
        }

        public override async Task<RemovePodSandboxResponse> RemovePodSandbox(RemovePodSandboxRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.RemovePodSandbox", $"{request.PodSandboxId}");

            if (ServiceContext.Instance.ImageCacheManager.IsImageCacheResource(request.PodSandboxId))
            {
                return ServiceContext.Instance.ImageCacheManager.RemovePodSandbox(request);
            }

            var sandboxId = SandboxId.Parse(request.PodSandboxId);
            request.PodSandboxId = sandboxId.RemoteSandboxId;
            try
            {
                var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(sandboxId.ContainerGroupId);
                await client.RemovePodSandbox(request, context.CancellationToken);
            }
            catch (SandboxNotFoundException)
            {
                ServiceContext.Instance.TraceEvents.Warning("RemovePodSandbox.SandboxNotFound", sandboxId.ToString());
            }

            ServiceContext.Instance.PodTrackerProvider.UntrackPod(sandboxId);
            if (stoppedPods.Remove(sandboxId.ToString(), out _))
            {
                ServiceContext.Instance.TraceEvents.Trace("RemovePodSandbox.RemoveSnapshot", sandboxId.ToString());
            }

            return new RemovePodSandboxResponse();
        }

        public override async Task<CreateContainerResponse> CreateContainer(CreateContainerRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace("RuntimeRequest.CreateContainer", request.ToString());
            if (ServiceContext.Instance.ImageCacheManager.IsImageCacheResource(request.PodSandboxId))
            {
                return ServiceContext.Instance.ImageCacheManager.CreateContainer(request);
            }

            var sandboxId = SandboxId.Parse(request.PodSandboxId);
            File.WriteAllText($"/var/lib/kubelet/{sandboxId.Uid}", request.SandboxConfig.Hostname);
            File.WriteAllText($"/var/lib/kubelet/{sandboxId.Uid}resolv.conf", request.SandboxConfig.DnsConfig.ToResolvConf());
            ServiceContext.Instance.TraceEvents.Trace("CreateContainer", request.ToString());
            request.Config.Mounts.Add(new Mount { ContainerPath = "/etc/hostname", HostPath = $"/var/lib/kubelet/{sandboxId.Uid}" });

            var injectDns = bool.Parse(request.SandboxConfig.Annotations.GetValueOrDefault("microsoft.containerinstance.virtualnode.injectdns", defaultValue: "true"));

            if (injectDns)
            {
                request.Config.Mounts.Add(new Mount { ContainerPath = "/etc/resolv.conf", HostPath = $"/var/lib/kubelet/{sandboxId.Uid}resolv.conf" });
            }

            var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(sandboxId.ContainerGroupId);
            request.PodSandboxId = sandboxId.RemoteSandboxId;
            var mountTasks = new List<Task>();
            var filteredMounts = request.Config.Mounts.Where(m => m.HostPath.StartsWith("/var/lib/kubelet/")).ToArray();
            request.Config.Mounts.Clear();
            request.Config.Mounts.AddRange(filteredMounts);
            foreach (var mnt in request.Config.Mounts)
            {
                ServiceContext.Instance.TraceEvents.Trace("Mount", mnt.ToString());
                var task = ServiceContext.Instance.PodTrackerProvider.TrackMountAsync(sandboxId, hostPath: mnt.HostPath, context.CancellationToken);
                mountTasks.Add(task);
            }

            if (mountTasks.Any())
            {
                ServiceContext.Instance.TraceEvents.Trace("CreateContainer.WaitForMounts", $"Start");
                try
                {
                    await Task.WhenAll(mountTasks).ConfigureAwait(continueOnCapturedContext: false);
                }
                catch (Exception ex)
                {
                    ServiceContext.Instance.TraceEvents.Trace("CreateContainer.WaitForMounts", $"Mounts failed: Error: '{ex}'");
                    throw;
                }

                ServiceContext.Instance.TraceEvents.Trace("CreateContainer.WaitForMounts", $"Done");
            }

            ServiceContext.Instance.TraceEvents.Trace("CreateContainer.FlushStagedFilesAsync", $"Start");
            try
            {
                await ServiceContext.Instance.PodTrackerProvider.FlushStagedFilesAsync(sandboxId, context.CancellationToken);
            }
            catch (Exception ex)
            {
                ServiceContext.Instance.TraceEvents.Trace("CreateContainer.FlushStagedFilesAsync", $"Failed: Error: '{ex}'");
                throw;
            }

            foreach (var mnt in request.Config.Mounts)
            {
                mnt.HostPath = $"sandbox://{mnt.HostPath}";
            }

            ServiceContext.Instance.PodTrackerProvider.StartBackgroundMonitors(sandboxId);

            CreateContainerResponse result;

            try
            {
                result = await client.CreateContainer(request, context.CancellationToken);
            }
            catch (RpcException ex)
            {
                throw ExceptionHelper.LogAndUnwrapGrpcException(ex);
            }

            await ServiceContext.Instance.PodTrackerProvider.RefreshAsync(sandboxId, context.CancellationToken);
            ServiceContext.Instance.TraceEvents.Trace(operationName: "CreateContainer", sandboxId.CreateContainerId(result.ContainerId).ToString());
            return new CreateContainerResponse
            {
                ContainerId = sandboxId.CreateContainerId(result.ContainerId).ToString()
            };
        }

        public override async Task<ExecResponse> Exec(ExecRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.Exec", request.ToString());
            var response = new ExecResponse
            {
                Url = $"http://127.0.0.1:{RemoteCommandCompatPort}/remotecriexec?request={Base64UrlEncoder.Encode(request.ToByteArray())}"
            };

            return response;
        }

        public override async Task<ExecSyncResponse> ExecSync(ExecSyncRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.ExecSync", request.ToString());

            var containerId = ContainerId.Parse(request.ContainerId);

            request.ContainerId = containerId.Container;
            var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(containerId.SandboxId.ContainerGroupId);
            var response = await client.ExecSync(request, context.CancellationToken);
            return response;
        }

        public override async Task<AttachResponse> Attach(AttachRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.Attach", request.ToString());

            var response = new AttachResponse
            {
                Url = $"http://127.0.0.1:{RemoteCommandCompatPort}/remotecriattach?request={Base64UrlEncoder.Encode(request.ToByteArray())}"
            };

            return response;
        }

        public override async Task<StartContainerResponse> StartContainer(StartContainerRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.StartContainer", message: $"{request.ContainerId}");

            if (ServiceContext.Instance.ImageCacheManager.IsImageCacheResource(request.ContainerId))
            {
                return ServiceContext.Instance.ImageCacheManager.StartContainer(request);
            }

            var containerId = ContainerId.Parse(request.ContainerId);

            request.ContainerId = containerId.Container;
            var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(containerId.SandboxId.ContainerGroupId);

            try
            {
                await client.StartContainer(request, context.CancellationToken);

            }
            catch (RpcException ex)
            {
                throw ExceptionHelper.LogAndUnwrapGrpcException(ex);
            }

            await ServiceContext.Instance.PodTrackerProvider.RefreshAsync(containerId.SandboxId, context.CancellationToken);
            return new StartContainerResponse();
        }

        public override async Task<StopContainerResponse> StopContainer(StopContainerRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.StopContainer", message: $"{request.ContainerId}");
            if (ServiceContext.Instance.ImageCacheManager.IsImageCacheResource(request.ContainerId))
            {
                return ServiceContext.Instance.ImageCacheManager.StopContainer(request);
            }

            var containerId = ContainerId.Parse(request.ContainerId);

            request.ContainerId = containerId.Container;
            var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(containerId.SandboxId.ContainerGroupId);
            var result = await client.StopContainer(request, context.CancellationToken);
            await ServiceContext.Instance.PodTrackerProvider.RefreshAsync(containerId.SandboxId, context.CancellationToken);
            return new StopContainerResponse();
        }

        public override async Task<RemoveContainerResponse> RemoveContainer(RemoveContainerRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.RemoveContainer", message: $"{request.ContainerId}");

            if (ServiceContext.Instance.ImageCacheManager.IsImageCacheResource(request.ContainerId))
            {
                return ServiceContext.Instance.ImageCacheManager.RemoveContainer(request);
            }

            var containerId = ContainerId.Parse(request.ContainerId);

            request.ContainerId = containerId.Container;
            var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(containerId.SandboxId.ContainerGroupId);
            try
            {
                var result = await client.RemoveContainer(request, context.CancellationToken);
                await ServiceContext.Instance.PodTrackerProvider.RefreshAsync(containerId.SandboxId, context.CancellationToken);
            }
            catch (SandboxNotFoundException)
            {
                ServiceContext.Instance.TraceEvents.Warning("RemoveContainer.SandboxNotFound", containerId.SandboxId.ToString());

                var stoppedPod = stoppedPods.GetValueOrDefault(containerId.SandboxId.ToString());
                if (stoppedPod != null)
                {
                    ServiceContext.Instance.TraceEvents.Trace("RemoveContainer.PodSnapshotFound", stoppedPod.ToString());
                    stoppedPod.ContainerStatus.RemoveAll(c => c.Status.Id == containerId.ToString());
                    stoppedPod.Containers.RemoveAll(c => c.Id == containerId.ToString());
                    ServiceContext.Instance.TraceEvents.Trace("RemoveContainer.RemoveContainerFromSnapshot", stoppedPod.ToString());
                }
            }

            return new RemoveContainerResponse();
        }

        public override async Task<ListContainersResponse> ListContainers(ListContainersRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.ListContainers", message: $"{request}");

            var containers = ServiceContext.Instance.PodTrackerProvider.Containers.FilterContainers(request.Filter).ToList();

            var result = new ListContainersResponse();
            result.Containers.Add(containers);

            var imageCacheContainers = ServiceContext.Instance.ImageCacheManager.ListContainers(request).Containers.FilterContainers(request.Filter).ToList();
            result.Containers.Add(imageCacheContainers);

            var stoppedContainers = stoppedPods.Values.SelectMany(p=>p.Containers).FilterContainers(request.Filter).ToList();
            result.Containers.Add(stoppedContainers);

            return result;
        }

        public override async Task<ListContainerStatsResponse> ListContainerStats(ListContainerStatsRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.ListContainerStats", message: $"{request}");

            var containerStats = ServiceContext.Instance.PodTrackerProvider.ContainerStats(request.Filter);
            var result = new ListContainerStatsResponse();
            foreach (var container in containerStats)
            {
                container.WritableLayer = null;
            }
            
            result.Stats.Add(containerStats);
            return result;
        }

        public override async Task<ContainerStatsResponse> ContainerStats(ContainerStatsRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.ContainerStats", message: $"{request.ContainerId}");

            var containerId = SandboxId.ParseContainerId(request.ContainerId);
            request.ContainerId = containerId.Container;
            var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(containerId.SandboxId.ContainerGroupId);
            var result =  await client.ContainerStats(request: request, cancellationToken: context.CancellationToken);
            result.Stats.Attributes.Id = containerId.ToString();
            result.Stats.WritableLayer = null;
            ServiceContext.Instance.TraceEvents.Trace("ContainerStats", result.ToString());
            return result;
        }

        public override async Task<ContainerStatusResponse> ContainerStatus(ContainerStatusRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.ContainerStatus", message: $"{request.ContainerId}");

            if (ServiceContext.Instance.ImageCacheManager.IsImageCacheResource(request.ContainerId))
            {
                return ServiceContext.Instance.ImageCacheManager.ContainerStatus(request);
            }

            var stoppedContainer = stoppedPods.SelectMany(p => p.Value.ContainerStatus).FirstOrDefault(c => c.Status.Id == request.ContainerId);
            if (stoppedContainer != null)
            {
                return stoppedContainer;
            }

            var containerId = SandboxId.ParseContainerId(request.ContainerId);
            var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(containerId.SandboxId.ContainerGroupId);
            request.ContainerId = containerId.Container;
            var result = await client.ContainerStatus(request: request, cancellationToken: context.CancellationToken);
            result.Status.Id = containerId.ToString();

            await ServiceContext.Instance.PodTrackerProvider.RunContainerLogger(containerId, result.Status.LogPath);
            foreach (var mnt in result.Status.Mounts)
            {
                try
                {
                    mnt.HostPath = mnt.HostPath.Replace("sandbox://", string.Empty);

                    if (!mnt.HostPath.StartsWith("/var/lib/kubelet/"))
                    {
                        continue;
                    }

                    await ServiceContext.Instance.PodTrackerProvider.TrackMountAsync(
                        sandboxId: containerId.SandboxId,
                        hostPath: mnt.HostPath,
                        cancellationToken: context.CancellationToken);
                }
                catch (Exception ex)
                {
                    // This is a best effort, failures will be retires in next container status call and also in background worker.
                    ServiceContext.Instance.TraceEvents.Error("ContainerStatus.TrackMount", ex.ToString());
                }
            }

            ServiceContext.Instance.PodTrackerProvider.StartBackgroundMonitors(containerId.SandboxId);

            return result;
        }

        public override async Task<ListPodSandboxResponse> ListPodSandbox(ListPodSandboxRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.ListPodSandbox", message: $"{request}");
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.ListPodSandbox", message: $"TerminatedPodSnapshots: '{stoppedPods.Count}', PodTrackers: '{ServiceContext.Instance.PodTrackerProvider.ActiveTrackersCount}'");

            var pods = ServiceContext.Instance.PodTrackerProvider.Pods.FilterPodSandboxes(request.Filter).ToList();
           

            var result = new ListPodSandboxResponse();
            result.Items.Add(pods);

            var imageCachePods = ServiceContext.Instance.ImageCacheManager.ListPodSandbox(request).Items.FilterPodSandboxes(request.Filter).ToList();
            result.Items.Add(imageCachePods);

            var stoppedPodsList = stoppedPods.Values.Select(p=>p.PodSandbox).FilterPodSandboxes(request.Filter).ToList();
            result.Items.Add(stoppedPodsList);

            return result;
        }

        public override async Task<PodSandboxStatsResponse> PodSandboxStats(PodSandboxStatsRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.PodSandboxStats", message: $"{request.PodSandboxId}");

            var sandboxId = SandboxId.Parse(request.PodSandboxId);
            request.PodSandboxId = sandboxId.RemoteSandboxId;
            var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(sandboxId.ContainerGroupId);
            var result= await client.PodSandboxStats(request: request, cancellationToken: context.CancellationToken);

            foreach (var container in (result?.Stats?.Linux?.Containers).CoalesceEnumerable())
            {
                container.WritableLayer = null;
            }

            foreach (var container in (result?.Stats?.Windows?.Containers).CoalesceEnumerable())
            {
                container.WritableLayer = null;
            }

            return result;
        }

        public override async Task<ListPodSandboxStatsResponse> ListPodSandboxStats(ListPodSandboxStatsRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.ListPodSandboxStats", message: $"{request}");

            var podStats = ServiceContext.Instance.PodTrackerProvider.PodSandboxStats(request.Filter);
            var result = new ListPodSandboxStatsResponse();
            foreach (var pod in podStats)
            {
                foreach (var container in (pod?.Linux?.Containers).CoalesceEnumerable())
                {
                    container.WritableLayer = null;
                }

                foreach (var container in (pod?.Windows?.Containers).CoalesceEnumerable())
                {
                    container.WritableLayer = null;
                }
            }

            result.Stats.Add(podStats);

            return result;
        }

        public override async Task<PodSandboxStatusResponse> PodSandboxStatus(PodSandboxStatusRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.PodSandboxStatus", message: $"{request.PodSandboxId}");

            if (ServiceContext.Instance.ImageCacheManager.IsImageCacheResource(request.PodSandboxId))
            {
                return ServiceContext.Instance.ImageCacheManager.PodSandboxStatus(request);
            }

            if (stoppedPods.ContainsKey(request.PodSandboxId))
            {
                return stoppedPods[request.PodSandboxId].PodSandboxStatus;
            }

            var sandboxId = SandboxId.Parse(request.PodSandboxId);
            request.PodSandboxId = sandboxId.RemoteSandboxId;
            var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(sandboxId.ContainerGroupId);
            var result = await client.PodSandboxStatus(request: request, cancellationToken: context.CancellationToken);
            foreach(var container in result.ContainersStatuses)
            {
                container.Id = sandboxId.CreateContainerId(container.Id).ToString();
            }

            result.Status.Id = sandboxId.ToString();
            return result;
        }

        public override async Task<ReopenContainerLogResponse> ReopenContainerLog(ReopenContainerLogRequest request, ServerCallContext context)
        {
            ServiceContext.Instance.TraceEvents.Trace(operationName: "RuntimeRequest.ReopenContainerLog", message: $"{request.ContainerId}");

            var containerId = ContainerId.Parse(request.ContainerId);
            await ServiceContext.Instance.PodTrackerProvider.ReopenContainerLogs(containerId);
            return new ReopenContainerLogResponse();
        }
    }
}
