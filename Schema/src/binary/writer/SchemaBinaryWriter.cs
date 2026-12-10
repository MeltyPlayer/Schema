using System;
using System.Runtime.CompilerServices;

using schema.binary.io;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter : ITopLevelBinaryWriter {
  private readonly IDelayedContentOutputStream impl_;
  private readonly WriteContext context_;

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
  public void Align(uint amt) => this.impl_.Align(amt);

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