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

  public struct Enumerator : IEnumerator<ChunkEntry<object, object>> {
    private readonly IReadOnlyList<ChunkEntry<TTag, TValueBase>> inner_;
    private readonly SchemaChunkList<TTag, TValueBase>? versionedStore_;
    private readonly int version_;
    private readonly int count_;
    private int index_;
    private ChunkEntry<object, object> current_;

    internal Enumerator(IReadOnlyList<ChunkEntry<TTag, TValueBase>> inner) {
      this.inner_ = inner;
      this.versionedStore_ = inner as SchemaChunkList<TTag, TValueBase>;
      this.version_ = this.versionedStore_?.Version ?? 0;
      this.count_ = inner.Count;
      this.index_ = -1;
      this.current_ = default;
    }

    public ChunkEntry<object, object> Current => this.current_;
    object IEnumerator.Current => this.current_;

    public bool MoveNext() {
      if (this.inner_ == null) {
        return false;
      }

      if ((this.versionedStore_ != null &&
           this.version_ != this.versionedStore_.Version) ||
          this.inner_.Count != this.count_) {
        throw new InvalidOperationException(
            "Collection was modified after the enumerator was created.");
      }

      var next = this.index_ + 1;
      if (next < this.count_) {
        this.index_ = next;
        var entry = this.inner_[next];
        this.current_ = new ChunkEntry<object, object>(entry.Tag!, entry.Value!);
        return true;
      }

      this.current_ = default;
      return false;
    }

    public void Reset() {
      if (this.inner_ != null &&
          ((this.versionedStore_ != null &&
            this.version_ != this.versionedStore_.Version) ||
           this.inner_.Count != this.count_)) {
        throw new InvalidOperationException(
            "Collection was modified after the enumerator was created.");
      }

      this.index_ = -1;
      this.current_ = default;
    }

    public void Dispose() { }
  }

  public Enumerator GetEnumerator() => new(inner);

  IEnumerator<ChunkEntry<object, object>> IEnumerable<ChunkEntry<object, object>>.GetEnumerator()
    => this.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
}

