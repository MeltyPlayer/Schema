using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace schema.util.generators;

/// <summary>
/// Immutable, structurally equatable array wrapper for incremental generator pipelines.
/// </summary>
public readonly struct EquatableArray<T>(ImmutableArray<T> array)
    : IEquatable<EquatableArray<T>>, IReadOnlyList<T> {
  public static readonly EquatableArray<T> Empty =
      new(ImmutableArray<T>.Empty);

  private readonly ImmutableArray<T> array_ = array;

  public ImmutableArray<T> AsImmutableArray()
    => this.array_.IsDefault ? ImmutableArray<T>.Empty : this.array_;

  public int Count => this.array_.IsDefault ? 0 : this.array_.Length;
  public bool IsEmpty => this.Count == 0;

  public T this[int index] => this.AsImmutableArray()[index];

  public ReadOnlySpan<T> AsSpan() => this.AsImmutableArray().AsSpan();

  public T[] ToArray()
    => this.Count == 0 ? [] : this.AsImmutableArray().ToArray();

  public bool Equals(EquatableArray<T> other) {
    var a = this.AsSpan();
    var b = other.AsSpan();
    if (a.Length != b.Length) {
      return false;
    }

    var comparer = EqualityComparer<T>.Default;
    for (var i = 0; i < a.Length; ++i) {
      if (!comparer.Equals(a[i], b[i])) {
        return false;
      }
    }

    return true;
  }

  public override bool Equals(object? obj)
    => obj is EquatableArray<T> other && this.Equals(other);

  public override int GetHashCode() {
    var span = this.AsSpan();
    var hash = 17;
    var comparer = EqualityComparer<T>.Default;
    for (var i = 0; i < span.Length; ++i) {
      var item = span[i];
      unchecked {
        hash = (hash * 397) ^ (item is null ? 0 : comparer.GetHashCode(item));
      }
    }

    return hash;
  }

  public ImmutableArray<T>.Enumerator GetEnumerator()
    => this.AsImmutableArray().GetEnumerator();

  IEnumerator<T> IEnumerable<T>.GetEnumerator()
    => ((IEnumerable<T>) this.AsImmutableArray()).GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator()
    => ((IEnumerable) this.AsImmutableArray()).GetEnumerator();

  public static bool operator ==(EquatableArray<T> left,
                                 EquatableArray<T> right)
    => left.Equals(right);

  public static bool operator !=(EquatableArray<T> left,
                                 EquatableArray<T> right)
    => !left.Equals(right);
}

public static class EquatableArrayExtensions {
  public static EquatableArray<T> ToEquatableArray<T>(
      this IEnumerable<T> source)
    => source switch {
        null => EquatableArray<T>.Empty,
        EquatableArray<T> existing => existing,
        ImmutableArray<T> immutable => new EquatableArray<T>(immutable),
        _ => new EquatableArray<T>(source.ToImmutableArray()),
    };
}

