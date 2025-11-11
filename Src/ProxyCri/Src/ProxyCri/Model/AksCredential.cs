// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Model
{
    using Newtonsoft.Json;

    public class AksCredential
    {
        [JsonProperty("cloud")]
        public string Cloud { get; set; }

        [JsonProperty("tenantId")]
        public string TenantID { get; set; }

        [JsonProperty("subscriptionId")]
        public string SubscriptionID { get; set; }

        [JsonProperty("aadClientId")]
        public string ClientID { get; set; }

        [JsonProperty("aadClientSecret")]
        public string ClientSecret { get; set; }

        [JsonProperty("resourceGroup")]
        public string ResourceGroup { get; set; }

        [JsonProperty("location")]
        public string Region { get; set; }

        [JsonProperty("vnetName")]
        public string VNetName { get; set; }

        [JsonProperty("vnetResourceGroup")]
        public string VNetResourceGroup { get; set; }

        [JsonProperty("userAssignedIdentityID")]
        public string UserAssignedIdentityID { get; set; }
    }
}
