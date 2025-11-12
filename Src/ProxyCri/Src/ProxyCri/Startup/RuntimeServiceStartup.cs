// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Startup
{
    using Microsoft.AspNetCore.Builder;
    using Microsoft.AspNetCore.Hosting;
    using Microsoft.Extensions.DependencyInjection;
    using ProxyCri.Grpc.Interceptors;
    using ProxyCri.Grpc.Services;
    using ProxyCri.Middleware;

    public class RuntimeServiceStartup : StartupBase
    {
        public override void ConfigureServices(IServiceCollection services)
        {
            base.ConfigureServices(services);
            services.AddGrpc(o =>
            {
                o.EnableDetailedErrors = true;
                o.Interceptors.Add<TraceInterceptor>();
                o.Interceptors.Add<ExceptionInterceptor>();
            });

            services.AddRouting();
        }
        public override void Configure(IApplicationBuilder app)
        {
            app.UseMiddleware<CorrelationHandlerMiddleware>();
            app.UseMiddleware<RequestTracingMiddleware>();
            app.UseRouting();
            app.UseEndpoints(endpoints =>
            {
                endpoints.MapGrpcService<RuntimeService>();
                endpoints.MapGrpcService<ImageService>();
            });
        }
    }
}
