// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroups
{
    using System.Text.Json.Serialization;

    public class ContainerGroupFromStandbyPoolProperties
    {
        [JsonPropertyName("provisioningState")]
        public string ProvisioningState { get; set; }

        [JsonPropertyName("standByPoolProfile")]
        public StandbyPoolReference StandByPoolProfile { get; set; } = new StandbyPoolReference();

        [JsonPropertyName("containerGroupProfile")]
        public ContainerGroupProfileReference ContainerGroupProfile { get; set; } = new ContainerGroupProfileReference();

        [JsonPropertyName("subnetIds")]
        public IList<SubnetReference> SubnetIds { get; set; } = new List<SubnetReference>();
    }
}
