// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.Grpc.Interceptors
{
    using global::Grpc.Core;
    using global::Grpc.Core.Interceptors;
    using global::VirtualCriClient.Common;
    using System;
    using System.Diagnostics;
    using System.Linq;
    using System.Threading.Tasks;

    public class ClientTraceInterceptor : Interceptor
    {
        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(TRequest request, ClientInterceptorContext<TRequest, TResponse> context, AsyncUnaryCallContinuation<TRequest, TResponse> continuation)
        {
            context = SetCorrelationId(context);

            var start = DateTime.UtcNow;

            TraceEvents.Instance.OutgoingGRPCRequestStarted(context.Method.FullName);

            var call = continuation(request, context);

            return new AsyncUnaryCall<TResponse>(
                HandleResponse(context.Method.FullName, start, call.ResponseAsync),
                call.ResponseHeadersAsync,
                call.GetStatus,
                call.GetTrailers,
                call.Dispose);
        }

        public override TResponse BlockingUnaryCall<TRequest, TResponse>(TRequest request, ClientInterceptorContext<TRequest, TResponse> context, BlockingUnaryCallContinuation<TRequest, TResponse> continuation)
        {
            context = SetCorrelationId(context);

            var start = DateTime.UtcNow;

            TraceEvents.Instance.OutgoingGRPCRequestStarted(context.Method.FullName);

            try
            {
                var result = continuation(request, context);
                TraceEvents.Instance.OutgoingGRPCRequestSucceeded(method: context.Method.FullName, duration: DateTime.UtcNow - start);
                return result;
            }
            catch (Exception ex)
            {
                TraceEvents.Instance.OutgoingGRPCRequestException(method: context.Method.FullName, duration: DateTime.UtcNow - start, exception: ex);
                throw;
            }
        }

        public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(TRequest request, ClientInterceptorContext<TRequest, TResponse> context, AsyncServerStreamingCallContinuation<TRequest, TResponse> continuation)
        {
            context = SetCorrelationId(context);

            var start = DateTime.UtcNow;

            TraceEvents.Instance.OutgoingGRPCRequestStarted(context.Method.FullName);

            return continuation(request, context);
        }

        private async Task<TResponse> HandleResponse<TResponse>(string method, DateTime start, Task<TResponse> inner)
        {
            try
            {
                var result = await inner;
                TraceEvents.Instance.OutgoingGRPCRequestSucceeded(method: method, duration: DateTime.UtcNow - start);
                return result;
            }
            catch (Exception ex)
            {
                TraceEvents.Instance.OutgoingGRPCRequestException(method: method, duration: DateTime.UtcNow - start, exception: ex);
                throw;
            }
        }

        private static ClientInterceptorContext<TRequest, TResponse> SetCorrelationId<TRequest, TResponse>(ClientInterceptorContext<TRequest, TResponse> context)
            where TRequest : class
            where TResponse : class
        {
            var correlationId = Activity.Current?.GetTagItem(key: Constants.ActivityTags.CorrelationId)?.ToString();

            var headers = context.Options.Headers ?? new Metadata();

            foreach (var item in headers.ToArray())
            {
                if (item.Key.Equals(Constants.Headers.CorrelationId, StringComparison.InvariantCultureIgnoreCase))
                {
                    headers.Remove(item);
                }
            }

            headers.Add(Constants.Headers.CorrelationId, correlationId ?? string.Empty);

            var newOptions = context.Options.WithHeaders(headers);
            return new ClientInterceptorContext<TRequest, TResponse>(
                method: context.Method,
                host: context.Host,
                options: newOptions);
        }
    }
}
