using System;
using System.Runtime.CompilerServices;

using schema.binary.io;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter : ITopLevelBinaryWriter {
  private DelayedContentOutputStream impl_;
  private WriteContext? context_;
  private int pendingUntrackedPushDepth_;

  private bool disposed_;

  public SchemaBinaryWriter() {
    this.impl_ = new DelayedContentOutputStream(null);
  }

  public SchemaBinaryWriter(Endianness endianness) {
    this.impl_ = new DelayedContentOutputStream(endianness);
  }

  private WriteContext Context_ {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => this.context_ ?? this.CreateAndReplayContext_();
  }

  [MethodImpl(MethodImplOptions.NoInlining)]
  private WriteContext CreateAndReplayContext_() {
    var ctx = new WriteContext();
    var pending = this.pendingUntrackedPushDepth_;
    this.pendingUntrackedPushDepth_ = 0;
    for (var i = 0; i < pending; ++i) {
      ctx.PushContainerScope();
    }
    this.context_ = ctx;
    return ctx;
  }

  public void Reset(Endianness? endianness = null) {
    while (this.transformWriteStack_ is { Count: > 0 }) {
      this.AbortTransformWrite();
    }

    this.impl_.Reset(endianness);
    this.context_?.Reset();
    this.pendingUntrackedPushDepth_ = 0;
    this.pooledTransformEncodedWriter_?.Reset();
    this.disposed_ = false;
  }

  public bool IsCurrentScopeTracked
    => this.context_ != null
        ? this.context_.IsCurrentScopeTracked
        : this.pendingUntrackedPushDepth_ == 0;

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

    var localPos = this.context_ != null
        ? this.context_.GetLocalPosition(this.impl_.Position)
        : this.impl_.Position;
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

#if NET8_0_OR_GREATER
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void WriteValue<T>(T value) where T : IBinarySerializable {
    if (value is ISchemaSpanFastWritable fast) {
      var localPos = this.context_ != null
          ? this.context_.GetLocalPosition(this.impl_.Position)
          : this.impl_.Position;
      if (fast.FastStaticByteSize is { } staticSize &&
          this.impl_.TryGetWriteSpan(staticSize, out var span)) {
        var sw = new SchemaSpanWriter(
            span,
            this.impl_.Endianness,
            this.impl_.IsOppositeEndiannessOfSystem,
            localPos);
        fast.WriteFast(ref sw);
        this.impl_.AdvanceWriteSpan(sw.BytesWritten);
        return;
      }

      var bw = new SchemaSpanWriter(
          this.impl_.AsBufferWriter(),
          this.impl_.Endianness,
          this.impl_.IsOppositeEndiannessOfSystem,
          fast.FastStaticByteSize ?? 256,
          localPos);
      fast.WriteFast(ref bw);
      bw.Flush();
      return;
    }

    value.Write(this);
  }
#endif

  public void Dispose() {
    if (this.disposed_) {
      return;
    }

    while (this.transformWriteStack_ is { Count: > 0 }) {
      this.AbortTransformWrite();
    }

    this.disposed_ = true;
    this.impl_.Dispose();
    this.pooledTransformChild_?.Impl.Dispose();
    this.pooledTransformChild_ = null;
    this.pooledTransformEncodedWriter_?.Dispose();
    this.pooledTransformEncodedWriter_ = null;
  }
}