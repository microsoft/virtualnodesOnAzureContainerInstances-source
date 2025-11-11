// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using Newtonsoft.Json;

namespace ProxyCri.ImageResolver.Model.OCI
{
    public class Platform
    {
        [JsonProperty("architecture")]
        public string Architecture { get; set; }

        [JsonProperty("variant")]
        public string Variant { get; set; }

        [JsonProperty("features")]
        public string[] Features { get; set; }

        [JsonProperty("os")]
        public string Os { get; set; }

        [JsonProperty("os.version")]
        public string OsVersion { get; set; }

        [JsonProperty("os.features")]
        public string[] OsFeatures { get; set; }

    }
}
