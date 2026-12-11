using System.Collections.Generic;
using System.Runtime.CompilerServices;

using schema.util.asserts;


namespace schema.binary;

internal sealed class SharedObjectRegistry(WriterLabelTable labels) {
  private sealed class ObjectReferenceEqualityComparer : IEqualityComparer<object> {
    public static ObjectReferenceEqualityComparer Instance { get; } = new();

    public new bool Equals(object? x, object? y) => object.ReferenceEquals(x, y);

    public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
  }

  private struct SharedWriteEntry {
    public WriterLabel StartLabel;
    public WriterLabel EndLabel;
    public int ScopeNodeId;
  }

  private readonly Dictionary<object, int> sharedObjectIds_ =
      new(ObjectReferenceEqualityComparer.Instance);
  private readonly List<SharedWriteEntry> entries_ = [];
  private readonly Stack<int> activeEntryIds_ = new();

  public bool TryBeginWrite(object instance, out SharedWriteHandle handle) {
    if (this.sharedObjectIds_.TryGetValue(instance, out var existingId)) {
      handle = new SharedWriteHandle(existingId);
      return false;
    }

    var id = this.entries_.Count;
    this.entries_.Add(
        new SharedWriteEntry {
            StartLabel = labels.Create(),
            EndLabel = labels.Create(),
            ScopeNodeId = -1,
        });
    this.sharedObjectIds_[instance] = id;
    handle = new SharedWriteHandle(id);
    return true;
  }

  public void BeginWrite(SharedWriteHandle handle, long absolutePosition) {
    Asserts.True(handle.Id >= 0 && handle.Id < this.entries_.Count);
    var entry = this.entries_[handle.Id];
    labels.Mark(entry.StartLabel, absolutePosition);
    this.activeEntryIds_.Push(handle.Id);
  }

  public void EndWrite(SharedWriteHandle handle, long absolutePosition) {
    Asserts.True(handle.Id >= 0 && handle.Id < this.entries_.Count);
    var poppedId = this.activeEntryIds_.Pop();
    Asserts.Equal(handle.Id, poppedId);
    var entry = this.entries_[handle.Id];
    labels.Mark(entry.EndLabel, absolutePosition);
  }

  public void TryAttachScopeNodeIfUnset(int scopeNodeId) {
    if (this.activeEntryIds_.Count == 0) {
      return;
    }

    var activeSharedId = this.activeEntryIds_.Peek();
    var entry = this.entries_[activeSharedId];
    if (entry.ScopeNodeId < 0) {
      entry.ScopeNodeId = scopeNodeId;
      this.entries_[activeSharedId] = entry;
    }
  }

  public (WriterLabel StartLabel, WriterLabel EndLabel, int ScopeNodeId) GetEntry(
      SharedWriteHandle handle) {
    Asserts.True(handle.Id >= 0 && handle.Id < this.entries_.Count);
    var entry = this.entries_[handle.Id];
    return (entry.StartLabel, entry.EndLabel, entry.ScopeNodeId);
  }

  public int GetScopeNodeId(int sharedEntryId)
    => this.entries_[sharedEntryId].ScopeNodeId;
}

