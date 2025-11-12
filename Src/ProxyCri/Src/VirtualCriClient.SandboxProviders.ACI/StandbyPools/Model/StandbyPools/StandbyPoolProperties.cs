// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.StandbyPools
{
    using System.Text.Json.Serialization;

    public class StandbyPoolProperties
    {
        [JsonPropertyName("elasticityProfile")]
        public ElasticityProfile ElasticityProfile { get; set; } = new ElasticityProfile();
        [JsonPropertyName("containerGroupProperties")]
        public StandbyPoolContainerGroupProperties ContainerGroupProperties { get; set; } = new StandbyPoolContainerGroupProperties();

        [JsonPropertyName("zones")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<string>? Zones { get; set; }
    }
}
