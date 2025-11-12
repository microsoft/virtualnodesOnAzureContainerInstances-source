// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Utility
{
    using Mono.Unix.Native;

    static class UnixHelper
    {
        static readonly Dictionary<FilePermissions, uint> chmodConversion = new Dictionary<FilePermissions, uint>
        {
            {FilePermissions.S_IRUSR,0400},
            {FilePermissions.S_IWUSR,0200},
            {FilePermissions.S_IXUSR,0100},
            {FilePermissions.S_IRGRP,0040},
            {FilePermissions.S_IWGRP,0020},
            {FilePermissions.S_IXGRP,0010},
            {FilePermissions.S_IROTH,0004},
            {FilePermissions.S_IWOTH,0002},
            {FilePermissions.S_IXOTH,0001},
        };

        public static string GetFileMode(string path)
        {
            var errorCode = Mono.Unix.Native.Syscall.lstat(path, out var stat);
            if (errorCode != 0)
            {
                throw new InvalidOperationException($"Error retrieving file mode. Error: '{errorCode}'");
            }


            return stat.st_mode.ToCHMODParameter();
        }

        private static string ToCHMODParameter(this FilePermissions mode)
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
