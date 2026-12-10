using System;

namespace schema.binary;

public interface IProvidedStack {
  void PushProvided(object value, Type? exportedType = null);
  void PopProvided();
  T GetProvided<T>();
  bool TryGetProvided<T>(out T? value);
}

