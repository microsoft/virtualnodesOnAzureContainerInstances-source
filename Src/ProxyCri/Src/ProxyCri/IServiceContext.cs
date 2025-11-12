// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri
{
    using ProxyCri.CsiUnwrapper;
    using ProxyCri.ImageCaching;
    using ProxyCri.ImageResolver;
    using ProxyCri.PodManager;
    using VirtualCriClient;
    using VirtualCriClient.SandboxProviders.ACI;

    public interface IServiceContext
    {
        IServiceConfiguration ServiceConfiguration { get; }

        TraceEvents TraceEvents { get; }

        IVirtualCriClientFactory VirtualCriClientFactory { get; }
        
        IPodTrackerProvider PodTrackerProvider { get; }

        ICSIUnwrapper CSIUnwrapper { get; }

        k8s.IKubernetes Kubernetes { get; }

        IImageResolver ImageResolver { get; }

        IImageCacheManager ImageCacheManager { get; }

        ISandboxProvider SandboxProvider { get; }
    }
}
