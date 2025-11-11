// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.ImageCaching
{
    using ProxyCri.ImageResolver.Model;
    using Runtime.V1;
    using System.Diagnostics;
    using System.Threading;
    using VirtualCriClient;
    using VirtualCriClient.Common.Extensions;
    using VirtualCriClient.Exceptions;

    class ImageCacheManagerJob
    {
        private readonly string id = Guid.NewGuid().ToString();
        private IVirtualCriClient client;
        private readonly CancellationTokenSource cancellationTokenSource = new CancellationTokenSource();
        private static SemaphoreSlim maxParallelPulls = new SemaphoreSlim(50);


        public ImageCacheManagerJob(IVirtualCriClient virtualCriClient)
        {
            client = virtualCriClient;
        }

        private Task task;

        public void Start()
        {
            lock (this)
            {
                if (task != null)
                {
                    return;
                }

                task = RunAsync(cancellationTokenSource.Token);
            }
        }

        public void Stop()
        {
            lock (this)
            {
                Cancel();
                if (task != null)
                {

                    try
                    {
                        task.Wait();
                    }
                    catch { }
                }
            }
        }

        public bool IsStopped =>  task == null || task.IsCompleted;

        public bool IsReady { get; private set; }

        public bool IsUpToDate { get; private set; }

        private void Cancel()
        {
            lock (this)
            {
                try
                {
                    cancellationTokenSource.Cancel();
                }
                catch { }
            }
        }

        public async Task RunAsync(CancellationToken cancellationToken)
        {
            var activity = new Activity("Request");
            activity.AddTag(global::VirtualCriClient.Common.Constants.ActivityTags.CorrelationId, $"ImageCacheManager.{id}#{client.Id}");
            activity.AddTag(global::VirtualCriClient.Common.Constants.ActivityTags.ActivityId, Guid.NewGuid().ToString());
            activity.Start();
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    try
                    {
                        await RefreshAsync(cancellationToken);
                    }
                    catch (SandboxNotFoundException)
                    {
                        ServiceContext.Instance.TraceEvents.Error(operationName: "PodTracker.RunAsync", message: "Sandbox not found => Stop tracker");
                        Cancel();
                        return;
                    }
                    catch (Exception ex)
                    {
                        ServiceContext.Instance.TraceEvents.Error(operationName: "PodTracker.RunAsync", message: ex.ToString());
                    }
                    finally
                    {
                        if (!cancellationToken.IsCancellationRequested)
                        {
                            try
                            {
                                await Task.Delay(TimeSpan.FromMinutes(1), cancellationToken)
                                    .ConfigureAwait(continueOnCapturedContext: false);
                            }
                            catch (TaskCanceledException) { }
                        }
                    }
                }
            }
            finally
            {
                activity.Dispose();
            }
        }

        private async Task RefreshAsync(CancellationToken cancellationToken)
        {
            var activity = new Activity("Request");
            activity.AddTag(global::VirtualCriClient.Common.Constants.ActivityTags.ActivityId, Guid.NewGuid().ToString());
            var operationNamePrefix = $"ProcessSandbox.{client.Id}";
            try
            {
                activity.Start();
                var containers = await client.ListContainers(new ListContainersRequest(), cancellationToken)
                    .ConfigureAwait(continueOnCapturedContext: false);
                this.IsReady = true;
                var allCached = true;
                foreach (var image in ServiceContext.Instance.ImageCacheManager.CachedImages.Shuffle())
                {
                    var containerName = NormalizationUtility.NormalizeStringCaseInsensitive(image.Image.Image, removeSymbols: true, maxLength: 64);
                    var imageInfo = ImageNameInfo.Parse(image.Image.Image);
                    if (!string.IsNullOrWhiteSpace(imageInfo.Digest))
                    {
                        containerName = NormalizationUtility.NormalizeStringCaseInsensitive(imageInfo.Digest, removeSymbols: true, maxLength: 64);
                        ServiceContext.Instance.TraceEvents.Trace(operationName: operationNamePrefix, message: $"Image '{image.Image.Image}' look by digest '{imageInfo.Digest}' containerName: '{containerName}'");
                    }

                    if (containers.Containers.Any(c => c.Metadata.Name.EqualsInsensitively(containerName)))
                    {
                        ServiceContext.Instance.TraceEvents.Trace(operationName: operationNamePrefix, message: $"Image found '{image.Image.Image}' '{containerName}'");
                        continue;
                    }

                    allCached = false;

                    ServiceContext.Instance.TraceEvents.Trace(operationName: operationNamePrefix, message: $"Pull Image: '{image.Image.Image}' '{containerName}'");
                    var waitForLock = DateTime.UtcNow;
                    await maxParallelPulls.WaitAsync(cancellationToken);
                    try
                    {
                        ServiceContext.Instance.TraceEvents.Trace(operationName: operationNamePrefix, message: $"Pull Image: '{image.Image.Image}' '{containerName}' - Start waitForLock:{DateTime.UtcNow - waitForLock}");

                        var imagePullResult = await client.PullImage(image, cancellationToken)
                              .ConfigureAwait(continueOnCapturedContext: false);

                        await client.CreateContainer(new CreateContainerRequest
                        {
                            SandboxConfig = image.SandboxConfig,
                            Config = new ContainerConfig
                            {
                                Metadata = new ContainerMetadata
                                {
                                    Name = containerName
                                },
                                Image = new ImageSpec
                                {
                                    Image = imagePullResult.ImageRef
                                }
                            }
                        }, cancellationToken);
                    }
                    finally
                    {
                        maxParallelPulls.Release();
                    }

                    ServiceContext.Instance.TraceEvents.Trace(operationName: operationNamePrefix, message: $"ContainerCreated '{containerName}'");

                    containers = await client.ListContainers(new ListContainersRequest(), cancellationToken)
                    .ConfigureAwait(continueOnCapturedContext: false);
                }

                this.IsUpToDate = allCached;
            }
            catch (SandboxNotFoundException)
            {
                this.IsReady = false;
                throw;
            }
            catch (Exception ex)
            {
                ServiceContext.Instance.TraceEvents.Error(operationName: operationNamePrefix, message: ex.ToString());
            }
            finally
            {
                activity.Stop();
            }
        }

        public override string ToString()
        {
            return $"Id: '{this.client.Id}', IsUpToDate: '{this.IsUpToDate}'";
        }
    }
}
