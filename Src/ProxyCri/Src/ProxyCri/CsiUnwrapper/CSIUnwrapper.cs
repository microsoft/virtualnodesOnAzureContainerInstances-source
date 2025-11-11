// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.CsiUnwrapper
{
    using Csi.V1;
    using ProxyCri.Model;

    abstract class CSIUnwrapper : ICSIUnwrapper
    {
        public ICSIUnwrapper Next { get; private set; } = UnknownCSIUnwrapper.Instance;

        public abstract Task PublishVolumeAsync(SandboxId sandboxId, NodePublishVolumeRequest request, CancellationToken cancellationToken);

        public ICSIUnwrapper WithNext<T>() where T : class, ICSIUnwrapper, new()
        {
            var instance = new T();
            this.Next = instance;
            return instance;
        }
    }
}
