// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.ImageResolver
{
    using global::VirtualCriClient.Common.Extensions;
    using System.Net.Http.Headers;

    public class RegistryServerClient
    {
        /// <summary>
        /// Gets or sets the service client.
        /// </summary>
        private HttpClient Client { get; set; }

        /// <summary>
        /// Initializes a new instance of the <see cref="RegistryServerClient"/> class.
        /// </summary>
        /// <param name="eventSource">The event source</param>
        public RegistryServerClient()
        {
            Client = new HttpClient();
        }

        public async Task<HttpResponseMessage> CallRegistryServer(
            HttpMethod method,
            string uri,
            Dictionary<string, string> headers,
            object content,
            RegistryCredentials registryCredentials)
        {
            var request = new HttpRequestMessage(method, uri);
            foreach (var kvp in headers)
            {
                request.Headers.TryAddWithoutValidation(kvp.Key, kvp.Value);
            }

            if (content != null)
            {
                request.Content = new StringContent(Newtonsoft.Json.JsonConvert.SerializeObject(content));
            }

            var response = await Client.SendAsync(request)
                        .ConfigureAwait(continueOnCapturedContext: false);

            AuthenticationHeaderValue authenticationHeaderValue = null;
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                var authHeader = response.Headers.WwwAuthenticate.FirstOrDefault();
                if (authHeader == null)
                {
                    response.EnsureSuccessStatusCode();
                }

                if (authHeader.Scheme.EqualsInsensitively("bearer"))
                {
                    var token = await BearerAuthentication(authHeader, registryCredentials).ConfigureAwait(false);
                    authenticationHeaderValue = new AuthenticationHeaderValue(scheme: "Bearer", token.Token ?? token.AccessToken);
                }
            }

            request = new HttpRequestMessage(method, uri);
            foreach (var kvp in headers)
            {
                request.Headers.TryAddWithoutValidation(kvp.Key, kvp.Value);
            }

            if (authenticationHeaderValue != null)
            {
                request.Headers.Authorization = authenticationHeaderValue;
            }

            if (content != null)
            {
                request.Content = new StringContent(Newtonsoft.Json.JsonConvert.SerializeObject(content));
            }

            response = await Client.SendAsync(request)
                        .ConfigureAwait(continueOnCapturedContext: false);
            response.EnsureSuccessStatusCode();
            return response;
        }

        private async Task<DockerAuthToken> BearerAuthentication(AuthenticationHeaderValue? authHeader, RegistryCredentials registryCredentials)
        {
            var bearerParams = authHeader.Parameter.Split(",", StringSplitOptions.RemoveEmptyEntries);
            var bearerParamsMap = bearerParams.ToDictionary(kvp => kvp.Split('=')[0], kvp => kvp.Split('=')[1].Trim('"'), StringComparer.InvariantCultureIgnoreCase);
            var uri = new Uri($"{bearerParamsMap["realm"]}?service={bearerParamsMap["service"]}&scope={bearerParamsMap["scope"]}");

            AuthenticationHeaderValue authentication = null;
            if (!string.IsNullOrEmpty(registryCredentials.Username) || !string.IsNullOrEmpty(registryCredentials.Password))
            {
                authentication = new AuthenticationHeaderValue(
                    scheme: "Basic",
                    parameter: $"{registryCredentials.Username}:{registryCredentials.Password}".EncodeToBase64String());
            }

            var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Authorization = authentication;
            var response = await
                Client
                .SendAsync(request)
                .ConfigureAwait(continueOnCapturedContext: false);
            response.EnsureSuccessStatusCode();
            var tokenContent = await response.Content.ReadAsStringAsync().ConfigureAwait(continueOnCapturedContext: false);
            return Newtonsoft.Json.JsonConvert.DeserializeObject<DockerAuthToken>(tokenContent);
        }
    }
}
