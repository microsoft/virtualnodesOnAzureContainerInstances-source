// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Extensions
{
    public static class LongExtensions
    {
        public static DateTime EpochToDateTime(this long epoch)
        {
            return new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddMilliseconds(epoch / 1000000);
        }
    }
}
