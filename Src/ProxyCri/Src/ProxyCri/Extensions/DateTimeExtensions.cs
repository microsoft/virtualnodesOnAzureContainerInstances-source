// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Extensions
{
    public static class DateTimeExtensions
    {
        public static long ToNanoSecondEpoch(this DateTime dateTime)
        {
            return (long)(dateTime - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds * 1000000;
        }
    }
}
