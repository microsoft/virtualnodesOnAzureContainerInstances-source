// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Middleware
{
    using Microsoft.AspNetCore.Http;
    using ProxyCri.Utility;

    public class MetricsMiddleware
    {
        private readonly RequestDelegate next;
        public MetricsMiddleware(RequestDelegate next)
        {
            this.next = next;
        }

        public async Task InvokeAsync(HttpContext httpContext)
        {
            if (httpContext.Request.Path.StartsWithSegments("/metrics"))
            {
                var podStats = ServiceContext.Instance.PodTrackerProvider.ContainerStats().Select(p => p.Value).ToArray();
                var response = PrometheusFormatter.FormatSummary(podStats, nodeName: ServiceContext.Instance.ServiceConfiguration.NodeName);
                httpContext.Response.ContentType = "text/plain; version=0.0.4";
                await httpContext.Response.WriteAsync(response);
            }
            else
            {
                await next.Invoke(httpContext).ConfigureAwait(false);
            }
        }
    }
}
