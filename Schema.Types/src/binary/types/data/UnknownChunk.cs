using System;

namespace schema.binary.types.data;

/// <summary>
///   Fallback chunk consisting of a 4-byte <see cref="FourCc"/> magic header,
///   a UInt32 size field, and raw <see cref="Data"/> bytes.
/// </summary>
public class UnknownChunk : IBinaryConvertible {
  private readonly int includedHeaderBytes_;

  private uint size_;

  public FourCc Magic { get; set; }

  public uint Size => this.size_;

  public byte[] Data { get; set; }

  public UnknownChunk() : this(0) { }

  public UnknownChunk(int includedHeaderBytes)
      : this(default, [], includedHeaderBytes) { }

  public UnknownChunk(FourCc magic, byte[] data, int includedHeaderBytes = 0) {
    ChunkIoHelper.ValidateIncludedHeaderBytes(includedHeaderBytes);
    this.Magic = magic;
    this.Data = data ?? throw new ArgumentNullException(nameof(data));
    this.includedHeaderBytes_ = includedHeaderBytes;
    this.size_ = checked((uint) ((long) this.Data.Length + includedHeaderBytes));
  }

  public void Read(IBinaryReader br) {
    var magic = this.Magic;
    magic.Read(br);
    this.Magic = magic;

    this.size_ = br.ReadUInt32();
    var useSizeLong = (long) this.size_ - this.includedHeaderBytes_;
    if (useSizeLong < 0) {
      throw new System.IO.InvalidDataException(
          $"Adjusted chunk size ({useSizeLong}) cannot be negative.");
    }
    var useSize = checked((int) useSizeLong);
    var scopedEnd = ChunkIoHelper.BeginChunkScopedRead(
        br,
        this.size_,
        this.includedHeaderBytes_);
    try {
      if (useSize == 0) {
        if (this.Data is not { Length: 0 }) {
          this.Data = Array.Empty<byte>();
        }
      } else if (this.Data is { Length: int existingLen } existing &&
                 existingLen == useSize) {
        br.ReadBytes(existing);
      } else {
        this.Data = br.ReadBytes(useSize);
      }
    } finally {
      ChunkIoHelper.EndChunkScopedRead(br, scopedEnd);
    }
  }

  public void Write(IBinaryWriter bw) {
    bw.PushContainerScope();
    try {
      var isTracked = bw.IsCurrentScopeTracked;
      if (isTracked) bw.MarkStartOfMember(nameof(this.Magic));
      this.Magic.Write(bw);
      if (isTracked) bw.MarkEndOfMember();

      if (isTracked) bw.MarkStartOfMember(nameof(this.size_));
      var patch = bw.ReservePatch(IntegerType.UInt32);
      if (isTracked) bw.MarkEndOfMember();

      if (isTracked) bw.MarkStartOfMember(nameof(this.Data));
      var data = this.Data ?? Array.Empty<byte>();
      var startPos = bw.GetAbsolutePosition();
      bw.WriteBytes(data);
      var writtenSize = bw.GetAbsolutePosition() - startPos;
      if (isTracked) bw.MarkEndOfMember();

      var adjustedLong = ChunkIoHelper.ComputeAdjustedWrittenSize(
          writtenSize,
          this.includedHeaderBytes_);
      bw.ResolvePatch(patch, adjustedLong);
      this.size_ = checked((uint) adjustedLong);
    } finally {
      bw.PopContainerScope();
    }
  }
}
