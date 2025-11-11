// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.CsiUnwrapper
{
    class UnknwonCsiDriverException : Exception
    {
        public UnknwonCsiDriverException(string driver) : base($"UnknwonCsiDriverException. Driver: '{driver}'")
        {
        }
    }
}
