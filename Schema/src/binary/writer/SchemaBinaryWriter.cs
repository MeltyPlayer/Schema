using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

using schema.binary.io;
using schema.util.data;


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

  private SchemaBinaryWriter(
      ISubDelayedContentOutputStream impl,
      Stack<Task<long>> parentLocalPositionStack,
      Stack<string> parentScopes,
      OutOfOrderDictionary<string, long> startPositions,
      OutOfOrderDictionary<string, long> endPositions) {
    this.impl_ = impl as IDelayedContentOutputStream;
    this.localPositionStack_ =
        new Stack<Task<long>>(parentLocalPositionStack.Reverse());
    this.scopes_ = new Stack<string>(parentScopes.Reverse());
    this.startPositions_ = startPositions;
    this.endPositions_ = endPositions;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Align(uint amt) => this.impl_.Align(amt);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void Close() => this.Dispose();

  public void Dispose() => this.disposed_ = true;
}