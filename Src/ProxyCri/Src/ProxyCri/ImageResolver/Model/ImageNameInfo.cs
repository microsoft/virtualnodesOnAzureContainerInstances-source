// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.ImageResolver.Model
{
    using global::VirtualCriClient.Common.Extensions;

    public class ImageNameInfo
    {
        public string Endpoint { get; set; }

        public string Repo { get; set; }

        public string Digest { get; set; }

        public string Tag { get; set; }

        public override string ToString()
        {
            if (!string.IsNullOrWhiteSpace(Digest))
            {
                return $"{Endpoint}/{Repo}@{Digest}";
            }
            return $"{Endpoint}/{Repo}:{Tag}";
        }

        static readonly string[] DefaultImageEndpoints = new string[]
        {
            "docker.io:docker.io","index.docker.io"
        };

        const string DockerHubManifestEndpoint = "index.docker.io";

        public static ImageNameInfo Parse(string repository)
        {
            string endpoint = null;
            string repositoryName = null;
            string tag = null;
            string digest = null;

            var segments = repository.SplitRemoveEmpty("/");
            if (segments.Any())
            {
                var dockerHub = DefaultImageEndpoints;
                foreach (var dockerHubImageEndpoint in dockerHub)
                {
                    if (segments[0].EqualsInsensitively(dockerHubImageEndpoint))
                    {
                        segments = segments.Skip(1).ToArray();
                        repository = segments.ConcatStrings("/");

                        break;
                    }
                }
            }

            if (segments.Length == 1)
            {
                endpoint = DockerHubManifestEndpoint;
                repositoryName = $"library/{segments[0]}";
            }
            else if (segments.Length >= 2)
            {
                if (segments[0].Contains("."))
                {
                    endpoint = segments[0];
                    repositoryName = segments.Skip(1).ConcatStrings("/");
                }
                else if (segments[0].EqualsInsensitively("store"))
                {
                    endpoint = DockerHubManifestEndpoint;
                    repositoryName = segments.Skip(1).ConcatStrings("/");
                }
                else
                {
                    endpoint = DockerHubManifestEndpoint;
                    repositoryName = repository;
                }
            }

            segments = repositoryName.SplitRemoveEmpty("@");
            if (segments.Length == 1)
            {
                segments = repositoryName.SplitRemoveEmpty(":");
                if (segments.Length == 1)
                {
                    tag = "latest";
                }
                else if (segments.Length == 2)
                {
                    repositoryName = segments[0];
                    tag = segments[1];
                }
                else
                {
                    throw new InvalidOperationException($"Can't parse image name '{repository}'");
                }
            }
            else if (segments.Length == 2)
            {
                // NOTE: When it contains '@', the image is identified by digest,
                // such as alpine@sha256:7df6db5aa61ae9480f52f0b3a06a140ab98d427f86d8d5de0bedab9b8df6b1c0.
                repositoryName = segments[0].SplitRemoveEmpty(":")[0];
                digest = segments[1];
            }

            return new ImageNameInfo
            {
                Endpoint = endpoint,
                Repo = repositoryName,
                Tag = tag,
                Digest = digest
            };
        }
    }
}
