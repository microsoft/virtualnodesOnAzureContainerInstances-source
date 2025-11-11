// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace VirtualCriClient.Common.Extensions
{
    using System.Diagnostics;

    public static class ActivityExtensions
    {
        public static Activity SpinNewActivity(
            this Activity activity,
            KeyValuePair<string, string>[] tagsToAdd = null,
            KeyValuePair<string, string>[] tagsToUpdate = null)
        {
            var newActivity = new Activity(Guid.NewGuid().ToString());
            var newTags = new Dictionary<string, string>();
            foreach (var tag in (activity?.Tags).CoalesceEnumerable())
            {
                newTags[tag.Key] = tag.Value;
            }

            foreach (var tag in tagsToUpdate.CoalesceEnumerable())
            {
                newTags[tag.Key] = tag.Value;
            }

            foreach (var tag in tagsToAdd.CoalesceEnumerable())
            {
                if (newTags.ContainsKey(tag.Key))
                {
                    continue;
                }

                newTags[tag.Key] = tag.Value;
            }

            foreach (var tag in newTags)
            {
                if (!string.IsNullOrWhiteSpace(tag.Value))
                {
                    newActivity.AddTag(tag.Key, tag.Value);
                }
            }

            return newActivity;
        }

    }
}
