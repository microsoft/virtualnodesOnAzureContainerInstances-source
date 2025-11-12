// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Startup
{
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Hosting;
    using Microsoft.Extensions.DependencyInjection;
    using ProxyCri.Middleware;

    public class StreamServiceStartup : StartupBase
    {
        public override void ConfigureServices(IServiceCollection services)
        {
            base.ConfigureServices(services);
        }
        public override void Configure(IApplicationBuilder app)
        {
            var websocketOptions = new WebSocketOptions();
            websocketOptions.AllowedOrigins.Add("*");
            app.UseWebSockets(websocketOptions);
            app.UseMiddleware<CorrelationHandlerMiddleware>();
            app.UseMiddleware<RequestTracingMiddleware>();
            app.UseMiddleware<StreamProcessorMiddleware>();
            app.UseMiddleware<MetricsMiddleware>();
        }
    }
}
