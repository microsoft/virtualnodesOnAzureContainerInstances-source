// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI
{
    using Azure.Core;

    public interface ISandboxProvider
    {
        Task<ResourceIdentifier> GetOrCreateSandboxAsync(string id, Dictionary<string, string> createSandboxContext, CancellationToken cancellationToken);
        Task<ResourceIdentifier> GetSandboxAsync(string id, CancellationToken cancellationToken);
        Task ReleaseSandboxAsync(string id, CancellationToken cancellationToken);
        Task<string[]> ListSandboxAsync(CancellationToken cancellationToken);
        Task InitAsync(CancellationToken cancellationToken);
        Task<string[]> ListPrecreatedSandboxAsync(CancellationToken cancellationToken);
        void StartBackgroundWorkers(CancellationToken cancellationToken);
        Task WaitForBackgroundWorkers();
        Task<bool> HasKubeProxyContainer(string containerGroupId, CancellationToken cancellationToken);
    }
}
