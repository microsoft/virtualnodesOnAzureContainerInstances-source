// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient
{
    using System.Threading;

    public interface ISandboxClientFactory
    {
        ISandboxClient Create(string id);

        Task<string[]> ListAsync(CancellationToken cancellationToken);

        Task<string[]> ListPreCreatedAsync(CancellationToken cancellationToken);
    }
}
