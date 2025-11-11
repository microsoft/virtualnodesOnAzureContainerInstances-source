// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.SandboxProviders.ACI.StandbyPools
{
    using Azure.Core;
    using Azure.Core.Pipeline;
    using Newtonsoft.Json;
    using Newtonsoft.Json.Linq;
    using System.Text;
    using global::VirtualCriClient.Common;

    internal class HttpPipelinePolicyZoneAddForStandbyPoolCg : HttpPipelinePolicy
    {
        public HttpPipelinePolicyZoneAddForStandbyPoolCg()
        {
        }

        public override void Process(HttpMessage message, ReadOnlyMemory<HttpPipelinePolicy> pipeline)
        {
            UpdateMessageWithZone(message);

            ProcessNext(message, pipeline);
        }

        public override ValueTask ProcessAsync(HttpMessage message, ReadOnlyMemory<HttpPipelinePolicy> pipeline)
        {
            UpdateMessageWithZone(message);

            return ProcessNextAsync(message, pipeline);
        }

        private void UpdateMessageWithZone(HttpMessage message)
        {
            // Only act upon StandbyPool CG reuse requests ... first culling to PUT requests for CGs in general
            if(message.Request.Method != RequestMethod.Put)
            {
                return;
            }

            var uriPath = message.Request.Uri.Path;
            if(string.IsNullOrWhiteSpace(uriPath) || !uriPath.Contains("/providers/Microsoft.ContainerInstance/containerGroups/"))
            {
                return;
            }

            var content = message.Request.Content;
            if (content != null)
            {
                using (var stream = new MemoryStream())
                {
                    content.WriteTo(stream, CancellationToken.None);
                    stream.Position = 0;
                    using (var reader = new StreamReader(stream))
                    {
                        var jsonString = reader.ReadToEnd();
                        TraceEvents.Instance.Trace("HttpPipelineZoneAdd.UpdateMessageWithZone", $"Start: {jsonString}");
                        JObject jsonObject = JObject.Parse(jsonString);

                        // Now culling out CGs that aren't StandByPool CGs, or those that do not have the zone tag applied
                        var standByPoolProfileId = jsonObject.SelectToken("$.properties.standByPoolProfile.id");
                        if (standByPoolProfileId == null)
                        {
                            TraceEvents.Instance.Trace("HttpPipelineZoneAdd.UpdateMessageWithZone", $"Skipping, no StandByPoolProfileId found: {jsonString}");
                            return;
                        }

                        var zonalTag = jsonObject.SelectToken("$.tags.['virtualnode.pods.zones']");
                        if (zonalTag == null)
                        {
                            TraceEvents.Instance.Trace("HttpPipelineZoneAdd.UpdateMessageWithZone", $"Skipping, no zonal tag found: {jsonString}");
                            return;
                        }

                        var zones = zonalTag.Value<string>().Split(';');
                        var zoneObject = JArray.FromObject(zones);
                        jsonObject.Add("zones", zoneObject);
                        var jsonStringUpdated = jsonObject.ToString(Formatting.None);
                        TraceEvents.Instance.Trace("HttpPipelineZoneAdd.UpdateMessageWithZone", $"Result: {jsonString} -> {jsonStringUpdated}");
                        message.Request.Content = RequestContent.Create(Encoding.UTF8.GetBytes(jsonStringUpdated));
                    }
                }
            }
        }
    }
}
