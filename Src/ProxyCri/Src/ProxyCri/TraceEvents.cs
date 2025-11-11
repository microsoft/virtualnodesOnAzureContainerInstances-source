// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri
{
    using System;
    using System.Diagnostics;

    public class TraceEvents
    {
        public void Trace(string operationName, string message)
        {
            global::VirtualCriClient.Common.TraceEvents.Instance.Trace(operationName, message);
        }

        public void Warning(string operationName, string message)
        {
            global::VirtualCriClient.Common.TraceEvents.Instance.Warning(operationName, message);
        }

        public void Error(string operationName, string message)
        {
            global::VirtualCriClient.Common.TraceEvents.Instance.Error(operationName, message);
        }
        public void IncomingHttpRequestStarted(string method, string uri)
        {
            this.Trace(operationName: "IncomingHttpRequestStarted", message: $"{method}|{uri}");
        }

        public void IncomingHttpRequestSucceeded(string method, string uri, TimeSpan duration, int statusCode)
        {
            this.Trace(operationName: "IncomingHttpRequestSucceeded", message: $"{method}|{uri}|{duration}|{statusCode}");
        }

        public void IncomingHttpRequestFailed(string method, string uri, TimeSpan duration, int statusCode, Exception ex)
        {
            this.Trace(operationName: "IncomingHttpRequestFailed", message: $"{method}|{uri}|{duration}|{statusCode}|{ex}");
        }
        public void IncomingGRPCRequestStarted(string method)
        {
            this.Trace(operationName: "IncomingGRPCRequestStart", message: method);
        }

        public void IncomingGRPCRequestSucceeded(string method, TimeSpan duration)
        {
            this.Trace(operationName: "IncomingGRPCRequestSucceeded", message: $"{method}|{duration}");
        }

        public void IncomingGRPCRequestFailed(string method, TimeSpan duration, global::Grpc.Core.Status status)
        {
            this.Trace(operationName: "IncomingGRPCRequestFailed", message: $"{method}|{duration}|{status.StatusCode}|{status.Detail}");
        }

        public void IncomingGRPCRequestException(string method, TimeSpan duration, Exception exception)
        {
            this.Trace(operationName: "IncomingGRPCRequestException", message: $"{method}|{duration}|{exception}");
        }
    }
}
