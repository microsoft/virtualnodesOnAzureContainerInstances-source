// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient
{
    using global::Grpc.Core;
    using Runtime.V1;
    using System.Runtime.CompilerServices;
    using Vn2.V1;

    public class VirtualCriClient : IVirtualCriClient
    {
        private readonly ISandboxClient sandboxClient;

        public string Id => this.sandboxClient.Id;

        public VirtualCriClient(ISandboxClient sandboxResolver)
        {
            this.sandboxClient = sandboxResolver;
        }

        public async Task<AttachResponse> Attach(AttachRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.AttachAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<CheckpointContainerResponse> CheckpointContainer(CheckpointContainerRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.CheckpointContainerAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<ContainerStatsResponse> ContainerStats(ContainerStatsRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.ContainerStatsAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<ContainerStatusResponse> ContainerStatus(ContainerStatusRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.ContainerStatusAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<CreateContainerResponse> CreateContainer(CreateContainerRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.CreateContainerAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<ExecResponse> Exec(ExecRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.ExecAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<ExecSyncResponse> ExecSync(ExecSyncRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.ExecSyncAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<AsyncServerStreamingCall<ContainerEventResponse>> GetContainerEvents(GetEventsRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return client.GetContainerEvents(request, cancellationToken: cancellationToken);
        }

        public async Task<ImageFsInfoResponse> ImageFsInfo(ImageFsInfoRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetImageServiceClientAsync(cancellationToken: cancellationToken);
            return await client.ImageFsInfoAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<ImageStatusResponse> ImageStatus(ImageStatusRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetImageServiceClientAsync(cancellationToken: cancellationToken);
            return await client.ImageStatusAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<ListContainersResponse> ListContainers(ListContainersRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.ListContainersAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<ListContainerStatsResponse> ListContainerStats(ListContainerStatsRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.ListContainerStatsAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<ListImagesResponse> ListImages(ListImagesRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetImageServiceClientAsync(cancellationToken: cancellationToken);
            return client.ListImages(request, cancellationToken: cancellationToken);
        }

        public async Task<ListMetricDescriptorsResponse> ListMetricDescriptors(ListMetricDescriptorsRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.ListMetricDescriptorsAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<ListPodSandboxResponse> ListPodSandbox(ListPodSandboxRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.ListPodSandboxAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<ListPodSandboxMetricsResponse> ListPodSandboxMetrics(ListPodSandboxMetricsRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.ListPodSandboxMetricsAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<ListPodSandboxStatsResponse> ListPodSandboxStats(ListPodSandboxStatsRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.ListPodSandboxStatsAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<PodSandboxStatsResponse> PodSandboxStats(PodSandboxStatsRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.PodSandboxStatsAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<PodSandboxStatusResponse> PodSandboxStatus(PodSandboxStatusRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.PodSandboxStatusAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<PortForwardResponse> PortForward(PortForwardRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.PortForwardAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<PullImageResponse> PullImage(PullImageRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetImageServiceClientAsync(cancellationToken: cancellationToken);
            return await client.PullImageAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<RemoveContainerResponse> RemoveContainer(RemoveContainerRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.RemoveContainerAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<RemoveImageResponse> RemoveImage(RemoveImageRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetImageServiceClientAsync(cancellationToken: cancellationToken);
            return await client.RemoveImageAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<RemovePodSandboxResponse> RemovePodSandbox(RemovePodSandboxRequest request, CancellationToken cancellationToken)
        {
            await this.sandboxClient.ReleaseSandbox(cancellationToken);
            return new RemovePodSandboxResponse();
        }

        public async Task<ReopenContainerLogResponse> ReopenContainerLog(ReopenContainerLogRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.ReopenContainerLogAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<RunPodSandboxResponse> RunPodSandbox(RunPodSandboxRequest request, Dictionary<string,string> createSandboxContext, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.CreateSandboxAsync(createSandboxContext: createSandboxContext, cancellationToken: cancellationToken);
            return await client.RunPodSandboxAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<RuntimeConfigResponse> RuntimeConfig(RuntimeConfigRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.RuntimeConfigAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<StartContainerResponse> StartContainer(StartContainerRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.StartContainerAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<StatusResponse> Status(StatusRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.StatusAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<StopContainerResponse> StopContainer(StopContainerRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.StopContainerAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<StopPodSandboxResponse> StopPodSandbox(StopPodSandboxRequest request, CancellationToken cancellationToken)
        {
            await this.sandboxClient.ReleaseSandbox(cancellationToken);
            return new StopPodSandboxResponse();
        }

        public async Task<UpdateContainerResourcesResponse> UpdateContainerResources(UpdateContainerResourcesRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.UpdateContainerResourcesAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<UpdateRuntimeConfigResponse> UpdateRuntimeConfig(UpdateRuntimeConfigRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.UpdateRuntimeConfigAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<VersionResponse> Version(VersionRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeServiceClientAsync(cancellationToken: cancellationToken);
            return await client.VersionAsync(request: request, cancellationToken: cancellationToken);
        }     
        
        public async Task<WriteFileResponse> WriteFile(WriteFileRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeExtensionServiceClientAsync(cancellationToken: cancellationToken);
            return await client.WriteFileAsync(request: request, cancellationToken: cancellationToken);
        }     

        public async Task<WriteFilesResponse> WriteFiles(WriteFilesRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeExtensionServiceClientAsync(cancellationToken: cancellationToken);
            return await client.WriteFilesAsync(request: request, cancellationToken: cancellationToken);
        }     
        
        public async IAsyncEnumerable<ReadContainerLogsResponse> ReadContainerLogs(ReadContainerLogsRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeExtensionServiceClientAsync(cancellationToken: cancellationToken);
            using (var call = client.ReadContainerLogs(request: request, cancellationToken: cancellationToken))
            {
                var result = call.ResponseStream.ReadAllAsync(cancellationToken);
                await foreach (var item in result.WithCancellation(cancellationToken))
                {
                    yield return item;
                }
            }
        }

        public async Task<StageAzureFileShareResponse> StageAzureFileShare(StageAzureFileShareRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeExtensionServiceClientAsync(cancellationToken: cancellationToken);
            return await client.StageAzureFileShareAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<MountBindResponse> MountBind(MountBindRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeExtensionServiceClientAsync(cancellationToken: cancellationToken);
            return await client.MountBindAsync(request: request, cancellationToken: cancellationToken);
        }

        public async Task<GetHostInfoResponse> GetHostInfo(GetHostInfoRequest request, CancellationToken cancellationToken)
        {
            var client = await this.sandboxClient.GetRuntimeExtensionServiceClientAsync(cancellationToken: cancellationToken);
            return await client.GetHostInfoAsync(request: request, cancellationToken: cancellationToken);
        }
    }
}
