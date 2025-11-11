// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

using Azure.ResourceManager.Resources;

namespace ConsoleApp8
{

    internal class Program
    {
        static void Main(string[] args)
        {
            if (args.Length < 3 || args[0] != "cleanup")
            {
                Console.WriteLine($"Error parsing arguments");
                Console.WriteLine($"vncli cleanup -n <node-name>");
                return;
            }

            string nodeName = null;
            if (args.Length > 1)
            {
                if (args[1] == "-n")
                {
                    nodeName = args[2];
                }
            }

            if (string.IsNullOrWhiteSpace(nodeName))
            {
                Console.WriteLine($"Error parsing arguments");
                Console.WriteLine($"vncli cleanup -n <node-name>");
                return;
            }

            AksCredential? aksCredential = ReadAksCredential();
            var subscription = GetValueOrDefault("Subscription", defaultValue: aksCredential?.SubscriptionID);
            var resourceGroup = GetValueOrDefault("ResourceGroup", defaultValue: aksCredential?.ResourceGroup);

            if (string.IsNullOrWhiteSpace(subscription) || string.IsNullOrWhiteSpace(resourceGroup))
            {
                Console.WriteLine($"Please set environment variables 'subscription' and 'resourceGroup'");
                return;
            }

            var client = new Azure.ResourceManager.ArmClient(new Azure.Identity.DefaultAzureCredential());
            var resources = client.GetResourceGroupResource(ResourceGroupResource.CreateResourceIdentifier(subscription, resourceGroup)).GetGenericResources(filter: $"tagName eq 'virtualnode.nodeName' and tagValue eq '{nodeName}'");
            foreach (var resource in resources)
            {
                Console.WriteLine(resource.Id);
            }

            Console.WriteLine("Delete these resources? Please enter 'delete' to proceed.");
            var input = Console.ReadLine();
            if (!string.Equals(input, "delete", StringComparison.InvariantCultureIgnoreCase))
            {
                Console.WriteLine("Skip delete");
                return;
            }

            foreach (var resource in resources)
            {
                try
                {
                    resource.Delete(waitUntil: Azure.WaitUntil.Completed);
                    Console.WriteLine($"Delete {resource.Id} Done.");

                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Delete {resource.Id} failed - {ex.Message}");
                }
            }
        }

        private static AksCredential? ReadAksCredential()
        {
            var aksCredentialLocation = Environment.GetEnvironmentVariable("AKS_CREDENTIAL_LOCATION");
            if (string.IsNullOrWhiteSpace(aksCredentialLocation))
            {
                return null;
            }

            var aksCredential = Newtonsoft.Json.JsonConvert.DeserializeObject<AksCredential>(File.ReadAllText(aksCredentialLocation));
            return aksCredential;
        }

        private static string GetValueOrDefault(string key, string defaultValue)
        {
            string value = null;
            try
            {
                value = Environment.GetEnvironmentVariable(key);
            }
            catch
            {

            }

            return string.IsNullOrWhiteSpace(value) ? defaultValue : value;
        }
    }
}
