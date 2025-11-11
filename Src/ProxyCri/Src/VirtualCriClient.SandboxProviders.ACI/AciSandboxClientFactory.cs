// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI
{
    using Azure.Core;
    using System.Threading;
    using global::VirtualCriClient.Common;

    public class AciSandboxClientFactory : ISandboxClientFactory
    {
        private readonly string nodeName;
        private readonly IArmClientFactory armClientFactory;
        private readonly ISandboxProvider sandboxProvider;

        public AciSandboxClientFactory(IArmClientFactory armClientFactory, ISandboxProvider sandboxProvider)
        {
            this.armClientFactory = armClientFactory;
            this.sandboxProvider = sandboxProvider;
        }

        public ISandboxClient Create(string id)
        {
            return new AciSandboxClient(
                id: id,
                sandboxProvider: sandboxProvider,
                armClientFactory: armClientFactory);
        }

        public async Task<string[]> ListAsync(CancellationToken cancellationToken)
        {
            var result = await sandboxProvider.ListSandboxAsync(cancellationToken: cancellationToken);
            TraceEvents.Instance.Trace(operationName: "AciSandboxClientFactory.ListAsync", message: Newtonsoft.Json.JsonConvert.SerializeObject(result));
            return result;
        }

        public async Task<string[]> ListPreCreatedAsync(CancellationToken cancellationToken)
        {
            return await sandboxProvider.ListPrecreatedSandboxAsync(cancellationToken: cancellationToken);
        }
    }
}
