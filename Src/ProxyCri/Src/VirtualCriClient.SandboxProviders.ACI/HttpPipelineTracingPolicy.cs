// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI
{
    using Azure.Core;
    using Azure.Core.Pipeline;
    using global::VirtualCriClient.Common;

    public class HttpPipelineTracingPolicy : HttpPipelinePolicy
    {
        public override void Process(HttpMessage message, ReadOnlyMemory<HttpPipelinePolicy> pipeline)
        {
            var start = DateTime.UtcNow;
            this.IncomingHttpRequestStarted(method: message.Request.Method.Method, uri: message.Request.Uri.ToUri().GetLeftPart(UriPartial.Path).ToString());
            try
            {
                ProcessNext(message, pipeline);
                var responseStatus = message.HasResponse ? message.Response.Status : -1;

                if (responseStatus >= 200 && responseStatus < 400)
                {
                    this.IncomingHttpRequestSucceeded(method: message.Request.Method.Method, uri: message.Request.Uri.ToUri().GetLeftPart(UriPartial.Path).ToString(), duration: DateTime.UtcNow - start, statusCode: responseStatus);
                }
                else
                {
                    this.IncomingHttpRequestFailed(method: message.Request.Method.Method, uri: message.Request.Uri.ToUri().GetLeftPart(UriPartial.Path).ToString(), duration: DateTime.UtcNow - start, statusCode: responseStatus, ex: null);
                }
            }
            catch (Exception ex)
            {
                var responseStatus = message.HasResponse ? message.Response.Status : -1;
                this.IncomingHttpRequestFailed(method: message.Request.Method.Method, uri: message.Request.Uri.ToUri().GetLeftPart(UriPartial.Path).ToString(), duration: DateTime.UtcNow - start, statusCode: responseStatus, ex: ex);
                throw;
            }
        }

        public override async ValueTask ProcessAsync(HttpMessage message, ReadOnlyMemory<HttpPipelinePolicy> pipeline)
        {
            var start = DateTime.UtcNow;
            this.IncomingHttpRequestStarted(method: message.Request.Method.Method, uri: message.Request.Uri.ToUri().GetLeftPart(UriPartial.Path).ToString());
            try
            {
                await ProcessNextAsync(message, pipeline);
                var responseStatus = message.HasResponse ? message.Response.Status : -1;

                if (responseStatus >= 200 && responseStatus < 400)
                {
                    this.IncomingHttpRequestSucceeded(method: message.Request.Method.Method, uri: message.Request.Uri.ToUri().GetLeftPart(UriPartial.Path).ToString(), duration: DateTime.UtcNow - start, statusCode: responseStatus);
                }
                else
                {
                    this.IncomingHttpRequestFailed(method: message.Request.Method.Method, uri: message.Request.Uri.ToUri().GetLeftPart(UriPartial.Path).ToString(), duration: DateTime.UtcNow - start, statusCode: responseStatus, ex: null);
                }
            }
            catch (Exception ex)
            {
                var responseStatus = message.HasResponse ? message.Response.Status : -1;
                this.IncomingHttpRequestFailed(method: message.Request.Method.Method, uri: message.Request.Uri.ToUri().GetLeftPart(UriPartial.Path).ToString(), duration: DateTime.UtcNow - start, statusCode: responseStatus, ex: ex);
                throw;
            }
        }

        public void IncomingHttpRequestStarted(string method, string uri)
        {
            TraceEvents.Instance.Trace(operationName: "AzureHttpRequestStarted", message: $"{method}|{uri}");
        }

        public void IncomingHttpRequestSucceeded(string method, string uri, TimeSpan duration, int statusCode)
        {
            TraceEvents.Instance.Trace(operationName: "AzureHttpRequestSucceeded", message: $"{method}|{uri}|{duration}|{statusCode}");
        }

        public void IncomingHttpRequestFailed(string method, string uri, TimeSpan duration, int statusCode, Exception ex)
        {
            TraceEvents.Instance.Trace(operationName: "AzureHttpRequestFailed", message: $"{method}|{uri}|{duration}|{statusCode}|{ex}");
        }
    }
}
