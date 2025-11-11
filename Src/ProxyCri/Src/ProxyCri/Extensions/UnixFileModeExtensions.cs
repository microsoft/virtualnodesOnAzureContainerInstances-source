// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Extensions
{

    static class UnixFileModeExtensions
    {
        static readonly Dictionary<UnixFileMode, uint> chmodConversion = new Dictionary<UnixFileMode, uint>
        {
            {UnixFileMode.UserRead,0400},
            {UnixFileMode.UserWrite,0200},
            {UnixFileMode.UserExecute,0100},
            {UnixFileMode.GroupRead,0040},
            {UnixFileMode.GroupWrite,0020},
            {UnixFileMode.GroupExecute,0010},
            {UnixFileMode.OtherRead,0004},
            {UnixFileMode.OtherWrite,0002},
            {UnixFileMode.OtherExecute,0001},
        };

        public static string ToCHMODParameter(this UnixFileMode mode)
        {
            uint result = 0;
            foreach (var flag in chmodConversion.Keys)
            {
                if (mode.HasFlag(flag))
                {
                    result += chmodConversion[flag];
                }
            }

            return result.ToString("D3");
        }
    }
}
