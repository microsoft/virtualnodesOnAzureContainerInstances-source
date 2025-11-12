// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Grpc.Interceptors
{
    using global::Grpc.Core;
    using global::Grpc.Core.Interceptors;
    using System;
    using System.Threading.Tasks;

    public class TraceInterceptor : Interceptor
    {
        public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(TRequest request, ServerCallContext context, UnaryServerMethod<TRequest, TResponse> continuation)
        {
            return await TraceCall(context, () => base.UnaryServerHandler(request, context, continuation))
                .ConfigureAwait(continueOnCapturedContext: false);
        }

        public override async Task ServerStreamingServerHandler<TRequest, TResponse>(TRequest request, IServerStreamWriter<TResponse> responseStream, ServerCallContext context, ServerStreamingServerMethod<TRequest, TResponse> continuation)
        {
            await TraceCall(context, () => base.ServerStreamingServerHandler(request, responseStream, context, continuation))
                .ConfigureAwait(continueOnCapturedContext: false);
        }

        public override async Task<TResponse> ClientStreamingServerHandler<TRequest, TResponse>(IAsyncStreamReader<TRequest> requestStream, ServerCallContext context, ClientStreamingServerMethod<TRequest, TResponse> continuation)
        {
            return await TraceCall(context, () => base.ClientStreamingServerHandler(requestStream, context, continuation))
                .ConfigureAwait(continueOnCapturedContext: false);
        }

        public override async Task DuplexStreamingServerHandler<TRequest, TResponse>(IAsyncStreamReader<TRequest> requestStream, IServerStreamWriter<TResponse> responseStream, ServerCallContext context, DuplexStreamingServerMethod<TRequest, TResponse> continuation)
        {
            await TraceCall(context, () => base.DuplexStreamingServerHandler(requestStream, responseStream, context, continuation))
                .ConfigureAwait(continueOnCapturedContext: false);
        }

        private async Task<TResponse> TraceCall<TResponse>(ServerCallContext context, Func<Task<TResponse>> method)
        {
            var start = DateTime.UtcNow;

            try
            {
                ServiceContext.Instance.TraceEvents.IncomingGRPCRequestStarted(context.Method);

                var result = await method().ConfigureAwait(continueOnCapturedContext: false);

                if (context.Status.StatusCode == StatusCode.OK)
                {
                    ServiceContext.Instance.TraceEvents.IncomingGRPCRequestSucceeded(method: context.Method, duration: DateTime.UtcNow - start);
                }
                else
                {
                    ServiceContext.Instance.TraceEvents.IncomingGRPCRequestFailed(method: context.Method, duration: DateTime.UtcNow - start, status: context.Status);
                }

                return result;

            }
            catch (RpcException ex)
            {
                ServiceContext.Instance.TraceEvents.IncomingGRPCRequestFailed(method: context.Method, duration: DateTime.UtcNow - start, status: ex.Status);
                throw;
            }
            catch (Exception ex)
            {
                ServiceContext.Instance.TraceEvents.IncomingGRPCRequestException(method: context.Method, duration: DateTime.UtcNow - start, exception: ex);
                throw;
            }
        }

        private async Task TraceCall(ServerCallContext context, Func<Task> method)
        {
            var start = DateTime.UtcNow;

            try
            {
                ServiceContext.Instance.TraceEvents.IncomingGRPCRequestStarted(context.Method);

                await method().ConfigureAwait(continueOnCapturedContext: false);

                if (context.Status.StatusCode == StatusCode.OK)
                {
                    ServiceContext.Instance.TraceEvents.IncomingGRPCRequestSucceeded(method: context.Method, duration: DateTime.UtcNow - start);
                }
                else
                {
                    ServiceContext.Instance.TraceEvents.IncomingGRPCRequestFailed(method: context.Method, duration: DateTime.UtcNow - start, status: context.Status);
                }

                return;

            }
            catch (RpcException ex)
            {
                ServiceContext.Instance.TraceEvents.IncomingGRPCRequestFailed(method: context.Method, duration: DateTime.UtcNow - start, status: ex.Status);
                throw;
            }
            catch (Exception ex)
            {
                ServiceContext.Instance.TraceEvents.IncomingGRPCRequestException(method: context.Method, duration: DateTime.UtcNow - start, exception: ex);
                throw;
            }
        }
    }
}
