// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroupProfiles
{
    using System.Text.Json.Serialization;

    public class ContainerProperties
    {
        /// <summary> The user-provided name of the container instance. </summary>
        /// <summary> The name of the image used to create the container instance. </summary>
        [JsonPropertyName("image")]
        public string Image { get; set; }

        /// <summary> The commands to execute within the container instance in exec form. </summary>
        [JsonPropertyName("command")]
        public IList<string> Command { get; set; } = new List<string>();

        /// <summary> The environment variables to set in the container instance. </summary>
        [JsonPropertyName("environmentVariables")]
        public IList<ContainerEnvironmentVariable> EnvironmentVariables { get; set; } = new List<ContainerEnvironmentVariable>();

        /// <summary> The resource requirements of the container instance. </summary>
        [JsonPropertyName("resources")]
        public ContainerResourceRequirements Resources { get; set; }

        /// <summary> The volume mounts available to the container instance. </summary>
        [JsonPropertyName("volumeMounts")]
        public IList<ContainerVolumeMount> VolumeMounts { get; set; } = new List<ContainerVolumeMount>();

        /// <summary> The container security properties. </summary>
        [JsonPropertyName("securityContext")]
        public ContainerSecurityContextDefinition SecurityContext { get; set; }
    }
}
