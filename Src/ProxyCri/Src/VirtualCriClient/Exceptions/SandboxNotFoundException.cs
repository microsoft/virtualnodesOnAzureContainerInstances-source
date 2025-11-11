// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.Exceptions
{
    public class SandboxNotFoundException : Exception
    {
        public SandboxNotFoundException(string id) : base(id) { }
    }
}
