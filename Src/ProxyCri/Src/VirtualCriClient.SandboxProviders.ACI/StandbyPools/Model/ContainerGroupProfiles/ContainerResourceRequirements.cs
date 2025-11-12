// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroupProfiles
{
    using System.Text.Json.Serialization;

    public class ContainerResourceRequirements
    {
        /// <summary> The resource requests of this container instance. </summary>
        [JsonPropertyName("requests")]
        public ContainerResourceRequestsContent Requests { get; set; }
    }
}
