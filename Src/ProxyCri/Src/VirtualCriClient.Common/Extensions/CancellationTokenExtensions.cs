// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.Common.Extensions
{
    public static class CancellationTokenExtensions
    {
        public static CancellationTokenSource WithTimeout(this CancellationToken cancellationToken, TimeSpan after)
        {
            var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(after);
            return cts;
        }
    }
}
