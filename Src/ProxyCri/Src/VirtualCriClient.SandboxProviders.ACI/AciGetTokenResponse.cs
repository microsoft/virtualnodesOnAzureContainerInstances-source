// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI
{
    using System.Text.Json.Serialization;

    class AciGetTokenResponse
    {
        [JsonPropertyName("address")]
        public string Address { get; set; }

        [JsonPropertyName("access_token")]
        public string Token { get; set; }
    }
}
