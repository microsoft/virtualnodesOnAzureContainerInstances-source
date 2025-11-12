// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroupProfiles
{
    using System.Text.Json.Serialization;

    public class ContainerSecurityContextDefinition
    {
        /// <summary> The flag to determine if the container permissions is elevated to Privileged. </summary>
        [JsonPropertyName("privileged")]
        public bool? Privileged { get; set; }
        /// <summary> A boolean value indicating whether the init process can elevate its privileges. </summary>
        [JsonPropertyName("allowPrivilegeEscalation")]
        public bool? AllowPrivilegeEscalation { get; set; }
        /// <summary> The capabilities to add or drop from a container. </summary>
        [JsonPropertyName("capabilities")]
        public ContainerSecurityContextCapabilitiesDefinition Capabilities { get; set; }
        /// <summary> Sets the User GID for the container. </summary>
        [JsonPropertyName("runAsGroup")]
        public int? RunAsGroup { get; set; }
        /// <summary> Sets the User UID for the container. </summary>
        [JsonPropertyName("runAsUser")]
        public int? RunAsUser { get; set; }
        /// <summary> a base64 encoded string containing the contents of the JSON in the seccomp profile. </summary>
        [JsonPropertyName("seccompProfile")]
        public string SeccompProfile { get; set; }
    }

}
