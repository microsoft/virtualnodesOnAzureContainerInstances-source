// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.Common
{
    public static class Constants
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
    }
}
