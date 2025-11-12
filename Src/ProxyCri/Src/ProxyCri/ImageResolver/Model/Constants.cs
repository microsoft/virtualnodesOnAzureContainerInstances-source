// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.ImageResolver.Model
{
    class Constants
    {
        public class MediaTypes
        {
            /// <summary>
            /// The media type for manifest V2.
            /// </summary>
            public const string ManifestV2MediaType = "application/vnd.docker.distribution.manifest.v2+json";

            /// <summary>
            /// The media type for manifest V1.
            /// </summary>
            public const string ManifestV1MediaType = "application/vnd.docker.distribution.manifest.v1+json";

            /// <summary>
            /// The media type for manifest OCI V1.
            /// </summary>
            public const string ManifestOciV1MediaType = "application/vnd.oci.image.manifest.v1+json";

            /// <summary>
            /// The media type for manifest OCI index V1.
            /// </summary>
            public const string ManifestOciIndexMediaType = "application/vnd.oci.image.index.v1+json";

            /// <summary>
            /// The media type for manifest list.
            /// </summary>
            public const string ManifestListMediaType = "application/vnd.docker.distribution.manifest.list.v2+json";
        }
    }
}
