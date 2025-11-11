// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using Grpc.Core;
using System.Runtime.CompilerServices;

namespace ProxyCri.Utility
{
    public static class ExceptionHelper
    {
        public static Exception LogAndUnwrapGrpcException(RpcException ex, [CallerMemberName] string operationName = "")
        {
            var errorDetail = ex.Status.Detail ?? "<no error details available>";
            ServiceContext.Instance.TraceEvents.Trace(operationName: $"{operationName}.Failed", message: $"Error occurred: {errorDetail}");
            return new Exception($"{operationName} error occurred: {errorDetail}");
        }
    }
}
