using ClannadMobileUnpacker.Utils;
using CsvHelper;
using System.Globalization;
using System.Text;

namespace ClannadMobileUnpacker.Formats.PSB
{
    public class PsbEditor
    {
        private byte[] _originalRaw;
        public List<PsbInstruction> Instructions = new List<PsbInstruction>();
        private List<int> _jumpTable = new List<int>();
        private byte[] _headerPrefix; 
        private byte[] _headerPadding;
        private int _scriptId;
        private int _extraTableOffset;
        private int _codeStart;
        private static readonly Encoding SJIS = Encoding.GetEncoding("shift-jis");

        public PsbEditor(string path)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            _originalRaw = File.ReadAllBytes(path);
        }

        public void DisassembleForEditing()
        {
            _codeStart = BinaryUtils.ReadInt16BE(_originalRaw, 0);
            int labelCount = BinaryUtils.ReadInt16BE(_originalRaw,2);
            _scriptId = BinaryUtils.ReadInt32BE(_originalRaw, 4);

            _headerPrefix = new byte[16];
            Array.Copy(_originalRaw, 0, _headerPrefix, 0, 16);

            // Jump Table
            _jumpTable.Clear();
            for (int i = 0; i < labelCount; i++)
            {
                _jumpTable.Add(BinaryUtils.ReadInt32BE(_originalRaw, 16 + i * 4));
            }

            // Padding
            int tableEnd = 16 + labelCount * 4;
            int padSize = _codeStart - tableEnd;
            _headerPadding = padSize > 0 ? _originalRaw.Skip(tableEnd).Take(padSize).ToArray() : new byte[0];

            Instructions.Clear();
            int ip = _codeStart;

            while (ip < _originalRaw.Length)
            {
                byte opcode = _originalRaw[ip];
                var instr = new PsbInstruction { OldOffset = ip, Opcode = opcode };

                if ((opcode & 0xF0) == 0xF0)
                {
                    if (ip + 2 >= _originalRaw.Length)
                    {
                        break;
                    }
                    int payloadLen = BinaryUtils.ReadInt16BE(_originalRaw,ip + 1);
                    int totalLen = payloadLen + 3;

                    if (ip + totalLen > _originalRaw.Length)
                    {
                        totalLen = _originalRaw.Length - ip;
                    }
                    instr.Data = _originalRaw.Skip(ip).Take(totalLen).ToArray();

                    if (opcode == 0xF0 && totalLen >= 4)
                    {
                        byte type = _originalRaw[ip + 3];
                        if (type == 1 && totalLen >= 8)
                        {
                            instr.IntValue = BinaryUtils.ReadInt32BE(_originalRaw, ip + 4);
                        }
                        else if (type == 2 && totalLen >= 6)
                        {
                            int sLen = BinaryUtils.ReadInt16BE(_originalRaw,ip + 4);
                            if (ip + 6 + sLen <= _originalRaw.Length)
                            {
                                instr.StringValue = SJIS.GetString(_originalRaw, ip + 6, sLen).TrimEnd('\0');
                            }
                        }
                    }
                    ip += totalLen;
                }
                else
                {
                    instr.Data = new byte[] { opcode };
                    ip += 1;
                }
                Instructions.Add(instr);
            }
        }

        public void Rebuild(Dictionary<int, string> translatedStrings, string outputPath)
        {
            int currentOffset = _codeStart;
            var offsetMap = new Dictionary<int, int>();
            foreach (var instr in Instructions)
            {
                instr.NewOffset = currentOffset;
                offsetMap[instr.OldOffset] = instr.NewOffset;

                if (instr.IsString && translatedStrings.TryGetValue(instr.OldOffset, out string text))
                {
                    instr.StringValue = text;
                    byte[] b = SJIS.GetBytes(text);
                    currentOffset += b.Length + 7;
                }
                else if (instr.IsIntLiteral)
                {
                    currentOffset += 8;
                }
                else
                {
                    currentOffset += instr.Data.Length;
                }
            }

            foreach (var instr in Instructions.Where(x => x.IsIntLiteral))
            {
                int targetOldAbs = _codeStart + instr.IntValue.Value;
                if (offsetMap.TryGetValue(targetOldAbs, out int targetNewAbs))
                {
                    instr.IntValue = targetNewAbs - _codeStart;
                }
            }

            using (var ms = new MemoryStream())
            {
                ms.Write(_headerPrefix, 0, 16);

                foreach (var oldRel in _jumpTable)
                {
                    int oldAbs = _codeStart + oldRel;
                    int newRel = offsetMap.TryGetValue(oldAbs, out int newAbs) ? newAbs - _codeStart : oldRel;
                    WriteInt32BE(ms, newRel);
                }

                ms.Write(_headerPadding, 0, _headerPadding.Length);

                // Bytecode
                foreach (var instr in Instructions)
                {
                    if (instr.IsString && translatedStrings.ContainsKey(instr.OldOffset))
                    {
                        byte[] b = SJIS.GetBytes(instr.StringValue);
                        ms.WriteByte(0xF0);
                        WriteInt16BE(ms, (short)(b.Length + 4));
                        ms.WriteByte(0x02);
                        WriteInt16BE(ms, (short)b.Length);
                        ms.Write(b, 0, b.Length);
                        ms.WriteByte(0x00);
                    }
                    else if (instr.IsIntLiteral)
                    {
                        ms.WriteByte(0xF0);
                        WriteInt16BE(ms, 5);
                        ms.WriteByte(0x01);
                        WriteInt32BE(ms, instr.IntValue.Value);
                    }
                    else ms.Write(instr.Data, 0, instr.Data.Length);
                }

                File.WriteAllBytes(outputPath, ms.ToArray());
            }
            
        }

        public void BuildFromCsv(string csvPath, string outputPath)
        {
            var translations = new Dictionary<int, string>();
            if (File.Exists(csvPath))
            {
                using (var reader = new StreamReader(csvPath, Encoding.UTF8))
                using (var csv = new CsvReader(reader, CultureInfo.InvariantCulture))
                    foreach (var record in csv.GetRecords<PsbTranslationRow>())
                    {
                        if (!string.IsNullOrWhiteSpace(record.Translated))
                        {
                            translations[int.Parse(record.Offset, NumberStyles.HexNumber)] = record.Translated;
                        }
                    }
            }

            Rebuild(translations, outputPath);
            Console.WriteLine($"[Success] Rebuilt: {outputPath}");
        }

        private void WriteInt16BE(Stream s, short value)
        {
            s.WriteByte((byte)(value >> 8)); 
            s.WriteByte((byte)value);
        }

        private void WriteInt32BE(Stream s, int value)
        {
            s.WriteByte((byte)(value >> 24)); 
            s.WriteByte((byte)(value >> 16));
            s.WriteByte((byte)(value >> 8));
            s.WriteByte((byte)value);
        }

        public void ExportToCsv(string csvPath)
        {
            var records = Instructions.Where(x => x.IsString)
                .Select(x => new PsbTranslationRow 
                {
                    Offset = x.OldOffset.ToString("X4"),
                    Original = x.StringValue,
                    Translated = "" 
                }).ToList();
            using (var writer = new StreamWriter(csvPath, false, Encoding.UTF8))
            using (var csv = new CsvWriter(writer, CultureInfo.InvariantCulture))
                csv.WriteRecords(records);
        }
    }
}