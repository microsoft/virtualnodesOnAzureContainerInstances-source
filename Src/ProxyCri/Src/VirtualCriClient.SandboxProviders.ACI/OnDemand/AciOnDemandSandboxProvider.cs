// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.OnDemand
{
    using Azure;
    using Azure.Core;
    using Azure.ResourceManager.ContainerInstance;
    using Azure.ResourceManager.ContainerInstance.Models;
    using Azure.ResourceManager.Models;
    using Azure.ResourceManager.Resources;
    using global::VirtualCriClient.Common;
    using Microsoft.Extensions.Azure;

    public class AciOnDemandSandboxProvider : BaseAciSandboxProvider
    {
        public AciOnDemandSandboxProvider(
            string subscription,
            string resourceGroup,
            string location,
            string subnet,
            string mountHostImage,
            string kubeProxyConfig,
            string clusterCidr,
            string nodeName,
            IReadOnlyDictionary<string, string> nodeConfig,
            IArmClientFactory armClientFactory) : base(
                subscription: subscription,
                resourceGroup: resourceGroup,
                location: location,
                subnet: subnet,
                nodeName: nodeName,
                mountHostImage: mountHostImage,
                kubeProxyConfig: kubeProxyConfig,
                clusterCidr: clusterCidr,
                nodeConfig: nodeConfig,
                armClientFactory: armClientFactory)
        {

        }

        private ContainerGroupData CreateContainerGroupData(ResourceIdentifier cgID, Dictionary<string, string> createSandboxContext)
        {
            double cpu = 4;
            double memory = 16;

            if (createSandboxContext.ContainsKey("microsoft.containerinstance.virtualnode.cpu"))
            {
                cpu = double.Parse(createSandboxContext["microsoft.containerinstance.virtualnode.cpu"]);
            }

            if (createSandboxContext.ContainsKey("microsoft.containerinstance.virtualnode.memoryingb"))
            {
                memory = double.Parse(createSandboxContext["microsoft.containerinstance.virtualnode.memoryingb"]);
            }

            var ccePolicy = createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.ccepolicy", defaultValue: null);
            var containers = new List<ContainerInstanceContainer>();
            var containerGroup = new ContainerGroupData(
                location: new AzureLocation(location),
                containers: containers,
                osType: ContainerInstanceOperatingSystemType.Linux);

            if (!string.IsNullOrWhiteSpace(ccePolicy))
            {
                memory = Math.Max(1, memory);
            }

            var container1 = new ContainerInstanceContainer(
                name: "mounthost",
                image: this.mountHostImage,
                resources: new ContainerResourceRequirements(requests: new ContainerResourceRequestsContent(memoryInGB: memory, cpu: cpu)));

            var zones = GetZones(createSandboxContext);
            if (!string.IsNullOrWhiteSpace(zones))
            {
                var zonesSplit = zones.Split(";");
                foreach (var zone in zonesSplit)
                {
                    containerGroup.Zones.Add(zone);
                }
            }

            container1.SecurityContext = new ContainerSecurityContextDefinition { IsPrivileged = true };
            container1.VolumeMounts.Add(new ContainerVolumeMount("vol1", mountPath: "/volumemountscratch"));

            containerGroup.Containers.Add(container1);

            containerGroup.RestartPolicy = ContainerGroupRestartPolicy.Always;
            containerGroup.Volumes.Add(new ContainerVolume("vol1") { EmptyDir = BinaryData.FromObjectAsJson(new object()) });

            var primarySubnet = createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.subnets.primary", defaultValue: subnet);
            var secondarySubnet = createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.subnets.secondary", defaultValue: null);

            containerGroup.SubnetIds.Add(new ContainerGroupSubnetId(ResourceIdentifier.Parse(primarySubnet)));

            if (!string.IsNullOrWhiteSpace(secondarySubnet))
            {
                containerGroup.SubnetIds.Add(new ContainerGroupSubnetId(ResourceIdentifier.Parse(secondarySubnet)));
            }

            containerGroup.Tags["krypton-deployment"] = "true";
            containerGroup.Tags["virtualnode.nodename"] = this.nodeName;
            containerGroup.Tags["virtualnode.createdat"] = DateTime.UtcNow.ToString();
            containerGroup.Tags["virtualnode.providerinstance"] = this.instanceId;

            var podName = createSandboxContext.GetValueOrDefault("virtualnode.pods.name");
            if (!string.IsNullOrWhiteSpace(podName))
            {
                containerGroup.Tags["virtualnode.pods.name"] = podName;
            }

            var ns = createSandboxContext.GetValueOrDefault("virtualnode.pods.namespace");
            if (!string.IsNullOrWhiteSpace(ns))
            {
                containerGroup.Tags["virtualnode.pods.namespace"] = ns;
            }

            var tipCluster = createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.tipcluster", defaultValue: null);
            if (!string.IsNullOrWhiteSpace(tipCluster))
            {
                containerGroup.Tags["TipCluster"] = tipCluster;
            }

            var managedIdentity = GetManagedServiceIdentity(createSandboxContext);
            if (managedIdentity != null)
            {
                containerGroup.Identity = managedIdentity;
            }

            var cmkVaultBase = createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.cmk.vaultbaseurl", defaultValue: null);
            var cmkKeyName = createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.cmk.keyname", defaultValue: null);
            var cmkKeyVersion = createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.cmk.keyversion", defaultValue: null);

            if (!string.IsNullOrWhiteSpace(cmkVaultBase) && !string.IsNullOrWhiteSpace(cmkKeyName) && !string.IsNullOrWhiteSpace(cmkKeyVersion))
            {
                var cmkVaultBaseUri = new Uri(cmkVaultBase);
                containerGroup.EncryptionProperties = new ContainerGroupEncryptionProperties(cmkVaultBaseUri, cmkKeyName, cmkKeyVersion);
                var cmkIdentity = createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.cmk.identity", defaultValue: null);
                if (!string.IsNullOrWhiteSpace(cmkIdentity))
                {
                    containerGroup.EncryptionProperties.Identity = cmkIdentity;
                }
            }

            if (!string.IsNullOrWhiteSpace(ccePolicy))
            {
                containerGroup.ConfidentialComputeCcePolicy = ccePolicy;
                containerGroup.Sku = ContainerGroupSku.Confidential;
            }
            else
            {
                // Kube-Proxy doesn't work with confidential. For non-confidential containers, check if we should add kube-proxy
                if (bool.Parse(createSandboxContext.GetValueOrDefault("microsoft.containerinstance.virtualnode.injectkubeproxy", defaultValue: "true")))
                {
                    this.AddKubeProxyContainer(containerGroup);
                }
            }

            this.CreateFirstPartyLoggerIfConfigured(createSandboxContext, containerGroup);

            var customTags = this.GetPodCustomTags(createSandboxContext);
            foreach (var tag in customTags)
            {
                // Don't overwrite system generated tags
                if (containerGroup.Tags.ContainsKey(tag.Key))
                {
                    continue;
                }

                containerGroup.Tags[tag.Key] = tag.Value;
            }

            var acrTrustedAccessIdentity = this.nodeConfig.GetValueOrDefault("VirtualNode_ACR_TRUSTED_ACCESS_IDENTITY", defaultValue: null);
            if (!string.IsNullOrWhiteSpace(acrTrustedAccessIdentity))
            {
                containerGroup.Identity = containerGroup.Identity ?? new ManagedServiceIdentity(ManagedServiceIdentityType.UserAssigned);
                containerGroup.Identity.UserAssignedIdentities.Add(new ResourceIdentifier(acrTrustedAccessIdentity), new UserAssignedIdentity());
            }

            return containerGroup;
        }

        private void AddKubeProxyContainer(ContainerGroupData containerGroupData)
        {
            var container = new ContainerInstanceContainer(
                name: KubeProxyContainerName,
                image: this.nodeConfig.GetValueOrDefault("VirtualNode_KubeProxyImage", "mcr.microsoft.com/aci/sc-proxy:v1.9.10-master_20180816.1"),
                resources: new ContainerResourceRequirements(requests: new ContainerResourceRequestsContent(memoryInGB: 0.1, cpu: 0.1)));
            container.SecurityContext = new ContainerSecurityContextDefinition { IsPrivileged = true };
            containerGroupData.Containers[0].Resources.Requests.Cpu -= 0.1;
            containerGroupData.Containers[0].Resources.Requests.MemoryInGB -= 0.1;
            container.Command.Add("/bin/bash");
            container.Command.Add("-c");
            container.Command.Add(
                "HASH_FILE=\"/volumemountscratch/last_kubeconfig_hash\"; " +
                "while [ ! -f \"$KUBECONFIG_FILE_PATH\" ]; do echo \"Waiting for $KUBECONFIG_FILE_PATH\"; sleep 1; done; " +
                "if [ -f \"$HASH_FILE\" ]; then " +
                    "last_hash=$(cat \"$HASH_FILE\"); " +
                "else " +
                    "last_hash=$(sha256sum \"$KUBECONFIG_FILE_PATH\" | awk '{print $1}'); " +
                    "echo \"$last_hash\" > \"$HASH_FILE\"; " +
                "fi; " +
                "while true; do " +
                    "hash_monitor() { " +
                        "while true; do " +
                            "sleep 2; " +
                            "if ! hash=$(sha256sum \"$KUBECONFIG_FILE_PATH\" | awk '{print $1}'); then echo \"[ERROR] Failed to hash kubeconfig\"; continue; fi; " +
                            "if ! last_hash=$(cat \"$HASH_FILE\"); then echo \"[ERROR] Failed to read hash file\"; continue; fi; " +
                            "if [ \"$hash\" != \"$last_hash\" ]; then " +
                                "echo \"kubeconfig file at $KUBECONFIG_FILE_PATH changed, restarting kube-proxy\"; " +
                                "if ! pkill -f \"^/hyperkube proxy\"; then echo \"[WARN] No kube-proxy process found to kill\"; fi; " +
                                "echo \"$hash\" > \"$HASH_FILE\"; " +
                            "fi; " +
                        "done; " +
                    "}; " +
                    "hash_monitor & " +
                    "MONITOR_PID=$!; " +
                    "/setup_iptables.sh; " +
                    "echo \"[INFO] Starting kube-proxy\"; " +
                    "exec /hyperkube proxy --kubeconfig=$KUBECONFIG_FILE_PATH --conntrack-max-per-core 0 --conntrack-min 0 --conntrack-tcp-timeout-close-wait 0 --conntrack-tcp-timeout-established 0 --cluster-cidr=$PARAM_CLUSTER_CIDR --feature-gates=ExperimentalCriticalPodAnnotation=true; " +
                    "EXIT_CODE=$?; " +
                    "echo \"[ERROR] kube-proxy exited with code $EXIT_CODE\"; " +
                    "kill $MONITOR_PID 2>/dev/null || true; " +
                    "sleep 3; " +
                "done"
            );


            container.EnvironmentVariables.Add(new ContainerEnvironmentVariable(name: "KUBECONFIG_FILE_PATH") { Value = "/volumemountscratch/mnt/kubeproxyconfig/kubeconfig" });
            container.EnvironmentVariables.Add(new ContainerEnvironmentVariable(name: "PARAM_CLUSTER_CIDR") { Value = this.clusterCidr });

            container.VolumeMounts.Add(new ContainerVolumeMount("vol1", mountPath: "/volumemountscratch"));

            containerGroupData.Containers.Add(container);
        }

        protected override async Task<ContainerGroupResource> CreateContainerGroupInternal(ResourceIdentifier cgID, Dictionary<string, string> createSandboxContext, CancellationToken cancellationToken)
        {
            TraceEvents.Instance.Trace("SandboxProvider.CreateContainerGroupInternal", cgID);
            var containerGroupData = CreateContainerGroupData(
                cgID: cgID,
                createSandboxContext: createSandboxContext);

            ResourceIdentifier resourceGroupId = ResourceGroupResource.CreateResourceIdentifier(
               subscriptionId: cgID.SubscriptionId,
               resourceGroupName: cgID.ResourceGroupName);

            var result = await
                this
                .armClientFactory
                .GetClient()
                .GetResourceGroupResource(resourceGroupId)
                .GetContainerGroups()
                .CreateOrUpdateAsync(waitUntil: WaitUntil.Completed, containerGroupName: cgID.Name, data: containerGroupData);
            return result.Value;
        }



        private void CreateFirstPartyLoggerIfConfigured(Dictionary<string, string> createSandboxContext, ContainerGroupData containerGroup)
        {
            // annotations in K8s must be under 63 characters long, so shortening firtpartylogger to fpl
            var loggerProviderId = createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.fpl.providerid", defaultValue: null);
            var loggerGcsAccount = createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.fpl.gcsaccount", defaultValue: null);
            var loggerGcsNamespace = createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.fpl.gcsnamespace", defaultValue: null);
            var loggerConfigVersion = createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.fpl.configversion", defaultValue: null);

            if (!string.IsNullOrWhiteSpace(loggerProviderId) && !string.IsNullOrWhiteSpace(loggerGcsAccount) && !string.IsNullOrWhiteSpace(loggerGcsNamespace) && !string.IsNullOrWhiteSpace(loggerConfigVersion))
            {
                containerGroup.Extensions.Add(CreateGenevaLoggerExtension(
                    providerId: loggerProviderId,
                    monitoringGcsAccount: loggerGcsAccount,
                    monitoringGcsNamespace: loggerGcsNamespace,
                    monitoringConfigVersion: loggerConfigVersion,
                    containerName: createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.fpl.containername", defaultValue: ".*"),
                    monitoringGcsEnvironment: createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.fpl.gcsenvironment", defaultValue: "DiagnosticsProd"),
                    payloadType: createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.fpl.payloadtype", defaultValue: "RawString"),
                    customMetadata: createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.fpl.custommetadata", defaultValue: "")
                ));
            }
        }

        private DeploymentExtensionSpec CreateGenevaLoggerExtension(string containerName, string providerId, string monitoringGcsAccount, string monitoringGcsNamespace, string monitoringConfigVersion, string monitoringGcsEnvironment, string payloadType, string customMetadata)
        {
            var genevaLogger = new DeploymentExtensionSpec(name: "firstpartylogger");
            genevaLogger.ExtensionType = "firstpartylogger";
            genevaLogger.Version = "0.27";
            genevaLogger.Settings = BinaryData.FromObjectAsJson(new
            {
                containername = containerName,
                providerid = providerId,
                MONITORING_GCS_ACCOUNT = monitoringGcsAccount,
                MONITORING_GCS_NAMESPACE = monitoringGcsNamespace,
                MONITORING_CONFIG_VERSION = monitoringConfigVersion,
                MONITORING_GCS_ENVIRONMENT = monitoringGcsEnvironment,
                payloadtype = payloadType,
                custom_metadata = customMetadata,
            });
            return genevaLogger;
        }
    }
}
