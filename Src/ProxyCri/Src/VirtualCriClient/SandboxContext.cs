// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient
{
    using Runtime.V1;
    using Vn2.V1;

    public class SandboxContext : ISandboxContext
    {
        public ISandboxClient Owner { get; }

        public CancellationTokenSource CancellationTokenSource { get; } = new CancellationTokenSource();

        public ImageService.ImageServiceClient ImageServiceClient { get; private set; }

        public RuntimeService.RuntimeServiceClient RuntimeServiceClient { get; private set; }

        public Vn2RuntimeExtensionService.Vn2RuntimeExtensionServiceClient RuntimeExtensionServiceClient { get; private set; }

        public string Token { get; private set; }

        public SandboxContext(ISandboxClient owner)
        {
            this.Owner = owner;
        }

        public void Init(
            ImageService.ImageServiceClient imageServiceClient,
            RuntimeService.RuntimeServiceClient runtimeServiceClient, 
            Vn2.V1.Vn2RuntimeExtensionService.Vn2RuntimeExtensionServiceClient runtimeExtensionServiceClient,
            string token)
        {
            this.ImageServiceClient = imageServiceClient;
            this.RuntimeServiceClient = runtimeServiceClient;
            this.RuntimeExtensionServiceClient = runtimeExtensionServiceClient;
            this.Token = token;
        }

        public async Task Invalidate(CancellationToken cancellationToken)
        {
            await this.Owner.Invalidate(this, cancellationToken);
        }
    }
}
