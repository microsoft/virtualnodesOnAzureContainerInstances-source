// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using Newtonsoft.Json;

namespace ProxyCri.ImageResolver.Model.OCI
{
    class ImageManifestIndexManifestItem : Descriptor
    {
        [JsonProperty("platform")]
        public Platform Platform { get; set; }
    }
}
