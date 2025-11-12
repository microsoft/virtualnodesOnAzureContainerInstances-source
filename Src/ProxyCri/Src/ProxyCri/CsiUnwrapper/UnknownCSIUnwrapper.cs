// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.CsiUnwrapper
{
    using Csi.V1;
    using ProxyCri.Model;

    class UnknownCSIUnwrapper : ICSIUnwrapper
    {
        public static readonly ICSIUnwrapper Instance = new UnknownCSIUnwrapper();

        private UnknownCSIUnwrapper()
        {

        }

        public Task PublishVolumeAsync(SandboxId sandboxId, NodePublishVolumeRequest request, CancellationToken cancellationToken)
        {
            throw new UnknwonCsiDriverException(request.ToString());
        }
    }
}
