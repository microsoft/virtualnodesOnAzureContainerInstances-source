// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroupProfiles
{
    using System.Text.Json.Serialization;

    public class ContainerSecurityContextCapabilitiesDefinition
    {
        /// <summary> The capabilities to add to the container. </summary>
        [JsonPropertyName("add")]
        public IList<string> Add { get; }
        /// <summary> The capabilities to drop from the container. </summary>
        [JsonPropertyName("drop")]
        public IList<string> Drop { get; }
    }

}
