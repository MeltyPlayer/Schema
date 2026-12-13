using System;

using schema.binary.attributes;


namespace schema.binary.types.data;

/// <summary>
///   Fallback chunk consisting of a 4-byte <see cref="FourCc"/> magic header,
///   a UInt32 size field, and raw <see cref="Data"/> bytes.
/// </summary>
[BinarySchema]
public partial class UnknownChunk : IBinaryConvertible {
  [Ignore]
  private readonly int includedHeaderBytes_;

  [Ignore]
  private uint size_;

  public FourCc Magic { get; set; }

  [Ignore]
  public uint Size => this.size_;

  [Ignore]
  public byte[] Data { get; set; }

  public UnknownChunk() : this(0) { }

  public UnknownChunk(int includedHeaderBytes)
      : this(default, [], includedHeaderBytes) { }

  public UnknownChunk(FourCc magic, byte[] data, int includedHeaderBytes = 0) {
    this.Magic = magic;
    this.Data = data ?? throw new ArgumentNullException(nameof(data));
    this.includedHeaderBytes_ = includedHeaderBytes;
    this.size_ = checked((uint) (this.Data.Length + includedHeaderBytes));
  }

  public void Read(IBinaryReader br) {
    var magic = this.Magic;
    magic.Read(br);
    this.Magic = magic;

    this.size_ = br.ReadUInt32();
    ChunkIoHelper.ReadScopedPayload(
        br,
        this.size_,
        this.includedHeaderBytes_,
        (r, useSize) => this.Data = r.ReadBytes(useSize));
  }

  public void Write(IBinaryWriter bw) {
    var adjustedLong = ChunkIoHelper.WritePatchedPayload(
        bw,
        IntegerType.UInt32,
        nameof(this.size_),
        nameof(this.Data),
        this.includedHeaderBytes_,
        () => bw.WriteBytes(this.Data),
        w => {
          w.MarkStartOfMember(nameof(this.Magic));
          this.Magic.Write(w);
          w.MarkEndOfMember();
        });
    this.size_ = checked((uint) adjustedLong);
  }
}
