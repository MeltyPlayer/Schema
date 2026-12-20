using System;
using System.Runtime.CompilerServices;

using schema.binary.io;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushQueueScope(string queueName)
    => this.context_.PushQueueScope(queueName);

  public void DeferToQueue(string queueName, Action<IBinaryWriter> write) {
    var frame = this.impl_.PeekEndiannessFrame();
    this.context_.DeferToQueue(queueName, write, frame);
  }

  public void DeferToQueue<TState>(
      string queueName,
      TState state,
      Action<IBinaryWriter, TState> write) {
    var frame = this.impl_.PeekEndiannessFrame();
    this.context_.DeferToQueue(queueName, state, write, frame);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void DeferToQueue(string queueName, Action write)
    => this.DeferToQueue(queueName, write, static (_, a) => a());

  public void PopAndEmitQueueScope(string queueName)
    => this.context_.PopAndEmitQueueScope(
        queueName,
        this,
        this.impl_.Position,
        this.impl_);
}
