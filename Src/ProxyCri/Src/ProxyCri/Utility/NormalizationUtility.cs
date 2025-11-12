// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Utility
{
    using global::VirtualCriClient.Common.Extensions;
    using System.Text;

    static class NormalizationUtility
    {
        public static string NormalizeCaseInsensitive(this string src, int lengthLimit = 128, string separator = "_")
        {
            return src.CoalesceString().ToUpperInvariant().Normalize(lengthLimit: lengthLimit, separator: separator);
        }

        public static string Normalize(this string src, int lengthLimit = 128, string separator = "_")
        {
            if (string.IsNullOrEmpty(src))
            {
                return src;
            }

            var hash = MurmurHash64.Hash(Encoding.UTF8.GetBytes(src));

            if (lengthLimit <= hash.Length + 1)
            {
                throw new ArgumentException(nameof(lengthLimit));
            }

            var sb = new StringBuilder(src.Length);
            for (var index = 0; index < src.Length; ++index)
            {
                var c = src[index];
                if (char.IsAsciiLetterOrDigit(c))
                {
                    sb.Append(c);
                }
            }

            var normalizedString = sb.ToString().ToUpperInvariant();
            if (normalizedString.Length == src.Length && normalizedString.Length < lengthLimit)
            {
                return normalizedString;
            }

            var totalLength = normalizedString.Length + hash.Length + 1;
            var extraChar = totalLength - lengthLimit;
            if (extraChar > 0)
            {
                return $"{normalizedString.Substring(0, normalizedString.Length - extraChar)}{separator}{hash}";
            }

            return $"{normalizedString}{separator}{hash}";
        }
    }
}
