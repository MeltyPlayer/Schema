using System;
using System.Runtime.CompilerServices;

namespace schema.binary;

public sealed partial class SchemaBinaryReader {
  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushProvided(object value, Type? exportedType = null)
    => (this.context_ ??= new()).Provided.Push(value, exportedType);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushProvidedKeyed(object value, Type? exportedType, string key)
    => (this.context_ ??= new()).Provided.Push(
        value,
        exportedType,
        SchemaKey.From(key));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushProvidedKeyed<TKey>(
      object value,
      Type? exportedType,
      TKey key)
      where TKey : unmanaged, Enum
    => (this.context_ ??= new()).Provided.Push(
        value,
        exportedType,
        SchemaKey.From(key));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PushProvidedKeyed(object value, Type? exportedType, SchemaKey key)
    => (this.context_ ??= new()).Provided.Push(value, exportedType, key);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void PopProvided()
    => (this.context_ ??= new()).Provided.Pop();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public T GetProvided<T>()
    => (this.context_ ??= new()).Provided.Get<T>();

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public T GetProvided<T>(string key)
    => (this.context_ ??= new()).Provided.Get<T>(SchemaKey.From(key));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public T GetProvided<T, TKey>(TKey key) where TKey : unmanaged, Enum
    => (this.context_ ??= new()).Provided.Get<T>(SchemaKey.From(key));

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public T GetProvided<T>(SchemaKey key)
    => (this.context_ ??= new()).Provided.Get<T>(key);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryGetProvided<T>(out T? value) {
    if (this.context_ == null || !this.context_.HasProvided) {
      value = default;
      return false;
    }

    return this.context_.Provided.TryGet(out value);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryGetProvided<T>(string key, out T? value)
    => this.TryGetProvided(SchemaKey.From(key), out value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryGetProvided<T, TKey>(TKey key, out T? value)
      where TKey : unmanaged, Enum
    => this.TryGetProvided(SchemaKey.From(key), out value);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryGetProvided<T>(SchemaKey key, out T? value) {
    if (this.context_ == null || !this.context_.HasProvided) {
      value = default;
      return false;
    }

    return this.context_.Provided.TryGet(out value, key);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public bool TryGetShared<T>(long absolutePosition, out T? value)
      where T : class {
    if (this.context_ == null) {
      value = null;
      return false;
    }

    return this.context_.TryGetShared(absolutePosition, out value);
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void SetShared<T>(long absolutePosition, T value) where T : class
    => (this.context_ ??= new()).SetShared(absolutePosition, value);
}
