using ClannadMobileUnpacker.Utils;
using System.Text;

namespace ClannadMobileUnpacker.Formats.PSB
{
    public class Disassembler
    {
        private byte[] _raw;
        private int _codeStart;
        private int _labelCount;
        private int _scriptId;
        private Stack<string> _stack = new Stack<string>();
        private static readonly Encoding SJIS = Encoding.GetEncoding("shift-jis");
        private StringBuilder sb = new StringBuilder();
        private string filePath;
        public Disassembler(string path)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
           filePath = path;
            _raw = File.ReadAllBytes(path);
            ParseHeader();
        }

        private void ParseHeader()
        {
            _codeStart = BinaryUtils.ReadInt16BE(_raw, 0);
            _labelCount = BinaryUtils.ReadInt16BE(_raw, 2);
            _scriptId = BinaryUtils.ReadInt32BE(_raw, 4);

            sb.AppendLine("==================================================");
            sb.AppendLine($" SCRIPT ID: 0x{_scriptId:X8}");
            sb.AppendLine($" LABELS: {_labelCount}");
            sb.AppendLine($" CODE START: 0x{_codeStart:X4}");
            sb.AppendLine("==================================================\n");
        }

        private string SafePop()
        {
            return _stack.Count > 0 ? _stack.Pop() : "EMPTY_STACK";
        }

        public void Run()
        {
            int ip = _codeStart;

            while (ip < _raw.Length)
            {
                int currentOffset = ip;
                byte opcode = _raw[ip];

                
                if ((opcode & 0xF0) == 0xF0)
                {
                    int payloadLen = BinaryUtils.ReadInt16BE(_raw, (ip + 1)); // read data len
                    int nextInstructionIp = ip + 3 + payloadLen;

                    if (opcode == 0xF0) // PUSH
                    {
                        HandlePush(currentOffset, ip + 3, payloadLen);
                    }
                    else if (opcode == 0xF1) // SPD (Label)
                    {
                        int labelId = BinaryUtils.ReadInt32BE(_raw, ip + 3);
                        sb.AppendLine($"\n0x{currentOffset:X4}: [LABEL_{labelId}]");
                    }
                    else // another F-comand
                    {
                        sb.AppendLine($"0x{currentOffset:X4}: DATA_BLOCK_{opcode:X2} (Len: {payloadLen})");
                    }

                    ip = nextInstructionIp; // always jump with lenght instruction
                    continue;
                }

                // MSGSEL (dynamic stask)
                if (opcode == 0x1F)
                {
                    HandleMsgSel(currentOffset);
                    ip += 1;
                    continue;
                }

                // another one-byte commands
                string name = GetOpName(opcode);
                string args = FormatArgs(opcode);

                sb.AppendLine($"0x{currentOffset:X4}: {name} {args}");
    
                ip += 1;
            }

            SaveCode();
        }

        private void HandlePush(int offset, int dataPos, int len)
        {
            StackDataType dataType = (StackDataType)_raw[dataPos];
            int payloadStart = dataPos + 1;
            string val = "???";

            switch (dataType)
            {
                case StackDataType.Int:
                    val = BinaryUtils.ReadInt32BE(_raw, payloadStart).ToString();
                    _stack.Push(val);
                    sb.AppendLine($"0x{offset:X4}: PUSH_INT {val}");
                    break;

                case StackDataType.String:
                    int strLen = BinaryUtils.ReadInt16BE(_raw, payloadStart);
                    val = SJIS.GetString(_raw, payloadStart + 2, strLen).TrimEnd('\0');
                    _stack.Push($"\"{val}\"");
                    sb.AppendLine($"0x{offset:X4}: PUSH_STR \"{val}\"");
                    break;

                case StackDataType.LocalInt:
                    string iIdx = SafePop();
                    val = $"LocalInt[{iIdx}]";
                    _stack.Push(val);
                    sb.AppendLine($"0x{offset:X4}: RESOLVE_LOCAL_INT (Index: {iIdx})");
                    break;

                case StackDataType.LocalStr:
                    string sIdx = SafePop();
                    val = $"LocalStr[{sIdx}]";
                    _stack.Push(val);
                    sb.AppendLine($"0x{offset:X4}: RESOLVE_LOCAL_STR (Index: {sIdx})");
                    break;

                case StackDataType.Global:
                    string gIdx = SafePop();
                    val = $"GlobalFlag[{gIdx}]";
                    _stack.Push(val);
                    sb.AppendLine($"0x{offset:X4}: RESOLVE_GLOBAL (Index: {gIdx})");
                    break;

                case StackDataType.None:
                    val = "NULL/NONE";
                    _stack.Push(val);
                    sb.AppendLine($"0x{offset:X4}: PUSH_EMPTY");
                    break;

                default:
                    val = $"UNKNOWN_DATA_{dataType}";
                    _stack.Push(val);
                    sb.AppendLine($"0x{offset:X4}: PUSH_DATA (Type: {(int)dataType})");
                    break;
            }
        }


        private void HandleMsgSel(int offset)
        {
            string unknown = SafePop();
            string initial = SafePop();
            int count = 0;
            int.TryParse(SafePop().Replace("\"", ""), out count);

            List<string> options = new List<string>();
            for (int i = 0; i < count; i++)
            {
                string text = SafePop();
                string label = SafePop();
                options.Add($"{text} -> {label}");
            }
            
            sb.AppendLine($"0x{offset:X4}: MSGSEL (Count: {count}, Options: {string.Join(" | ", options)})");
        }

        public static int GetArgCountForOp(byte op)
        {
            int count = op switch
            {
                // system
                0x01 => 1,
                0x02 => 1,
                0x07 => 1,
                0x08 => 1,
                0x09 => 2,
                0x0D => 1,
                0x0E => 2,
                0x0F => 2,

                // MSG
                0x10 => 4,
                0x14 => 1,
                0x15 => 1,
                0x17 => 1,
                0x18 => 1,

                // CG
                0x20 => 2,
                0x21 => 3,
                0x23 => 2,
                0x24 => 1,
                0x26 => 6,

                // sound
                0x30 => 3,
                0x31 => 1,
                0x32 => 1,
                0x38 => 3,
                0x39 => 1,
                0x3A => 1,
                0x3B => 2,

                // mathematic (завжди 2 операнди, крім NOT)
                0xB0 => 2,
                0xB1 => 2,
                0xB2 => 2,
                0xB3 => 2,
                0xB4 => 2,
                0xB5 => 2,
                0xB6 => 2,
                0xB8 => 2,
                0xB9 => 2,
                0xBA => 2,
                0xBB => 2,
                0xBC => 2,
                0xBD => 2,
                0xBE => 2,
                0xBF => 2,
                0xB7 => 1, // NOT

                // memory
                0x49 => 3,
                0x4A => 3,
                0x4B => 2,
                0xA2 => 2, // POP/ASSIGN (Index, Value)
                0xA3 => 1, // IF (Result)

                _ => 0
            };

            return count;
        }

        private string FormatArgs(byte op)
        {
            // Determine the number of arguments for each command from the stack
            int count = GetArgCountForOp(op);
            if (count == 0)
                return "";

            List<string> args = new List<string>();
            for (int i = 0; i < count; i++)
            {
                args.Add(SafePop());
            }

            return "(" + string.Join(", ", args) + ")";
        }

        private string GetOpName(byte op)
        {
            return op switch
            {
                // System / Control
                0xF0 => "PUSH",
                0xF1 => "SPD",         // Script Pointer Definition
                0xA2 => "POP",         // ASSIGN
                0xA3 => "IF",
                0xA4 => "LMK",         // Logic Mark / RETURN
                0x01 => "TITLE",
                0x02 => "CHAPTER",
                0x07 => "PREFONT",
                0x08 => "PRELOAD",
                0x09 => "FARCALL",     // Call another script
                0x0A => "FARRETURN",
                0x0B => "VAR_CLEAR",
                0x0C => "SYSJUMP",     // Original 12
                0x0D => "JUMP",        // Original 13
                0x0E => "FARJUMP",
                0x0F => "WAIT",        // Original 15

                // Messages
                0x10 => "MSG",
                0x11 => "MSGSTART",
                0x12 => "MSGWAITBUTTON",
                0x14 => "MSGCLEAR",
                0x15 => "MSGCOLOR",
                0x16 => "MSGCLOSE",
                0x17 => "MSGSIZE",
                0x18 => "MSGFRAMETYPE",
                0x1F => "MSGSEL",

                // Graphics (CG)
                0x20 => "CGLOAD",
                0x21 => "CGATTRIBUTE",
                0x23 => "CGFADE",
                0x24 => "CGDEL",
                0x26 => "CGSCROLL",    // Original 38

                // Sound (BGM / PCM)
                0x30 => "BGMPLAY",
                0x31 => "BGMSTOP",
                0x32 => "BGMVOLUME",
                0x38 => "PCMPLAY",     // Voice
                0x39 => "PCMSTOP",     // 57
                0x3A => "PCMVOLUME",   // 58
                0x3B => "WAITPCM",     // 59

                // Effects and Animation
                0x40 => "EF_SHAKE",    // 64
                0x41 => "VIBRATION",   // 65
                0x42 => "ACHIEVEMENT", // 66
                0x44 => "MOVPLAY",     // 68
                0x45 => "ANIME_CLEAR", // 69
                0x46 => "ANIME_ADD",   // 70
                0x47 => "ANIME_START", // 71
                0x48 => "ANIME_STOP",  // 72

                // Events and Memory
                0x49 => "EVENT_MEMREAD",  // 73
                0x4A => "EVENT_MEMWRITE", // 74
                0x4B => "EVENT_EXEC",     // 75
                0x50 => "STRPOS",         // 80
                0x51 => "STRLEN",         // 81

                // Math (Opcodes 0xB0 - 0xBF)
                0xB0 => "ADD(+)",      // -80
                0xB1 => "SUB(-)",      // -79
                0xB2 => "MUL(*)",      // -78
                0xB3 => "DIV(/)",      // -77
                0xB4 => "MOD(%)",      // -76
                0xB5 => "AND(&)",      // -75
                0xB6 => "OR(|)",       // -74
                0xB7 => "NOT(!)",      // -73
                0xB8 => "EQ(==)",      // -72
                0xB9 => "NEQ(!=)",     // -71
                0xBA => "GEQ(>=)",     // -70
                0xBB => "LEQ(<=)",     // -69
                0xBC => "GT(>)",       // -68
                0xBD => "LT(<)",       // -67
                0xBE => "LAND(&&)",    // -66
                0xBF => "LOR(||)",     // -65

                0xE0 => "DEBUG_PRINT", // -32

                _ => $"UNKNOWN_0x{op:X2}"
            };
        }

        private void SaveCode()
        {
            string fileDir = Path.GetDirectoryName(filePath);
            string fimeName = Path.GetFileNameWithoutExtension(filePath);
            string savePath = Path.Combine(fileDir, fimeName + ".txt");
            File.WriteAllText(savePath, sb.ToString(), Encoding.UTF8);
            Console.WriteLine($"Disaamebled code saved to: {savePath}");
            sb.Clear();
        }
        
    }

}
