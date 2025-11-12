// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri
{
    internal static class Constants
    {
        public static class ActivityTags
        {
            public const string CorrelationId = "correlationid";
            public const string ActivityId = "activityid";
        }

        public static class Headers
        {
            public const string CorrelationId = "x-ms-aci-correlationid";
        }

        public static class Annotations
        {
            /// <summary>
            /// If image pulled by same credential in last x minutes, use it from the cache
            /// </summary>
            public const string SkipRecentPulledImages = "microsoft.containerinstance.virtualnode.skiprecentpulledimages";

            /// <summary>
            /// If image pulled by same pod before, reuse it from cache
            /// </summary>
            public const string SkipPulledImages = "microsoft.containerinstance.virtualnode.skippulledimages";

            /// <summary>
            /// If set the agent will try to resolve the manifest to find the appropriate image (from a multi-architecture) image, that matches the sandbox OS/Arch
            /// </summary>
            public const string ResolveImage = "microsoft.containerinstance.virtualnode.resolveimage";
        }
    }
}
