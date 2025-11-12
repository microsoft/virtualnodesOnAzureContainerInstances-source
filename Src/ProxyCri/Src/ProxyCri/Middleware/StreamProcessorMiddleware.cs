// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Middleware
{
    using Microsoft.AspNetCore.Http;
    using Microsoft.Extensions.Primitives;
    using Microsoft.IdentityModel.Tokens;
    using ProxyCri.Model;
    using ProxyCri.Utility;
    using System.Net.WebSockets;

    public class StreamProcessorMiddleware
    {
        private readonly RequestDelegate next;
        public StreamProcessorMiddleware(RequestDelegate next)
        {
            this.next = next;
        }

        public async Task InvokeAsync(HttpContext httpContext)
        {
            if (httpContext.Request.Path.StartsWithSegments(new PathString("/metrics")))
            {
                await next.Invoke(httpContext).ConfigureAwait(false);
                return;
            }

            ServiceContext.Instance.TraceEvents.Trace("StreamProcessorMiddleware", $"IsWebsocketRequest: '{httpContext.WebSockets.IsWebSocketRequest}', Path: '{httpContext.Request.Path}'");
            ServiceContext.Instance.TraceEvents.Trace("StreamProcessorMiddleware", Newtonsoft.Json.JsonConvert.SerializeObject(httpContext.Request.Headers.ToDictionary()));
            if (httpContext.WebSockets.IsWebSocketRequest)
            {
                if (httpContext.Request.Path.StartsWithSegments(new PathString("/remotecriexec")))
                {
                    await ProcessRemoteCriExecStreamRequest(httpContext, httpContext.RequestAborted).ConfigureAwait(false);
                    return;
                }
                else if (httpContext.Request.Path.StartsWithSegments(new PathString("/remotecriattach")))
                {
                    await ProcessRemoteCriAttachStreamRequest(httpContext, httpContext.RequestAborted).ConfigureAwait(false);
                    return;
                }
            }
            else
            {
                httpContext.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
                await httpContext.Response.WriteAsync("Please use WebSocket protocol. WebSocket protocol is available in KUBECTL version >= 1.28 with environment variable 'KUBECTL_REMOTE_COMMAND_WEBSOCKETS=true'.");
                return;
            }

            await next.Invoke(httpContext).ConfigureAwait(continueOnCapturedContext: false);
        }


        private string GetQueryOrDefault(IQueryCollection queries, string key, string defaultVal)
        {
            var entry = queries[key];
            if (entry == StringValues.Empty)
            {
                return defaultVal;
            }

            return entry;
        }

        public async Task<ClientWebSocket> ConnectRemoteSocketAsync(string agentUri, CancellationToken cancellationToken)
        {
            ServiceContext.Instance.TraceEvents.Trace("StreamProcessorMiddleware.ConnectRemoteSocketAsync", agentUri);

            var agentSocket = new ClientWebSocket();
            agentSocket.Options.RemoteCertificateValidationCallback = (sender, cert, chain, policyErrors) => true;

            var execUriResponse = Newtonsoft.Json.JsonConvert.DeserializeObject<ExecUriResponse>(agentUri);
            agentSocket.Options.SetRequestHeader("authorization", execUriResponse.Token);
            await agentSocket.ConnectAsync(new Uri(execUriResponse.Url), CancellationToken.None);
            return agentSocket;
        }

        private async Task ProcessRemoteCriExecStreamRequest(HttpContext context, CancellationToken cancellationToken)
        {
            ServiceContext.Instance.TraceEvents.Trace("StreamProcessorMiddleware.ProcessRemoteCriExecStreamRequest", "Start");
            var requestParam = GetQueryOrDefault(context.Request.Query, "request", string.Empty);
            var execRequest = Runtime.V1.ExecRequest.Parser.ParseFrom(Base64UrlEncoder.DecodeBytes(requestParam));

            var containerId = ContainerId.Parse(execRequest.ContainerId);

            execRequest.ContainerId = containerId.Container;
            var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(containerId.SandboxId.ContainerGroupId);
            var response = await client.Exec(execRequest, cancellationToken);

            var remoteSocket = await ConnectRemoteSocketAsync(response.Url, cancellationToken);
            var websocketProxy = new WebsocketProxy();
            var websocket = await context.WebSockets.AcceptWebSocketAsync(context.WebSockets.WebSocketRequestedProtocols.FirstOrDefault());
            await websocketProxy.RunProxyAsync(websocket, remoteSocket, CancellationToken.None);
        }

        private async Task ProcessRemoteCriAttachStreamRequest(HttpContext context, CancellationToken cancellationToken)
        {
            var requestParam = GetQueryOrDefault(context.Request.Query, "request", string.Empty);
            var execRequest = Runtime.V1.AttachRequest.Parser.ParseFrom(Base64UrlEncoder.DecodeBytes(requestParam));

            var containerId = ContainerId.Parse(execRequest.ContainerId);

            execRequest.ContainerId = containerId.Container;
            var client = ServiceContext.Instance.VirtualCriClientFactory.GetSandboxClient(containerId.SandboxId.ContainerGroupId);
            var response = await client.Attach(execRequest, cancellationToken);

            var remoteSocket = await ConnectRemoteSocketAsync(response.Url, cancellationToken);
            var websocketProxy = new WebsocketProxy();
            var websocket = await context.WebSockets.AcceptWebSocketAsync(context.WebSockets.WebSocketRequestedProtocols.FirstOrDefault());
            await websocketProxy.RunProxyAsync(websocket, remoteSocket, CancellationToken.None);
        }
    }


}
