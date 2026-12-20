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
  private readonly byte[]? magicAsciiBytes_;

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
    ChunkIoHelper.ValidateIncludedHeaderBytes(includedHeaderBytes);
    this.Magic = magic ?? throw new ArgumentNullException(nameof(magic));
    if (data is null) {
      throw new ArgumentNullException(nameof(data));
    }
    this.Data = data;
    this.includedHeaderBytes_ = includedHeaderBytes;
    this.magicAsciiBytes_ = ChunkIoHelper.TryBuildNonZeroAsciiBytes(magic);
  }

  public void Read(IBinaryReader br) {
    if (this.magicAsciiBytes_ is { } magicBytes) {
      br.AssertBytes(magicBytes);
    } else {
      br.AssertString(this.Magic);
    }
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
      if (isTracked) bw.MarkStartOfMember(nameof(this.Magic));
      if (this.magicAsciiBytes_ is { } magicBytes) {
        bw.WriteBytes(magicBytes);
      } else {
        bw.WriteString(this.Magic);
      }
      if (isTracked) bw.MarkEndOfMember();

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
