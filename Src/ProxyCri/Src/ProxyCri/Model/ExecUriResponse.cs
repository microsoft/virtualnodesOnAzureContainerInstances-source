// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Model
{
    using Newtonsoft.Json;

    public class ExecUriResponse
    {
        [JsonProperty("url")]
        public string Url { get; set; }

        [JsonProperty("token")]
        public string Token { get; set; }
    }
}
