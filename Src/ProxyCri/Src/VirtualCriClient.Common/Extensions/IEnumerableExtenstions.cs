// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.Common.Extensions
{
    using System;

    public static class IEnumerableExtenstions
    {
        public static IEnumerable<TItem> Shuffle<TItem>(this IEnumerable<TItem> src)
        {
            return src.CoalesceEnumerable().ToDictionary(i => Random.Shared.Next(), i => i).OrderBy(kvp => kvp.Key).Select(kvp => kvp.Value).ToArray();
        }
        
        public static IEnumerable<TItem> CoalesceEnumerable<TItem>(this IEnumerable<TItem> src)
        {
            return src ?? new TItem[0];
        }

        public static bool ContainsInsensitively(this IEnumerable<string> src, string text)
        {
            return src
                .CoalesceEnumerable()
                .Any(item => string.Equals(
                    item.CoalesceString(),
                    text.CoalesceString(),
                    StringComparison.InvariantCultureIgnoreCase));
        }

        public static TValue GetValueWithDefault<TKey, TValue>(this IDictionary<TKey, TValue> src, TKey key, TValue defaultValue = default)
        {
            if (!src.ContainsKey(key))
            {
                return defaultValue;
            }

            return src[key];
        }
    }
}
