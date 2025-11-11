// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.PodManager
{
    using ProxyCri.Model;
    using Runtime.V1;
    using VirtualCriClient.Common.Extensions;

    public class PodSnapshot
    {
        public SandboxId SandboxId { get; set; }

        public PodSandbox PodSandbox { get; set; }

        public List<Container> Containers { get; set; }

        public List<ContainerStatusResponse> ContainerStatus { get; set; }

        public PodSandboxStatusResponse PodSandboxStatus { get; set; }

        public override string ToString()
        {
            return $"SandboxId: '{SandboxId}', PodSandbox: '{PodSandbox}', Containers: '{Containers.CoalesceEnumerable().Select(c => c?.ToString() ?? string.Empty).ConcatStrings(", ")}', ContainerStatus: '{ContainerStatus.CoalesceEnumerable().Select(c => c?.ToString() ?? string.Empty).ConcatStrings(", ")}', PodSandboxStatus: '{PodSandboxStatus}'";
        }
    }
}
