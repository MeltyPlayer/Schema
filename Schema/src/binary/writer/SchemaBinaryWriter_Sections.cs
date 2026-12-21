using System;
using System.Runtime.CompilerServices;

using schema.binary.io;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushQueueScope(string queueName)
    => this.Context_.PushQueueScope(SchemaKey.From(queueName));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushQueueScope<TKey>(TKey queueKey)
      where TKey : unmanaged, Enum
    => this.Context_.PushQueueScope(SchemaKey.From(queueKey));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushQueueScope(SchemaKey queueKey)
    => this.Context_.PushQueueScope(queueKey);

  public void DeferToQueue(string queueName, Action<IBinaryWriter> write)
    => this.DeferToQueue(SchemaKey.From(queueName), write);

  public void DeferToQueue<TKey>(TKey queueKey, Action<IBinaryWriter> write)
      where TKey : unmanaged, Enum
    => this.DeferToQueue(SchemaKey.From(queueKey), write);

  public void DeferToQueue(SchemaKey queueKey, Action<IBinaryWriter> write) {
    var frame = this.impl_.PeekEndiannessFrame();
    this.Context_.DeferToQueue(queueKey, write, frame);
  }

  public void DeferToQueue<TState>(
      string queueName,
      TState state,
      Action<IBinaryWriter, TState> write)
    => this.DeferToQueue(SchemaKey.From(queueName), state, write);

  public void DeferToQueue<TKey, TState>(
      TKey queueKey,
      TState state,
      Action<IBinaryWriter, TState> write)
      where TKey : unmanaged, Enum
    => this.DeferToQueue(SchemaKey.From(queueKey), state, write);

  public void DeferToQueue<TState>(
      SchemaKey queueKey,
      TState state,
      Action<IBinaryWriter, TState> write) {
    var frame = this.impl_.PeekEndiannessFrame();
    this.Context_.DeferToQueue(queueKey, state, write, frame);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void DeferToQueue(string queueName, Action write)
    => this.DeferToQueue(SchemaKey.From(queueName), write, static (_, a) => a());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void DeferToQueue<TKey>(TKey queueKey, Action write)
      where TKey : unmanaged, Enum
    => this.DeferToQueue(SchemaKey.From(queueKey), write, static (_, a) => a());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void DeferToQueue(SchemaKey queueKey, Action write)
    => this.DeferToQueue(queueKey, write, static (_, a) => a());

  public void PopAndEmitQueueScope(string queueName)
    => this.PopAndEmitQueueScope(SchemaKey.From(queueName));

  public void PopAndEmitQueueScope<TKey>(TKey queueKey)
      where TKey : unmanaged, Enum
    => this.PopAndEmitQueueScope(SchemaKey.From(queueKey));

  public void PopAndEmitQueueScope(SchemaKey queueKey)
    => this.Context_.PopAndEmitQueueScope(
        queueKey,
        this,
        this.impl_.Position,
        this.impl_);
}
