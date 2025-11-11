// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroupProfiles
{
    using System.Text.Json.Serialization;

    public class ContainerEnvironmentVariable
    {
        /// <summary> The name of the environment variable. </summary>
        [JsonPropertyName("name")]
        public string Name { get; set; }
        /// <summary> The value of the environment variable. </summary>
        [JsonPropertyName("value")]
        public string Value { get; set; }
        /// <summary> The value of the secure environment variable. </summary>
        [JsonPropertyName("secureValue")]
        public string SecureValue { get; set; }
    }

}
