// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Utility
{
    public static class MathUtility
    {

        /// <summary>
        /// Shift with rotation
        /// </summary>
        /// <param name="value">Value</param>
        /// <param name="shift">Shift</param>
        /// <param name="min">Minimum inclusive</param>
        /// <param name="max">Maximum inclusive</param>
        public static int Shift(int value, int shift, int min, int max)
        {
            value = value + shift;
            if (value < min)
            {
                var rotation = Math.Abs(min - value);
                value = max - rotation + 1;
            }
            else if (value > max)
            {
                value = value - max + min - 1;
            }

            return value;
        }

        public static int Bin(int bucket, int value)
        {
            var mod = value % bucket;
            return value - mod;
        }

        public static uint RotateLeft32(this uint value, int count)
        {
            return value << count | value >> 32 - count;
        }

        public static ulong RotateLeft64(this ulong value, int count)
        {
            return value << count | value >> 64 - count;
        }
    }
}
