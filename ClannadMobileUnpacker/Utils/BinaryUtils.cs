using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ClannadMobileUnpacker.Utils
{
    internal class BinaryUtils
    {
        public static ushort ReadUInt16LE(byte[] data, int off)
        {
            return (ushort)(data[off] | data[off + 1] << 8);
        }

        public static int ReadInt32LE(byte[] data, int off)
        {
            return data[off] | data[off + 1] << 8 | data[off + 2] << 16 | data[off + 3] << 24;
        }

        public static short ReadInt16BE(byte[] data, int offset) => (short)(data[offset] << 8 | data[offset + 1]);
        public static int ReadInt32BE(byte[] data, int offset) => data[offset] << 24 | data[offset + 1] << 16 | data[offset + 2] << 8 | data[offset + 3];

    }
}
