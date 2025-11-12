// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroupProfiles
{
    using System.Text.Json.Serialization;

    public class ConfidentialComputeProperties
    {
        [JsonPropertyName("ccePolicy")]
        public string CCEPolicy { get; set; }
    }
}
