// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.StandbyPools
{
    using System.Text.Json.Serialization;

    public class ElasticityProfile
    {
        [JsonPropertyName("maxReadyCapacity")]
        public int MaxReadyCapacity { get; set; } = 5;
        [JsonPropertyName("refillPolicy")]
        public string RefillPolicy { get; set; } = "always";
    }
}
