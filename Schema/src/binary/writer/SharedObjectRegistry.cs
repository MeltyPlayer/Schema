using System;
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

  private Dictionary<object, int>? sharedObjectIds_;
  private List<SharedWriteEntry>? entries_;
  private Stack<int>? activeEntryIds_;

  public bool TryBeginWrite(object instance, out SharedWriteHandle handle) {
    var sharedObjectIds = this.sharedObjectIds_ ??=
        new(ObjectReferenceEqualityComparer.Instance);
    if (sharedObjectIds.TryGetValue(instance, out var existingId)) {
      handle = new SharedWriteHandle(existingId);
      return false;
    }

    var entries = this.entries_ ??= [];
    var id = entries.Count;
    entries.Add(
        new SharedWriteEntry {
            StartLabel = labels.Create(),
            EndLabel = labels.Create(),
            ScopeNodeId = -1,
        });
    sharedObjectIds[instance] = id;
    handle = new SharedWriteHandle(id);
    return true;
  }

  public void BeginWrite(SharedWriteHandle handle, long absolutePosition) {
    Asserts.True(this.entries_ != null &&
                 handle.Id >= 0 &&
                 handle.Id < this.entries_.Count);
    var entry = this.entries_![handle.Id];
    labels.Mark(entry.StartLabel, absolutePosition);
    (this.activeEntryIds_ ??= new()).Push(handle.Id);
  }

  public void EndWrite(SharedWriteHandle handle, long absolutePosition) {
    Asserts.True(this.entries_ != null &&
                 handle.Id >= 0 &&
                 handle.Id < this.entries_.Count &&
                 this.activeEntryIds_ != null);
    var poppedId = this.activeEntryIds_!.Pop();
    Asserts.Equal(handle.Id, poppedId);
    var entry = this.entries_![handle.Id];
    labels.Mark(entry.EndLabel, absolutePosition);
  }

  public void TryAttachScopeNodeIfUnset(int scopeNodeId) {
    if (this.activeEntryIds_ == null || this.activeEntryIds_.Count == 0) {
      return;
    }

    var activeSharedId = this.activeEntryIds_.Peek();
    var entry = this.entries_![activeSharedId];
    if (entry.ScopeNodeId < 0) {
      entry.ScopeNodeId = scopeNodeId;
      this.entries_[activeSharedId] = entry;
    }
  }

  public (WriterLabel StartLabel, WriterLabel EndLabel, int ScopeNodeId) GetEntry(
      SharedWriteHandle handle) {
    Asserts.True(this.entries_ != null &&
                 handle.Id >= 0 &&
                 handle.Id < this.entries_.Count);
    var entry = this.entries_![handle.Id];
    return (entry.StartLabel, entry.EndLabel, entry.ScopeNodeId);
  }

  public int GetScopeNodeId(int sharedEntryId)
    => this.entries_![sharedEntryId].ScopeNodeId;

  public void Reset() {
    this.sharedObjectIds_?.Clear();
    this.entries_?.Clear();
    this.activeEntryIds_?.Clear();
  }
}
