// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using Newtonsoft.Json;

namespace ProxyCri.ImageResolver.Model.OCI
{
    class ImageManifestIndexV1
    {

        [JsonProperty("schemaVersion")]
        public string SchemaVersion { get; set; }

        [JsonProperty("mediaType")]
        public string MediaType { get; set; }

        [JsonProperty("artifactType")]
        public string ArtifactType { get; set; }

        [JsonProperty("manifests")]
        public ImageManifestIndexManifestItem[] Manifests { get; set; }

        [JsonProperty("annotations")]
        public Dictionary<string, string> Annotations { get; set; }

        [JsonProperty("subject")]
        public Descriptor Subject { get; set; }
    }
}
