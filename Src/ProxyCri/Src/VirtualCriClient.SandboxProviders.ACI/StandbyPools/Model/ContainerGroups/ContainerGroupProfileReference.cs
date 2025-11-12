// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroups
{
    using System.Text.Json.Serialization;

    public class ContainerGroupProfileReference
    {
        [JsonPropertyName("id")]
        public string Id { get; set; }

        [JsonPropertyName("revision")]
        public int Revision { get; set; }
    }
}
