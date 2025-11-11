// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Grpc.Interceptors
{
    using global::Grpc.Core;
    using global::Grpc.Core.Interceptors;
    using System;
    using System.Threading.Tasks;
    using VirtualCriClient.Exceptions;

    public class ExceptionInterceptor : Interceptor
    {
        public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(TRequest request, ServerCallContext context, UnaryServerMethod<TRequest, TResponse> continuation)
        {
            return await HandleExceptions(context, () => base.UnaryServerHandler(request, context, continuation))
                .ConfigureAwait(continueOnCapturedContext: false);
        }

        public override async Task ServerStreamingServerHandler<TRequest, TResponse>(TRequest request, IServerStreamWriter<TResponse> responseStream, ServerCallContext context, ServerStreamingServerMethod<TRequest, TResponse> continuation)
        {
            await HandleExceptions(context, () => base.ServerStreamingServerHandler(request, responseStream, context, continuation))
                .ConfigureAwait(continueOnCapturedContext: false);
        }

        public override async Task<TResponse> ClientStreamingServerHandler<TRequest, TResponse>(IAsyncStreamReader<TRequest> requestStream, ServerCallContext context, ClientStreamingServerMethod<TRequest, TResponse> continuation)
        {
            return await HandleExceptions(context, () => base.ClientStreamingServerHandler(requestStream, context, continuation))
                .ConfigureAwait(continueOnCapturedContext: false);
        }

        public override async Task DuplexStreamingServerHandler<TRequest, TResponse>(IAsyncStreamReader<TRequest> requestStream, IServerStreamWriter<TResponse> responseStream, ServerCallContext context, DuplexStreamingServerMethod<TRequest, TResponse> continuation)
        {
            await HandleExceptions(context, () => base.DuplexStreamingServerHandler(requestStream, responseStream, context, continuation))
                .ConfigureAwait(continueOnCapturedContext: false);
        }

        private async Task<TResponse> HandleExceptions<TResponse>(ServerCallContext context, Func<Task<TResponse>> method)
        {
            try
            {

                return await method().ConfigureAwait(continueOnCapturedContext: false);

            }
            catch (KeyNotFoundException ex)
            {
                throw new RpcException(new Status(StatusCode.NotFound, $"{ex.Message}"));
            }
            catch (SandboxNotFoundException ex)
            {
                throw new RpcException(new Status(StatusCode.NotFound, $"Sandbox not found - {ex.Message}"));
            }
            catch (ValidationException ex)
            {
                throw new RpcException(new Status(StatusCode.InvalidArgument, ex.Message));
            }
            catch (Exception ex)
            {
                throw new RpcException(new Status(StatusCode.Internal, ex.Message));
            }
        }

        private async Task HandleExceptions(ServerCallContext context, Func<Task> method)
        {
            try
            {

                await method().ConfigureAwait(continueOnCapturedContext: false);

            }
            catch (KeyNotFoundException ex)
            {
                throw new RpcException(new Status(StatusCode.NotFound, $"{ex.Message}"));
            }
            catch (SandboxNotFoundException ex)
            {
                throw new RpcException(new Status(StatusCode.NotFound, $"Sandbox not found - {ex.Message}"));
            }
            catch (ValidationException ex)
            {
                throw new RpcException(new Status(StatusCode.InvalidArgument, ex.Message));
            }
            catch (Exception ex)
            {
                throw new RpcException(new Status(StatusCode.Internal, ex.Message));
            }
        }
    }
}
