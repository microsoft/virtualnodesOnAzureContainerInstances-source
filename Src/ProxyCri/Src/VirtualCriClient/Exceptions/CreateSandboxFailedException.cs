// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.Exceptions
{
    public class CreateSandboxFailedException : Exception
    {
        public CreateSandboxFailedException(string id) : base(id) { }
    }
}
