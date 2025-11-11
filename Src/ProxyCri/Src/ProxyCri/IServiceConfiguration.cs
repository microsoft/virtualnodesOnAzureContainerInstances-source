// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri
{
    using ProxyCri.Model;

    public interface IServiceConfiguration
    {
        string ListenEndpoint { get; }
        string Subscription { get; }
        string ResourceGroup { get; }
        string Location { get; }
        string Subnet { get; }
        string MountHostImage { get; }
        string AksCredentialLocation { get; }
        AksCredential AksCredential { get; }
        string NodeName { get; }
        IReadOnlyDictionary<string, string> NodeConfig { get; }
        public string SandboxProviderType { get; }
        public bool SkipRecentPulledImagesEnabled { get; }
        public bool HostResolveImageEnabled { get; }
        public bool ACRTrsutedAccessEnabled { get; }
    }
}
