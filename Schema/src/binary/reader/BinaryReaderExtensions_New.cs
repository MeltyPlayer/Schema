namespace schema.binary;

public static partial class BinaryReaderExtensions {
  public static byte ScopedReadByteAt(this IBinaryReader br, long position) {
    var tmp = br.Position;
    br.Position = position;

    var value = br.ReadByte();

    br.Position = tmp;

    return value;
  }

  public static short ScopedReadInt16At(this IBinaryReader br, long position) {
    var tmp = br.Position;
    br.Position = position;

    var value = br.ReadInt16();

    br.Position = tmp;

    return value;
  }

  public static ushort ScopedReadUInt16At(this IBinaryReader br, long position) {
    var tmp = br.Position;
    br.Position = position;

    var value = br.ReadUInt16();

    br.Position = tmp;

    return value;
  }

  public static int ScopedReadInt32At(this IBinaryReader br, long position) {
    var tmp = br.Position;
    br.Position = position;

    var value = br.ReadInt32();

    br.Position = tmp;

    return value;
  }

  public static uint ScopedReadUInt32At(this IBinaryReader br, long position) {
    var tmp = br.Position;
    br.Position = position;

    var value = br.ReadUInt32();

    br.Position = tmp;

    return value;
  }

  public static string ScopedReadNullTerminatedStringAt(
      this IBinaryReader br,
      long position) {
    var tmp = br.Position;
    br.Position = position;

    var value = br.ReadNullTerminatedString();

    br.Position = tmp;

    return value;
  }
}