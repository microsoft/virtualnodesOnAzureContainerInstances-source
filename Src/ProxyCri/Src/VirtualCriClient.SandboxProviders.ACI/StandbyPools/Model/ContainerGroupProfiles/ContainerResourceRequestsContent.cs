// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroupProfiles
{
    using System.Text.Json.Serialization;

    public class ContainerResourceRequestsContent
    {
        /// <summary> The memory request in GB of this container instance. </summary>
        [JsonPropertyName("memoryInGB")]
        public double MemoryInGB { get; set; }
        /// <summary> The CPU request of this container instance. </summary>
        [JsonPropertyName("cpu")]
        public double Cpu { get; set; }
    }


}
