using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

using schema.binary.io;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushQueueScope(string queueName)
    => this.context_.PushQueueScope(queueName);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public Task<long> GetQueueStartPosition(string queueName)
    => this.context_.GetQueueStartPosition(queueName);

  public void DeferToQueue(string queueName, Action<IBinaryWriter> write) {
    var frame = ((DelayedContentOutputStream) this.impl_).PeekEndiannessFrame();
    this.context_.DeferToQueue(queueName, write, frame);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void DeferToQueue(string queueName, Action write)
    => this.DeferToQueue(queueName, _ => write());

  public void PopAndEmitQueueScope(string queueName) {
    var delayedStream = (DelayedContentOutputStream) this.impl_;
    this.context_.PopAndEmitQueueScope(
        queueName,
        this,
        delayedStream.PushEndiannessFrame,
        delayedStream.PopEndianness);
  }
}

