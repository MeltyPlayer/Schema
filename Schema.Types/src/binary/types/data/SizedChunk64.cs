using System;

using schema.binary.attributes;


namespace schema.binary.types.data;

/// <summary>
///   UInt64 size-prefixed chunk wrapper containing <see cref="Data"/>.
/// </summary>
[BinarySchema]
[TrackMemberScopes]
public partial class SizedChunk64<T> : ISizedChunk<T>
    where T : IBinaryConvertible, new() {
  [Ignore]
  private readonly int includedHeaderBytes_;

  [Ignore]
  private ulong size_;

  [Ignore]
  public ulong Size => this.size_;

  public T Data { get; set; }

  public SizedChunk64() : this(0) { }

  public SizedChunk64(int includedHeaderBytes)
      : this(new T(), includedHeaderBytes) { }

  public SizedChunk64(T data, int includedHeaderBytes = 0) {
    if (data is null) {
      throw new ArgumentNullException(nameof(data));
    }
    this.Data = data;
    this.includedHeaderBytes_ = includedHeaderBytes;
  }

  public void Read(IBinaryReader br) {
    this.size_ = br.ReadUInt64();
    ChunkIoHelper.ReadScopedPayload(
        br,
        checked((long) this.size_),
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
        IntegerType.UInt64,
        nameof(this.size_),
        nameof(this.Data),
        this.includedHeaderBytes_,
        () => this.Data.Write(bw));
    this.size_ = checked((ulong) adjustedLong);
  }
}

