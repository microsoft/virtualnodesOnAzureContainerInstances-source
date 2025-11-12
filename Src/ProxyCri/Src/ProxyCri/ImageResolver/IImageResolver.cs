// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using ProxyCri.ImageResolver.Model;
using ProxyCri.ImageResolver.Model.OCI;

namespace ProxyCri.ImageResolver
{
    public interface IImageResolver
    {
        Task<ImageNameInfo> ResolveManifestAsync(ImageNameInfo image, RegistryCredentials registryCredentials, Platform platform);
    }
}
