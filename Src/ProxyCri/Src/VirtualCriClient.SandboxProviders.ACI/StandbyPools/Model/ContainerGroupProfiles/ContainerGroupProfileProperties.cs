// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroupProfiles
{
    using System.Text.Json.Serialization;

    public class ContainerGroupProfileProperties
    {
        [JsonPropertyName("restartPolicy")]
        public string RestartPolicy { get; set; }

        [JsonPropertyName("containers")]
        public IList<ContainerInstanceContainer> Containers { get; } = new List<ContainerInstanceContainer>();

        [JsonPropertyName("volumes")]
        public IList<ContainerVolume> Volumes { get; } = new List<ContainerVolume>();

        [JsonPropertyName("osType")]
        public string OSType { get; set; }

        [JsonPropertyName("useKrypton")]
        public bool UseKrypton { get; set; }

        [JsonPropertyName("sku")]
        public string? Sku { get; internal set; }

        [JsonPropertyName("confidentialComputeProperties")]
        public ConfidentialComputeProperties ConfidentialComputeCcePolicy { get; internal set; }

        [JsonPropertyName("extensions")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public IList<ContainerExtension>? Extensions { get; internal set; }
    }
}
