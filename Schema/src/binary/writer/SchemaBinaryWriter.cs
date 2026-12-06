using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

using schema.binary.io;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter : ITopLevelBinaryWriter {
  private readonly IDelayedContentOutputStream impl_;

  private bool disposed_;

  public SchemaBinaryWriter() {
    this.impl_ = new DelayedContentOutputStream(null);
    this.localPositionStack_.Push(Task.FromResult(0L));
  }

  public SchemaBinaryWriter(Endianness endianness) {
    this.impl_ = new DelayedContentOutputStream(endianness);
    this.localPositionStack_.Push(Task.FromResult(0L));
  }

  private SchemaBinaryWriter(Endianness? endianness,
                             ISubDelayedContentOutputStream impl) {
    this.impl_ = impl as IDelayedContentOutputStream;
    this.localPositionStack_.Push(Task.FromResult(0L));
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Align(uint amt) => this.impl_.Align(amt);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Close() => this.Dispose();

  public void Dispose() => this.disposed_ = true;
}