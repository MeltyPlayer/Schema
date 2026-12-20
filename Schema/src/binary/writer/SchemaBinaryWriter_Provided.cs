using System;
using System.Runtime.CompilerServices;

namespace schema.binary;

public sealed partial class SchemaBinaryWriter {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushProvided(object value, Type? exportedType = null)
    => this.Context_.Provided.Push(value, exportedType);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopProvided() => this.Context_.Provided.Pop();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public T GetProvided<T>() => this.Context_.Provided.Get<T>();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryGetProvided<T>(out T? value) {
    if (this.context_ is not { HasProvided: true }) {
      value = default;
      return false;
    }

    return this.context_.Provided.TryGet(out value);
  }
}

