// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri
{
    using ProxyCri.Model;
    using System.Numerics;
    using System.Security.Cryptography;
    using System.Text;
    using VirtualCriClient.Common.Extensions;

    class ServiceConfiguration : IServiceConfiguration
    {
        public string ListenEndpoint { get; }

        public string Subscription { get; }

        public string ResourceGroup { get; }

        public string Location { get; }

        public string Subnet { get; }

        public string AksCredentialLocation { get; }

        public AksCredential AksCredential { get; }

        public string MountHostImage { get; }

        public string NodeName { get; }

        public string SandboxProviderType { get; }

        public IReadOnlyDictionary<string, string> NodeConfig { get; }

        public bool SkipRecentPulledImagesEnabled { get; }

        public bool HostResolveImageEnabled { get; }

        public bool ACRTrsutedAccessEnabled { get; }

        public ServiceConfiguration()
        {
            this.AksCredentialLocation = Environment.GetEnvironmentVariable("AKS_CREDENTIAL_LOCATION");
            this.AksCredential = Newtonsoft.Json.JsonConvert.DeserializeObject<AksCredential>(File.ReadAllText(this.AksCredentialLocation));

            this.ListenEndpoint = Environment.GetEnvironmentVariable("ListenEndpoint");
            this.Subscription = GetValueOrDefault("Subscription", defaultValue: this.AksCredential.SubscriptionID);
            this.ResourceGroup = GetValueOrDefault("ResourceGroup", defaultValue: this.AksCredential.ResourceGroup);
            this.Location = GetValueOrDefault("Location", defaultValue: this.AksCredential.Region);
            this.MountHostImage = Environment.GetEnvironmentVariable("MountHostImage");
            this.NodeName = Environment.GetEnvironmentVariable("NodeName");
            this.SandboxProviderType = GetValueOrDefault("SandboxProviderType", "OnDemand");
            this.SkipRecentPulledImagesEnabled = bool.Parse(GetValueOrDefault("SkipRecentPulledImagesEnabled", "false"));
            this.HostResolveImageEnabled = bool.Parse(GetValueOrDefault("HostResolveImageEnabled", "false"));

            this.Subnet = GetDefaultSubnet();

            var nodeConfig = new Dictionary<string, string>();

            foreach (var key in Environment.GetEnvironmentVariables().Keys.Cast<string>())
            {
                if (key.StartsWith("VirtualNode_"))
                {
                    nodeConfig[key] = Environment.GetEnvironmentVariable(key);
                }
            }

            this.NodeConfig = nodeConfig;
            this.ACRTrsutedAccessEnabled = !string.IsNullOrWhiteSpace(this.NodeConfig.GetValueOrDefault("VirtualNode_ACR_TRUSTED_ACCESS_IDENTITY", defaultValue: null));
        }

        private string GetDefaultSubnet()
        {
            var subnetName = GetValueOrDefault("Subnets", "cg");

            // if provided as a list, select one to use for this node
            if (subnetName.Contains(","))
            {
                var subnetNames = subnetName.SplitRemoveEmpty(",");
                var nodeNameHash = SHA256.HashData(UTF8Encoding.UTF8.GetBytes(this.NodeName));
                var nodeNameHashAsInt = new BigInteger(nodeNameHash);
                nodeNameHashAsInt = BigInteger.Abs(nodeNameHashAsInt);
                var index = nodeNameHashAsInt % (uint)subnetNames.Count();
                subnetName = subnetNames[(uint)index];
                global::VirtualCriClient.Common.TraceEvents.Instance.Trace("SelectSubnet", $"NodeName: '{this.NodeName}', NodeNameHash: '{nodeNameHashAsInt}', SubnetIndex: '{index}', SubnetCount: '{subnetNames.Count()}', Subnet: '{subnetName}'");
            }

            // If subnet is already a full resource id, use it as is
            if (subnetName.StartsWith("/subscriptions/", StringComparison.OrdinalIgnoreCase))
            {
                return subnetName;
            }
            else
            {
                var subnetResourceGroup = string.IsNullOrWhiteSpace(this.AksCredential.VNetResourceGroup) ? this.AksCredential.ResourceGroup : this.AksCredential.VNetResourceGroup;

                return $"/subscriptions/{this.AksCredential.SubscriptionID}/resourceGroups/{subnetResourceGroup}/providers/Microsoft.Network/virtualNetworks/{this.AksCredential.VNetName}/subnets/{subnetName}";
            }
        }

        private string GetValueOrDefault(string key, string defaultValue)
        {
            string value = null;
            try
            {
                value = Environment.GetEnvironmentVariable(key);
            }
            catch
            {

            }

            return string.IsNullOrWhiteSpace(value) ? defaultValue : value;
        }
    }
}
