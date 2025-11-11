// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using Newtonsoft.Json;

namespace ProxyCri.ImageResolver.Model.OCI
{
    class Descriptor
    {
        [JsonProperty("mediaType")]
        public string MediaType { get; set; }

        [JsonProperty("data")]
        public string Data { get; set; }

        [JsonProperty("artifactType")]
        public string ArtifactType { get; set; }

        [JsonProperty("digest")]
        public string Digest { get; set; }

        [JsonProperty("size")]
        public long Size { get; set; }

        [JsonProperty("urls")]
        public string[] Urls { get; set; }

        [JsonProperty("annotations")]
        public Dictionary<string, string> Annotations { get; set; }
    }
}
