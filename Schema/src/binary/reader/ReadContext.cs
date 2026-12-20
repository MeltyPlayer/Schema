using System;
using System.Collections.Generic;

namespace schema.binary;

internal sealed class ReadContext {
  private Dictionary<(long AbsolutePosition, Type TargetType), object>?
      sharedObjects_;
  private ProvidedStack? provided_;

  public ProvidedStack Provided => this.provided_ ??= new();
  public bool HasProvided => this.provided_ != null;

  public Dictionary<(long AbsolutePosition, Type TargetType), object>?
      SwapSharedObjects(
          Dictionary<(long AbsolutePosition, Type TargetType), object>?
              replacement = null) {
    var previous = this.sharedObjects_;
    this.sharedObjects_ = replacement;
    return previous;
  }

  public bool TryGetShared<T>(long absolutePosition, out T? value)
      where T : class {
    if (this.sharedObjects_ != null &&
        this.sharedObjects_.TryGetValue((absolutePosition, typeof(T)),
                                        out var raw)) {
      value = (T) raw;
      return true;
    }

    value = null;
    return false;
  }

  public void SetShared<T>(long absolutePosition, T value) where T : class
    => (this.sharedObjects_ ??= new())[(absolutePosition, typeof(T))] = value;

  public void Reset() {
    this.sharedObjects_?.Clear();
    this.provided_?.Clear();
  }
}
