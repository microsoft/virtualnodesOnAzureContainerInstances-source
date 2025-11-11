// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.Common
{
    using System;
    using System.Diagnostics;

    public class TraceEvents
    {
        public static readonly TraceEvents Instance = new TraceEvents();
        public void Trace(string operationName, string message)
        {
            var activityId = Activity.Current?.GetTagItem(Constants.ActivityTags.ActivityId);
            var correlationId = Activity.Current?.GetTagItem(Constants.ActivityTags.CorrelationId);
            Console.WriteLine($"{DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fffffff")}|Trace|{correlationId}|{activityId}|{operationName}|{message.ReplaceLineEndings("\\r\\n")}");
        }

        public void Warning(string operationName, string message)
        {
            var activityId = Activity.Current?.GetTagItem(Constants.ActivityTags.ActivityId);
            var correlationId = Activity.Current?.GetTagItem(Constants.ActivityTags.CorrelationId);
            Console.WriteLine($"{DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fffffff")}|Warning|{correlationId}|{activityId}|{operationName}|{message.ReplaceLineEndings("\\r\\n")}");
        }

        public void Error(string operationName, string message)
        {
            var activityId = Activity.Current?.GetTagItem(Constants.ActivityTags.ActivityId);
            var correlationId = Activity.Current?.GetTagItem(Constants.ActivityTags.CorrelationId);
            Console.WriteLine($"{DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss.fffffff")}|Error|{correlationId}|{activityId}|{operationName}|{message.ReplaceLineEndings("\\r\\n")}");
        }
        public void OutgoingGRPCRequestStarted(string method)
        {
            this.Trace(operationName: "OutgoingGRPCRequestStart", message: method);
        }

        public void OutgoingGRPCRequestSucceeded(string method, TimeSpan duration)
        {
            this.Trace(operationName: "OutgoingGRPCRequestSucceeded", message: $"{method}|{duration}");
        }

        public void OutgoingGRPCRequestFailed(string method, TimeSpan duration, global::Grpc.Core.Status status)
        {
            this.Trace(operationName: "OutgoingGRPCRequestFailed", message: $"{method}|{duration}|{status.StatusCode}|{status.Detail}");
        }

        public void OutgoingGRPCRequestException(string method, TimeSpan duration, Exception exception)
        {
            this.Trace(operationName: "OutgoingGRPCRequestException", message: $"{method}|{duration}|{exception}");
        }
    }
}
