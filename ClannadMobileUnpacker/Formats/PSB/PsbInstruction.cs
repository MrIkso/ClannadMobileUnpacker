
namespace ClannadMobileUnpacker.Formats.PSB
{
    public class PsbInstruction
    {
        public int OldOffset { get; set; }
        public int NewOffset { get; set; }
        public byte Opcode { get; set; }
        public byte[] Data { get; set; }
        public string StringValue { get; set; }
        public int? IntValue { get; set; }
        public bool IsString => StringValue != null;
        public bool IsIntLiteral => IntValue != null && Opcode == 0xF0;
    }
}