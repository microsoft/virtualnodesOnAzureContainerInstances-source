// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using ProxyCri.ImageResolver.Model;
using ProxyCri.ImageResolver.Model.OCI;
using System.Collections.Concurrent;

namespace ProxyCri.ImageResolver
{
    public class CachedImageResolver : IImageResolver
    {
        private ImageResolver inner = new ImageResolver();
        private ConcurrentDictionary<string, CacheEntry> cache = new ConcurrentDictionary<string, CacheEntry>(StringComparer.InvariantCultureIgnoreCase);

        class CacheEntry
        {
            public DateTime ExpiresAt { get; set; }
            public ImageNameInfo ImageNameInfo { get; set; }
        }
        
        public async Task<ImageNameInfo> ResolveManifestAsync(ImageNameInfo image, RegistryCredentials registryCredentials, Platform platform)
        {
            var record = cache.GetValueOrDefault(image.ToString());
            if (record != null && record.ExpiresAt.AddMinutes(3) > DateTime.UtcNow)
            {
                ServiceContext.Instance.TraceEvents.Trace("CachedImageResolver.CacheHit", $"OriginalImage: '{image.ToString()}', ResolvedImage: '{record.ImageNameInfo.ToString()}, ExpiresAt: '{record.ExpiresAt}'");
                return record.ImageNameInfo;
            }

            var imageInfo = await this.inner.ResolveManifestAsync(image, registryCredentials, platform);
            cache[image.ToString()] = new CacheEntry
            {
                ExpiresAt = DateTime.UtcNow,
                ImageNameInfo = imageInfo
            };

            ServiceContext.Instance.TraceEvents.Trace("CachedImageResolver.CacheMiss", $"OriginalImage: '{image.ToString()}', ResolvedImage: '{imageInfo.ToString()}");

            return imageInfo;
        }
    }
}
