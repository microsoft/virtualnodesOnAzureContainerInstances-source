// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri
{
    using k8s;
    using k8s.Models;
    using Microsoft.AspNetCore.Hosting;
    using Microsoft.Extensions.Hosting;
    using ProxyCri.Model;
    using ProxyCri.Startup;
    using System.Collections.Concurrent;
    using System.Diagnostics;
    using VirtualCriClient;

    internal class Program
    {
        static void Main(string[] args)
        {
            try
            {
                // Display the current settings
                ThreadPool.GetMaxThreads(out int workerThreads, out int completionPortThreads);
                Console.WriteLine($"Max worker threads: {workerThreads}");
                Console.WriteLine($"Max completion port threads: {completionPortThreads}");
                ThreadPool.SetMaxThreads(workerThreads * 100, completionPortThreads * 100);
                ThreadPool.GetMaxThreads(out workerThreads, out completionPortThreads);
                Console.WriteLine($"Max worker threads: {workerThreads}");
                Console.WriteLine($"Max completion port threads: {completionPortThreads}");

                var cts = new CancellationTokenSource(TimeSpan.FromMinutes(2));
                ServiceContext.InitAsync(cts.Token).GetAwaiter().GetResult();
                ServiceContext.Instance.TraceEvents.Trace(operationName: "LoadAllSandboxClients", message: $"Start");

                ServiceContext.Instance.Kubernetes.EventsV1.CreateNamespacedEvent(
                    namespaceParameter: "default",
                    body: new Eventsv1Event
                    {
                        Action = "Rehydrate",
                        Metadata = new V1ObjectMeta
                        { Name = $"vn2-rehydrate-{DateTime.UtcNow.Ticks}" },
                        EventTime = DateTime.UtcNow,
                        Note = $"Rehydrate VN2",
                        Reason = $"Rehydrate VN2",
                        Regarding = new V1ObjectReference { Kind = "Node", Name = ServiceContext.Instance.ServiceConfiguration.NodeName },
                        Type = "Normal",
                        ReportingController = "ProxyCri",
                        ReportingInstance = ServiceContext.Instance.ServiceConfiguration.NodeName
                    });

                ServiceContext.Instance.TraceEvents.Trace(operationName: "Rehydrate", message: $"Start");

                var activity = new Activity("Request");
                activity.AddTag(global::VirtualCriClient.Common.Constants.ActivityTags.CorrelationId, $"Rehydrate.{Guid.NewGuid()}");
                activity.AddTag(global::VirtualCriClient.Common.Constants.ActivityTags.ActivityId, Guid.NewGuid().ToString());
                activity.Start();
                var start = DateTime.UtcNow;
                try
                {
                    var clients = ServiceContext.Instance.VirtualCriClientFactory.LoadAllSandboxClients(CancellationToken.None).Result;
                    ServiceContext.Instance.TraceEvents.Trace(operationName: "Rehydrate.LoadAllSandboxClients", message: $"Done. Client found: '{clients.Count()}'");
                    var tasks = new List<Task<string>>();
                    foreach (var client in clients)
                    {
                        tasks.Add(TryInitClientAsync(client, CancellationToken.None));
                    }

                    Task.WhenAll(tasks).Wait();
                    ServiceContext.Instance.TraceEvents.Trace($"Rehydrate", $"Total: '{tasks.Count}' Summary: '{Newtonsoft.Json.JsonConvert.SerializeObject(tasks.GroupBy(t => t.Result).ToDictionary(g => g.Key, g => g.Count()))}'");
                }
                catch (Exception ex)
                {
                    ServiceContext.Instance.Kubernetes.EventsV1.CreateNamespacedEvent(
                        namespaceParameter: "default",
                        body: new Eventsv1Event
                        {
                            Action = "Rehydrate",
                            Metadata = new V1ObjectMeta
                            { Name = $"vn2-rehydrate-{DateTime.UtcNow.Ticks}" },
                            EventTime = DateTime.UtcNow,
                            Note = $"Rehydrate VN2 failed",
                            Reason = $"Rehydrate VN2 failed",
                            Regarding = new V1ObjectReference { Kind = "Node", Name = ServiceContext.Instance.ServiceConfiguration.NodeName },
                            Type = "Warning",
                            ReportingController = "ProxyCri",
                            ReportingInstance = ServiceContext.Instance.ServiceConfiguration.NodeName
                        });

                    throw;
                }
                finally
                {
                    activity.Stop();
                }

                var end = DateTime.UtcNow;
                ServiceContext.Instance.TraceEvents.Trace(operationName: "Rehydrate", message: $"Rehydrate VN2 complete ({end - start})");
                ServiceContext.Instance.Kubernetes.EventsV1.CreateNamespacedEvent(
                    namespaceParameter: "default",
                    body: new Eventsv1Event
                    {
                        Action = "Rehydrate",
                        Metadata = new V1ObjectMeta
                        { Name = $"vn2-rehydrate-{DateTime.UtcNow.Ticks}" },
                        EventTime = DateTime.UtcNow,
                        Note = $"Rehydrate VN2 complete ({end - start})",
                        Reason = $"Rehydrate VN2 complete ({end - start})",
                        Regarding = new V1ObjectReference { Kind = "Node", Name = ServiceContext.Instance.ServiceConfiguration.NodeName },
                        Type = "Normal",
                        ReportingController = "ProxyCri",
                        ReportingInstance = ServiceContext.Instance.ServiceConfiguration.NodeName
                    });

                ServiceContext.Instance.TraceEvents.Trace(operationName: "InitClients", message: $"Done");
                var host = new WebHostBuilder()
                    .ConfigureServices(services =>
                    {
                    }).ConfigureLogging(logging =>
                    {
                        //  logging.AddConsole(); // Add console logging
                        // logging.AddDebug(); // Add debug logging
                    })
                    .UseStartup<RuntimeServiceStartup>()
                    .UseKestrel(options =>
                    {
                        options.ListenAnyIP(50051,
                            o =>
                            {
                                o.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http2;
                            });
                    });

                var server1 = host.Start();
                var host2 = new WebHostBuilder()
                    .ConfigureServices(services =>
                    {
                    }).ConfigureLogging(logging =>
                    {
                        //  logging.AddConsole(); // Add console logging
                        // logging.AddDebug(); // Add debug logging
                    })
                    .UseStartup<StreamServiceStartup>()
                    .UseKestrel(options =>
                    {
                        options.ListenAnyIP(50052,
                            o =>
                            {
                                o.Protocols = Microsoft.AspNetCore.Server.Kestrel.Core.HttpProtocols.Http1;
                            });
                    });

                var server2 = host2.Start();

                ServiceContext.Instance.ImageCacheManager.StartBackgroundWorkers(CancellationToken.None);
                ServiceContext.Instance.SandboxProvider.StartBackgroundWorkers(CancellationToken.None);

                Task.WhenAny(
                    server1.WaitForShutdownAsync(),
                    server2.WaitForShutdownAsync(),
                    Task.Run(() => ReSync(CancellationToken.None)),
                    ServiceContext.Instance.SandboxProvider.WaitForBackgroundWorkers(),
                    ServiceContext.Instance.ImageCacheManager.WaitForBackgroundWorkers())
                    .Wait();
            }
            catch (Exception ex)
            {
                try
                {
                    ServiceContext.Instance.TraceEvents.Error(operationName: "Main", message: ex.ToString());
                }
                catch { }

                throw;
            }
        }

        private static async Task ReSync(CancellationToken cancellationToken)
        {
            var activity = new Activity("Request");
            activity.AddTag(global::VirtualCriClient.Common.Constants.ActivityTags.CorrelationId, $"ReSync.{Guid.NewGuid()}");
            activity.AddTag(global::VirtualCriClient.Common.Constants.ActivityTags.ActivityId, Guid.NewGuid().ToString());
            activity.Start();
            try
            {
                ConcurrentDictionary<string, DateTime> state = new ConcurrentDictionary<string, DateTime>();
                while (!cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        var clients = ServiceContext.Instance.VirtualCriClientFactory.LoadAllSandboxClients(CancellationToken.None).Result;
                        var tasks = new List<Task<string>>();
                        foreach (var client in clients)
                        {
                            tasks.Add(ResyncClient(client, state, CancellationToken.None));
                        }

                        Task.WhenAll(tasks).Wait();
                        ServiceContext.Instance.TraceEvents.Trace($"ReSync", $"Total: '{tasks.Count}' Summary: '{Newtonsoft.Json.JsonConvert.SerializeObject(tasks.GroupBy(t => t.Result).ToDictionary(g => g.Key, g => g.Count()))}'");
                    }
                    catch (Exception ex)
                    {
                        ServiceContext.Instance.TraceEvents.Trace($"ReSync", ex.ToString());
                    }
                    finally
                    {
                        await Task.Delay(TimeSpan.FromMinutes(5));
                    }
                }
            }
            finally
            {
                activity.Dispose();
            }
        }

        private static async Task<string> TryInitClientAsync(IVirtualCriClient client, CancellationToken cancellationToken)
        {
            var activity = new Activity("Request");
            activity.AddTag(global::VirtualCriClient.Common.Constants.ActivityTags.ActivityId, Guid.NewGuid().ToString());
            activity.Start();

            try
            {
                using (var timedCts = new CancellationTokenSource(TimeSpan.FromSeconds(60)))
                {
                    using (var cts = CancellationTokenSource.CreateLinkedTokenSource(timedCts.Token, cancellationToken))
                    {
                        while (true)
                        {
                            if (cts.Token.IsCancellationRequested)
                            {
                                return "Error";
                            }

                            try
                            {
                                ServiceContext.Instance.TraceEvents.Trace(operationName: "Rehydrate.InitClient", message: $"{client.Id}");

                                var podSandbox = await client.ListPodSandbox(new Runtime.V1.ListPodSandboxRequest(), cts.Token);
                                var sandbox = podSandbox.Items.FirstOrDefault();
                                if (sandbox == null)
                                {
                                    ServiceContext.Instance.TraceEvents.Trace(operationName: "Rehydrate.InitClient", message: $"{client.Id} - No sandbox found => Remove");

                                    await client.RemovePodSandbox(new Runtime.V1.RemovePodSandboxRequest { }, cts.Token);
                                    return "NotFound";
                                }

                                var sandboxId = SandboxId.Create(
                                    uid: sandbox.Metadata.Uid,
                                    attempt: sandbox.Metadata.Attempt.ToString(),
                                    remoteSandboxId: sandbox.Id);

                                ServiceContext.Instance.TraceEvents.Trace(operationName: "Rehydrate.InitClient", message: $"{client.Id} - Sandbox Found '{sandboxId}' => Track");

                                ServiceContext.Instance.PodTrackerProvider.TrackPod(sandboxId);
                                await ServiceContext.Instance.PodTrackerProvider.RefreshAsync(sandboxId, cancellationToken);
                                return "Done";
                            }
                            catch (TaskCanceledException)
                            {
                                if (cts.Token.IsCancellationRequested)
                                {
                                    return "Error";
                                }
                            }
                            catch (Exception ex)
                            {
                                ServiceContext.Instance.TraceEvents.Trace(operationName: "Rehydrate.InitClient", message: $"{client.Id} - {ex}");
                                return "Error";
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ServiceContext.Instance.TraceEvents.Trace(operationName: "Rehydrate.InitClient", message: $"{client.Id} -  Failed - {ex}");
                return "Error";
            }
            finally
            {
                activity.Dispose();
            }
        }

        private static async Task<string> ResyncClient(IVirtualCriClient client, ConcurrentDictionary<string, DateTime> state, CancellationToken cancellationToken)
        {
            var activity = new Activity("Request");
            activity.AddTag(global::VirtualCriClient.Common.Constants.ActivityTags.ActivityId, Guid.NewGuid().ToString());
            activity.Start();

            try
            {
                ServiceContext.Instance.TraceEvents.Trace(operationName: "Resync.ResyncClient", message: $"{client.Id}");

                var podSandbox = await client.ListPodSandbox(new Runtime.V1.ListPodSandboxRequest(), cancellationToken);
                var sandbox = podSandbox.Items.FirstOrDefault();
                if (sandbox == null)
                {

                    var orphanedSince = state.GetOrAdd(client.Id, (k) => DateTime.UtcNow);
                    var orphanedDuration = DateTime.UtcNow - orphanedSince;
                    ServiceContext.Instance.TraceEvents.Trace(operationName: "Resync.ResyncClient", message: $"{client.Id} - No sandbox found since '{orphanedSince}', duration '{orphanedDuration}'");

                    if (orphanedSince.AddMinutes(15) < DateTime.UtcNow)
                    {
                        ServiceContext.Instance.TraceEvents.Trace(operationName: "Resync.ResyncClient", message: $"{client.Id} - Orphaned threshold hit '{orphanedDuration}' => Remove");

                        await client.RemovePodSandbox(new Runtime.V1.RemovePodSandboxRequest { }, cancellationToken);
                        return "Orphaned";
                    }
                    else
                    {
                        return "NoSandbox";
                    }
                }

                state.TryRemove(client.Id, out _);

                var sandboxId = SandboxId.Create(
                    uid: sandbox.Metadata.Uid,
                    attempt: sandbox.Metadata.Attempt.ToString(),
                    remoteSandboxId: sandbox.Id);

                ServiceContext.Instance.TraceEvents.Trace(operationName: "Resync.ResyncClient", message: $"{client.Id} - Sandbox Found '{sandboxId}' => Track");

                ServiceContext.Instance.PodTrackerProvider.TrackPod(sandboxId);
                await ServiceContext.Instance.PodTrackerProvider.RefreshAsync(sandboxId, cancellationToken);
                return "Running";
            }
            catch (Exception ex)
            {
                ServiceContext.Instance.TraceEvents.Trace(operationName: "Resync.ResyncClient", message: $"{client.Id} - {ex}");
                return "Error";
            }
            finally
            {
                activity.Dispose();
            }
        }
    }
}
