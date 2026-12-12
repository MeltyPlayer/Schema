namespace schema.binary;

public static partial class BinaryReaderExtensions {
  public static byte ScopedReadByteAt(this IBinaryReader br, long position) {
    var tmp = br.Position;
    try {
      br.Position = position;
      return br.ReadByte();
    } finally {
      br.Position = tmp;
    }
  }

  public static short ScopedReadInt16At(this IBinaryReader br, long position) {
    var tmp = br.Position;
    try {
      br.Position = position;
      return br.ReadInt16();
    } finally {
      br.Position = tmp;
    }
  }

  public static ushort ScopedReadUInt16At(this IBinaryReader br, long position) {
    var tmp = br.Position;
    try {
      br.Position = position;
      return br.ReadUInt16();
    } finally {
      br.Position = tmp;
    }
  }

  public static int ScopedReadInt32At(this IBinaryReader br, long position) {
    var tmp = br.Position;
    try {
      br.Position = position;
      return br.ReadInt32();
    } finally {
      br.Position = tmp;
    }
  }

  public static uint ScopedReadUInt32At(this IBinaryReader br, long position) {
    var tmp = br.Position;
    try {
      br.Position = position;
      return br.ReadUInt32();
    } finally {
      br.Position = tmp;
    }
  }

  public static string ScopedReadNullTerminatedStringAt(
      this IBinaryReader br,
      long position) {
    var tmp = br.Position;
    try {
      br.Position = position;
      return br.ReadNullTerminatedString();
    } finally {
      br.Position = tmp;
    }
  }
}