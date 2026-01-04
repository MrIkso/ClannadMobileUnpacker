using ClannadMobileUnpacker.Utils;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace ClannadMobileUnpacker.Formats.PT2
{
    public class Pt2Unpacker
    {
        public void Convert2Png(string pt2File, string outputPng)
        {
            using (var fs = File.OpenRead(pt2File))
            using (var br = new BinaryReader(fs))
            {

                fs.Position = 4;
                ushort fullWidth = br.ReadUInt16();
                ushort fullHeight = br.ReadUInt16();
                byte cols = br.ReadByte();
                byte rows = br.ReadByte();
                fs.Position = 16;

                int tileCount = cols * rows;
                var tileInfos = new TileInfo[tileCount];

                for (int i = 0; i < tileCount; i++)
                {
                    fs.Position += 8;
                    tileInfos[i].CompressedSize = br.ReadInt32();
                    tileInfos[i].Width = br.ReadUInt16();
                    tileInfos[i].Height = br.ReadUInt16();
                }

                using (var bitmap = new Bitmap(fullWidth, fullHeight, PixelFormat.Format32bppArgb))
                {
                    int tileIdx = 0;
                    int yOffset = 0;

                    for (int r = 0; r < rows; r++)
                    {
                        int xOffset = 0;
                        int currentRowHeight = 0;

                        for (int c = 0; c < cols; c++)
                        {
                            var info = tileInfos[tileIdx++];
                            byte[] compressedData = br.ReadBytes(info.CompressedSize);
                            byte[] decompressed = Decompressor.DeLZ77CMain(compressedData);
                            WriteTileToBitmap(bitmap, decompressed, xOffset, yOffset, info.Width, info.Height);

                            xOffset += info.Width;
                            currentRowHeight = Math.Max(currentRowHeight, info.Height);
                        }
                        yOffset += currentRowHeight;
                    }
                    bitmap.Save(outputPng, ImageFormat.Png);
                }
            }
        }

        private void WriteTileToBitmap(Bitmap bmp, byte[] data, int x, int y, int tileW, int tileH)
        {
            int copyW = Math.Min(tileW, bmp.Width - x);
            int copyH = Math.Min(tileH, bmp.Height - y);

            if (copyW <= 0 || copyH <= 0)
                return;

            var rect = new Rectangle(x, y, copyW, copyH);
            var bmpData = bmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);

            try
            {
                IntPtr ptr = bmpData.Scan0;
                int tileStride = tileW * 4;
                int bmpStride = bmpData.Stride;

                for (int row = 0; row < copyH; row++)
                {
                    int srcOffset = row * tileStride;
                    // invert colors
                    for (int i = 0; i < copyW; i++)
                    {
                        int idx = srcOffset + (i * 4);
                        byte r = data[idx + 0];
                        byte g = data[idx + 1];
                        byte b = data[idx + 2];
                        byte a = data[idx + 3];

                        // ARGB -> BGRA
                        data[idx + 0] = b;
                        data[idx + 1] = g;
                        data[idx + 2] = r;
                        data[idx + 3] = a;
                    }

                    IntPtr destPtr = IntPtr.Add(ptr, row * bmpStride);
                    Marshal.Copy(data, srcOffset, destPtr, copyW * 4);
                }
            }
            finally
            {
                bmp.UnlockBits(bmpData);
            }
        }

        private struct TileInfo
        {
            public int CompressedSize;
            public ushort Width;
            public ushort Height;
        }
    }
}