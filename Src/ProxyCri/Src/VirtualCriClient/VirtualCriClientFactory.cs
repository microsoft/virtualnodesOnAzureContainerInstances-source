// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient
{
    using System.Collections.Concurrent;
    using System.Threading;
    using global::VirtualCriClient.Common;

    public class VirtualCriClientFactory : IVirtualCriClientFactory
    {
        private readonly ISandboxClientFactory sandboxClientFactory;
        private ConcurrentDictionary<string, VirtualCriClient> sandboxCache = new ConcurrentDictionary<string, VirtualCriClient>();
        private ConcurrentDictionary<string, VirtualCriClient> preCreatedSandboxCache = new ConcurrentDictionary<string, VirtualCriClient>();

        public VirtualCriClientFactory(ISandboxClientFactory sandboxClientFactory)
        {
            this.sandboxClientFactory = sandboxClientFactory;
        }

        public IVirtualCriClient GetSandboxClient(string id)
        {
            return sandboxCache.GetOrAdd(id, (k) => new VirtualCriClient(this.sandboxClientFactory.Create(id)));
        }

        public IVirtualCriClient GetPreCreatedSandboxClient(string id)
        {
            return this.preCreatedSandboxCache.GetOrAdd(id, (k) => new VirtualCriClient(this.sandboxClientFactory.Create(id)));
        }

        public async Task<IVirtualCriClient[]> LoadAllSandboxClients(CancellationToken cancellationToken)
        {
            var clients = await this.sandboxClientFactory.ListAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
            TraceEvents.Instance.Trace(operationName: "LoadAllSandboxClients.ListAsync", Newtonsoft.Json.JsonConvert.SerializeObject(clients));
            foreach (var id in clients)
            {
                GetSandboxClient(id);
            }

            var result = sandboxCache.Values.ToArray();
            TraceEvents.Instance.Trace(operationName: "LoadAllSandboxClients.CachedClients", Newtonsoft.Json.JsonConvert.SerializeObject(result.Select(r => r.Id)));
            return result;
        }

        public async Task<IVirtualCriClient[]> LoadPreCreatedSandboxClients(CancellationToken cancellationToken)
        {
            var result = new List<IVirtualCriClient>();
            var preCreated = await this.sandboxClientFactory.ListPreCreatedAsync(cancellationToken).ConfigureAwait(continueOnCapturedContext: false);
            foreach (var id in preCreated)
            {
                result.Add(GetPreCreatedSandboxClient(id));
            }

            foreach (var removedId in this.preCreatedSandboxCache.Keys.Except(preCreated).ToArray())
            {
                this.preCreatedSandboxCache.Remove(removedId, out _);
            }

            return result.ToArray();
        }
    }
}
