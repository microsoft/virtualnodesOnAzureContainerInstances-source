// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.CsiUnwrapper
{
    using Csi.V1;
    using ProxyCri.Model;

    class CsiUnwrapperPipeline : CSIUnwrapper
    {
        public override Task PublishVolumeAsync(SandboxId sandboxId, NodePublishVolumeRequest request, CancellationToken cancellationToken)
        {
            return Next.PublishVolumeAsync(sandboxId, request, cancellationToken);
        }
    }
}
