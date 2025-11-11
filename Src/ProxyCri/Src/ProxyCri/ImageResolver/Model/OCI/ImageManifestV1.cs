// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using Newtonsoft.Json;

namespace ProxyCri.ImageResolver.Model.OCI
{
    class ImageManifestV1
    {

        [JsonProperty("schemaVersion")]
        public string SchemaVersion { get; set; }

        [JsonProperty("mediaType")]
        public string MediaType { get; set; }

        [JsonProperty("artifactType")]
        public string ArtifactType { get; set; }

        [JsonProperty("subject")]
        public Descriptor Subject { get; set; }

        [JsonProperty("annotations")]
        public Dictionary<string, string> Annotations { get; set; }

        [JsonProperty("layers")]
        public Descriptor[] Layers { get; set; }

        [JsonProperty("config")]
        public Descriptor Config { get; set; }
    }
}
