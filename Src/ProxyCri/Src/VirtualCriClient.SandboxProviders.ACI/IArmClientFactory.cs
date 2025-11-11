// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI
{
    using Azure.ResourceManager;

    public interface IArmClientFactory
    {
        ArmClient GetClient();
    }
}
