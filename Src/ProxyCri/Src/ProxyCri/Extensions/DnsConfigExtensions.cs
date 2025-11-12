// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Extensions
{
    using global::VirtualCriClient.Common.Extensions;
    using Runtime.V1;
    using System.Text;

    static class DnsConfigExtensions
    {
        private const string DefaultAzureDns = "168.63.129.16";

        public static string ToResolvConf(this DNSConfig dNSConfig)
        {
            var sb = new StringBuilder();
            if (dNSConfig.Searches.Any())
            {
                sb.AppendLine($"search {dNSConfig.Searches.ConcatStrings(" ")}");
            }

            foreach (var server in dNSConfig.Servers)
            {
                sb.AppendLine($"nameserver {server}");
            }

            if (!dNSConfig.Servers.Contains(DefaultAzureDns))
            {
                sb.AppendLine($"nameserver {DefaultAzureDns}");
            }

            if (dNSConfig.Options.Any())
            {
                sb.AppendLine($"options {dNSConfig.Options.ConcatStrings(" ")}");
            }

            return sb.ToString();
        }
    }
}
