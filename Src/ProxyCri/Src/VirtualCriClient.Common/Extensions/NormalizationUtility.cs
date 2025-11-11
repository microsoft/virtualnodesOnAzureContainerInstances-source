// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.Common.Extensions
{
    using System.Security.Cryptography;
    using System.Text;

    public class NormalizationUtility
    {
        public static string NormalizeStringCaseInsensitive(string str, int maxLength, bool removeSymbols = false)
        {
            var normalizedString = str.ToLowerInvariant();

            if (removeSymbols)
            {
                normalizedString = new string(str.Where(c => c.IsAsciiLetterOrDigit()).ToArray());
            }

            if (normalizedString.Length <= maxLength && normalizedString.EqualsInsensitively(str))
            {
                return normalizedString;
            }

            var hashBytes = SHA256.HashData(UTF8Encoding.UTF8.GetBytes(str));
            var hash = BitConverter.ToString(hashBytes).ToLowerInvariant().Replace("-", "");
            if (hash.Length > 12)
            {
                hash = hash.Substring(0, 12);
            }

            var stringLength = maxLength - 13;
            if (normalizedString.Length > stringLength)
            {
                normalizedString = normalizedString.Substring(0, stringLength);
            }

            return $"{normalizedString}-{hash}";
        }
    }
}
