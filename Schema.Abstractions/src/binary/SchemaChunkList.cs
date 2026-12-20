using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace schema.binary;

/// <summary>
///   Version-tracked ordered chunk backing list shared between <see cref="IChunks"/>,
///   filtered case views, and cached object views.
/// </summary>
public sealed class SchemaChunkList<TTag, TValueBase> : List<ChunkEntry<TTag, TValueBase>> {
  private ChunkEntryObjectList<TTag, TValueBase>? objectList_;

  public int Version { get; private set; }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void AddWithVersion(ChunkEntry<TTag, TValueBase> entry) {
    this.Add(entry);
    ++this.Version;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void InsertWithVersion(int index, ChunkEntry<TTag, TValueBase> entry) {
    this.Insert(index, entry);
    ++this.Version;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void RemoveAtWithVersion(int index) {
    this.RemoveAt(index);
    ++this.Version;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ReplaceAtWithVersion(int index, ChunkEntry<TTag, TValueBase> entry) {
    this[index] = entry;
    ++this.Version;
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ClearWithVersion() {
    if (this.Count > 0) {
      this.Clear();
      ++this.Version;
    }
  }

  public IReadOnlyList<ChunkEntry<object, object>> AsObjectList()
    => this.objectList_ ??= new ChunkEntryObjectList<TTag, TValueBase>(this);
}

/// <summary>
///   Lazily synchronized filtered <see cref="IReadOnlyList{T}"/> view over
///   <see cref="SchemaChunkList{TTag, TValueBase}"/> for repeatable chunk properties.
/// </summary>
public sealed class ChunkFilteredList<TTag, TValueBase, TElement> : IReadOnlyList<TElement> {
  private readonly SchemaChunkList<TTag, TValueBase> store_;
  private readonly TTag singleTag_;
  private readonly TTag[]? excludedCaseTags_;
  private readonly bool isDefault_;
  private readonly List<int> indices_ = new();
  private int cachedVersion_ = -1;

  private ChunkFilteredList(
      SchemaChunkList<TTag, TValueBase> store,
      TTag singleTag,
      TTag[]? excludedCaseTags,
      bool isDefault) {
    this.store_ = store;
    this.singleTag_ = singleTag;
    this.excludedCaseTags_ = excludedCaseTags;
    this.isDefault_ = isDefault;
  }

  [SuppressMessage("Design", "CA1000:Do not declare static members on generic types")]
  public static ChunkFilteredList<TTag, TValueBase, TElement> ForTag(
      SchemaChunkList<TTag, TValueBase> store,
      TTag tag)
    => new(store, tag, null, false);

  [SuppressMessage("Design", "CA1000:Do not declare static members on generic types")]
  public static ChunkFilteredList<TTag, TValueBase, TElement> ForDefault(
      SchemaChunkList<TTag, TValueBase> store,
      TTag[] excludedCaseTags)
    => new(store, default!, excludedCaseTags, true);

  public int Count {
    get {
      this.EnsureSynced_();
      return this.indices_.Count;
    }
  }

  public TElement this[int index] {
    get {
      this.EnsureSynced_();
      return (TElement) (object) this.store_[this.indices_[index]].Value!;
    }
  }

  public struct Enumerator : IEnumerator<TElement> {
    private readonly SchemaChunkList<TTag, TValueBase> store_;
    private readonly List<int> indices_;
    private readonly int version_;
    private int index_;
    private TElement current_;

    internal Enumerator(ChunkFilteredList<TTag, TValueBase, TElement> list) {
      list.EnsureSynced_();
      this.store_ = list.store_;
      this.indices_ = list.indices_;
      this.version_ = list.store_.Version;
      this.index_ = -1;
      this.current_ = default!;
    }

    public TElement Current => this.current_;
    object? IEnumerator.Current => this.current_;

    public bool MoveNext() {
      if (this.indices_ == null) {
        return false;
      }

      if (this.version_ != this.store_.Version) {
        throw new InvalidOperationException(
            "Collection was modified after the enumerator was created.");
      }

      var next = this.index_ + 1;
      if (next < this.indices_.Count) {
        this.index_ = next;
        this.current_ = (TElement) (object) this.store_[this.indices_[next]].Value!;
        return true;
      }

      this.current_ = default!;
      return false;
    }

    public void Reset() {
      if (this.store_ != null && this.version_ != this.store_.Version) {
        throw new InvalidOperationException(
            "Collection was modified after the enumerator was created.");
      }

      this.index_ = -1;
      this.current_ = default!;
    }

    public void Dispose() { }
  }

  public Enumerator GetEnumerator() => new(this);

  IEnumerator<TElement> IEnumerable<TElement>.GetEnumerator() => this.GetEnumerator();

  IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();

  private void EnsureSynced_() {
    var version = this.store_.Version;
    if (this.cachedVersion_ == version) {
      return;
    }

    this.cachedVersion_ = version;
    this.indices_.Clear();

    var store = this.store_;
    var eq = EqualityComparer<TTag>.Default;
    if (!this.isDefault_) {
      var targetTag = this.singleTag_;
      for (var i = 0; i < store.Count; ++i) {
        if (eq.Equals(store[i].Tag, targetTag)) {
          this.indices_.Add(i);
        }
      }
      return;
    }

    var excluded = this.excludedCaseTags_ ?? Array.Empty<TTag>();
    for (var i = 0; i < store.Count; ++i) {
      var tag = store[i].Tag;
      var isExcluded = false;
      for (var j = 0; j < excluded.Length; ++j) {
        if (eq.Equals(tag, excluded[j])) {
          isExcluded = true;
          break;
        }
      }
      if (!isExcluded) {
        this.indices_.Add(i);
      }
    }
  }
}

