using System;

using schema.binary.attributes;


namespace schema.binary.types.data;

/// <summary>
///   UInt32 size-prefixed chunk wrapper containing <see cref="Data"/>.
/// </summary>
[BinarySchema]
[TrackMemberScopes]
public partial class SizedChunk32<T> : ISizedChunk<T>
    where T : IBinaryConvertible, new() {
  [Ignore]
  private readonly int includedHeaderBytes_;

  [Ignore]
  private uint size_;

  [Ignore]
  public uint Size => this.size_;

  public T Data { get; set; }

  public SizedChunk32() : this(0) { }

  public SizedChunk32(int includedHeaderBytes)
      : this(new T(), includedHeaderBytes) { }

  public SizedChunk32(T data, int includedHeaderBytes = 0) {
    if (data is null) {
      throw new ArgumentNullException(nameof(data));
    }
    this.Data = data;
    this.includedHeaderBytes_ = includedHeaderBytes;
  }

  public void Read(IBinaryReader br) {
    this.size_ = br.ReadUInt32();
    ChunkIoHelper.ReadScopedPayload(
        br,
        this.size_,
        this.includedHeaderBytes_,
        (r, _) => {
          var data = this.Data;
          data.Read(r);
          this.Data = data;
        });
  }

  public void Write(IBinaryWriter bw) {
    var adjustedLong = ChunkIoHelper.WritePatchedPayload(
        bw,
        IntegerType.UInt32,
        nameof(this.size_),
        nameof(this.Data),
        this.includedHeaderBytes_,
        () => this.Data.Write(bw));
    this.size_ = checked((uint) adjustedLong);
  }
}
