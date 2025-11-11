// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI
{
    using Azure.Core;
    using Azure.ResourceManager.ContainerInstance;
    using Azure.ResourceManager.ContainerInstance.Models;
    using global::Grpc.Core.Interceptors;
    using global::Grpc.Net.Client;
    using Runtime.V1;
    using System.Net.Http.Json;
    using System.Threading;
    using global::VirtualCriClient.Grpc.Interceptors;
    using Vn2.V1;
    using global::VirtualCriClient.Common;

    class AciSandboxClient : ISandboxClient
    {
        private readonly string id;
        private GrpcChannel channel;
        private SandboxContext sandboxContext;
        private readonly SemaphoreSlim semaphoreSlim = new SemaphoreSlim(1);
        private readonly ISandboxProvider sandboxProvider;
        private readonly IArmClientFactory armClientFactory;

        public string Id => this.id;
        private readonly string operationNamePrefix;

        public async Task Invalidate(SandboxContext sandboxContext, CancellationToken cancellationToken)
        {
            if (this.sandboxContext != sandboxContext)
            {
                TraceEvents.Instance.Trace(operationName: $"{operationNamePrefix}.Invalidate.NotCurrent", message: $"id: '{id}'");
                return;
            }

            await semaphoreSlim.WaitAsync(cancellationToken);
            try
            {
                if (this.sandboxContext == sandboxContext)
                {
                    TraceEvents.Instance.Trace(operationName: $"{operationNamePrefix}.Invalidate", message: $"id: '{id}'");
                    this.sandboxContext.CancellationTokenSource.Cancel();
                    this.sandboxContext = null;
                }
            }
            finally
            {
                semaphoreSlim.Release();
            }
        }

        public async Task ReleaseSandbox(CancellationToken cancellationToken)
        {
            await semaphoreSlim.WaitAsync(cancellationToken);

            try
            {
                TraceEvents.Instance.Trace(operationName: $"{operationNamePrefix}.ReleaseSandbox", id);
                await sandboxProvider.ReleaseSandboxAsync(id: id, cancellationToken: cancellationToken);
            }
            finally
            {
                semaphoreSlim.Release();
            }
        }

        public AciSandboxClient(string id, ISandboxProvider sandboxProvider, IArmClientFactory armClientFactory)
        {
            this.id = id;
            this.sandboxProvider = sandboxProvider;
            this.armClientFactory = armClientFactory;
            this.operationNamePrefix = $"AciSandboxClient.{id}";
        }

        private async Task<SandboxContext> RefreshSanboxContext(bool create, Dictionary<string, string> createSandboxContext, CancellationToken cancellationToken)
        {
            while (true)
            {
                try
                {
                    return await this.RefreshSanboxContextInternal(create: create, createSandboxContext: createSandboxContext, cancellationToken: cancellationToken);
                }
                catch (TaskCanceledException)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        throw;
                    }
                }
            }
        }

        private async Task<SandboxContext> RefreshSanboxContextInternal(bool create, Dictionary<string,string> createSandboxContext, CancellationToken cancellationToken)
        {
            var currentSanboxContext = sandboxContext;
            if (currentSanboxContext != null)
            {
                return currentSanboxContext;
            }

            var waitForLock = DateTime.UtcNow;
            await semaphoreSlim.WaitAsync(cancellationToken);

            try
            {
                currentSanboxContext = this.sandboxContext;
                if (currentSanboxContext != null)
                {
                    TraceEvents.Instance.Trace(operationName: $"{operationNamePrefix}.RefreshSanboxContext.GetExisting", $"{id} - waitForLock: '{DateTime.UtcNow - waitForLock}'");
                    return currentSanboxContext;
                }

                ResourceIdentifier cgId;
                if (create)
                {
                    TraceEvents.Instance.Trace(operationName: $"{operationNamePrefix}.RefreshSanboxContext.CreateSandbox", $"{id} - waitForLock: '{DateTime.UtcNow - waitForLock}'");

                    cgId = await sandboxProvider.GetOrCreateSandboxAsync(id: id, createSandboxContext: createSandboxContext, cancellationToken: cancellationToken);
                }
                else
                {
                    TraceEvents.Instance.Trace(operationName: $"{operationNamePrefix}.RefreshSanboxContext.GetSandbox", $"{id} - waitForLock: '{DateTime.UtcNow - waitForLock}'");

                    cgId = await sandboxProvider.GetSandboxAsync(id: id, cancellationToken: cancellationToken);
                }

                var cg = this.armClientFactory.GetClient().GetContainerGroupResource(cgId);
                var result = await cg.ExecuteContainerCommandAsync(
                    containerName: "mounthost",
                    content: new ContainerExecContent { Command = "ls", TerminalSize = new ContainerExecRequestTerminalSize { Cols = 100, Rows = 100 } });
                var tokenUri = result.Value.WebSocketUri.ToString()
                    .Replace("/execstream", "/remotecri")
                    .Replace("wss:", "https:");
                var msg = new HttpRequestMessage();
                msg.Method = HttpMethod.Get;
                msg.Headers.TryAddWithoutValidation("authorization", result.Value.Password);
                msg.RequestUri = new Uri(tokenUri);
                var httpClient = new HttpClient();
                httpClient.Timeout = TimeSpan.FromMinutes(15);
                var token = await httpClient.SendAsync(msg);
                token.EnsureSuccessStatusCode();
                var azureVirutalCriGetTokenResponse = await token.Content.ReadFromJsonAsync<AciGetTokenResponse>();
                channel = GrpcChannel.ForAddress(azureVirutalCriGetTokenResponse.Address);
                var sandboxContext = new SandboxContext(owner: this);
                var invoker = channel.Intercept(new VirtualCriClientInterceptor(sandboxContext)).Intercept(new ClientTraceInterceptor());
                var runtimeServiceClient = new RuntimeService.RuntimeServiceClient(invoker);
                var imageServiceClient = new ImageService.ImageServiceClient(invoker);
                var runtimeExtensionServiceClient = new Vn2RuntimeExtensionService.Vn2RuntimeExtensionServiceClient(invoker);
                sandboxContext.Init(
                    runtimeServiceClient: runtimeServiceClient, 
                    imageServiceClient: imageServiceClient,
                    runtimeExtensionServiceClient: runtimeExtensionServiceClient,
                    token: azureVirutalCriGetTokenResponse.Token);
                this.sandboxContext = sandboxContext;
                TraceEvents.Instance.Trace(operationName: $"{operationNamePrefix}.RefreshSanboxContext.CreateNewSandboxContext", $"id: '{id}");

                return sandboxContext;
            }
            finally
            {
                semaphoreSlim.Release();
            }
        }

        public async Task<ImageService.ImageServiceClient> GetImageServiceClientAsync(CancellationToken cancellationToken)
        {
            var sandboxContext = await RefreshSanboxContext(create: false, createSandboxContext: null, cancellationToken: cancellationToken);
            return sandboxContext.ImageServiceClient;
        }

        public async Task<RuntimeService.RuntimeServiceClient> GetRuntimeServiceClientAsync(CancellationToken cancellationToken)
        {
            var sandboxContext = await RefreshSanboxContext(create: false, createSandboxContext: null, cancellationToken: cancellationToken);
            return sandboxContext.RuntimeServiceClient;
        }

        public async Task<RuntimeService.RuntimeServiceClient> CreateSandboxAsync(Dictionary<string,string> createSandboxContext, CancellationToken cancellationToken)
        {
            var sandboxContext = await RefreshSanboxContext(
                create: true, 
                createSandboxContext: createSandboxContext, 
                cancellationToken: cancellationToken);

            return sandboxContext.RuntimeServiceClient;
        }

        public async Task<Vn2RuntimeExtensionService.Vn2RuntimeExtensionServiceClient> GetRuntimeExtensionServiceClientAsync(CancellationToken cancellationToken)
        {
            var sandboxContext = await RefreshSanboxContext(create: false, createSandboxContext: null, cancellationToken: cancellationToken);
            return sandboxContext.RuntimeExtensionServiceClient;
        }
    }
}
