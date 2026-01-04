using System;

namespace ClannadMobileUnpacker.Utils
{
    public static class Decompressor
    {

        public static byte[] DeLZ77CMain(byte[] input)
        {
            if (input == null || input.Length < 4)
                return null;

            int decompSize = input[0] | (input[1] << 8) | (input[2] << 16);
            byte flag = input[3];
            int bitLen = flag & 0x0F;

            int threshold = ((flag & 0x40) != 0) ? (1 << bitLen) - 1 : -1;

            byte[] output = new byte[decompSize];
            int outPos = 0;
            int inPos = 4;

            uint maskCount = 0xFFFF;

            while (outPos < decompSize && inPos < input.Length)
            {
                if (maskCount == 0xFFFF)
                {
                    if (inPos + 2 > input.Length) break;
                    maskCount = (uint)(input[inPos] | (input[inPos + 1] << 8)) | 0xFFFF0000;
                    inPos += 2;
                }

                if ((maskCount & 1) != 0)
                {
                    output[outPos++] = input[inPos++];
                }
                else
                {
                    if (inPos + 2 > input.Length)
                        break;

                    ushort word = (ushort)(input[inPos] | (input[inPos + 1] << 8));
                    int len = word & ((1 << bitLen) - 1);
                    int dist = word >> bitLen;

                    if (dist != 0)
                    {
                        inPos += 2;
                    }
                    else
                    {
                        if (inPos + 4 > input.Length)
                            break;
                        dist = (ushort)(input[inPos + 2] | (input[inPos + 3] << 8));
                        inPos += 4;
                    }

                    if (len == threshold && threshold != -1)
                    {
                        if (inPos < input.Length)
                        {
                            len += input[inPos++];
                        }
                    }

                    int count = len + 3;
                    int src = outPos - dist;
                    if (src < 0)
                        break;
                    for (int i = 0; i < count && outPos < decompSize; i++)
                    {
                        output[outPos++] = output[src + i];
                    }
                }

                maskCount >>= 1;
            }

            return output;
        }
    }
}