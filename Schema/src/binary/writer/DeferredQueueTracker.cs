using System;
using System.Collections.Generic;
using System.Linq;

using schema.util.asserts;


namespace schema.binary;

internal sealed class DeferredQueueTracker {
  private sealed class QueueScope(WriterLabel startLabel) {
    public WriterLabel StartLabel { get; } = startLabel;
    public List<QueueEntry> Entries { get; } = [];
    public bool IsEmitting { get; set; }
  }

  private sealed class PositionScopeFrame(long localBase) {
    public long LocalBase { get; } = localBase;

    public Dictionary<string, Stack<QueueScope>> QueueScopes { get; } =
      new(StringComparer.Ordinal);

    public Dictionary<string, List<QueueEntry>> UnemittedQueues { get; } =
      new(StringComparer.Ordinal);
  }

  private readonly record struct QueueEntry(
      Action<IBinaryWriter> Write,
      int CapturedContainerNodeId,
      int CapturedMemberNodeId,
      (EndiannessSource Source, Endianness Endianness)? CapturedEndiannessFrame,
      ProvidedNode? CapturedProvidedHead);

  private readonly WriterLabelTable labels_;
  private readonly Stack<PositionScopeFrame> frames_ = new();
  private readonly HashSet<string> unemittedPositionScopeQueueNames_ =
      new(StringComparer.Ordinal);

  public DeferredQueueTracker(WriterLabelTable labels) {
    this.labels_ = labels;
    this.frames_.Push(new PositionScopeFrame(0L));
  }

  public long CurrentLocalBase => this.frames_.Peek().LocalBase;

  public long GetLocalPosition(long absolutePosition)
    => absolutePosition - this.frames_.Peek().LocalBase;

  public void PushPositionScope(long absolutePosition)
    => this.frames_.Push(new PositionScopeFrame(absolutePosition));

  public void PopPositionScope() {
    Asserts.True(this.frames_.Count >= 2);
    var closing = this.frames_.Pop();

    foreach (var pair in closing.UnemittedQueues) {
      if (pair.Value.Count > 0) {
        this.unemittedPositionScopeQueueNames_.Add(pair.Key);
      }
    }

    foreach (var pair in closing.QueueScopes) {
      foreach (var scope in pair.Value) {
        if (!scope.IsEmitting && scope.Entries.Count > 0) {
          this.unemittedPositionScopeQueueNames_.Add(pair.Key);
        }
      }
    }
  }

  public void PushQueueScope(string queueName) {
    var frame = this.frames_.Peek();
    if (!frame.QueueScopes.TryGetValue(queueName, out var stack)) {
      stack = new Stack<QueueScope>();
      frame.QueueScopes[queueName] = stack;
    }

    stack.Push(new QueueScope(this.labels_.Create()));
  }

  public void DeferToQueue(
      string queueName,
      Action<IBinaryWriter> write,
      int containerNodeId,
      int memberNodeId,
      (EndiannessSource Source, Endianness Endianness)? endiannessFrame,
      ProvidedNode? providedHead) {
    var frame = this.frames_.Peek();
    List<QueueEntry>? targetQueue = null;
    if (frame.QueueScopes.TryGetValue(queueName, out var stack) &&
        stack.Count > 0) {
      foreach (var scope in stack) {
        if (!scope.IsEmitting) {
          targetQueue = scope.Entries;
          break;
        }
      }

      if (targetQueue == null) {
        targetQueue = stack.Peek().Entries;
      }
    }

    if (targetQueue == null) {
      if (!frame.UnemittedQueues.TryGetValue(queueName, out targetQueue!)) {
        targetQueue = [];
        frame.UnemittedQueues[queueName] = targetQueue;
      }
    }

    targetQueue.Add(
        new QueueEntry(
            write,
            containerNodeId,
            memberNodeId,
            endiannessFrame,
            providedHead));
  }

  public void PopAndEmitQueueScope(
      string queueName,
      IBinaryWriter writer,
      long absolutePosition,
      MemberScopeTree scopes,
      ProvidedStack provided,
      Action<(EndiannessSource Source, Endianness Endianness)?> pushEndiannessFrame,
      Action popEndianness) {
    var frame = this.frames_.Peek();
    Asserts.True(
        frame.QueueScopes.TryGetValue(queueName, out var stack) &&
        stack.Count > 0,
        $"Expected an active queue scope for '{queueName}'.");

    var scope = stack.Peek();
    scope.IsEmitting = true;
    this.labels_.Mark(scope.StartLabel, absolutePosition);

    try {
      for (var i = 0; i < scope.Entries.Count; ++i) {
        var entry = scope.Entries[i];
        var prevNodeId = scopes.CurrentNodeId;
        var prevProvided = provided.SwapHead(entry.CapturedProvidedHead);
        scopes.PushCapturedScope(
            entry.CapturedContainerNodeId,
            entry.CapturedMemberNodeId);
        pushEndiannessFrame(entry.CapturedEndiannessFrame);
        try {
          entry.Write(writer);
        } finally {
          popEndianness();
          scopes.PopCapturedScope(prevNodeId);
          provided.SwapHead(prevProvided);
        }
      }
    } finally {
      stack.Pop();
    }
  }

  public WriterLabel GetQueueStartLabel(string queueName) {
    var frame = this.frames_.Peek();
    if (frame.QueueScopes.TryGetValue(queueName, out var stack) &&
        stack.Count > 0) {
      return stack.Peek().StartLabel;
    }

    throw new InvalidOperationException(
        $"Queue '{queueName}' has no active scope in the current position scope.");
  }

  public void AssertAllQueuesEmitted() {
    var unemitted = new SortedSet<string>(
        this.unemittedPositionScopeQueueNames_,
        StringComparer.Ordinal);

    foreach (var frame in this.frames_) {
      foreach (var pair in frame.UnemittedQueues) {
        if (pair.Value.Count > 0) {
          unemitted.Add(pair.Key);
        }
      }

      foreach (var pair in frame.QueueScopes) {
        foreach (var scope in pair.Value) {
          if (!scope.IsEmitting && scope.Entries.Count > 0) {
            unemitted.Add(pair.Key);
          }
        }
      }
    }

    if (unemitted.Count > 0) {
      var list = string.Join(", ", unemitted.Select(n => $"'{n}'"));
      throw new InvalidOperationException(
          $"Queue(s) {list} had items deferred via WDeferWithin/DeferToQueue but were never emitted.");
    }
  }
}

