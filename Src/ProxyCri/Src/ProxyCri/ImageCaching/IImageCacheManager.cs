// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using Runtime.V1;

namespace ProxyCri.ImageCaching
{
    public interface IImageCacheManager
    {
        PullImageRequest[] CachedImages { get; }

        void StartBackgroundWorkers(CancellationToken cancellationToken);
        Task WaitForBackgroundWorkers();
        ContainerStatusResponse ContainerStatus(ContainerStatusRequest request);
        CreateContainerResponse CreateContainer(CreateContainerRequest request);
        bool IsImageCacheResource(PodSandboxConfig podSandboxConfig);
        bool IsImageCacheResource(string podOrContainerId);
        ListContainersResponse ListContainers(ListContainersRequest request);
        ListPodSandboxResponse ListPodSandbox(ListPodSandboxRequest request);
        PodSandboxStatusResponse PodSandboxStatus(PodSandboxStatusRequest request);
        Task<PullImageResponse> PullImage(PullImageRequest request);
        RemoveContainerResponse RemoveContainer(RemoveContainerRequest request);
        RemovePodSandboxResponse RemovePodSandbox(RemovePodSandboxRequest request);
        RunPodSandboxResponse RunPodSandbox(RunPodSandboxRequest request);
        StartContainerResponse StartContainer(StartContainerRequest request);
        StopContainerResponse StopContainer(StopContainerRequest request);
        StopPodSandboxResponse StopPodSandbox(StopPodSandboxRequest request);
    }
}
