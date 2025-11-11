// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient
{
    using global::Grpc.Core;
    using Runtime.V1;
    using System.Runtime.CompilerServices;
    using Vn2.V1;

    public interface IVirtualCriClient
    {
        string Id { get; }
        Task<AttachResponse> Attach(AttachRequest request, CancellationToken cancellationToken);
        Task<CheckpointContainerResponse> CheckpointContainer(CheckpointContainerRequest request, CancellationToken cancellationToken);
        Task<ContainerStatsResponse> ContainerStats(ContainerStatsRequest request, CancellationToken cancellationToken);
        Task<ContainerStatusResponse> ContainerStatus(ContainerStatusRequest request, CancellationToken cancellationToken);
        Task<CreateContainerResponse> CreateContainer(CreateContainerRequest request, CancellationToken cancellationToken);
        Task<ExecResponse> Exec(ExecRequest request, CancellationToken cancellationToken);
        Task<ExecSyncResponse> ExecSync(ExecSyncRequest request, CancellationToken cancellationToken);
        Task<AsyncServerStreamingCall<ContainerEventResponse>> GetContainerEvents(GetEventsRequest request, CancellationToken cancellationToken);
        Task<ImageFsInfoResponse> ImageFsInfo(ImageFsInfoRequest request, CancellationToken cancellationToken);
        Task<ImageStatusResponse> ImageStatus(ImageStatusRequest request, CancellationToken cancellationToken);
        Task<ListContainersResponse> ListContainers(ListContainersRequest request, CancellationToken cancellationToken);
        Task<ListContainerStatsResponse> ListContainerStats(ListContainerStatsRequest request, CancellationToken cancellationToken);
        Task<ListImagesResponse> ListImages(ListImagesRequest request, CancellationToken cancellationToken);
        Task<ListMetricDescriptorsResponse> ListMetricDescriptors(ListMetricDescriptorsRequest request, CancellationToken cancellationToken);
        Task<ListPodSandboxResponse> ListPodSandbox(ListPodSandboxRequest request, CancellationToken cancellationToken);
        Task<ListPodSandboxMetricsResponse> ListPodSandboxMetrics(ListPodSandboxMetricsRequest request, CancellationToken cancellationToken);
        Task<ListPodSandboxStatsResponse> ListPodSandboxStats(ListPodSandboxStatsRequest request, CancellationToken cancellationToken);
        Task<PodSandboxStatsResponse> PodSandboxStats(PodSandboxStatsRequest request, CancellationToken cancellationToken);
        Task<PodSandboxStatusResponse> PodSandboxStatus(PodSandboxStatusRequest request, CancellationToken cancellationToken);
        Task<PortForwardResponse> PortForward(PortForwardRequest request, CancellationToken cancellationToken);
        Task<PullImageResponse> PullImage(PullImageRequest request, CancellationToken cancellationToken);
        Task<RemoveContainerResponse> RemoveContainer(RemoveContainerRequest request, CancellationToken cancellationToken);
        Task<RemoveImageResponse> RemoveImage(RemoveImageRequest request, CancellationToken cancellationToken);
        Task<RemovePodSandboxResponse> RemovePodSandbox(RemovePodSandboxRequest request, CancellationToken cancellationToken);
        Task<ReopenContainerLogResponse> ReopenContainerLog(ReopenContainerLogRequest request, CancellationToken cancellationToken);
        Task<RunPodSandboxResponse> RunPodSandbox(RunPodSandboxRequest request, Dictionary<string, string> createSandboxContext, CancellationToken cancellationToken);
        Task<RuntimeConfigResponse> RuntimeConfig(RuntimeConfigRequest request, CancellationToken cancellationToken);
        Task<StartContainerResponse> StartContainer(StartContainerRequest request, CancellationToken cancellationToken);
        Task<StatusResponse> Status(StatusRequest request, CancellationToken cancellationToken);
        Task<StopContainerResponse> StopContainer(StopContainerRequest request, CancellationToken cancellationToken);
        Task<StopPodSandboxResponse> StopPodSandbox(StopPodSandboxRequest request, CancellationToken cancellationToken);
        Task<UpdateContainerResourcesResponse> UpdateContainerResources(UpdateContainerResourcesRequest request, CancellationToken cancellationToken);
        Task<UpdateRuntimeConfigResponse> UpdateRuntimeConfig(UpdateRuntimeConfigRequest request, CancellationToken cancellationToken);
        Task<VersionResponse> Version(VersionRequest request, CancellationToken cancellationToken);
        Task<WriteFileResponse> WriteFile(WriteFileRequest request, CancellationToken cancellationToken);
        Task<WriteFilesResponse> WriteFiles(WriteFilesRequest request, CancellationToken cancellationToken);
        Task<StageAzureFileShareResponse> StageAzureFileShare(StageAzureFileShareRequest request, CancellationToken cancellationToken);
        Task<MountBindResponse> MountBind(MountBindRequest request, CancellationToken cancellationToken);
        IAsyncEnumerable<ReadContainerLogsResponse> ReadContainerLogs(ReadContainerLogsRequest request, [EnumeratorCancellation] CancellationToken cancellationToken);
        Task<GetHostInfoResponse> GetHostInfo(GetHostInfoRequest request, CancellationToken cancellationToken);
    }
}
