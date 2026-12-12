using System;
using System.Collections.Generic;

namespace schema.binary;

internal sealed class ReadContext {
  private Dictionary<(long AbsolutePosition, Type TargetType), object>
      sharedObjects_ = new();

  public ProvidedStack Provided { get; } = new();

  public Dictionary<(long AbsolutePosition, Type TargetType), object>
      SwapSharedObjects(
          Dictionary<(long AbsolutePosition, Type TargetType), object>?
              replacement = null) {
    var previous = this.sharedObjects_;
    this.sharedObjects_ = replacement ?? new();
    return previous;
  }

  public bool TryGetShared<T>(long absolutePosition, out T? value)
      where T : class {
    if (this.sharedObjects_.TryGetValue((absolutePosition, typeof(T)),
                                        out var raw)) {
      value = (T) raw;
      return true;
    }

    value = null;
    return false;
  }

  public void SetShared<T>(long absolutePosition, T value) where T : class
    => this.sharedObjects_[(absolutePosition, typeof(T))] = value;
}
