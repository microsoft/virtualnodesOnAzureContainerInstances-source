// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Extensions
{
    using Google.Protobuf.Collections;

    static class LabelExtensions
    {
        public static bool IsMatch(this MapField<string, string> labels, MapField<string, string> labelSelectors)
        {
            foreach (var labelSelector in labelSelectors)
            {
                if (!labels.ContainsKey(labelSelector.Key))
                {
                    return false;
                }

                if (labels[labelSelector.Key] != labelSelector.Value)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
