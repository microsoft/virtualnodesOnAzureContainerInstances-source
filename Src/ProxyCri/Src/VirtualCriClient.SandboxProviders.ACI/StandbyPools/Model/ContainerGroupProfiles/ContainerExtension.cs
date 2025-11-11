// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using System.Text.Json.Serialization;

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroupProfiles
{
    public class ContainerExtension
    {
        [JsonPropertyName("name")]
        public string Name { get; set; }

        [JsonPropertyName("properties")]
        public ContainerExtensionProperties Properties { get; set; }
    }
}
