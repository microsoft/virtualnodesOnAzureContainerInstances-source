// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.CsiUnwrapper
{
    using Csi.V1;
    using k8s;
    using ProxyCri.Model;
    using System.Text;
    using Vn2.V1;

    internal class AzureFileCSIUnwrapper : CSIUnwrapper
    {
        public override async Task PublishVolumeAsync(SandboxId sandboxId, NodePublishVolumeRequest request, CancellationToken cancellationToken)
        {
            ScrubAndLogNodePublishVolumeRequest(request);

            string account;
            string key;
            string shareName;
            string stagePath;

            if (!string.IsNullOrWhiteSpace(request.StagingTargetPath))
            {
                var fn = Path.Combine(request.StagingTargetPath, "virtual-csi-volume-stage-request.bin");
                if (!File.Exists(fn))
                {
                    throw new InvalidOperationException($"Staged volume info not found {fn}");
                }

                var stageVolumeRequest = NodeStageVolumeRequest.Parser.ParseFrom(File.ReadAllBytes(fn));
                stagePath = $"sandbox://{stageVolumeRequest.StagingTargetPath}";

                ScrubAndLogStageVolumeRequest(stageVolumeRequest);

                if (stageVolumeRequest.Secrets.ContainsKey("azurestorageaccountkey"))
                {
                    account = stageVolumeRequest.Secrets["azurestorageaccountname"];
                    key = stageVolumeRequest.Secrets["azurestorageaccountkey"];
                    shareName = stageVolumeRequest.VolumeContext["sharename"];
                }
                else
                {
                    var parts = stageVolumeRequest.VolumeId.Split('#');
                    account = parts[1];
                    shareName = parts[2];
                    var secretName = $"azure-storage-account-{account}-secret";
                    var secretNamespace = stageVolumeRequest.VolumeContext["secretnamespace"];
                    var secret = await ServiceContext.Instance.Kubernetes.CoreV1.ReadNamespacedSecretAsync(name: secretName, namespaceParameter: secretNamespace);
                    key = UTF8Encoding.UTF8.GetString(secret.Data["azurestorageaccountkey"]);
                }
            }
            else
            {
                var secretName = request.VolumeContext["secretName"];
                var secretNamespace = request.VolumeContext["csi.storage.k8s.io/pod.namespace"];
                shareName = request.VolumeContext["shareName"];
                var secret = await ServiceContext.Instance.Kubernetes.CoreV1.ReadNamespacedSecretAsync(name: secretName, namespaceParameter: secretNamespace);
                account = UTF8Encoding.UTF8.GetString(secret.Data["azurestorageaccountname"]);
                key = UTF8Encoding.UTF8.GetString(secret.Data["azurestorageaccountkey"]);
                stagePath = $"sandbox://{request.TargetPath}";
            }

            var result = await ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(sandboxId.ContainerGroupId)
                .StageAzureFileShare(new StageAzureFileShareRequest
                {
                    Account = account,
                    Key = key,
                    Share = shareName,
                    MountPoint = stagePath
                },
                cancellationToken);
            ServiceContext.Instance.TraceEvents.Trace("StageAzureFileShare.StdOut", result.StdOut);
            ServiceContext.Instance.TraceEvents.Trace("StageAzureFileShare.StdError", result.StdError);
            ServiceContext.Instance.TraceEvents.Trace("StageAzureFileShare.ExitCode", result.ExitCode.ToString());
            if (result.ExitCode != 0)
            {
                throw new InvalidOperationException($"Stage volume failed {result.ExitCode}");
            }

            if (!string.IsNullOrWhiteSpace(request.StagingTargetPath))
            {
                var result2 = await ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(sandboxId.ContainerGroupId)
                .MountBind(new MountBindRequest
                {
                    Source = $"sandbox://{request.StagingTargetPath}",
                    MountPoint = $"sandbox://{request.TargetPath}"
                },
                cancellationToken);
                ServiceContext.Instance.TraceEvents.Trace("PublishAzureFileShare.StdOut", result2.StdOut);
                ServiceContext.Instance.TraceEvents.Trace("PublishAzureFileShare.StdError", result2.StdError);
                ServiceContext.Instance.TraceEvents.Trace("PublishAzureFileShare.ExitCode", result2.ExitCode.ToString());
                if (result.ExitCode != 0)
                {
                    throw new InvalidOperationException($"Publish volume failed {result2.ExitCode}");
                }
            }
        }

        private readonly string[] forbiddenKeyStrings = new string[] { "token", "secret", "key" };
        private const string redactedString = "Redacted";

        private void ScrubAndLogStageVolumeRequest(NodeStageVolumeRequest stageVolumeRequest)
        {
            try
            {
                // Scrub secrets before logging
                var stageVolumeRequestScrubbed = stageVolumeRequest.Clone();
                foreach (var keyToScrub in stageVolumeRequestScrubbed.Secrets.Keys)
                {
                    stageVolumeRequestScrubbed.Secrets[keyToScrub] = redactedString;
                }

                // Scrub forbidden keys in VolumeContext
                foreach (var key in stageVolumeRequestScrubbed.VolumeContext.Keys.ToList())
                {
                    if (this.forbiddenKeyStrings.Any(f => key.Contains(f, StringComparison.OrdinalIgnoreCase)))
                    {
                        stageVolumeRequestScrubbed.VolumeContext[key] = redactedString;
                    }
                }

                ServiceContext.Instance.TraceEvents.Trace("NodeStageVolumeRequest", $"Scrubbed Request: {stageVolumeRequestScrubbed.ToString()}");
            }
            catch (Exception ex)
            {
                ServiceContext.Instance.TraceEvents.Trace("NodeStageVolumeRequest", $"Failed to scrub and log NodeStageVolumeRequest: {ex}");
            }
        }

        private void ScrubAndLogNodePublishVolumeRequest(NodePublishVolumeRequest publishVolumeRequest)
        {
            try
            {
                // Scrub secrets before logging
                var publishVolumeRequestScrubbed = publishVolumeRequest.Clone();
                foreach (var keyToScrub in publishVolumeRequestScrubbed.Secrets.Keys)
                {
                    publishVolumeRequestScrubbed.Secrets[keyToScrub] = redactedString;
                }

                // Scrub forbidden keys in VolumeContext
                foreach (var key in publishVolumeRequestScrubbed.VolumeContext.Keys.ToList())
                {
                    if (this.forbiddenKeyStrings.Any(f => key.Contains(f, StringComparison.OrdinalIgnoreCase)))
                    {
                        publishVolumeRequestScrubbed.VolumeContext[key] = redactedString;
                    }
                }

                ServiceContext.Instance.TraceEvents.Trace("NodePublishVolumeRequest", $"Scrubbed Request: {publishVolumeRequestScrubbed.ToString()}");
            }
            catch (Exception ex)
            {
                ServiceContext.Instance.TraceEvents.Trace("NodePublishVolumeRequest", $"Failed to scrub and log NodePublishVolumeRequest: {ex}");
            }
        }
    }
}
