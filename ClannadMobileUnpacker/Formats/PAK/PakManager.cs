using ClannadMobileUnpacker.Utils;

namespace ClannadMobileUnpacker.Formats.PAK
{
    public class PakEntry
    {
        public uint Hash { get; set; }
        public int PakId { get; set; }
        public long Offset { get; set; }
        public int Size { get; set; }

        public override string ToString()
        {
            return $"[Pak {PakId:D2}] Hash: {Hash:X8} | Offset: 0x{Offset:X8} | Size: {Size} bytes";
        }
    }

    public class PakManager
    {
        private byte[] _tblData;
        private string _baseDir;
        private string _archiveName;

        // header .tbl
        public int FileCount { get; set; }
        private int _headerSize;
        private int _hashShift;
        private uint _crcSeed;

        public List<PakEntry> Entries = new List<PakEntry>();

        public PakManager(string tblPath)
        {
            _tblData = File.ReadAllBytes(tblPath);
            _baseDir = Path.GetDirectoryName(tblPath);
            _archiveName = Path.GetFileNameWithoutExtension(tblPath);
            ParseTable();
        }


        private void ParseTable()
        {
            // read header, first 16 bytes
            // 0-1: Magic Number (0x5050 / 'PP')
            ushort magic = BinaryUtils.ReadUInt16LE(_tblData, 0);
            if (magic != 0x5050)
                throw new Exception("Invalid header (extepted 'PP')");

            // 2-3: Header Size
            _headerSize = BinaryUtils.ReadUInt16LE(_tblData,2);

            // 4-7: File Count
            FileCount = BinaryUtils.ReadInt32LE(_tblData, 4);

            // 8-9: Unknown / Flags
            int unknownField = BinaryUtils.ReadUInt16LE(_tblData,8);

            // 10-11: Hash Shift 
            _hashShift = BinaryUtils.ReadUInt16LE(_tblData,10);

            // 12-15: CRC Seed
            _crcSeed = (uint)BinaryUtils.ReadInt32LE(_tblData, 12);

            Console.WriteLine($"[Header Check]");
            Console.WriteLine($"  File Count: {FileCount}");
            Console.WriteLine($"  Header Size: {_headerSize} bytes");
            Console.WriteLine($"  CRC Seed: 0x{_crcSeed:X8}");
            Console.WriteLine($"  Unknown Field: {unknownField}");

            // read file info, 77 bits size
            for (int i = 0; i < FileCount; i++)
            {
                int bitStart = _headerSize * 8 + i * 77;

                var entry = new PakEntry
                {
                    Hash = (uint)ReadBits(bitStart, 28),
                    PakId = ReadBits(bitStart + 28, 4),
                    Offset = (long)ReadBits(bitStart + 32, 20) * 2048,
                    Size = ReadBits(bitStart + 52, 25)
                };
                Entries.Add(entry);
            }
        }


        public byte[] ExtractFileByName(string fileName)
        {
            long targetHash = CalculateScrambledHash(fileName);
            var entry = Entries.Find(x => x.Hash == targetHash);

            if (entry == null)
                return null;
            return ExtractEntry(entry);
        }

        public byte[] ExtractEntry(PakEntry entry)
        {
            string pakName = Path.Combine(_baseDir, $"{_archiveName}{entry.PakId:D2}.pak");
            if (!File.Exists(pakName))
                return null;

            using (var fs = new FileStream(pakName, FileMode.Open, FileAccess.Read))
            {
                byte[] buffer = new byte[entry.Size];
                fs.Seek(entry.Offset, SeekOrigin.Begin);
                fs.Read(buffer, 0, entry.Size);
                return buffer;
            }
        }

        private int ReadBits(int bitOffset, int bitCount)
        {
            int byteIdx = bitOffset / 8;
            int bitIdx = bitOffset % 8;
            long buffer = 0;

            for (int i = 0; i < 8 && byteIdx + i < _tblData.Length; i++)
            {
                buffer |= (long)_tblData[byteIdx + i] << 56 - i * 8;
            }

            buffer <<= bitIdx;
            return (int)((ulong)buffer >> 64 - bitCount);
        }

        public uint CalculateScrambledHash(string name)
        {
            uint crc = Crc32Algorithm.Calculate(name, _crcSeed);
            int shift = _hashShift >> 1 & 31;
            uint scrambled = crc << 32 - shift | crc >> shift;

            return scrambled & 0x0FFFFFFF;
        }

    }
}

