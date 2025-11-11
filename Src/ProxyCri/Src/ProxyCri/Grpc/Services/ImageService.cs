// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Grpc.Services
{
    using global::Grpc.Core;
    using ProxyCri.Extensions;
    using ProxyCri.ImageResolver.Model;
    using ProxyCri.Model;
    using Runtime.V1;
    using ProxyCri.Utility;

    public class ImageService : Runtime.V1.ImageService.ImageServiceBase
    {
        public override async Task<PullImageResponse> PullImage(PullImageRequest request, ServerCallContext context)
        {
            if (ServiceContext.Instance.ImageCacheManager.IsImageCacheResource(request.SandboxConfig))
            {
                return await ServiceContext.Instance.ImageCacheManager.PullImage(request);
            }

            LogRequest(request);

            var hostResolveImage = false;
            if (ServiceContext.Instance.ServiceConfiguration.HostResolveImageEnabled
                || ServiceContext.Instance.ServiceConfiguration.ACRTrsutedAccessEnabled)
            {
                hostResolveImage = true;
                request.SandboxConfig.Annotations[ProxyCri.Constants.Annotations.ResolveImage] = "true";
            }

            request.SandboxConfig.Annotations[ProxyCri.Constants.Annotations.SkipRecentPulledImages] = ServiceContext.Instance.ServiceConfiguration.SkipRecentPulledImagesEnabled.ToString();

            if (!hostResolveImage)
            {
                try
                {
                    var image = await ServiceContext.Instance.ImageResolver.ResolveManifestAsync(
                        image: ImageNameInfo.Parse(request.Image.Image),
                        registryCredentials: new ImageResolver.RegistryCredentials { Username = request.Auth?.Username, Password = request.Auth?.Password },
                        platform: new ImageResolver.Model.OCI.Platform { Os = "linux", Architecture = "amd64" });
                    var resolvedImage = image.ToString();

                    ServiceContext.Instance.TraceEvents.Trace(operationName: "PullImage.ResolveImage", message: $"OriginalImage: '{request.Image.Image}', ResolvedImage: '{resolvedImage}'");
                   
                    request.SandboxConfig.Annotations[ProxyCri.Constants.Annotations.ResolveImage] = "false";
                    request.Image.Image = resolvedImage;
                }
                catch (Exception ex)
                {
                    ServiceContext.Instance.TraceEvents.Trace(operationName: "PullImage.ResolveImage", message: $"Error resolving image. Fallback to original image {ex}");
                }
            }

            var sandboxId = SandboxId.Create(
                uid: request.SandboxConfig.Metadata.Uid,
                attempt: request.SandboxConfig.Metadata.Attempt.ToString(),
                remoteSandboxId: "unknown");
            var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(sandboxId.ContainerGroupId);
            try
            {
                var result = await client.PullImage(request, context.CancellationToken);
                return new PullImageResponse
                {
                    ImageRef = result.ImageRef
                };
            }
            catch (RpcException ex)
            {
                throw ExceptionHelper.LogAndUnwrapGrpcException(ex);
            }
        }

        private static void LogRequest(PullImageRequest request)
        {
            var sanitizedRequest = request.Clone();
            if (sanitizedRequest.Auth != null)
            {
                var sanitizedAuth = new AuthConfig
                {
                    Username = sanitizedRequest.Auth.Username
                };

                if (!string.IsNullOrWhiteSpace(sanitizedRequest.Auth.Password))
                {
                    sanitizedAuth.Password = "<SANITIZED>";
                }

                if (!string.IsNullOrWhiteSpace(sanitizedRequest.Auth.Auth))
                {
                    sanitizedAuth.Auth = "<SANITIZED>";
                }

                sanitizedRequest.Auth = sanitizedAuth;
            }

            ServiceContext.Instance.TraceEvents.Trace(operationName: "PullImage", message: sanitizedRequest.ToString());
        }

        public override async Task<ListImagesResponse> ListImages(ListImagesRequest request, ServerCallContext context)
        {
            return new ListImagesResponse();
        }

        public override async Task<ImageStatusResponse> ImageStatus(ImageStatusRequest request, ServerCallContext context)
        {
            return new ImageStatusResponse();
        }

        public override async Task<RemoveImageResponse> RemoveImage(RemoveImageRequest request, ServerCallContext context)
        {
            return new RemoveImageResponse();
        }

        public override async Task<ImageFsInfoResponse> ImageFsInfo(ImageFsInfoRequest request, ServerCallContext context)
        {
            var result = new ImageFsInfoResponse();
            result.ImageFilesystems.Add(new FilesystemUsage
            {
                FsId = new FilesystemIdentifier
                {
                    Mountpoint = "/var/lib/kubelet"
                },
                Timestamp = DateTime.UtcNow.ToNanoSecondEpoch(),
                UsedBytes = new UInt64Value
                {
                    Value = 1
                },
                InodesUsed = new UInt64Value
                {
                    Value = 1
                }
            });

            return result;
        }
    }
}
