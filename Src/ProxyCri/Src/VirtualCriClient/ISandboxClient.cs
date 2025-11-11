// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient
{
    using Runtime.V1;

    public interface ISandboxClient
    {
        string Id { get; }

        Task Invalidate(SandboxContext sandboxContext, CancellationToken cancellationToken);

        Task<RuntimeService.RuntimeServiceClient> GetRuntimeServiceClientAsync(CancellationToken cancellationToken);

        Task<Vn2.V1.Vn2RuntimeExtensionService.Vn2RuntimeExtensionServiceClient> GetRuntimeExtensionServiceClientAsync(CancellationToken cancellationToken);

        Task<ImageService.ImageServiceClient> GetImageServiceClientAsync(CancellationToken cancellationToken);

        Task<RuntimeService.RuntimeServiceClient> CreateSandboxAsync(Dictionary<string, string> createSandboxContext, CancellationToken cancellationToken);

        Task ReleaseSandbox(CancellationToken cancellationToken);
    }
}
