// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Model
{
    public class SandboxId
    {
        private SandboxId(string uid, string attempt, string remoteSandboxId)
        {
            Attempt = attempt;
            Uid = uid;
            RemoteSandboxId = remoteSandboxId;
        }

        public string Attempt { get; }

        public string Uid { get; }

        public string RemoteSandboxId { get; }

        public string ContainerGroupId => $"{Uid}_{Attempt}";

        public override string ToString()
        {
            return $"pods/{Uid}/attempts/{Attempt}/sandboxes/{RemoteSandboxId}";
        }

        public static SandboxId Parse(string sandboxId)
        {
            var parts = sandboxId.Split('/');
            return new SandboxId(uid: parts[1], attempt: parts[3], remoteSandboxId: parts[5]);
        }

        public static SandboxId Create(string uid, string attempt, string remoteSandboxId)
        {
            return new SandboxId(uid: uid.Normalize(), attempt: attempt.Normalize(), remoteSandboxId: remoteSandboxId);
        }

        public ContainerId CreateContainerId(string containerId)
        {
            return new ContainerId(sandboxId: this, container: containerId);
        }

        public static ContainerId ParseContainerId(string containerId)
        {
            var parts = containerId.Split('/');
            var sandboxId = new SandboxId(uid: parts[1], attempt: parts[3], remoteSandboxId: parts[5]);
            return new ContainerId(sandboxId: sandboxId, container: parts[7]);
        }
    }
}
