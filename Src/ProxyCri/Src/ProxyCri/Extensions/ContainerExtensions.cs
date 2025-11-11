// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Extensions
{
    using Runtime.V1;
    static class ContainerExtensions
    {
        public static List<Container> FilterContainers(this IEnumerable<Container> containers, ContainerFilter filter)
        {
            if (filter == null)
            {
                return containers.ToList();
            }

            var result = new List<Container>();

            foreach (var container in containers)
            {
                if (!string.IsNullOrWhiteSpace(filter.Id))
                {
                    if (filter.Id != container.Id)
                    {
                        continue;
                    }
                }

                if (!string.IsNullOrWhiteSpace(filter.PodSandboxId))
                {
                    if (filter.PodSandboxId != container.PodSandboxId)
                    {
                        continue;
                    }
                }

                if (filter.State != null && container.State != filter.State.State)
                {
                    continue;
                }

                if (!container.Labels.IsMatch(filter.LabelSelector))
                {
                    continue;
                }

                result.Add(container);
            }

            return result;
        }

        public static List<Container> FilterContainers(this IEnumerable<Container> containers, ContainerStatsFilter filter)
        {
            if (filter == null)
            {
                return containers.ToList();
            }

            var result = new List<Container>();

            foreach (var container in containers)
            {
                if (!string.IsNullOrWhiteSpace(filter.Id))
                {
                    if (filter.Id != container.Id)
                    {
                        continue;
                    }
                }

                if (!string.IsNullOrWhiteSpace(filter.PodSandboxId))
                {
                    if (filter.PodSandboxId != container.PodSandboxId)
                    {
                        continue;
                    }
                }

                if (!container.Labels.IsMatch(filter.LabelSelector))
                {
                    continue;
                }

                result.Add(container);
            }

            return result;
        }
    }
}
