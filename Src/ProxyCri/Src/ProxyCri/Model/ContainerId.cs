// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Model
{
    public class ContainerId
    {
        public ContainerId(SandboxId sandboxId, string container)
        {
            SandboxId = sandboxId;
            Container = container;
        }

        public SandboxId SandboxId { get; }

        public string Container { get; }

        public static ContainerId Parse(string containerId)
        {
            return SandboxId.ParseContainerId(containerId);
        }

        public override string ToString()
        {
            return $"{SandboxId}/containers/{Container}";
        }
    }
}
