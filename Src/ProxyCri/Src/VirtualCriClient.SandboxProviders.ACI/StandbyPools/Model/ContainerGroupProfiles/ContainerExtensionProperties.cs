// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using System.Text.Json.Serialization;

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroupProfiles
{
    public class ContainerExtensionProperties
    {
        [JsonPropertyName("extensionType")]
        public string ExtensionType { get; set; }

        [JsonPropertyName("version")]
        public string Version { get; set; }

        [JsonPropertyName("settings")]
        public Dictionary<string, string> Settings { get; set; }
    }
}
