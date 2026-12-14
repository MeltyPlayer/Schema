using System;
using System.Collections;
using System.Collections.Generic;

namespace schema.binary;

/// <summary>
///   Zero-copy read-only view projecting typed <see cref="ChunkEntry{TTag, TValueBase}"/>
///   items as <see cref="ChunkEntry{T1, T2}"/> over <see cref="object"/> for non-generic
///   <see cref="IChunks"/> callers.
/// </summary>
public sealed class ChunkEntryObjectList<TTag, TValueBase>(
    IReadOnlyList<ChunkEntry<TTag, TValueBase>> inner)
    : IReadOnlyList<ChunkEntry<object, object>> {
  public int Count => inner.Count;

  public ChunkEntry<object, object> this[int index] {
    get {
      var entry = inner[index];
      return new ChunkEntry<object, object>(entry.Tag!, entry.Value!);
    }
  }

  public IEnumerator<ChunkEntry<object, object>> GetEnumerator() {
    for (var i = 0; i < inner.Count; ++i) {
      yield return this[i];
    }
  }

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}

