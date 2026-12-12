using System;
using System.IO;
using schema.binary.attributes;


namespace schema.binary.types.data;

[BinarySchema]
public partial class PassThruUInt32SizedSection<T> : ISizedSection<T>
    where T : IBinaryConvertible {
  [Ignore]
  private readonly int tweakSize_;

  [Ignore]
  private uint size_;

  [Ignore]
  public uint Size => this.size_;

  public T Data { get; }

  public PassThruUInt32SizedSection(T data) {
    this.Data = data;
  }

  public PassThruUInt32SizedSection(T data, int tweakSize) {
    this.Data = data;
    this.tweakSize_ = tweakSize;
  }

  public void Read(IBinaryReader br) {
    this.size_ = br.ReadUInt32();

    var useSize = (long) this.size_ + this.tweakSize_;
    if (useSize < 0) {
      throw new InvalidDataException(
          $"Adjusted section size ({useSize}) cannot be negative.");
    }

    var basePosition = br.Position;
    br.ScopedReadAt(br.Position, useSize, () => this.Data.Read(br));
    br.Position = basePosition + useSize;
  }

  public void Write(IBinaryWriter bw) {
    bw.PushContainerScope();
    try {
      bw.MarkStartOfMember(nameof(this.size_));
      var patch = bw.ReservePatch(SchemaIntegerType.UInt32);
      bw.MarkEndOfMember();

      bw.MarkStartOfMember(nameof(this.Data));
      var writtenSize = bw.ScopedWrite(() => this.Data.Write(bw));
      bw.MarkEndOfMember();

      var adjustedSizeLong = writtenSize - this.tweakSize_;
      var adjustedSize = checked((uint) adjustedSizeLong);
      this.size_ = adjustedSize;
      bw.ResolvePatch(patch, adjustedSize);
    } finally {
      bw.PopContainerScope();
    }
  }
}