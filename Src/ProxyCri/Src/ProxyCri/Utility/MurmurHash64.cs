// Copyright (c) Microsoft Corporation.
// Licensed under the MIT license.

namespace ProxyCri.Utility
{
    class MurmurHash64
    {
        public static string Hash(byte[] data, uint seed = 0)
        {
            const uint C1 = 0x239b961b;
            const uint C2 = 0xab0e9789;
            const uint C3 = 0x561ccd1b;
            const uint C4 = 0x0bcaa747;
            const uint C5 = 0x85ebca6b;
            const uint C6 = 0xc2b2ae35;

            var length = data.Length;

            unchecked
            {
                var h1 = seed;
                var h2 = seed;

                var index = 0;
                while (index + 7 < length)
                {
                    var k1 = (uint)(data[index + 0] | data[index + 1] << 8 | data[index + 2] << 16 | data[index + 3] << 24);
                    var k2 = (uint)(data[index + 4] | data[index + 5] << 8 | data[index + 6] << 16 | data[index + 7] << 24);

                    k1 *= C1;
                    k1 = k1.RotateLeft32(15);
                    k1 *= C2;
                    h1 ^= k1;
                    h1 = h1.RotateLeft32(19);
                    h1 += h2;
                    h1 = h1 * 5 + C3;

                    k2 *= C2;
                    k2 = k2.RotateLeft32(17);
                    k2 *= C1;
                    h2 ^= k2;
                    h2 = h2.RotateLeft32(13);
                    h2 += h1;
                    h2 = h2 * 5 + C4;

                    index += 8;
                }

                var tail = length - index;
                if (tail > 0)
                {
                    var k1 = tail >= 4 ? (uint)(data[index + 0] | data[index + 1] << 8 | data[index + 2] << 16 | data[index + 3] << 24) :
                              tail == 3 ? (uint)(data[index + 0] | data[index + 1] << 8 | data[index + 2] << 16) :
                              tail == 2 ? (uint)(data[index + 0] | data[index + 1] << 8) :
                                            data[index + 0];

                    k1 *= C1;
                    k1 = k1.RotateLeft32(15);
                    k1 *= C2;
                    h1 ^= k1;

                    if (tail > 4)
                    {
                        var k2 = tail == 7 ? (uint)(data[index + 4] | data[index + 5] << 8 | data[index + 6] << 16) :
                                  tail == 6 ? (uint)(data[index + 4] | data[index + 5] << 8) :
                                                data[index + 4];

                        k2 *= C2;
                        k2 = k2.RotateLeft32(17);
                        k2 *= C1;
                        h2 ^= k2;
                    }
                }

                h1 ^= (uint)length;
                h2 ^= (uint)length;

                h1 += h2;
                h2 += h1;

                h1 ^= h1 >> 16;
                h1 *= C5;
                h1 ^= h1 >> 13;
                h1 *= C6;
                h1 ^= h1 >> 16;

                h2 ^= h2 >> 16;
                h2 *= C5;
                h2 ^= h2 >> 13;
                h2 *= C6;
                h2 ^= h2 >> 16;

                h1 += h2;
                h2 += h1;

                return ((ulong)h2 << 32 | h1).ToString("X16");
            }
        }
    }
}
