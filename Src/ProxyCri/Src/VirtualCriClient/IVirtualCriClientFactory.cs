// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient
{
    public interface IVirtualCriClientFactory
    {
        IVirtualCriClient GetSandboxClient(string id);
        Task<IVirtualCriClient[]> LoadAllSandboxClients(CancellationToken cancellationToken);
        Task<IVirtualCriClient[]> LoadPreCreatedSandboxClients(CancellationToken cancellationToken);
    }
}
