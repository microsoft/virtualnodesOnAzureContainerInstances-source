// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools
{
    using Azure;
    using Azure.Core;
    using Azure.ResourceManager.ContainerInstance;
    using Azure.ResourceManager.Resources;
    using global::VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroupProfiles;
    using global::VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.ContainerGroups;
    using global::VirtualCriClient.SandboxProviders.ACI.StandbyPools.Model.StandbyPools;
    using System.Collections.Generic;
    using System.Security.Cryptography;
    using System.Text;
    using System.Threading;
    using global::VirtualCriClient.Exceptions;
    using global::VirtualCriClient.Common;
    using Azure.ResourceManager.Models;

    public class AciStandbyPoolSandboxProvider : BaseAciSandboxProvider
    {
        private readonly ResourceIdentifier profileId;
        private readonly ResourceIdentifier standbypoolId;
        private readonly string poolPrefix;

        public AciStandbyPoolSandboxProvider(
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
            var poolName = Common.Extensions.NormalizationUtility.NormalizeStringCaseInsensitive(str: this.nodeName, maxLength: 24, removeSymbols: true);
            this.poolPrefix = $"{poolName}_";
            this.profileId = new ResourceIdentifier($"/subscriptions/{this.subscription}/resourceGroups/{this.resourceGroup}/providers/Microsoft.ContainerInstance/containerGroupProfiles/{poolName}");
            this.standbypoolId = new ResourceIdentifier($"/subscriptions/{this.subscription}/resourceGroups/{this.resourceGroup}/providers/Microsoft.StandbyPool/standbyContainerGroupPools/{poolName}");
        }

        public override async Task InitAsync(CancellationToken cancellationToken)
        {
            try
            {
                await VerifyStandbyPoolAsync(cancellationToken: cancellationToken)
                    .ConfigureAwait(continueOnCapturedContext: false);
                TraceEvents.Instance.Trace(operationName: "AciStandbyPoolSandboxProvider.InitAsync", "Done");
            }
            catch (Exception ex)
            {
                TraceEvents.Instance.Error(operationName: "AciStandbyPoolSandboxProvider.InitAsync", ex.ToString());
                throw;
            }
        }

        public override async Task<string[]> ListPrecreatedSandboxAsync(CancellationToken cancellationToken)
        {
            ResourceIdentifier resourceGroupId = ResourceGroupResource.CreateResourceIdentifier(
               subscriptionId: subscription,
               resourceGroupName: resourceGroup);

            var resources = this.armClientFactory.GetClient().GetResourceGroupResource(ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup))
                .GetGenericResources(filter: $"resourceType eq 'Microsoft.ContainerInstance/containerGroups' and substringof('{this.poolPrefix}', name)")
                .ToArray();

            return resources
                .Select(c => c.Data.Id.Name)
            .ToArray();
        }

        protected override async Task<ContainerGroupResource> CreateContainerGroupInternal(ResourceIdentifier cgID, Dictionary<string, string> createSandboxContext, CancellationToken cancellationToken)
        {
            TraceEvents.Instance.Trace("SandboxProvider.CreateContainerGroupInternal", cgID);

            ResourceIdentifier resourceGroupId = ResourceGroupResource.CreateResourceIdentifier(
               subscriptionId: cgID.SubscriptionId,
               resourceGroupName: cgID.ResourceGroupName);

            var ccePolicy = createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.ccepolicy", defaultValue: null);
            var nodeCcePolicy = this.nodeConfig.GetValueOrDefault(key: "VirtualNode_SandboxProvider_StandbyPools_CcePolicy", defaultValue: null);
            if (!string.IsNullOrWhiteSpace(nodeCcePolicy))
            {
                if (string.IsNullOrWhiteSpace(ccePolicy))
                {
                    ccePolicy = nodeCcePolicy;
                }
                else if (ccePolicy != nodeCcePolicy)
                {
                    throw new ValidationException($"Pod CCE Policy doesn't match Node (StandbyPool) CCE Policy. Please schedule the pod on a node with a matching policy or don't set the policy on the POD so it would automatically pick up the node policy.");
                }
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(ccePolicy))
                {
                    throw new ValidationException($"Pod CCE Policy is specified but Standby Pool's wasn't. Please schedule the pod on a node with a matching policy or don't set the policy on the POD so it will run on non-confidential hardware.");
                }
            }

            var containerGroupProperties = new ContainerGroupFromStandbyPoolProperties
            {
                ContainerGroupProfile = new Model.ContainerGroups.ContainerGroupProfileReference
                {
                    Id = profileId,
                    Revision = 1
                },
                StandByPoolProfile = new StandbyPoolReference
                {
                    Id = standbypoolId
                },
                SubnetIds = new List<Model.ContainerGroups.SubnetReference>
                {
                    new Model.ContainerGroups.SubnetReference
                    {
                        Id  = subnet
                    }
                }
            };

            var containerGroupData = new GenericResourceData(location);
            containerGroupData.Properties = BinaryData.FromObjectAsJson(containerGroupProperties);

            var managedIdentity = GetManagedServiceIdentity(createSandboxContext);
            if (managedIdentity != null)
            {
                containerGroupData.Identity = managedIdentity;
            }

            containerGroupData.Tags["virtualnode.nodename"] = this.nodeName;
            containerGroupData.Tags["virtualnode.createdat"] = DateTime.UtcNow.ToString();
            containerGroupData.Tags["virtualnode.providerinstance"] = this.instanceId;

            var podName = createSandboxContext.GetValueOrDefault("virtualnode.pods.name");
            if (!string.IsNullOrWhiteSpace(podName))
            {
                containerGroupData.Tags["virtualnode.pods.name"] = podName;
            }

            var ns = createSandboxContext.GetValueOrDefault("virtualnode.pods.namespace");
            if (!string.IsNullOrWhiteSpace(ns))
            {
                containerGroupData.Tags["virtualnode.pods.namespace"] = ns;
            }

            var zones = GetZones(createSandboxContext);
            if (!string.IsNullOrWhiteSpace(zones))
            {
                // This tag instructs our pipeline policy to overwrite the lack of zones in the request with the ones in the tag
                containerGroupData.Tags["virtualnode.pods.zones"] = zones;
            }

            var customTags = this.GetPodCustomTags(createSandboxContext);
            foreach (var tag in customTags)
            {
                // Don't overwrite system generated tags
                if (containerGroupData.Tags.ContainsKey(tag.Key))
                {
                    continue;
                }

                containerGroupData.Tags[tag.Key] = tag.Value;
            }

            var result = await
                this.armClientFactory.GetClient()
                .GetGenericResources()
                .CreateOrUpdateAsync(waitUntil: WaitUntil.Completed, resourceId: cgID, data: containerGroupData);
            TraceEvents.Instance.Trace("SandboxProvider.CreateContainerGroupInternal", "Complete");
            return await this.armClientFactory.GetClient().GetContainerGroupResource(cgID).GetAsync();
        }

        private GenericResourceData CreateStandByPoolData(bool forHashing)
        {
            var standbyPool = new GenericResourceData(location: new AzureLocation(location));
            var properties = new StandbyPoolProperties();
            properties.ElasticityProfile.MaxReadyCapacity = forHashing ? 0 : int.Parse(nodeConfig.GetValueOrDefault("VirtualNode_SandboxProvider_StandbyPools_MaxReadyCapacity", "10"));
            properties.ContainerGroupProperties.ContainerGroupProfile.Id = profileId;
            properties.ContainerGroupProperties.ContainerGroupProfile.Revision = 1;
            properties.ContainerGroupProperties.SubnetIds.Add(new Model.StandbyPools.SubnetReference { Id = new ResourceIdentifier(subnet) });
            properties.Zones = null;
            if(nodeConfig.ContainsKey("VirtualNode_SandboxProvider_StandbyPools_Zones") && !string.IsNullOrWhiteSpace(nodeConfig["VirtualNode_SandboxProvider_StandbyPools_Zones"]))
            {
                var zones = nodeConfig["VirtualNode_SandboxProvider_StandbyPools_Zones"].Trim().Split(";");
                if(zones.Length > 0)
                {
                    TraceEvents.Instance.Trace("SandboxProvider.CreateStandByPoolData", $"Adding Zones: {zones}");
                    properties.Zones = zones;
                }
            }
            standbyPool.Properties = BinaryData.FromObjectAsJson(properties);
            standbyPool.Tags["virtualnode.nodename"] = this.nodeName;
            return standbyPool;
        }

        private ContainerGroupProfileProperties CreateContainerGroupProfileProperties(bool forHashing)
        {
            double cpu = double.Parse(nodeConfig.GetValueOrDefault("VirtualNode_SandboxProvider_StandbyPools_Cpu", "4"));
            double memory = double.Parse(nodeConfig.GetValueOrDefault("VirtualNode_SandboxProvider_StandbyPools_Memory", "16"));
            var containers = new List<ContainerInstanceContainer>();

            var properties = new ContainerGroupProfileProperties();
            properties.OSType = nodeConfig.GetValueOrDefault("VirtualNode_SandboxProvider_StandbyPools_Os", "Linux");
            properties.UseKrypton = true;

            var container1 = new ContainerInstanceContainer();

            container1.Name = "mounthost";
            container1.Properties.Image = mountHostImage;
            container1.Properties.Resources = new ContainerResourceRequirements
            {
                Requests = new ContainerResourceRequestsContent
                {
                    MemoryInGB = memory,
                    Cpu = cpu
                }
            };

            container1.Properties.SecurityContext = new ContainerSecurityContextDefinition { Privileged = true };
            container1.Properties.VolumeMounts.Add(new ContainerVolumeMount
            {
                Name = "vol1",
                MountPath = "/volumemountscratch"
            });

            properties.Containers.Add(container1);
            properties.RestartPolicy = "Always";
            properties.Volumes.Add(new ContainerVolume
            {
                Name = "vol1",
                EmptyDir = new object()
            });

            var ccePolicy = nodeConfig.GetValueOrDefault(key: "VirtualNode_SandboxProvider_StandbyPools_CcePolicy", defaultValue: null);
            if (!string.IsNullOrWhiteSpace(ccePolicy))
            {
                properties.ConfidentialComputeCcePolicy = new ConfidentialComputeProperties { CCEPolicy = ccePolicy };
                properties.Sku = "Confidential";
                container1.Properties.Resources.Requests.MemoryInGB = Math.Max(1, container1.Properties.Resources.Requests.MemoryInGB);
            }
            else
            {
                // Kube-Proxy doesn't work with confidential. For non-confidential containers, check if we should add kube-proxy
                if (bool.Parse(nodeConfig.GetValueOrDefault("VirtualNode_SandboxProvider_StandbyPools_InjectKubeProxy", defaultValue: "true")))
                {
                    AddKubeProxyContainer(properties: properties, forHashing: forHashing);
                }
            }

            this.CreateFirstPartyLoggerIfConfigured(nodeConfig, properties);

            TraceEvents.Instance.Trace("CreateContainerGroupProfileData", BinaryData.FromObjectAsJson(properties).ToString());

            return properties;
        }

        private void AddKubeProxyContainer(ContainerGroupProfileProperties properties, bool forHashing)
        {
            var container = new ContainerInstanceContainer();
            container.Name = KubeProxyContainerName;
            container.Properties.Image = nodeConfig.GetValueOrDefault("VirtualNode_SandboxProvider_StandbyPools_KubeProxyImage", "mcr.microsoft.com/aci/sc-proxy:v1.9.10-master_20180816.1");
            container.Properties.Resources = new ContainerResourceRequirements
            {
                Requests = new ContainerResourceRequestsContent
                {
                    MemoryInGB = 0.1,
                    Cpu = 0.1
                }
            };

            container.Properties.SecurityContext = new ContainerSecurityContextDefinition { Privileged = true };
            properties.Containers[0].Properties.Resources.Requests.Cpu -= 0.1;
            properties.Containers[0].Properties.Resources.Requests.MemoryInGB -= 0.1;
            container.Properties.Command.Add("/bin/bash");
            container.Properties.Command.Add("-c");
            container.Properties.Command.Add(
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


            container.Properties.EnvironmentVariables.Add(new ContainerEnvironmentVariable
            {
                Name = "KUBECONFIG_FILE_PATH",
                Value = "/volumemountscratch/mnt/kubeproxyconfig/kubeconfig"
            });

            container.Properties.EnvironmentVariables.Add(new ContainerEnvironmentVariable
            {
                Name = "PARAM_CLUSTER_CIDR",
                Value = clusterCidr
            });

            if (!forHashing)
            {
                container.Properties.VolumeMounts.Add(new ContainerVolumeMount
                {
                    Name = "vol1",
                    MountPath = "/volumemountscratch"
                });
            }

            properties.Containers.Add(container);
        }

        private async Task VerifyStandbyPoolAsync(CancellationToken cancellationToken)
        {
            TraceEvents.Instance.Trace("SandboxProvider.VerifyStandbyPoolAsync.ProfileId", this.profileId);
            TraceEvents.Instance.Trace("SandboxProvider.VerifyStandbyPoolAsync.PoolId", this.standbypoolId);

            var poolHash = ComputePoolHash();
            TraceEvents.Instance.Trace("SandboxProvider.VerifyStandbyPoolAsync.PoolHash", poolHash);

            await CleanupStaleStandbyPoolsAsync(poolHash: poolHash, cancellationToken: cancellationToken)
                .ConfigureAwait(continueOnCapturedContext: false);

            await CleanupStaleProfilesAsync(profileHash: poolHash, cancellationToken: cancellationToken)
                .ConfigureAwait(continueOnCapturedContext: false);

            await CreateStandbyPoolAsync(
                poolHash: poolHash,
                cancellationToken: cancellationToken)
                .ConfigureAwait(continueOnCapturedContext: false);
        }

        private string ComputeProfileHash()
        {
            var profilePropertiesForHashing = CreateContainerGroupProfileProperties(forHashing: true);
            var serializedProfile = System.Text.Json.JsonSerializer.Serialize(profilePropertiesForHashing);
            var profileHash = BitConverter.ToString(SHA256.HashData(Encoding.UTF8.GetBytes(serializedProfile))).Replace("-", "");

            TraceEvents.Instance.Trace(operationName: "VerifyStandbyPoolAsync.SerializedProfile", serializedProfile);
            TraceEvents.Instance.Trace(operationName: "VerifyStandbyPoolAsync.HashPool", profileHash);

            return profileHash;
        }

        private string ComputePoolHash()
        {
            var profileHash = ComputeProfileHash();
            var poolPropertiesForHashing = CreateStandByPoolData(forHashing: true);
            var poolHash = BitConverter.ToString(SHA256.HashData(poolPropertiesForHashing.Properties.ToArray())).Replace("-", "") + "." + profileHash;

            TraceEvents.Instance.Trace(operationName: "VerifyStandbyPoolAsync.HashProfile", poolHash);

            return poolHash;
        }

        private async Task CreateStandbyPoolAsync(string poolHash, CancellationToken cancellationToken)
        {
            TraceEvents.Instance.Trace(operationName: "CreateStandbyPool", $"poolHash: '{poolHash}'");

            await CreateContainerGroupProfileAsync(profileHash: poolHash, cancellationToken: cancellationToken).ConfigureAwait(continueOnCapturedContext: false);

            var standbyPool = CreateStandByPoolData(forHashing: false);
            standbyPool.Tags["poolhash"] = poolHash;
            TraceEvents.Instance.Trace(operationName: "CreateStandbyPool", $"Start create Pool. poolHash: '{poolHash}'");

            // THIS API apparently DOESN'T get the zones outside the property bag, so we will not use the special ARM clients
            //ArmClient clientToUse = GetClientToUse();

            var result = await
                this.armClientFactory.GetClient()
                .GetGenericResources()
                .CreateOrUpdateAsync(
                    waitUntil: WaitUntil.Completed,
                    resourceId: standbypoolId,
                    data: standbyPool,
                    cancellationToken: cancellationToken);
            TraceEvents.Instance.Trace(operationName: "CreateStandbyPool", $"Create Pool Complete. poolHash: '{poolHash}'");
        }

        private async Task<bool> StandbyPoolExistsAsync(CancellationToken cancellationToken)
        {
            return await
                this.armClientFactory.GetClient()
                .GetGenericResources()
                .ExistsAsync(standbypoolId, cancellationToken)
                .ConfigureAwait(continueOnCapturedContext: false);
        }

        private async Task<bool> ContainerGroupProfileExistsAsync(CancellationToken cancellationToken)
        {
            return await
                this.armClientFactory.GetClient()
                .GetGenericResources()
                .ExistsAsync(profileId, cancellationToken)
                .ConfigureAwait(continueOnCapturedContext: false);
        }

        private async Task CreateContainerGroupProfileAsync(string profileHash, CancellationToken cancellationToken)
        {
            TraceEvents.Instance.Trace(operationName: "CreateContainerGroupProfile", $"profileHash: '{profileHash}'");

            var profileExists = await ContainerGroupProfileExistsAsync(cancellationToken: cancellationToken)
                .ConfigureAwait(continueOnCapturedContext: false);

            if (profileExists)
            {
                TraceEvents.Instance.Trace(operationName: "CreateContainerGroupProfile", $"Profile exists. profileHash: '{profileHash}' => Skip");
                return;
            }

            var profileProperties = CreateContainerGroupProfileProperties(forHashing: false);
            var profile = new GenericResourceData(location);
            profile.Properties = BinaryData.FromObjectAsJson(profileProperties);
            profile.Tags["virtualnode.nodename"] = this.nodeName;
            profile.Tags["profilehash"] = profileHash;

            TraceEvents.Instance.Trace(operationName: "CreateContainerGroupProfile", $"Start create profile. profileHash: '{profileHash}'.");

            var result = await
                this.armClientFactory.GetClient()
                .GetGenericResources()
                .CreateOrUpdateAsync(
                    waitUntil: WaitUntil.Completed,
                    resourceId: profileId,
                    data: profile,
                    cancellationToken: cancellationToken);
            TraceEvents.Instance.Trace(operationName: "CreateContainerGroupProfile", $"Create profile complete. profileHash: '{profileHash}'.");
        }


        private async Task CleanupStaleStandbyPoolsAsync(string poolHash, CancellationToken cancellationToken)
        {
            try
            {
                var pool = await
                    this.armClientFactory.GetClient()
                    .GetGenericResources()
                    .GetAsync(standbypoolId, cancellationToken)
                    .ConfigureAwait(continueOnCapturedContext: false);

                pool.Value.Data.Tags.TryGetValue("poolhash", out string actualPoolHash);
                if (poolHash.Equals(actualPoolHash, StringComparison.InvariantCultureIgnoreCase))
                {
                    TraceEvents.Instance.Trace("SandboxProvider.CleanupStaleStandbyPools", $"Expected StandByPool hash found. Expected: '{poolHash}'.");
                    return;
                }

                TraceEvents.Instance.Trace("SandboxProvider.CleanupStaleStandbyPools", $"Unexpcted pool hash found. Expected: '{poolHash}', Actual: '{actualPoolHash}' => Delete Pool");

                await pool.Value.DeleteAsync(WaitUntil.Completed, cancellationToken: cancellationToken)
                    .ConfigureAwait(continueOnCapturedContext: false);
            }
            catch (RequestFailedException ex) when (ex.Status == 404)
            {
                TraceEvents.Instance.Trace("SandboxProvider.CleanupStaleStandbyPools", "StandByPool Not Found.");
                return;
            }
        }

        private async Task CleanupStaleProfilesAsync(string profileHash, CancellationToken cancellationToken)
        {
            try
            {
                var profile = await
                    this.armClientFactory.GetClient()
                    .GetGenericResources()
                    .GetAsync(profileId, cancellationToken)
                    .ConfigureAwait(continueOnCapturedContext: false);

                profile.Value.Data.Tags.TryGetValue("profilehash", out string actualProfileHash);
                if (profileHash.Equals(actualProfileHash, StringComparison.InvariantCultureIgnoreCase))
                {
                    TraceEvents.Instance.Trace("SandboxProvider.CleanupStaleProfiles", $"Expected Profile hash found. Expected: '{profileHash}'.");
                    return;
                }

                TraceEvents.Instance.Trace("SandboxProvider.CleanupStaleStandbyPools", $"Unexpcted profile hash found. Expected: '{profileHash}', Actual: '{actualProfileHash}' => Delete Profile");

                await profile.Value.DeleteAsync(WaitUntil.Completed, cancellationToken: cancellationToken)
                    .ConfigureAwait(continueOnCapturedContext: false);
            }
            catch (RequestFailedException ex) when (ex.Status == 404)
            {
                TraceEvents.Instance.Trace("SandboxProvider.CleanupStaleProfiles", "Profile Not Found.");
                return;
            }
        }

        private const string FplEnvPrefix = "VirtualNode_SandboxProvider_StandbyPools_FPL_";
        // Values that must be provided
        private const string FplEnvProviderId = FplEnvPrefix + "providerid";
        private const string FplEnvGcsAccount = FplEnvPrefix + "gcsaccount";
        private const string FplEnvGcsNamespace = FplEnvPrefix + "gcsnamespace";
        // Values that can be provided, otherwise defaulting
        private const string FplEnvContainerName = FplEnvPrefix + "containername";
        private const string FplEnvConfigVersion = FplEnvPrefix + "configversion";
        private const string FplEnvGcsEnvironment = FplEnvPrefix + "gcsenvironment";
        private const string FplEnvPayloadType = FplEnvPrefix + "payloadtype";
        private const string FplEnvCustomMetadata = FplEnvPrefix + "custommetadata";


        private void CreateFirstPartyLoggerIfConfigured(IReadOnlyDictionary<string, string> nodeContext, ContainerGroupProfileProperties containerGroup)
        {
            // annotations in K8s must be under 63 characters long, so shortening firtpartylogger to fpl
            var loggerProviderId = nodeContext.GetValueOrDefault(key: FplEnvProviderId, defaultValue: null);
            var loggerGcsAccount = nodeContext.GetValueOrDefault(key: FplEnvGcsAccount, defaultValue: null);
            var loggerGcsNamespace = nodeContext.GetValueOrDefault(key: FplEnvGcsNamespace, defaultValue: null);
            var loggerConfigVersion = nodeContext.GetValueOrDefault(key: FplEnvConfigVersion, defaultValue: null);

            if (!string.IsNullOrWhiteSpace(loggerProviderId) && !string.IsNullOrWhiteSpace(loggerGcsAccount) && !string.IsNullOrWhiteSpace(loggerGcsNamespace) && !string.IsNullOrWhiteSpace(loggerConfigVersion))
            {
                if (containerGroup.Extensions == null)
                {
                    containerGroup.Extensions = new List<ContainerExtension>();
                }

                containerGroup.Extensions.Add(CreateGenevaLoggerExtension(
                    providerId: loggerProviderId,
                    monitoringGcsAccount: loggerGcsAccount,
                    monitoringGcsNamespace: loggerGcsNamespace,
                    monitoringConfigVersion: loggerConfigVersion,
                    containerName: GetNodeConfigValueOrDefaultIfEmpty(FplEnvContainerName, ".*"),
                    monitoringGcsEnvironment: GetNodeConfigValueOrDefaultIfEmpty(FplEnvGcsEnvironment, "DiagnosticsProd"),
                    payloadType: GetNodeConfigValueOrDefaultIfEmpty(FplEnvPayloadType, "RawString"),
                    customMetadata: GetNodeConfigValueOrDefaultIfEmpty(FplEnvCustomMetadata, "")
                ));

                TraceEvents.Instance.Trace(operationName: "CreateFirstPartyLoggerIfConfigured", $"Extensions configured: '{BinaryData.FromObjectAsJson(containerGroup.Extensions).ToString()}'.");
            }
        }

        private string GetNodeConfigValueOrDefaultIfEmpty(string key, string defaultValue)
        {
            var value = nodeConfig.GetValueOrDefault(key, defaultValue);
            return string.IsNullOrWhiteSpace(value) ? defaultValue : value;
        }

        private ContainerExtension CreateGenevaLoggerExtension(string containerName, string providerId, string monitoringGcsAccount, string monitoringGcsNamespace, string monitoringConfigVersion, string monitoringGcsEnvironment, string payloadType, string customMetadata)
        {
            var genevaLogger = new ContainerExtension() { Name = "firstpartylogger", Properties = new ContainerExtensionProperties() };
            genevaLogger.Properties.ExtensionType = "firstpartylogger";
            genevaLogger.Properties.Version = "0.27";
            genevaLogger.Properties.Settings = new Dictionary<string, string>();
            genevaLogger.Properties.Settings.Add("containername", containerName);
            genevaLogger.Properties.Settings.Add("providerid", providerId);
            genevaLogger.Properties.Settings.Add("MONITORING_GCS_ACCOUNT", monitoringGcsAccount);
            genevaLogger.Properties.Settings.Add("MONITORING_GCS_NAMESPACE", monitoringGcsNamespace);
            genevaLogger.Properties.Settings.Add("MONITORING_CONFIG_VERSION", monitoringConfigVersion);
            genevaLogger.Properties.Settings.Add("MONITORING_GCS_ENVIRONMENT", monitoringGcsEnvironment);
            genevaLogger.Properties.Settings.Add("payloadtype", payloadType);
            genevaLogger.Properties.Settings.Add("custom_metadata", customMetadata);

            return genevaLogger;
        }
    }
}
