// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI
{
    using Azure;
    using Azure.Core;
    using Azure.ResourceManager.ContainerInstance;
    using Azure.ResourceManager.Models;
    using Azure.ResourceManager.Resources;
    using global::VirtualCriClient.Common;
    using global::VirtualCriClient.Common.Extensions;
    using global::VirtualCriClient.Exceptions;
    using System.Diagnostics;

    public abstract class BaseAciSandboxProvider : ISandboxProvider
    {
        protected readonly string subscription;
        protected readonly string resourceGroup;
        protected readonly string location;
        protected readonly string subnet;
        protected readonly string mountHostImage;
        protected readonly string kubeProxyConfig;
        protected readonly string clusterCidr;
        protected readonly string nodeName;
        protected readonly IReadOnlyDictionary<string, string> nodeConfig;
        protected readonly IArmClientFactory armClientFactory;
        protected readonly string instanceId = Guid.NewGuid().ToString();
        private Task garbageCollectionTask;
        private SemaphoreSlim MaxParallelOperations = new SemaphoreSlim(200);
        protected const string KubeProxyContainerName = "kubeproxy";

        public BaseAciSandboxProvider(
            string subscription,
            string resourceGroup,
            string location,
            string subnet,
            string mountHostImage,
            string kubeProxyConfig,
            string clusterCidr,
            string nodeName,
            IReadOnlyDictionary<string, string> nodeConfig,
            IArmClientFactory armClientFactory)
        {
            this.subscription = subscription;
            this.resourceGroup = resourceGroup;
            this.location = location;
            this.subnet = subnet;
            this.kubeProxyConfig = kubeProxyConfig;
            this.clusterCidr = clusterCidr;
            this.mountHostImage = mountHostImage;
            this.nodeName = nodeName;
            this.nodeConfig = nodeConfig;
            this.armClientFactory = armClientFactory;
        }

        public async Task<ResourceIdentifier> GetSandboxAsync(string id, CancellationToken cancellationToken)
        {
            var cgId = ContainerGroupResource.CreateResourceIdentifier(
                subscriptionId: subscription,
                resourceGroupName: resourceGroup,
                containerGroupName: id);
            var result = await VerifyContainerGroup(
                cgID: cgId,
                create: false,
                createSandboxContext: null,
                cancellationToken: cancellationToken);

            if (result)
            {
                return cgId;
            }

            throw new SandboxNotFoundException(cgId.ToString());
        }

        public async Task<ResourceIdentifier> GetOrCreateSandboxAsync(string id, Dictionary<string, string> createSandboxContext, CancellationToken cancellationToken)
        {
            var cgId = ContainerGroupResource.CreateResourceIdentifier(
                subscriptionId: subscription,
                resourceGroupName: resourceGroup,
                containerGroupName: id);
            var result = await VerifyContainerGroup(
                cgID: cgId,
                create: true,
                createSandboxContext: createSandboxContext,
                cancellationToken: cancellationToken);

            if (result)
            {
                return cgId;
            }

            throw new CreateSandboxFailedException(cgId.ToString());
        }

        public async Task ReleaseSandboxAsync(string id, CancellationToken cancellationToken)
        {
            TraceEvents.Instance.Trace("SandboxProvider.ReleaseSandboxAsync", id);

            var cgId = ContainerGroupResource.CreateResourceIdentifier(
                subscriptionId: subscription,
                resourceGroupName: resourceGroup,
                containerGroupName: id);
            await DeleteContainerGroup(cgId, cancellationToken);
        }

        private async Task DeleteContainerGroup(ResourceIdentifier cgID, CancellationToken cancellationToken)
        {
            TraceEvents.Instance.Trace("SandboxProvider.DeleteContainerGroup", cgID);

            await this.MaxParallelOperations.WaitAsync(cancellationToken);
            try
            {
                TraceEvents.Instance.Trace("SandboxProvider.DeleteContainerGroup", "Start delete");

                var cg = this.armClientFactory.GetClient().GetContainerGroupResource(cgID);
                using (var cts = cancellationToken.WithTimeout(TimeSpan.FromSeconds(40)))
                {
                    await cg.DeleteAsync(WaitUntil.Started, cts.Token);
                }
            }
            catch (RequestFailedException ex) when (ex.Status == 404)
            {
                TraceEvents.Instance.Trace("SandboxProvider.DeleteContainerGroup", "Not Found");
                return;
            }
            catch (RequestFailedException ex) when (ex.Status == 200)
            {
                TraceEvents.Instance.Trace("SandboxProvider.DeleteContainerGroup", "Exdception was thrown. But Status is 200");
                return;
            }
            finally
            {
                MaxParallelOperations.Release();
            }
        }

        private async Task<bool> VerifyContainerGroup(ResourceIdentifier cgID, bool create, Dictionary<string, string> createSandboxContext, CancellationToken cancellationToken)
        {
            ContainerGroupResource cg;
            try
            {
                cg = await WaitContainerGroupAsync(cgID, cancellationToken);
                if (cg.Data.ProvisioningState.Equals("succeeded", StringComparison.InvariantCultureIgnoreCase))
                {
                    if ((cg.Data.InstanceView?.State).CoalesceString().EqualsInsensitively("Running"))
                    {
                        TraceEvents.Instance.Trace("SandboxProvider.VerifyContainerGroup", "Succeeded");
                        return true;
                    }
                    else
                    {
                        TraceEvents.Instance.Trace("SandboxProvider.VerifyContainerGroup", "Succeeded but instance is not Running");
                        await this.DeleteContainerGroup(cgID, cancellationToken);
                    }
                }
                else if (cg.Data.ProvisioningState.Equals("failed", StringComparison.InvariantCultureIgnoreCase)
                    || cg.Data.ProvisioningState.Equals("cancelled", StringComparison.InvariantCultureIgnoreCase))
                {
                    TraceEvents.Instance.Trace("SandboxProvider.VerifyContainerGroup", "Failed => Delete");
                    await this.DeleteContainerGroup(cgID, cancellationToken);
                }
            }
            catch (WaitForContainerGroupTimeoutException)
            {
                TraceEvents.Instance.Trace("SandboxProvider.VerifyContainerGroup", "Timeout => Delete");
                await this.DeleteContainerGroup(cgID, cancellationToken);
            }
            catch (RequestFailedException ex) when (ex.Status == 404)
            {
                TraceEvents.Instance.Trace("SandboxProvider.VerifyContainerGroup", "Not Found");
            }
            catch (Exception ex)
            {
                TraceEvents.Instance.Trace("SandboxProvider.VerifyContainerGroup", ex.ToString());
                throw;
            }

            if (!create)
            {
                return false;
            }

            var waitForLock = DateTime.UtcNow;
            await this.MaxParallelOperations.WaitAsync(cancellationToken);
            try
            {
                TraceEvents.Instance.Trace("SandboxProvider.VerifyContainerGroup", $"CreateContainerGroupInternal - waitForLock: '{DateTime.UtcNow - waitForLock}'");

                cg = await CreateContainerGroupInternal(
                cgID: cgID,
                createSandboxContext: createSandboxContext,
                cancellationToken: cancellationToken);
            }
            finally
            {
                this.MaxParallelOperations.Release();
            }

            TraceEvents.Instance.Trace("SandboxProvider.VerifyContainerGroup", $"ProvisioningState: '{cg?.Data?.ProvisioningState}', State: '{cg?.Data?.InstanceView?.State}'");

            if (cg?.Data?.ProvisioningState?.ToLowerInvariant() != "succeeded"
                || (!(cg?.Data?.InstanceView?.State).CoalesceString().EqualsInsensitively("Running")))
            {
                TraceEvents.Instance.Trace("SandboxProvider.VerifyContainerGroup", $"Failed => Delete");
                await this.DeleteContainerGroup(cgID, cancellationToken);
                return false;
            }

            return true;
        }

        class WaitForContainerGroupTimeoutException : Exception
        {

        }

        private async Task<ContainerGroupResource> WaitContainerGroupAsync(ResourceIdentifier cgID, CancellationToken cancellationToken)
        {
            TraceEvents.Instance.Trace("SandboxProvider.WaitContainerGroupAsync", cgID);
            var start = DateTime.UtcNow;

            while (true)
            {
                var waitForLock = DateTime.UtcNow;
                await this.MaxParallelOperations.WaitAsync(cancellationToken);
                try
                {
                    TraceEvents.Instance.Trace("SandboxProvider.WaitContainerGroupAsync", $"GetContainerGroup - waitForLock: '{DateTime.UtcNow - waitForLock}'");
                    cancellationToken.ThrowIfCancellationRequested();
                    var cg = this.armClientFactory.GetClient().GetContainerGroupResource(cgID);
                    using (var cts = cancellationToken.WithTimeout(TimeSpan.FromSeconds(10)))
                    {
                        cg = await cg.GetAsync(cancellationToken: cts.Token);
                        TraceEvents.Instance.Trace("SandboxProvider.WaitContainerGroupAsync", $"ProvisioningState: '{cg?.Data?.ProvisioningState}', State: '{cg?.Data?.InstanceView?.State}'");
                        if (cg.Data.ProvisioningState.Equals("succeeded", StringComparison.InvariantCultureIgnoreCase)
                            || cg.Data.ProvisioningState.Equals("failed", StringComparison.InvariantCultureIgnoreCase)
                            || cg.Data.ProvisioningState.Equals("cancelled", StringComparison.InvariantCultureIgnoreCase))
                        {
                            return cg;
                        }
                        else if (!cg.Data.Tags.ContainsKey("virtualnode.providerinstance"))
                        {
                        }
                        else if (!cg.Data.Tags.GetValueWithDefault("virtualnode.providerinstance").EqualsInsensitively(this.instanceId))
                        {
                            TraceEvents.Instance.Trace("SandboxProvider.WaitContainerGroupAsync.OldProviderInProgress", $"ProvisioningState: '{cg?.Data?.ProvisioningState}', State: '{cg?.Data?.InstanceView?.State}' => Don't wait");
                            return cg;
                        }
                    }
                }
                finally
                {
                    this.MaxParallelOperations.Release();
                }

                if (start.AddMinutes(10) < DateTime.UtcNow)
                {
                    throw new WaitForContainerGroupTimeoutException();
                }

                await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken);
            }
        }

        protected abstract Task<ContainerGroupResource> CreateContainerGroupInternal(ResourceIdentifier cgID, Dictionary<string, string> createSandboxContext, CancellationToken cancellationToken);

        public async Task<string[]> ListSandboxAsync(CancellationToken cancellationToken)
        {
            ResourceIdentifier resourceGroupId = ResourceGroupResource.CreateResourceIdentifier(
               subscriptionId: subscription,
               resourceGroupName: resourceGroup);

            var resources = this.armClientFactory.GetClient().GetResourceGroupResource(ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup))
                .GetGenericResources(filter: $"tagName eq 'virtualnode.nodeName' and tagValue eq '{this.nodeName}'")
                .ToArray();

            return resources
                .Where(c => c.Id.ResourceType.Namespace.EqualsInsensitively("Microsoft.ContainerInstance") && c.Id.ResourceType.Type.EqualsInsensitively( "containerGroups"))
                .Select(c => c.Data.Id.Name)
                .ToArray();
        }

        public void StartBackgroundWorkers(CancellationToken cancellationToken)
        {
            this.garbageCollectionTask = Task.Run(() => GarbageCollectionAsync(cancellationToken));
        }

        public async Task WaitForBackgroundWorkers()
        {
            if (this.garbageCollectionTask == null)
            {
                return;
            }

            await this.garbageCollectionTask;
        }

        private async Task GarbageCollectionAsync(CancellationToken cancellationToken)
        {
            var garbageCollectionActivity = Activity
                .Current
                .SpinNewActivity(tagsToUpdate: [new KeyValuePair<string, string>(global::VirtualCriClient.Common.Constants.ActivityTags.CorrelationId, Guid.NewGuid().ToString())])
                .Start();
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    var activity = Activity
                    .Current
                    .SpinNewActivity(tagsToUpdate: [new KeyValuePair<string, string>(global::VirtualCriClient.Common.Constants.ActivityTags.ActivityId, Guid.NewGuid().ToString())])
                    .Start();

                    try
                    {
                        await GarbageCollectionInternalAsync(cancellationToken).ConfigureAwait(false);
                        await Task.Delay(TimeSpan.FromMinutes(1));
                    }
                    catch (Exception ex)
                    {
                        TraceEvents.Instance.Trace(operationName: "AciSandboxProvider.GarbageCollection", ex.ToString());
                        await Task.Delay(TimeSpan.FromMinutes(1));
                    }
                    finally
                    {
                        activity.Stop();
                    }
                }
            }
            finally
            {
                garbageCollectionActivity.Stop();
            }
        }

        private async Task GarbageCollectionInternalAsync(CancellationToken cancellationToken)
        {
            TraceEvents.Instance.Trace(operationName: "AciSandboxProvider.GarbageCollection", $"Start");

            int processed = 0;
            int ownedByNode = 0;
            int ownedByProviderInstance = 0;
            int ownedByOtherInstance = 0;
            int deleted = 0;
            int tagsUpdated = 0;
            int errors = 0;
            await foreach (var resource in this.armClientFactory.GetClient().GetResourceGroupResource(ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup))
                .GetContainerGroups()
                .GetAllAsync(cancellationToken).WithCancellation(cancellationToken))
            {
                try
                {
                    processed++;
                    if (resource.Data.Tags.GetValueWithDefault("virtualnode.nodename").EqualsInsensitively(this.nodeName))
                    {
                        ownedByNode++;
                        if (!resource.Data.Tags.GetValueWithDefault("virtualnode.providerinstance").EqualsInsensitively(this.instanceId))
                        {
                            ownedByOtherInstance++;
                            if (resource.Data.Tags.GetValueWithDefault("setfordelete") == "true")
                            {
                                deleted++;
                                TraceEvents.Instance.Trace(operationName: "AciSandboxProvider.GarbageCollection.Delete", $"Resource: '{resource.Id}', ProvisioningState: '{resource.Data.ProvisioningState}'");

                                await resource.DeleteAsync(WaitUntil.Started, cancellationToken: cancellationToken)
                                    .ConfigureAwait(continueOnCapturedContext: false);
                            }
                            else if (!resource.Data.ProvisioningState.EqualsInsensitively("succeeded"))
                            {
                                deleted++;
                                TraceEvents.Instance.Trace(operationName: "AciSandboxProvider.GarbageCollection.Delete", $"Resource: '{resource.Id}', ProvisioningState: '{resource.Data.ProvisioningState}'");

                                await resource.DeleteAsync(WaitUntil.Started, cancellationToken: cancellationToken)
                                    .ConfigureAwait(continueOnCapturedContext: false);
                            }
                            else
                            {
                                var state = await this.armClientFactory.GetClient().GetContainerGroupResource(resource.Id).GetAsync(cancellationToken);
                                if (!((state.Value?.Data?.ProvisioningState).CoalesceString().EqualsInsensitively("succeeded")
                                    && (state.Value?.Data?.InstanceView?.State).CoalesceString().EqualsInsensitively("running")))
                                {
                                    deleted++;
                                    TraceEvents.Instance.Trace(operationName: "AciSandboxProvider.GarbageCollection.Delete", $"Resource: '{resource.Id}', ProvisioningState: '{state?.Value?.Data?.ProvisioningState}', Status: '{state?.Value?.Data?.InstanceView?.State}'");

                                    await resource.DeleteAsync(WaitUntil.Started, cancellationToken: cancellationToken)
                                        .ConfigureAwait(continueOnCapturedContext: false);
                                }
                            }
                        }
                        else
                        {
                            ownedByProviderInstance++;
                        }
                    }
                }
                catch (Exception ex)
                {
                    TraceEvents.Instance.Trace(operationName: "AciSandboxProvider.GarbageCollection", ex.ToString());
                    errors++;
                }
            }

            TraceEvents.Instance.Trace(operationName: "AciSandboxProvider.GarbageCollection", $"Done. Processed: '{processed}', ownedByNode: '{ownedByNode}', ownedByProviderInstance: '{ownedByProviderInstance}', ownedByOtherInstance: '{ownedByOtherInstance}', deleted: '{deleted}', tagsUpdated: '{tagsUpdated}', errors: '{errors}'");
        }

        public virtual Task InitAsync(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public virtual Task<string[]> ListPrecreatedSandboxAsync(CancellationToken cancellationToken)
        {
            return Task.FromResult(Array.Empty<string>());
        }

        protected string GetZones(Dictionary<string, string> createSandboxContext)
        {
            // If pod provides zones, use them... otherwise use the node default, if configured
            // We will consider the zone provided to pod as empty an explicit request to not use zones
            if (createSandboxContext.ContainsKey("microsoft.containerinstance.virtualnode.zones"))
            {
                return createSandboxContext["microsoft.containerinstance.virtualnode.zones"];
            }
            else if (nodeConfig.ContainsKey("VirtualNode_Zones") && !string.IsNullOrWhiteSpace(nodeConfig["VirtualNode_Zones"]))
            {
                return nodeConfig["VirtualNode_Zones"];
            }
            return string.Empty;
        }

        private Dictionary<string, string> GetNodeCustomTags()
        {
            var customTagsString = this.nodeConfig.GetValueOrDefault(key: "VirtualNode_CustomTags", defaultValue: null);
            return ParseCustomTags(customTagsString);
        }

        protected Dictionary<string, string> GetPodCustomTags(Dictionary<string, string> createSandboxContext)
        {
            var nodeTags = GetNodeCustomTags();
            var podTags = ParseCustomTags(createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.customtags", defaultValue: null));
            var result = new Dictionary<string, string>(nodeTags, StringComparer.InvariantCultureIgnoreCase);
            foreach (var kvp in podTags)
            {
                result[kvp.Key] = kvp.Value;
            }

            return result;
        }

        private Dictionary<string, string> ParseCustomTags(string customTagsString)
        {
            var result = new Dictionary<string, string>(StringComparer.InvariantCultureIgnoreCase);
            if (!string.IsNullOrWhiteSpace(customTagsString))
            {
                var customTags = customTagsString.Split(';');
                foreach (var tag in customTags)
                {
                    var kvp = tag.Split('=');
                    if (kvp.Length == 2 && !string.IsNullOrWhiteSpace(kvp[0]) && !string.IsNullOrWhiteSpace(kvp[1]))
                    {
                        result[kvp[0]] = kvp[1];
                    }
                }
            }

            return result;
        }

        protected Azure.ResourceManager.Models.ManagedServiceIdentity? GetManagedServiceIdentity(Dictionary<string, string> createSandboxContext)
        {
            Azure.ResourceManager.Models.ManagedServiceIdentity? identity = null;
            var assignedIdentity = createSandboxContext.GetValueOrDefault(key: "microsoft.containerinstance.virtualnode.identity", defaultValue: null);
            if (!string.IsNullOrWhiteSpace(assignedIdentity))
            {
                identity = new Azure.ResourceManager.Models.ManagedServiceIdentity(ManagedServiceIdentityType.UserAssigned);
                identity.UserAssignedIdentities[ResourceIdentifier.Parse(assignedIdentity)] = new Azure.ResourceManager.Models.UserAssignedIdentity();
            }
            return identity;
        }

        public virtual async Task<bool> HasKubeProxyContainer(string containerGroupId, CancellationToken cancellationToken)
        {
            var cgId = ContainerGroupResource.CreateResourceIdentifier(
                subscriptionId: subscription,
                resourceGroupName: resourceGroup,
                containerGroupName: containerGroupId);

            try
            {
                var cg = await this.armClientFactory.GetClient().GetContainerGroupResource(cgId).GetAsync(cancellationToken);
                return cg.Value.Data.Containers.Any(c => c.Name.EqualsInsensitively(KubeProxyContainerName));
            }
            catch (RequestFailedException ex) when (ex.Status == 404)
            {
                TraceEvents.Instance.Trace("SandboxProvider.HasKubeProxyContainer", "Container group not found");
                return false;
            }
            catch (Exception ex)
            {
                TraceEvents.Instance.Trace("SandboxProvider.HasKubeProxyContainer", ex.ToString());
                throw;
            }
        }

    }
}
