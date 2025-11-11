// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.Common.Extensions
{
    using System.Text;

    public static class StringExtensions
    {
        public static string CoalesceString(this string src)
        {
            return src ?? string.Empty;
        }

        public static string EncodeToBase64String(this string original)
        {
            return Convert.ToBase64String(Encoding.UTF8.GetBytes(original));
        }

        public static string ConcatStrings(this IEnumerable<string> strings, string separator = "")
        {
            return string.Join(separator, strings);
        }

        public static string[] SplitRemoveEmpty(this string source, params string[] separator)
        {
            return source.Split(separator, StringSplitOptions.RemoveEmptyEntries);
        }

        public static bool IsAsciiLetterOrDigit(this char c)
        {
            return c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9';
        }

        public static bool EqualsInsensitively(this string src, string text)
        {
            return string.Equals(
                src.CoalesceString(),
                text.CoalesceString(),
                StringComparison.InvariantCultureIgnoreCase);
        }
    }
}
