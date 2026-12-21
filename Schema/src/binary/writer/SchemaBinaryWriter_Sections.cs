using System;
using System.Runtime.CompilerServices;

using schema.binary.io;


namespace schema.binary;

public sealed partial class SchemaBinaryWriter {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushDeferredScope(string deferredName)
    => this.Context_.PushDeferredScope(SchemaKey.From(deferredName));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushDeferredScope<TKey>(TKey deferredKey)
      where TKey : unmanaged, Enum
    => this.Context_.PushDeferredScope(SchemaKey.From(deferredKey));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushDeferredScope(SchemaKey deferredKey)
    => this.Context_.PushDeferredScope(deferredKey);

  public void DeferTo(string deferredName, Action<IBinaryWriter> write)
    => this.DeferTo(SchemaKey.From(deferredName), write);

  public void DeferTo<TKey>(TKey deferredKey, Action<IBinaryWriter> write)
      where TKey : unmanaged, Enum
    => this.DeferTo(SchemaKey.From(deferredKey), write);

  public void DeferTo(SchemaKey deferredKey, Action<IBinaryWriter> write) {
    var frame = this.impl_.PeekEndiannessFrame();
    this.Context_.DeferTo(deferredKey, write, frame);
  }

  public void DeferTo<TState>(
      string deferredName,
      TState state,
      Action<IBinaryWriter, TState> write)
    => this.DeferTo(SchemaKey.From(deferredName), state, write);

  public void DeferTo<TKey, TState>(
      TKey deferredKey,
      TState state,
      Action<IBinaryWriter, TState> write)
      where TKey : unmanaged, Enum
    => this.DeferTo(SchemaKey.From(deferredKey), state, write);

  public void DeferTo<TState>(
      SchemaKey deferredKey,
      TState state,
      Action<IBinaryWriter, TState> write) {
    var frame = this.impl_.PeekEndiannessFrame();
    this.Context_.DeferTo(deferredKey, state, write, frame);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void DeferTo(string deferredName, Action write)
    => this.DeferTo(SchemaKey.From(deferredName), write, static (_, a) => a());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void DeferTo<TKey>(TKey deferredKey, Action write)
      where TKey : unmanaged, Enum
    => this.DeferTo(SchemaKey.From(deferredKey), write, static (_, a) => a());

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void DeferTo(SchemaKey deferredKey, Action write)
    => this.DeferTo(deferredKey, write, static (_, a) => a());

  public void PopAndEmitDeferredScope(string deferredName, uint align = 0)
    => this.PopAndEmitDeferredScope(SchemaKey.From(deferredName), align);

  public void PopAndEmitDeferredScope<TKey>(TKey deferredKey, uint align = 0)
      where TKey : unmanaged, Enum
    => this.PopAndEmitDeferredScope(SchemaKey.From(deferredKey), align);

  public void PopAndEmitDeferredScope(SchemaKey deferredKey, uint align = 0)
    => this.Context_.PopAndEmitDeferredScope(
        deferredKey,
        this,
        this.impl_,
        align);
}
