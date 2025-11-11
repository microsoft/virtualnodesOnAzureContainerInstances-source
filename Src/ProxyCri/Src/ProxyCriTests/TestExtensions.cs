// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Tests.Grpc.Services
{
    using global::Grpc.Core;
    using Moq;

    public static class TestExtensions
    {
        public static ServerCallContext CreateServerCallContext(this object src)
        {
            return new Mock<ServerCallContext>(MockBehavior.Loose).Object;
        }
    }
}
