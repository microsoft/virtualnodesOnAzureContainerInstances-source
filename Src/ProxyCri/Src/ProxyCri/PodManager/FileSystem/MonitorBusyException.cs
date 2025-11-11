// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.PodManager.FileSystem
{
    class MonitorBusyException : Exception
    {
        public MonitorBusyException(string message) : base($"Monitor is busy. {message}") { }
    }
}
