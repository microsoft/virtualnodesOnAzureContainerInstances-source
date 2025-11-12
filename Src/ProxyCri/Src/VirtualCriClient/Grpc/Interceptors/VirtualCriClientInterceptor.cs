// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.Grpc.Interceptors
{
    using global::Grpc.Core;
    using global::Grpc.Core.Interceptors;
    using global::VirtualCriClient.Common;
    using global::VirtualCriClient.Common.Extensions;
    using global::VirtualCriClient.Exceptions;
    using System.Diagnostics;
    using System.Threading;

    public class VirtualCriClientInterceptor : Interceptor
    {
        private readonly ISandboxContext sandboxContext;

        public VirtualCriClientInterceptor(ISandboxContext sandboxContext)
        {
            this.sandboxContext = sandboxContext;
        }

        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(TRequest request, ClientInterceptorContext<TRequest, TResponse> context, AsyncUnaryCallContinuation<TRequest, TResponse> continuation)
        {
            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(context.Options.CancellationToken, sandboxContext.CancellationTokenSource.Token))
            {
                var headers = context.Options.Headers ?? new Metadata();
                headers.Add("authorization", sandboxContext.Token);
                var correlationId = Activity.Current?.GetTagItem(Constants.ActivityTags.CorrelationId)?.ToString();
                if (!string.IsNullOrWhiteSpace(correlationId))
                {
                    headers.Add(Constants.Headers.CorrelationId, correlationId.ToString());
                }

                var newOptions = context.Options
                    .WithHeaders(headers)
                    .WithCancellationToken(cts.Token);

                context = new ClientInterceptorContext<TRequest, TResponse>(
                    method: context.Method,
                    host: context.Host,
                    options: newOptions);
                var call = continuation(request, context);

                return new AsyncUnaryCall<TResponse>(
                    HandleResponse(call.ResponseAsync, context.Options.CancellationToken),
                    call.ResponseHeadersAsync,
                    call.GetStatus,
                    call.GetTrailers,
                    call.Dispose);
            }
        }

        public override TResponse BlockingUnaryCall<TRequest, TResponse>(TRequest request, ClientInterceptorContext<TRequest, TResponse> context, BlockingUnaryCallContinuation<TRequest, TResponse> continuation)
        {
            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(context.Options.CancellationToken, sandboxContext.CancellationTokenSource.Token))
            {

                try
                {
                    var headers = context.Options.Headers ?? new Metadata();
                    headers.Add("authorization", sandboxContext.Token);
                    var correlationId = Activity.Current?.GetTagItem(Constants.ActivityTags.CorrelationId)?.ToString();
                    if (!string.IsNullOrWhiteSpace(correlationId))
                    {
                        headers.Add(Constants.Headers.CorrelationId, correlationId.ToString());
                    }

                    var newOptions = context.Options
                        .WithHeaders(headers)
                        .WithCancellationToken(cts.Token);
                    context = new ClientInterceptorContext<TRequest, TResponse>(
                        method: context.Method,
                        host: context.Host,
                        options: newOptions);
                    return continuation(request, context);
                }
                catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
                {
                    if (ex.Status.Detail.CoalesceString().Contains("Pod not found", StringComparison.InvariantCultureIgnoreCase))
                    {
                        TraceEvents.Instance.Trace(operationName: "VirtualCriClientInterceptor.NotFound", message: ex.Message);
                        sandboxContext.Invalidate(cts.Token).GetAwaiter().GetResult();

                        throw new SandboxNotFoundException(string.Empty);
                    }

                    throw;
                }
                catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
                {
                    TraceEvents.Instance.Trace(operationName: "VirtualCriClientInterceptor.PermissionDenied", message: ex.Message);
                    sandboxContext.Invalidate(context.Options.CancellationToken).GetAwaiter().GetResult();

                    if (ex.Status.Detail.CoalesceString().Contains("Authenticated replica not found", StringComparison.InvariantCultureIgnoreCase))
                    {
                        throw new SandboxNotFoundException(string.Empty);
                    }

                    throw;
                }
            }
        }

        public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(TRequest request, ClientInterceptorContext<TRequest, TResponse> context, AsyncServerStreamingCallContinuation<TRequest, TResponse> continuation)
        {
            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(context.Options.CancellationToken, sandboxContext.CancellationTokenSource.Token))
            {
                var headers = context.Options.Headers ?? new Metadata();
                headers.Add("authorization", sandboxContext.Token);
                var correlationId = Activity.Current?.GetTagItem(Constants.ActivityTags.CorrelationId)?.ToString();
                if (!string.IsNullOrWhiteSpace(correlationId))
                {
                    headers.Add(Constants.Headers.CorrelationId, correlationId.ToString());
                }

                var newOptions = context.Options
                    .WithHeaders(headers)
                    .WithCancellationToken(cts.Token);

                context = new ClientInterceptorContext<TRequest, TResponse>(
                    method: context.Method,
                    host: context.Host,
                    options: newOptions);
                return continuation(request, context);
            }
        }

        private async Task<TResponse> HandleResponse<TResponse>(Task<TResponse> inner, CancellationToken cancellationToken)
        {
            try
            {
                var result = await inner;
                return result;
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.NotFound)
            {
                if (ex.Status.Detail.CoalesceString().Contains("Pod not found", StringComparison.InvariantCultureIgnoreCase))
                {
                    TraceEvents.Instance.Trace(operationName: "VirtualCriClientInterceptor.NotFound", message: ex.Message);
                    await sandboxContext.Invalidate(cancellationToken);

                    throw new SandboxNotFoundException(string.Empty);
                }

                throw;
            }
            catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
            {
                TraceEvents.Instance.Trace(operationName: "VirtualCriClientInterceptor.PermissionDenied", message: ex.Message);
                await sandboxContext.Invalidate(cancellationToken);

                if (ex.Status.Detail.CoalesceString().Contains("Authenticated replica not found", StringComparison.InvariantCultureIgnoreCase))
                {
                    throw new SandboxNotFoundException(string.Empty);
                }

                throw;
            }
        }
    }
}
