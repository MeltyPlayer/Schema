using System;

namespace schema.binary;

public interface IProvidedStack {
  void PushProvided(object value, Type? exportedType = null);
  void PushProvidedKeyed(object value, Type? exportedType, string key);
  void PushProvidedKeyed<TKey>(object value, Type? exportedType, TKey key)
      where TKey : unmanaged, Enum;
  void PushProvidedKeyed(object value, Type? exportedType, SchemaKey key);
  void PopProvided();
  T GetProvided<T>();
  T GetProvided<T>(string key);
  T GetProvided<T, TKey>(TKey key) where TKey : unmanaged, Enum;
  T GetProvided<T>(SchemaKey key);
  bool TryGetProvided<T>(out T? value);
  bool TryGetProvided<T>(string key, out T? value);
  bool TryGetProvided<T, TKey>(TKey key, out T? value)
      where TKey : unmanaged, Enum;
  bool TryGetProvided<T>(SchemaKey key, out T? value);
}

