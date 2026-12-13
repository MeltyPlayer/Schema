using System.IO;

using schema.binary.attributes;


namespace schema.binary.types.data;

/// <summary>
///   UInt32 size-prefixed chunk wrapper containing <see cref="Data"/>.
/// </summary>
[BinarySchema]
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
    this.Data = data;
    this.includedHeaderBytes_ = includedHeaderBytes;
  }

  public void Read(IBinaryReader br) {
    this.size_ = br.ReadUInt32();

    var useSize = (long) this.size_ - this.includedHeaderBytes_;
    if (useSize < 0) {
      throw new InvalidDataException(
          $"Adjusted chunk size ({useSize}) cannot be negative.");
    }

    var basePosition = br.Position;
    br.ScopedReadAt(br.Position,
                    useSize,
                    () => {
                      var data = this.Data;
                      data.Read(br);
                      this.Data = data;
                    });
    br.Position = basePosition + useSize;
  }

  public void Write(IBinaryWriter bw) {
    bw.PushContainerScope();
    try {
      bw.MarkStartOfMember(nameof(this.size_));
      var patch = bw.ReservePatch(IntegerType.UInt32);
      bw.MarkEndOfMember();

      bw.MarkStartOfMember(nameof(this.Data));
      var writtenSize = bw.ScopedWrite(() => this.Data.Write(bw));
      bw.MarkEndOfMember();

      var adjustedSizeLong = writtenSize + this.includedHeaderBytes_;
      var adjustedSize = checked((uint) adjustedSizeLong);
      this.size_ = adjustedSize;
      bw.ResolvePatch(patch, adjustedSize);
    } finally {
      bw.PopContainerScope();
    }
  }
}
