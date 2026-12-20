using System;
using System.Runtime.CompilerServices;

using schema.binary.io;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter : ITopLevelBinaryWriter {
  private DelayedContentOutputStream impl_;
  private WriteContext context_;

  private bool disposed_;

  public SchemaBinaryWriter() {
    this.impl_ = new DelayedContentOutputStream(null);
    this.context_ = new WriteContext();
  }

  public SchemaBinaryWriter(Endianness endianness) {
    this.impl_ = new DelayedContentOutputStream(endianness);
    this.context_ = new WriteContext();
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Align(uint amt) => this.Align(amt, 0);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Align(uint amt, byte fillByte) {
    if (amt == 0) {
      throw new ArgumentOutOfRangeException(nameof(amt));
    }

    if (amt == 1) {
      return;
    }

    var localPos = this.context_.GetLocalPosition(this.impl_.Position);
    if ((amt & (amt - 1)) == 0) {
      var delta = (uint) ((-localPos) & (amt - 1));
      if (delta != 0) {
        this.impl_.Fill(delta, fillByte);
      }
      return;
    }

    var rem = localPos % amt;
    if (rem < 0) {
      rem += amt;
    }

    if (rem != 0) {
      this.impl_.Fill(amt - rem, fillByte);
    }
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Close() => this.Dispose();

  public void Dispose() {
    if (this.disposed_) {
      return;
    }

    this.disposed_ = true;
    this.impl_.Dispose();
  }
}