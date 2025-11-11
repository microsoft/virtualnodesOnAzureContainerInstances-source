// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroupProfiles
{
    using System.Text.Json.Serialization;

    public class ContainerInstanceContainer
    {
        /// <summary> The user-provided name of the container instance. </summary>
        [JsonPropertyName("name")]
        public string Name { get; set; }
        /// <summary> The name of the image used to create the container instance. </summary>
        [JsonPropertyName("properties")]
        public ContainerProperties Properties { get; set; } = new ContainerProperties();
    }
}
