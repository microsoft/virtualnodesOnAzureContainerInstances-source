// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Middleware
{
    using global::VirtualCriClient.Common.Extensions;
    using Microsoft.AspNetCore.Http;
    using System;
    using System.Diagnostics;
    using System.Threading.Tasks;

    public class CorrelationHandlerMiddleware
    {
        private readonly RequestDelegate _next;
        public CorrelationHandlerMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext httpContext)
        {
            var activity = new Activity("Request");
            var correlationIdValues = httpContext
                .Request
                .Headers
                .GetValueWithDefault(
                key: Constants.Headers.CorrelationId,
                defaultValue: default);

            var correlationId = correlationIdValues.FirstOrDefault();
            if (!Guid.TryParse(correlationId, out _))
            {
                correlationId = null;
            }

            correlationId = string.IsNullOrWhiteSpace(correlationId) ? Guid.NewGuid().ToString() : correlationId;

            activity.AddTag(Constants.ActivityTags.ActivityId, Guid.NewGuid().ToString());
            activity.AddTag(Constants.ActivityTags.CorrelationId, correlationId);

            try
            {
                activity.Start();

                await _next.Invoke(httpContext)
                    .ConfigureAwait(continueOnCapturedContext: false);
            }
            finally
            {
                activity.Stop();
            }
        }
    }
}
