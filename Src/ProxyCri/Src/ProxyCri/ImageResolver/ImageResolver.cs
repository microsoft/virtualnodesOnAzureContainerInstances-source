// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.ImageResolver
{
    using global::VirtualCriClient.Common.Extensions;
    using ProxyCri.ImageResolver.Model;
    using ProxyCri.ImageResolver.Model.OCI;
    using System;
    using System.Text;

    class ImageResolver : IImageResolver
    {
        private readonly string acceptedManifestHeaders = $"{Constants.MediaTypes.ManifestV1MediaType},{Constants.MediaTypes.ManifestV2MediaType},{Constants.MediaTypes.ManifestListMediaType},{Constants.MediaTypes.ManifestOciV1MediaType},{Constants.MediaTypes.ManifestOciIndexMediaType}";

        public async Task<ImageNameInfo> ResolveManifestAsync(ImageNameInfo image, RegistryCredentials registryCredentials, Platform platform)
        {
            var uri = $"https://{image.Endpoint}/v2/{image.Repo}/manifests/{image.Tag}";
            if (string.IsNullOrWhiteSpace(image.Tag))
            {
                uri = $"https://{image.Endpoint}/v2/{image.Repo}/manifests/{image.Digest}";
            }

            ServiceContext.Instance.TraceEvents.Trace("ImageResolver.ResolveManifestAsync", $"Endpoint: '{image.Endpoint}', Repo: '{image.Repo}', Digest: '{image.Digest}', Tag: '{image.Tag}', uri: '{uri}'");

            var result = await new RegistryServerClient()
                .CallRegistryServer(
            HttpMethod.Get,
                uri,
                new Dictionary<string, string> { { "accept", acceptedManifestHeaders } },
                null,
                registryCredentials);


            var manifestContent = await result.Content.ReadAsStringAsync();
            ServiceContext.Instance.TraceEvents.Trace("ImageResolver.ResolveManifestAsync", $"ContentType: '{result.Content.Headers.ContentType}' Content: '{manifestContent}");

            if (result.Content.Headers.ContentType.ToString().EqualsInsensitively(Constants.MediaTypes.ManifestListMediaType))
            {
                var manifestList = Newtonsoft.Json.JsonConvert.DeserializeObject<ImageManifestIndexV1>(await result.Content.ReadAsStringAsync());
                foreach (var manifest in manifestList.Manifests)
                {
                    if (manifest.Platform.Os.EqualsInsensitively(platform.Os)
                        && manifest.Platform.Architecture.EqualsInsensitively(platform.Architecture))
                    {
                        return new ImageNameInfo
                        {
                            Endpoint = image.Endpoint,
                            Repo = image.Repo,
                            Digest = manifest.Digest
                        };
                    }
                }
            }
            else if (result.Content.Headers.ContentType.ToString().EqualsInsensitively(Constants.MediaTypes.ManifestV2MediaType))
            {
                return new ImageNameInfo
                {
                    Endpoint = image.Endpoint,
                    Repo = image.Repo,
                    Digest = result.Headers.GetValues("Docker-Content-Digest").First()
                };
            }

            return image;
        }
    }
}
