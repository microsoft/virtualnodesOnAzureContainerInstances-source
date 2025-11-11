// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Utility
{
    using Runtime.V1;
    using System.Globalization;
    using System.Text;

    public static class PrometheusFormatter
    {
        // MAIN: convert your in-memory stats to Prometheus text format
        public static string FormatSummary(ContainerStats[] containers, string nodeName = "unknown")
        {
            var samples = new List<Sample>();

            foreach (var container in containers)
            {
                var podName = container.Attributes.Labels.GetValueOrDefault("io.kubernetes.pod.name", defaultValue: "unknown");
                var ns = container.Attributes.Labels.GetValueOrDefault("io.kubernetes.pod.namespace", defaultValue: "unknown");
                var cname = container.Attributes.Metadata.Name ?? "unknown";

                // cpu usageCoreNanoSeconds -> cri_container_cpu_usage_core_nanoseconds

                if (container.Cpu.UsageCoreNanoSeconds != null)
                {
                    samples.Add(new Sample(
                             "container_cpu_usage_seconds_total",
                             container.Cpu.UsageCoreNanoSeconds.Value/ 1_000_000_000,
                             new Labels(ns, podName, cname, nodeName)));
                }

                if (container.Memory.WorkingSetBytes != null)
                {
                    samples.Add(new Sample(
                             "container_memory_working_set_bytes",
                             container.Memory.WorkingSetBytes.Value,
                             new Labels(ns, podName, cname, nodeName)));
                }
            }

            return ToPrometheusText(samples);
        }

        // --- helpers -------------------------------------------------------------

        private static string ToPrometheusText(List<Sample> samples)
        {
            var sb = new StringBuilder(samples.Count * 64);

            // one HELP/TYPE per family
            foreach (var name in samples.Select(s => s.Name).Distinct())
            {
                sb.Append("# HELP ").Append(name).AppendLine(" Exported from CRI/Kubelet stats");
                sb.Append("# TYPE ").Append(name).AppendLine(" gauge");
            }

            foreach (var s in samples)
            {
                sb.Append(s.Name)
                  .Append('{').Append(s.Labels.AsPromLabels()).Append('}')
                  .Append(' ')
                  .AppendLine(s.Value.ToString(CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }

        private readonly record struct Sample(string Name, ulong Value, Labels Labels);

        private readonly record struct Labels(string Namespace, string Pod, string Container, string Node)
        {
            public string AsPromLabels()
            {
                return $"namespace=\"{Esc(Namespace)}\"," +
                       $"pod=\"{Esc(Pod)}\"," +
                       $"container=\"{Esc(Container)}\"," +
                       $"node=\"{Esc(Node)}\"";
            }

            private static string Esc(string s) =>
                s.Replace("\\", "\\\\").Replace("\n", "\\n").Replace("\"", "\\\"");
        }
    }

}
