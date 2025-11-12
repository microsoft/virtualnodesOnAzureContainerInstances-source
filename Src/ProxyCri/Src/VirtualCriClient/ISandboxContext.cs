// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.


namespace VirtualCriClient
{
    public interface ISandboxContext
    {
        string Token { get; }

        CancellationTokenSource CancellationTokenSource { get; }

        Task Invalidate(CancellationToken cancellationToken);
    }
}
