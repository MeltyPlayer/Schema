using System;
using System.IO;
using System.Runtime.CompilerServices;


namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  public long Position {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.positionManagerImpl_.Position;
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    set => this.positionManagerImpl_.Position = value;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertPosition(long expectedPosition) {
    SchemaBinaryReader.Assert_(expectedPosition, this.Position);
  }

  public long Length {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.positionManagerImpl_.Length;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public long GetAbsolutePosition() => this.positionManagerImpl_.AbsolutePosition;

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushPositionScope() => this.positionManagerImpl_.PushPositionScope();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopPositionScope() => this.positionManagerImpl_.PopPositionScope();

  public bool Eof {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.Position >= this.Length;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AssertNotEof() {
    if (this.Eof) {
      throw new EndOfStreamException(
          $"Attempted to read past the end of the stream: position '{this.Position}' of stream length '{this.Length}'");
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Align(uint amt) {
    if (amt == 0) {
      throw new ArgumentOutOfRangeException(nameof(amt));
    }

    if (amt == 1) {
      return;
    }

    var rem = this.Position % amt;
    if (rem < 0) {
      rem += amt;
    }

    if (rem != 0) {
      this.Position += amt - rem;
    }
  }
}