using System;

using System;

using schema.binary.attributes;


namespace schema.binary.types.data;

/// <summary>
///   Magic-prefixed and UInt64 size-prefixed chunk wrapper containing <see cref="Data"/>.
/// </summary>
[BinarySchema]
[TrackMemberScopes]
public partial class MagicChunk64<T> : IMagicChunk<T>, ISizedChunk<T>
    where T : IBinaryConvertible, new() {
  [Ignore]
  private readonly int includedHeaderBytes_;

  [Ignore]
  private ulong size_;

  [Ignore]
  public string Magic { get; }

  [Ignore]
  public ulong Size => this.size_;

  public T Data { get; set; }

  public MagicChunk64(string magic, int includedHeaderBytes = 0)
      : this(magic, new T(), includedHeaderBytes) { }

  public MagicChunk64(string magic, T data, int includedHeaderBytes = 0) {
    this.Magic = magic ?? throw new ArgumentNullException(nameof(magic));
    if (data is null) {
      throw new ArgumentNullException(nameof(data));
    }
    this.Data = data;
    this.includedHeaderBytes_ = includedHeaderBytes;
  }

  public void Read(IBinaryReader br) {
    br.AssertString(this.Magic);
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
        () => this.Data.Write(bw),
        w => {
          w.MarkStartOfMember(nameof(this.Magic));
          w.WriteString(this.Magic);
          w.MarkEndOfMember();
        });
    this.size_ = checked((ulong) adjustedLong);
  }
}
