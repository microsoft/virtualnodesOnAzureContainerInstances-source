// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroups
{
    using System.Text.Json.Serialization;

    public class SubnetReference
    {
        [JsonPropertyName("id")]
        public string Id { get; set; }
    }
}
