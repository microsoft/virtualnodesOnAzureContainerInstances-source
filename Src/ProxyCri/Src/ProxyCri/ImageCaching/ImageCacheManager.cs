// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.ImageCaching
{
    using VirtualCriClient.Common.Extensions;
    using Runtime.V1;
    using System.Collections.Concurrent;
    using System.Net;
    using System.Threading;
    using ProxyCri.Extensions;
    using IdentityModel;
    using k8s;
    using k8s.Models;
    using ProxyCri.ImageResolver.Model;

    class ImageCacheManager : IImageCacheManager
    {
        private readonly ConcurrentDictionary<string, PullImageRequest> images = new ConcurrentDictionary<string, PullImageRequest>();
        private readonly ConcurrentDictionary<string, PodSandboxStatus> pods = new ConcurrentDictionary<string, PodSandboxStatus>();
        private readonly ConcurrentDictionary<string, ContainerStatus> containers = new ConcurrentDictionary<string, ContainerStatus>();
        private readonly ConcurrentDictionary<string, string> containerToPod = new ConcurrentDictionary<string, string>();
        private readonly ConcurrentDictionary<string, ImageCacheManagerJob> jobs = new ConcurrentDictionary<string, ImageCacheManagerJob>();
        private DateTime lastGC;

        public PullImageRequest[] CachedImages => images.Values.ToArray();
        private Task task;

        public void StartBackgroundWorkers(CancellationToken cancellationToken)
        {
            this.task = Task.Run(() => CacheImagesAsync(cancellationToken));
        }

        public async Task WaitForBackgroundWorkers()
        {
            if (task == null)
            {
                return;
            }

            await task;
        }

        private async Task CacheImagesAsync(CancellationToken cancellationToken)
        {
            var lastReportedUpToDate = int.MinValue;
            var lastReportedWarmPool = int.MinValue;
            var lastReportedImages = string.Empty;

            lastGC = DateTime.UtcNow;
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    if (lastGC.Add(TimeSpan.FromMinutes(10)) < DateTime.UtcNow)
                    {
                        images.Clear();
                        lastGC = DateTime.UtcNow;
                    }

                    foreach(var job in jobs)
                    {
                        if (job.Value.IsStopped)
                        {
                            jobs.TryRemove(job.Key, out _);
                        }
                    }

                    var upToDate = jobs.Where(j => j.Value.IsUpToDate).Count();
                    var warmPool = jobs.Where(j => j.Value.IsReady).Count();
                    ServiceContext.Instance.TraceEvents.Trace("ImagecachemanagerInstances", $"ImageCaching/WarmPoolCapacity: '{upToDate}/{warmPool}'");
                    ServiceContext.Instance.TraceEvents.Trace("ImagecachemanagerInstances", Newtonsoft.Json.JsonConvert.SerializeObject(jobs.Values.Select(i => i.ToString())));

                    if (lastReportedUpToDate != upToDate || lastReportedWarmPool != warmPool)
                    {
                        ServiceContext.Instance.Kubernetes.EventsV1.CreateNamespacedEvent(
                            namespaceParameter: "default",
                            body: new Eventsv1Event
                            {
                                Action = "Vn2ImageCaching",
                                Metadata = new V1ObjectMeta
                                { Name = $"vn2-image-caching-{DateTime.UtcNow.Ticks}" },
                                EventTime = DateTime.UtcNow,
                                Note = $"ImageCaching/WarmPoolCapacity: '{upToDate}/{warmPool}'",
                                Reason = "VN2 Image caching State",
                                Regarding = new V1ObjectReference { Kind = "Node", Name = ServiceContext.Instance.ServiceConfiguration.NodeName },
                                Type = "Normal",
                                ReportingController = "ProxyCri",
                                ReportingInstance = ServiceContext.Instance.ServiceConfiguration.NodeName
                            });

                        lastReportedUpToDate = upToDate;
                        lastReportedWarmPool = warmPool;
                    }

                    ServiceContext.Instance.TraceEvents.Trace("ImagesToCache", images.Select(i => i.Value.ToString()).ConcatStrings());
                    var clients = ServiceContext.Instance.VirtualCriClientFactory.LoadPreCreatedSandboxClients(CancellationToken.None).Result;
                    ServiceContext.Instance.TraceEvents.Trace(operationName: "LoadPreCreatedSandboxClients", message: $"Found Clients: '{clients.Count()}'");
                    foreach (var client in clients)
                    {
                        var job = jobs.GetOrAdd(client.Id, k => new ImageCacheManagerJob(client));
                        if (job.IsStopped)
                        {
                            jobs.Remove(client.Id, out _);
                            job = jobs.GetOrAdd(client.Id, k => new ImageCacheManagerJob(client));
                        }

                        job.Start();
                    }

                    var clientsToRemove = jobs.Keys.Except(clients.Select(c => c.Id)).ToArray();
                    foreach (var client in clientsToRemove)
                    {
                        var job = jobs.GetValueOrDefault(client);
                        job?.Stop();
                        job = jobs.GetValueOrDefault(client);
                        if (job.IsStopped)
                        {
                            jobs.TryRemove(client, out _);
                        }
                    }

                    var imagesList = Newtonsoft.Json.JsonConvert.SerializeObject(this.images.Select(i => i.Value.Image.Image).OrderBy(i => i).ToArray());
                    if (lastReportedImages != imagesList)
                    {
                        ServiceContext.Instance.Kubernetes.EventsV1.CreateNamespacedEvent(
                            namespaceParameter: "default",
                            body: new Eventsv1Event
                            {
                                Action = "Vn2ImageCachingImages",
                                Metadata = new V1ObjectMeta
                                { Name = $"vn2-image-caching-{DateTime.UtcNow.Ticks}" },
                                EventTime = DateTime.UtcNow,
                                Note = $"Images to cache: {imagesList}",
                                Reason = "Images to cache list changed",
                                Regarding = new V1ObjectReference { Kind = "Node", Name = ServiceContext.Instance.ServiceConfiguration.NodeName },
                                Type = "Normal",
                                ReportingController = "ProxyCri",
                                ReportingInstance = ServiceContext.Instance.ServiceConfiguration.NodeName
                            });

                        lastReportedImages = imagesList;
                    }
                }
                catch (Exception ex)
                {
                    ServiceContext.Instance.TraceEvents.Error(operationName: "CacheImagesAsync", message: ex.ToString());
                }
                finally
                {
                    await Task.Delay(TimeSpan.FromSeconds(10));
                }
            }
        }

        public async Task<PullImageResponse> PullImage(PullImageRequest request)
        {
            try
            {
                var image = await ServiceContext.Instance.ImageResolver.ResolveManifestAsync(
                    image: ImageNameInfo.Parse(request.Image.Image),
                    registryCredentials: new ImageResolver.RegistryCredentials { Username = request.Auth?.Username, Password = request.Auth?.Password },
                    platform: new ImageResolver.Model.OCI.Platform { Os = "linux", Architecture = "amd64" });
                var resolvedImage = image.ToString();

                ServiceContext.Instance.TraceEvents.Trace(operationName: "PullImage.ResolveImage", message: $"OriginalImage: '{request.Image.Image}', ResolvedImage: '{resolvedImage}'");

                request.Image.Image = resolvedImage;
            }
            catch (Exception ex)
            {
                ServiceContext.Instance.TraceEvents.Trace(operationName: "PullImage.ResolveImage", message: $"Error resolving image. Fallback to original image {ex}");
            }

            images[request.Image.Image] = request;

            return new PullImageResponse
            {
                ImageRef = request.Image.Image
            };
        }

        public bool IsImageCacheResource(PodSandboxConfig podSandboxConfig)
        {
            return podSandboxConfig.Annotations.ContainsKey("microsoft.containerinstance.virtualnode.imagecachepod");
        }

        public bool IsImageCacheResource(string podOrContainerId)
        {
            return podOrContainerId.Contains("vn2.standbypools.imagecache/");
        }

        public RunPodSandboxResponse RunPodSandbox(RunPodSandboxRequest request)
        {
            var sadnboxId = $"vn2.standbypools.imagecache/{Guid.NewGuid()}";
            pods[sadnboxId] = new PodSandboxStatus
            {
                Id = sadnboxId,
                CreatedAt = DateTime.UtcNow.ToNanoSecondEpoch(),
                Metadata = request.Config.Metadata,
                Linux = new LinuxPodSandboxStatus(),
                Network = new PodSandboxNetworkStatus
                {
                    Ip = Dns.GetHostEntry(Dns.GetHostName()).AddressList.FirstOrDefault().ToString()
                },
                RuntimeHandler = request.RuntimeHandler,
                State = PodSandboxState.SandboxReady
            };
            pods[sadnboxId].Annotations.Add(request.Config.Annotations);
            pods[sadnboxId].Labels.Add(request.Config.Labels);
            return new RunPodSandboxResponse
            {
                PodSandboxId = sadnboxId
            };
        }

        public StopPodSandboxResponse StopPodSandbox(StopPodSandboxRequest request)
        {
            pods[request.PodSandboxId].State = PodSandboxState.SandboxNotready;
            foreach(var containerId in containerToPod.Where(kvp=>kvp.Value==request.PodSandboxId))
            {
                TryStopContainer(containerId.Key);
            }
            return new StopPodSandboxResponse();
        }

        public RemovePodSandboxResponse RemovePodSandbox(RemovePodSandboxRequest request)
        {
            pods.TryRemove(request.PodSandboxId, out _);
            foreach (var containerId in containerToPod.Where(kvp => kvp.Value == request.PodSandboxId))
            {
                this.containers.TryRemove(containerId.Key, out _);
                this.containerToPod.TryRemove(containerId.Key, out _);
            }

            return new RemovePodSandboxResponse();
        }

        public CreateContainerResponse CreateContainer(CreateContainerRequest request)
        {
            var containerId = $"vn2.standbypools.imagecache/{Guid.NewGuid()}";
            containerToPod[containerId] = request.PodSandboxId;
            containers[containerId] = new ContainerStatus
            {
                CreatedAt = DateTime.UtcNow.ToNanoSecondEpoch(),
                Id = containerId,
                Image = request.Config.Image,
                Metadata = request.Config.Metadata,
                State = ContainerState.ContainerCreated,
                ImageRef = request.Config.Image.Image
            };
            containers[containerId].Annotations.Add(request.Config.Annotations);
            containers[containerId].Labels.Add(request.Config.Labels);
            return new CreateContainerResponse
            {
                ContainerId = containerId
            };
        }

        public StartContainerResponse StartContainer(StartContainerRequest request)
        {
            containers[request.ContainerId].State = ContainerState.ContainerRunning;
            containers[request.ContainerId].StartedAt = DateTime.UtcNow.ToNanoSecondEpoch();
            return new StartContainerResponse();
        }

        public StopContainerResponse StopContainer(StopContainerRequest request)
        {
            TryStopContainer(request.ContainerId);

            return new StopContainerResponse();
        }

        private void TryStopContainer(string containerId)
        {
            try
            {
                containers[containerId].State = ContainerState.ContainerExited;
                containers[containerId].FinishedAt = DateTime.UtcNow.AddMinutes(-10).ToNanoSecondEpoch();
                containers[containerId].ExitCode = 0;
            }
            catch { }
        }

        public RemoveContainerResponse RemoveContainer(RemoveContainerRequest request)
        {
            containers.TryRemove(request.ContainerId, out _);
            return new RemoveContainerResponse();
        }

        public ListContainersResponse ListContainers(ListContainersRequest request)
        {
            StopContainers();

            var result = new ListContainersResponse();
            foreach (var container in containers)
            {
                var c = new Container
                {
                    PodSandboxId = containerToPod[container.Key],
                    State = container.Value.State,
                    CreatedAt = container.Value.CreatedAt,
                    Id = container.Value.Id,
                    Image = container.Value.Image,
                    Metadata = container.Value.Metadata,
                    ImageRef = container.Value.ImageRef
                };

                c.Annotations.Add(container.Value.Annotations);
                c.Labels.Add(container.Value.Labels);

                result.Containers.Add(c);
            }

            return result;
        }

        private void StopContainers()
        {
            foreach (var container in containers.Values.Where(c => c.State == ContainerState.ContainerRunning))
            {
                if (container.StartedAt.EpochToDateTime().AddMinutes(1) < DateTime.UtcNow)
                {
                    container.FinishedAt = DateTime.UtcNow.AddMinutes(-10).ToNanoSecondEpoch();
                    container.State = ContainerState.ContainerExited;
                }
            }
        }

        public ContainerStatusResponse ContainerStatus(ContainerStatusRequest request)
        {
            StopContainers();

            return new ContainerStatusResponse { Status = containers[request.ContainerId] };
        }

        public ListPodSandboxResponse ListPodSandbox(ListPodSandboxRequest request)
        {
            var result = new ListPodSandboxResponse();
            foreach (var pod in pods)
            {
                var c = new PodSandbox
                {
                    State = pod.Value.State,
                    CreatedAt = pod.Value.CreatedAt,
                    Id = pod.Value.Id,
                    Metadata = pod.Value.Metadata
                };

                c.Annotations.Add(pod.Value.Annotations);
                c.Labels.Add(pod.Value.Labels);

                result.Items.Add(c);
            }

            return result;
        }

        public PodSandboxStatusResponse PodSandboxStatus(PodSandboxStatusRequest request)
        {
            return new PodSandboxStatusResponse { Status = pods[request.PodSandboxId] };
        }
    }
}
