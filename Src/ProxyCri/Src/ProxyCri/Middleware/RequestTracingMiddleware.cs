// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Middleware
{
    using Microsoft.AspNetCore.Http;
    using Microsoft.AspNetCore.Http.Extensions;
    using System;
    using System.Threading.Tasks;
    public class RequestTracingMiddleware
    {
        private readonly RequestDelegate _next;

        public RequestTracingMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext httpContext)
        {
            var start = DateTime.UtcNow;
            //ServiceContext.Instance.TraceEvents.IncomingHttpRequestStarted(method: httpContext.Request.Method, uri: httpContext.Request.GetDisplayUrl());
            try
            {
                await _next.Invoke(httpContext)
                    .ConfigureAwait(continueOnCapturedContext: false);

                if (httpContext.Response.StatusCode >= 200 && httpContext.Response.StatusCode < 400)
                {
                    // ServiceContext.Instance.TraceEvents.IncomingHttpRequestSucceeded(method: httpContext.Request.Method, uri: httpContext.Request.GetDisplayUrl(), duration: DateTime.UtcNow - start, statusCode: httpContext.Response.StatusCode);
                }
                else
                {
                    ServiceContext.Instance.TraceEvents.IncomingHttpRequestFailed(method: httpContext.Request.Method, uri: httpContext.Request.GetDisplayUrl(), duration: DateTime.UtcNow - start, statusCode: httpContext.Response.StatusCode, ex: null);
                }
            }
            catch (Exception ex)
            {
                ServiceContext.Instance.TraceEvents.IncomingHttpRequestFailed(method: httpContext.Request.Method, uri: httpContext.Request.GetDisplayUrl(), duration: DateTime.UtcNow - start, statusCode: httpContext.Response.StatusCode, ex: ex);
            }
        }
    }
}
