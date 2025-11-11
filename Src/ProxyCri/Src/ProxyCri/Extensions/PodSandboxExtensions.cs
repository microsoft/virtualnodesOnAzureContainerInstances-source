// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Extensions
{
    using Runtime.V1;

    static class PodSandboxExtensions
    {
        public static List<PodSandbox> FilterPodSandboxes(this IEnumerable<PodSandbox> pods, PodSandboxFilter filter)
        {
            if (filter == null)
            {
                return pods.ToList();
            }

            var result = new List<PodSandbox>();

            foreach (var pod in pods)
            {
                if (!string.IsNullOrWhiteSpace(filter.Id))
                {
                    if (filter.Id != pod.Id)
                    {
                        continue;
                    }
                }

                if (filter.State != null && pod.State != filter.State.State)
                {
                    continue;
                }

                if (!pod.Labels.IsMatch(filter.LabelSelector))
                {
                    continue;
                }

                result.Add(pod);
            }

            return result;
        }

        public static List<PodSandbox> FilterPodSandboxes(this IEnumerable<PodSandbox> pods, PodSandboxStatsFilter filter)
        {
            if (filter == null)
            {
                return pods.ToList();
            }

            var result = new List<PodSandbox>();

            foreach (var pod in pods)
            {
                if (!string.IsNullOrWhiteSpace(filter.Id))
                {
                    if (filter.Id != pod.Id)
                    {
                        continue;
                    }
                }

                if (!pod.Labels.IsMatch(filter.LabelSelector))
                {
                    continue;
                }

                result.Add(pod);
            }

            return result;
        }
    }
}
