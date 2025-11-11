// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.StandbyPools
{
    using System.Text.Json.Serialization;

    public class StandbyPoolContainerGroupProperties
    {
        [JsonPropertyName("containerGroupProfile")]
        public ContainerGroupProfileReference ContainerGroupProfile { get; set; } = new ContainerGroupProfileReference();

        [JsonPropertyName("subnetIds")]
        public IList<SubnetReference> SubnetIds { get; set; } = new List<SubnetReference>();
    }
}
