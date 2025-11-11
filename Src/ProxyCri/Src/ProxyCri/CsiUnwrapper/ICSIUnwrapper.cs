// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.CsiUnwrapper
{
    using Csi.V1;
    using ProxyCri.Model;

    public interface ICSIUnwrapper
    {
        Task PublishVolumeAsync(SandboxId sandboxId, NodePublishVolumeRequest request, CancellationToken cancellationToken);
    }
}
