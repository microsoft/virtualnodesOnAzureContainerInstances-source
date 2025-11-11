// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroupProfiles
{
    using System.Text.Json.Serialization;

    public class ContainerVolumeMount
    {
        /// <summary> The name of the volume mount. </summary>
        [JsonPropertyName("name")]
        public string Name { get; set; }
        /// <summary> The path within the container where the volume should be mounted. Must not contain colon (:). </summary>
        [JsonPropertyName("mountPath")]
        public string MountPath { get; set; }
    }
}
