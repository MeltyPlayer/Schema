using System;
using System.Collections.Generic;

using schema.util.asserts;


namespace schema.binary;

internal sealed class WriterLabelTable {
  private const int MAX_ALIAS_DEPTH_ = 16;

  private struct LabelState {
    public long Position;
    public int AliasTargetLabelId;
    public bool IsEmpty;
  }

  private readonly List<LabelState> labels_ = [];

  public void Reset() => this.labels_.Clear();

  public WriterLabel Create() {
    var id = this.labels_.Count;
    this.labels_.Add(
        new LabelState {
            Position = -1,
            AliasTargetLabelId = -1,
            IsEmpty = false,
        });
    return new WriterLabel(id);
  }

  public bool IsDirectlyMarked(WriterLabel label) {
    Asserts.True(label.Id >= 0 && label.Id < this.labels_.Count);
    return this.labels_[label.Id].Position >= 0;
  }

  public void Mark(WriterLabel label, long absolutePosition, bool isEmpty = false) {
    Asserts.True(label.Id >= 0 && label.Id < this.labels_.Count);
    var state = this.labels_[label.Id];
    state.Position = absolutePosition;
    state.IsEmpty = isEmpty;
    this.labels_[label.Id] = state;
  }

  public void Alias(WriterLabel label, WriterLabel targetLabel) {
    Asserts.True(label.Id >= 0 && label.Id < this.labels_.Count);
    Asserts.True(targetLabel.Id >= 0 && targetLabel.Id < this.labels_.Count);
    var state = this.labels_[label.Id];
    state.AliasTargetLabelId = targetLabel.Id;
    this.labels_[label.Id] = state;
  }

  public long ResolvePosition(WriterLabel label, string contextDesc) {
    if (this.TryResolvePosition(label, out var position, out var errorKind)) {
      return position;
    }

    throw CreateResolveError_(errorKind, contextDesc, null, null);
  }

  public long ResolveMemberPosition(
      WriterLabel label,
      string prefix,
      string? memberPath,
      string? suffix = null) {
    if (this.TryResolvePosition(label, out var position, out var errorKind)) {
      return position;
    }

    throw CreateResolveError_(errorKind, prefix, memberPath, suffix);
  }

  public bool TryResolvePosition(
      WriterLabel label,
      out long position,
      out int errorKind)
    => this.TryResolvePosition(label, out position, out errorKind, out _);

  public bool TryResolvePosition(
      WriterLabel label,
      out long position,
      out int errorKind,
      out bool isEmpty) {
    if (!label.IsValid || label.Id >= this.labels_.Count) {
      position = 0;
      errorKind = 1;
      isEmpty = false;
      return false;
    }

    var currentId = label.Id;
    for (var depth = 0; depth < MAX_ALIAS_DEPTH_; ++depth) {
      var state = this.labels_[currentId];
      if (state.AliasTargetLabelId >= 0) {
        currentId = state.AliasTargetLabelId;
        continue;
      }

      if (state.Position < 0) {
        position = 0;
        errorKind = 2;
        isEmpty = false;
        return false;
      }

      position = state.Position;
      errorKind = 0;
      isEmpty = state.IsEmpty;
      return true;
    }

    position = 0;
    errorKind = 3;
    isEmpty = false;
    return false;
  }

  internal static InvalidOperationException CreateResolveError(
      int errorKind,
      string contextDesc)
    => CreateResolveError_(errorKind, contextDesc, null, null);

  private static InvalidOperationException CreateResolveError_(
      int errorKind,
      string prefix,
      string? memberPath,
      string? suffix) {
    var desc = memberPath == null
        ? prefix
        : $"{prefix} '{memberPath}'{suffix}";
    return errorKind switch {
        1 => new InvalidOperationException($"Target position for {desc} was never created."),
        2 => new InvalidOperationException($"Target position for {desc} was never marked."),
        _ => new InvalidOperationException($"Cyclic alias encountered while resolving {desc}."),
    };
  }
}

