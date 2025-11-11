// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Grpc.Services
{
    using global::Grpc.Core;
    using Runtime.V1;
    using System.Net;

    class MockRuntimeService : Runtime.V1.RuntimeService.RuntimeServiceBase
    {
        private static Dictionary<string, PodSandboxStatus> pods = new Dictionary<string, PodSandboxStatus>();
        private static Dictionary<string, ContainerStatus> containers = new Dictionary<string, ContainerStatus>();
        private static Dictionary<string, string> containerToPod = new Dictionary<string, string>();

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
            var sadnboxId = Guid.NewGuid().ToString();
            pods[sadnboxId] = new Runtime.V1.PodSandboxStatus
            {
                Id = sadnboxId,
                CreatedAt = DateTime.UtcNow.Ticks,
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

        public override async Task<StopPodSandboxResponse> StopPodSandbox(StopPodSandboxRequest request, ServerCallContext context)
        {
            pods[request.PodSandboxId].State = PodSandboxState.SandboxNotready;
            return new StopPodSandboxResponse();
        }

        public override async Task<RemovePodSandboxResponse> RemovePodSandbox(RemovePodSandboxRequest request, ServerCallContext context)
        {
            pods.Remove(request.PodSandboxId);
            return new RemovePodSandboxResponse();
        }

        public override async Task<CreateContainerResponse> CreateContainer(CreateContainerRequest request, ServerCallContext context)
        {
            var containerId = Guid.NewGuid().ToString();
            containerToPod[containerId] = request.PodSandboxId;
            containers[containerId] = new ContainerStatus
            {
                CreatedAt = DateTime.UtcNow.Ticks,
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

        public override async Task<StartContainerResponse> StartContainer(StartContainerRequest request, ServerCallContext context)
        {
            containers[request.ContainerId].State = ContainerState.ContainerRunning;
            containers[request.ContainerId].StartedAt = DateTime.UtcNow.Ticks;
            return new StartContainerResponse();
        }

        public override async Task<StopContainerResponse> StopContainer(StopContainerRequest request, ServerCallContext context)
        {
            containers[request.ContainerId].State = ContainerState.ContainerExited;
            containers[request.ContainerId].FinishedAt = DateTime.UtcNow.Ticks;
            containers[request.ContainerId].ExitCode = 0;

            return new StopContainerResponse();
        }

        public override async Task<RemoveContainerResponse> RemoveContainer(RemoveContainerRequest request, ServerCallContext context)
        {
            containers.Remove(request.ContainerId);
            return new RemoveContainerResponse();
        }

        public override async Task<ListContainersResponse> ListContainers(ListContainersRequest request, ServerCallContext context)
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

        private static void StopContainers()
        {
            foreach (var container in containers.Values.Where(c => c.State == ContainerState.ContainerRunning))
            {
                if (new DateTime(container.StartedAt).AddMinutes(1) < DateTime.UtcNow)
                {
                    container.FinishedAt = DateTime.UtcNow.Ticks;
                    container.State = ContainerState.ContainerExited;
                }
            }
        }

        public override async Task<ContainerStatusResponse> ContainerStatus(ContainerStatusRequest request, ServerCallContext context)
        {
            StopContainers();

            return new ContainerStatusResponse { Status = containers[request.ContainerId] };
        }

        public override async Task<ListPodSandboxResponse> ListPodSandbox(ListPodSandboxRequest request, ServerCallContext context)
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

        public override async Task<PodSandboxStatusResponse> PodSandboxStatus(PodSandboxStatusRequest request, ServerCallContext context)
        {
            return new PodSandboxStatusResponse { Status = pods[request.PodSandboxId] };
        }
    }
}
