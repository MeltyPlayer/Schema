using System;
using System.Collections.Generic;

using schema.util.asserts;


namespace schema.binary;

internal sealed class WriterLabelTable {
  private const int MAX_ALIAS_DEPTH_ = 16;

  private struct LabelState {
    public long Position;
    public int AliasTargetLabelId;
  }

  private readonly List<LabelState> labels_ = [];

  public WriterLabel Create() {
    var id = this.labels_.Count;
    this.labels_.Add(
        new LabelState {
            Position = -1,
            AliasTargetLabelId = -1,
        });
    return new WriterLabel(id);
  }

  public void Mark(WriterLabel label, long absolutePosition) {
    Asserts.True(label.Id >= 0 && label.Id < this.labels_.Count);
    var state = this.labels_[label.Id];
    state.Position = absolutePosition;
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
    if (!label.IsValid || label.Id >= this.labels_.Count) {
      throw new InvalidOperationException(
          $"Target position for {contextDesc} was never created.");
    }

    var currentId = label.Id;
    for (var depth = 0; depth < MAX_ALIAS_DEPTH_; ++depth) {
      var state = this.labels_[currentId];
      if (state.AliasTargetLabelId >= 0) {
        currentId = state.AliasTargetLabelId;
        continue;
      }

      if (state.Position < 0) {
        throw new InvalidOperationException(
            $"Target position for {contextDesc} was never marked.");
      }

      return state.Position;
    }

    throw new InvalidOperationException(
        $"Cyclic alias encountered while resolving {contextDesc}.");
  }
}

