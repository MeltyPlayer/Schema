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
    ChunkIoHelper.ValidateIncludedHeaderBytes(includedHeaderBytes);
    if (data is null) {
      throw new ArgumentNullException(nameof(data));
    }
    this.Data = data;
    this.includedHeaderBytes_ = includedHeaderBytes;
  }

  public void Read(IBinaryReader br) {
    this.size_ = br.ReadUInt64();
    var scopedEnd = ChunkIoHelper.BeginChunkScopedRead(
        br,
        checked((long) this.size_),
        this.includedHeaderBytes_);
    try {
      var data = this.Data;
      data.Read(br);
      this.Data = data;
    } finally {
      ChunkIoHelper.EndChunkScopedRead(br, scopedEnd);
    }
  }

  public void Write(IBinaryWriter bw) {
    bw.PushContainerScope();
    try {
      var isTracked = bw.IsCurrentScopeTracked;
      if (isTracked) bw.MarkStartOfMember(nameof(this.size_));
      var patch = bw.ReservePatch(IntegerType.UInt64);
      if (isTracked) bw.MarkEndOfMember();

      if (isTracked) bw.MarkStartOfMember(nameof(this.Data));
      var startPos = bw.GetAbsolutePosition();
      this.Data.Write(bw);
      var writtenSize = bw.GetAbsolutePosition() - startPos;
      if (isTracked) bw.MarkEndOfMember();

      var adjustedLong = ChunkIoHelper.ComputeAdjustedWrittenSize(
          writtenSize,
          this.includedHeaderBytes_);
      bw.ResolvePatch(patch, adjustedLong);
      this.size_ = checked((ulong) adjustedLong);
    } finally {
      bw.PopContainerScope();
    }
  }
}

