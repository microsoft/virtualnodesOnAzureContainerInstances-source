// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Grpc.Services
{
    using global::Grpc.Core;
    using Runtime.V1;

    class MockImageService : Runtime.V1.ImageService.ImageServiceBase
    {
        public override async Task<PullImageResponse> PullImage(PullImageRequest request, ServerCallContext context)
        {
            var sanitizedRequest = request.Clone();
            if (sanitizedRequest.Auth != null)
            {
                if (!string.IsNullOrWhiteSpace(sanitizedRequest.Auth.Password))
                {
                    ServiceContext.Instance.TraceEvents.Trace(operationName: "PullImage", message: sanitizedRequest.ToString());
                }
            }

            return new PullImageResponse
            {
                ImageRef = request.Image.Image
            };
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
            return new ImageFsInfoResponse
            {
            };
        }
    }
}
