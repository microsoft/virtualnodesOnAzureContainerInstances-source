// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri
{
    using Azure.Core;
    using Azure.Identity;
    using global::VirtualCriClient.Common.Extensions;
    using k8s;
    using k8s.KubeConfigModels;
    using k8s.Models;
    using ProxyCri.CsiUnwrapper;
    using ProxyCri.ImageCaching;
    using ProxyCri.ImageResolver;
    using ProxyCri.Model;
    using ProxyCri.PodManager;
    using System.Linq;
    using VirtualCriClient;
    using VirtualCriClient.SandboxProviders.ACI;
    using VirtualCriClient.SandboxProviders.ACI.OnDemand;
    using VirtualCriClient.SandboxProviders.ACI.StandbyPools;

    public class ServiceContext : IServiceContext
    {
        public static IServiceContext Instance { get; private set; }

        public IServiceConfiguration ServiceConfiguration { get; private set; }

        public TraceEvents TraceEvents { get; } = new TraceEvents();

        public IVirtualCriClientFactory VirtualCriClientFactory { get; private set; }

        public IPodTrackerProvider PodTrackerProvider { get; private set; }

        public ICSIUnwrapper CSIUnwrapper { get; private set; }

        public IKubernetes Kubernetes { get; private set; }

        public IImageResolver ImageResolver { get; private set; }

        public IImageCacheManager ImageCacheManager { get; private set; }

        public ISandboxProvider SandboxProvider { get; private set; }

        public static void SetServiceContext(IServiceContext serviceContext)
        {
            Instance = serviceContext;
        }

        public static async Task InitAsync(CancellationToken cancellationToken)
        {
            ServiceContext instance = new ServiceContext();
            instance.ServiceConfiguration = new ServiceConfiguration();
            instance.ImageCacheManager = new ImageCacheManager();
            instance.Kubernetes = new Kubernetes(KubernetesClientConfiguration.InClusterConfig());

            instance.Kubernetes.EventsV1.CreateNamespacedEvent(
                namespaceParameter: "default",
                body: new Eventsv1Event
                {
                    Action = "Init",
                    Metadata = new V1ObjectMeta
                    { Name = $"vn2-init-{DateTime.UtcNow.Ticks}" },
                    EventTime = DateTime.UtcNow,
                    Note = $"Initialize VN2",
                    Reason = "VN2 Init",
                    Regarding = new V1ObjectReference { Kind = "Node", Name = instance.ServiceConfiguration.NodeName },
                    Type = "Normal",
                    ReportingController = "ProxyCri",
                    ReportingInstance = instance.ServiceConfiguration.NodeName
                });

            try
            {
                var azureCredential = GetCredential(instance);
                var armClientFactory = new ArmClientFactory(
                    credential: azureCredential, 
                    injectZonePipelinePolicy: instance.ServiceConfiguration.SandboxProviderType.EqualsInsensitively("StandbyPool"));

                instance.SandboxProvider = CreateSandboxProvider(
                    serviceContext: instance,
                    armClientFactory: armClientFactory);

                await instance.SandboxProvider.InitAsync(cancellationToken: cancellationToken)
                    .ConfigureAwait(continueOnCapturedContext: false);

                instance.VirtualCriClientFactory = new VirtualCriClientFactory(new AciSandboxClientFactory(
                    sandboxProvider: instance.SandboxProvider,
                    armClientFactory: armClientFactory));

                var csiPipeline = new CsiUnwrapperPipeline();
                csiPipeline.WithNext<AzureFileCSIUnwrapper>();

                instance.CSIUnwrapper = csiPipeline;
                instance.ImageResolver = new ImageResolver.CachedImageResolver();
                instance.PodTrackerProvider = new PodTrackerProvider();
                ServiceContext.Instance = instance;
                instance.Kubernetes.EventsV1.CreateNamespacedEvent(
                    namespaceParameter: "default",
                    body: new Eventsv1Event
                    {
                        Action = "Init",
                        Metadata = new V1ObjectMeta
                        { Name = $"vn2-init-{DateTime.UtcNow.Ticks}" },
                        EventTime = DateTime.UtcNow,
                        Note = $"Initialize VN2 complete",
                        Reason = "VN2 Init complete",
                        Regarding = new V1ObjectReference { Kind = "Node", Name = instance.ServiceConfiguration.NodeName },
                        Type = "Normal",
                        ReportingController = "ProxyCri",
                        ReportingInstance = instance.ServiceConfiguration.NodeName
                    });
            }
            catch (Exception ex)
            {
                instance.Kubernetes.EventsV1.CreateNamespacedEvent(
                    namespaceParameter: "default",
                    body: new Eventsv1Event
                    {
                        Action = "Init",
                        Metadata = new V1ObjectMeta
                        { Name = $"vn2-init-{DateTime.UtcNow.Ticks}" },
                        EventTime = DateTime.UtcNow,
                        Note = $"Initialize VN2 failed '{ex.Message}'",
                        Reason = "VN2 Init failed",
                        Regarding = new V1ObjectReference { Kind = "Node", Name = instance.ServiceConfiguration.NodeName },
                        Type = "Warning",
                        ReportingController = "ProxyCri",
                        ReportingInstance = instance.ServiceConfiguration.NodeName
                    });

                throw;
            }
        }

        private static ISandboxProvider CreateSandboxProvider(ServiceContext serviceContext, IArmClientFactory armClientFactory)
        {
            var clusterMasterUri = GetClusterMasterUri();
            var kubeConfig = GenerateKubeConfig(clusterMasterUri);

            var clusterCidr = serviceContext.TryGetClusterCidr();
            serviceContext.TraceEvents.Trace(operationName: "ServiceContext.Init", $"Cluster.Cidr = '{clusterCidr}'");

            if (serviceContext.ServiceConfiguration.SandboxProviderType.EqualsInsensitively("OnDemand"))
            {
                return CreateOnDemandSandboxProvider(serviceContext, armClientFactory, kubeConfig, clusterCidr);
            }
            else if (serviceContext.ServiceConfiguration.SandboxProviderType.EqualsInsensitively("StandbyPool"))
            {
                return CreateStandbyPoolSandboxProvider(serviceContext, armClientFactory, kubeConfig, clusterCidr);
            }

            throw new InvalidOperationException($"Unknown sandbox provider type '{serviceContext.ServiceConfiguration.SandboxProviderType}'");
        }

        private static ISandboxProvider CreateStandbyPoolSandboxProvider(ServiceContext instance, IArmClientFactory armClientFactory, string kubeConfig, string clusterCidr)
        {
            return new AciStandbyPoolSandboxProvider(
                subscription: instance.ServiceConfiguration.Subscription,
                resourceGroup: instance.ServiceConfiguration.ResourceGroup,
                location: instance.ServiceConfiguration.Location,
                subnet: instance.ServiceConfiguration.Subnet,
                kubeProxyConfig: kubeConfig,
                clusterCidr: clusterCidr,
                mountHostImage: instance.ServiceConfiguration.MountHostImage,
                nodeName: instance.ServiceConfiguration.NodeName,
                nodeConfig: instance.ServiceConfiguration.NodeConfig,
                armClientFactory: armClientFactory);
        }

        private static ISandboxProvider CreateOnDemandSandboxProvider(ServiceContext instance, IArmClientFactory armClientFactory, string kubeConfig, string clusterCidr)
        {
            return new AciOnDemandSandboxProvider(
                subscription: instance.ServiceConfiguration.Subscription,
                resourceGroup: instance.ServiceConfiguration.ResourceGroup,
                location: instance.ServiceConfiguration.Location,
                subnet: instance.ServiceConfiguration.Subnet,
                kubeProxyConfig: kubeConfig,
                nodeName: instance.ServiceConfiguration.NodeName,
                nodeConfig: instance.ServiceConfiguration.NodeConfig,
                clusterCidr: clusterCidr,
                mountHostImage: instance.ServiceConfiguration.MountHostImage,
                armClientFactory: armClientFactory);
        }

        internal static string GenerateKubeConfig(string masterURI)
        {
            var serviceAccountPath = Path.Combine($"{Path.DirectorySeparatorChar}var", "run", "secrets", "kubernetes.io", "serviceaccount");

            var certAuthData = File.ReadAllBytes(Path.Combine(serviceAccountPath , "ca.crt"));
            var token = File.ReadAllText(Path.Combine(serviceAccountPath, "token"));

            var name = "virtual-kubelet";

            var config = new K8SConfiguration
            {
                ApiVersion = "v1",
                Kind = "Config",
                Clusters = new[] {
                    new  k8s.KubeConfigModels.Cluster {
                        Name= name,
                        ClusterEndpoint = new ClusterEndpoint
                        {
                            Server = masterURI,
                            CertificateAuthorityData = Convert.ToBase64String(certAuthData)
                        }
                    },
                },
                Users = new[] {
                    new User
                    {
                        Name= name,
                        UserCredentials = new UserCredentials
                        {
                            Token= token
                        },
                    },
                },
                Contexts = new[] {
                    new Context
                    {
                        Name= name,
                        ContextDetails=new ContextDetails
                        {
                            Cluster = name,
                            User=name
                        }
                    },
                },
                CurrentContext = name,
            };

            return k8s.KubernetesYaml.Serialize(config);
        }

        private string TryGetClusterCidr()
        {
            try
            {
                var kubeProxyDef = KubernetesJson.Deserialize<V1DaemonSet>(File.ReadAllText("/kubeconfig/kubeproxy.json"));
                foreach (var container in kubeProxyDef.Spec.Template.Spec.Containers)
                {
                    foreach (var command in container.Command)
                    {
                        if (command.StartsWith("--cluster-cidr="))
                        {
                            return command.Split("=")[1];
                        }
                    }
                    foreach (var arg in container.Args)
                    {
                        if (arg.StartsWith("--cluster-cidr="))
                        {
                            return arg.Split("=")[1];
                        }
                    }
                }

                return null;
            }
            catch (Exception ex)
            {
                this.TraceEvents.Error(operationName: "ServiceContext.TryGetClusterCidr", message: ex.ToString());
                return null;
            }
        }

        internal static string GetClusterMasterUri()
        {
            var clusterMasterUri = Environment.GetEnvironmentVariable("CLUSTER_MASTER_URI");
            if (string.IsNullOrWhiteSpace(clusterMasterUri))
            {
                clusterMasterUri = TryGetClusterMasterUri();

                if (string.IsNullOrWhiteSpace(clusterMasterUri))
                {
                    clusterMasterUri = Environment.GetEnvironmentVariable("KUBERNETES_SERVICE_HOST");
                }

                clusterMasterUri = $"https://{clusterMasterUri}:{Environment.GetEnvironmentVariable("KUBERNETES_SERVICE_PORT")}";
            }

            return clusterMasterUri;
        }

        internal static string TryGetClusterMasterUri()
        {
            try
            {
                var podList = KubernetesJson.Deserialize<V1PodList>(File.ReadAllText("/kubeconfig/systempods.json"));
                foreach (var pod in podList.Items)
                {
                    foreach (var container in pod.Spec.Containers)
                    {
                        foreach (var env in container.Env)
                        {
                            if (env.Name.EqualsInsensitively("KUBERNETES_SERVICE_HOST") && env.Value.Any(c => char.IsAsciiLetter(c)))
                            {
                                return env.Value;
                            }
                        }
                    }
                }


                return null;
            }
            catch (Exception ex)
            {
                ServiceContext.Instance?.TraceEvents.Error(operationName: "ServiceContext.TryGetClusterMasterUri", message: ex.ToString());
                return null;
            }
        }

        private static TokenCredential GetCredential(ServiceContext instance)
        {
            TokenCredential tokenCredential;
            var aksCredential = instance.ServiceConfiguration.AksCredential;
            if (aksCredential != null)
            {
                if (!string.IsNullOrWhiteSpace(aksCredential.UserAssignedIdentityID))
                {
                    instance.TraceEvents.Trace("ServiceContext.Init", message: "Use ManagedIdentityCredential");
                    return new ManagedIdentityCredential(
                        clientId: aksCredential.UserAssignedIdentityID);
                }

                if (!string.IsNullOrWhiteSpace(aksCredential.ClientSecret))
                {
                    instance.TraceEvents.Trace("ServiceContext.Init", message: "Use ClientSecretCredential");
                    return new ClientSecretCredential(
                        tenantId: aksCredential.TenantID,
                        clientId: aksCredential.ClientID,
                        clientSecret: aksCredential.ClientSecret);
                }
            }

            instance.TraceEvents.Trace("ServiceContext.Init", message: "Use DefaultAzureCredential");
            return new DefaultAzureCredential();
        }

        private static AksCredential? GetAksCredentials(ServiceContext instance)
        {
            var aksCredential = Newtonsoft.Json.JsonConvert.DeserializeObject<AksCredential>(File.ReadAllText(instance.ServiceConfiguration.AksCredentialLocation));
            instance.TraceEvents.Trace("ServiceContext.Init", message: File.ReadAllText(instance.ServiceConfiguration.AksCredentialLocation));
            return aksCredential;
        }
    }
}
