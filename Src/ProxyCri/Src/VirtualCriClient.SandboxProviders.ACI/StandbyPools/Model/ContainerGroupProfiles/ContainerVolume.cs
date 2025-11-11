// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroupProfiles
{
    using System.Text.Json.Serialization;

    public class ContainerVolume
    {
        /// <summary> The name of the volume. </summary>
        [JsonPropertyName("name")]
        public string Name { get; set; }
        /// <summary> The Azure File volume. </summary>
        [JsonPropertyName("emptyDir")]
        public object EmptyDir { get; set; }
        /// <summary> The secret volume. </summary>
        [JsonPropertyName("secret")]
        public Dictionary<string, string> Secret { get; set; }
    }
}
