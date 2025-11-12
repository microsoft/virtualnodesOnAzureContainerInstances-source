// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI
{
    using Azure.Core;
    using Azure.Core.Pipeline;
    using Azure.Identity;
    using Azure.ResourceManager;
    using Azure.ResourceManager.ContainerInstance;
    using System.Collections.Concurrent;
    using System.Net.Http;
    using global::VirtualCriClient.Common;
    using global::VirtualCriClient.SandboxProviders.ACI.StandbyPools;

    public class ArmClientFactory : IArmClientFactory
    {
        private readonly ConcurrentDictionary<int, ArmClient> cache = new ConcurrentDictionary<int, ArmClient>();
        private int numberOfClients = 20;
        private readonly TokenCredential credential;
        private readonly bool injectZonePipelinePolicy;
        private readonly ArmEnvironment armEnvironment;

        public ArmClientFactory(TokenCredential credential, bool injectZonePipelinePolicy)
        {
            this.credential = credential ?? new DefaultAzureCredential();
            this.injectZonePipelinePolicy = injectZonePipelinePolicy;

            // Allow the user to override the ARM endpoint base URL if deploying outside of Azure's public cloud.
            // If no override is provided, default to public cloud to preserve the existing behavior.
            armEnvironment = ArmEnvironment.AzurePublicCloud;
            string? armEndpointBaseUrlOverride = Environment.GetEnvironmentVariable("ArmEndpointBaseUrl");
            // Fairly basic validation on the override value. The virtual node will not come up unless a valid ARM endpoint is provided.
            if (!string.IsNullOrEmpty(armEndpointBaseUrlOverride) && Uri.IsWellFormedUriString(armEndpointBaseUrlOverride, UriKind.Absolute))
            {
                TraceEvents.Instance.Trace("ArmClientFactory.ArmClientFactory", $"Using the provided ARM endpoint base URL: '{armEndpointBaseUrlOverride}'.");
                armEnvironment = new ArmEnvironment(new Uri(armEndpointBaseUrlOverride), armEndpointBaseUrlOverride);
            }
            else
            {
                TraceEvents.Instance.Trace("ArmClientFactory.ArmClientFactory", "An override value for the ARM endpoint base URL either was not provided or does not resolve to a valid URL. Defaulting to Azure's public cloud.");
            }
        }

        public ArmClient GetClient()
        {
            var index = Math.Abs(Guid.NewGuid().GetHashCode()) % numberOfClients;
            return cache.GetOrAdd(
                index,
                _ =>
                {
                    var httpClient = new HttpClient(new HttpClientHandler());
                    httpClient.Timeout = TimeSpan.FromSeconds(40);
                    var options = new ArmClientOptions
                    {
                        Transport = new HttpClientTransport(httpClient),
                        Environment = armEnvironment
                    };

                    if (this.injectZonePipelinePolicy)
                    {
                        options.AddPolicy(new HttpPipelinePolicyZoneAddForStandbyPoolCg(), HttpPipelinePosition.PerCall);
                    }

                    options.AddPolicy(new HttpPipelineTracingPolicy(), HttpPipelinePosition.PerRetry);
                    
                    options.SetApiVersion(ContainerGroupResource.ResourceType, "2023-05-01");
                    options.SetApiVersion("Microsoft.ContainerInstance/containerGroupProfiles", "2024-05-01-preview");
                    options.SetApiVersion("Microsoft.StandbyPool/standbyContainerGroupPools", "2024-08-01-preview");

                    var client = new ArmClient(
                        credential: credential,
                        defaultSubscriptionId: default,
                        options: options);
                    return client;
                });
        }
    }
}
