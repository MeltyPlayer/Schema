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

    public Dictionary<string, Stack<QueueScope>>? QueueScopes { get; set; }

    public Dictionary<string, List<QueueEntry>>? UnemittedQueues { get; set; }
  }

  private readonly record struct QueueEntry(
      Action<IBinaryWriter> Write,
      int CapturedContainerNodeId,
      int CapturedMemberNodeId,
      (EndiannessSource Source, Endianness Endianness)? CapturedEndiannessFrame,
      ProvidedNode? CapturedProvidedHead);

  private readonly WriterLabelTable labels_;
  private readonly Stack<PositionScopeFrame> frames_ = new();
  private HashSet<string>? unemittedPositionScopeQueueNames_;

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

    if (closing.UnemittedQueues != null) {
      foreach (var pair in closing.UnemittedQueues) {
        if (pair.Value.Count > 0) {
          (this.unemittedPositionScopeQueueNames_ ??= new(StringComparer.Ordinal)).Add(pair.Key);
        }
      }
    }

    if (closing.QueueScopes != null) {
      foreach (var pair in closing.QueueScopes) {
        foreach (var scope in pair.Value) {
          if (!scope.IsEmitting && scope.Entries.Count > 0) {
            (this.unemittedPositionScopeQueueNames_ ??= new(StringComparer.Ordinal)).Add(pair.Key);
          }
        }
      }
    }
  }

  public void PushQueueScope(string queueName) {
    var frame = this.frames_.Peek();
    var queueScopes = frame.QueueScopes ??= new(StringComparer.Ordinal);
    if (!queueScopes.TryGetValue(queueName, out var stack)) {
      stack = new Stack<QueueScope>();
      queueScopes[queueName] = stack;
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
    if (frame.QueueScopes != null &&
        frame.QueueScopes.TryGetValue(queueName, out var stack) &&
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
      var unemittedQueues = frame.UnemittedQueues ??= new(StringComparer.Ordinal);
      if (!unemittedQueues.TryGetValue(queueName, out targetQueue!)) {
        targetQueue = [];
        unemittedQueues[queueName] = targetQueue;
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
    Stack<QueueScope>? stack = null;
    Asserts.True(
        frame.QueueScopes != null &&
        frame.QueueScopes.TryGetValue(queueName, out stack) &&
        stack.Count > 0,
        $"Expected an active queue scope for '{queueName}'.");

    var scope = stack!.Peek();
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
    if (frame.QueueScopes != null &&
        frame.QueueScopes.TryGetValue(queueName, out var stack) &&
        stack.Count > 0) {
      return stack.Peek().StartLabel;
    }

    throw new InvalidOperationException(
        $"Queue '{queueName}' has no active scope in the current position scope.");
  }

  public void AssertAllQueuesEmitted() {
    SortedSet<string>? unemitted = null;
    if (this.unemittedPositionScopeQueueNames_ is { Count: > 0 }) {
      unemitted = new SortedSet<string>(
          this.unemittedPositionScopeQueueNames_,
          StringComparer.Ordinal);
    }

    foreach (var frame in this.frames_) {
      if (frame.UnemittedQueues != null) {
        foreach (var pair in frame.UnemittedQueues) {
          if (pair.Value.Count > 0) {
            (unemitted ??= new SortedSet<string>(StringComparer.Ordinal)).Add(pair.Key);
          }
        }
      }

      if (frame.QueueScopes != null) {
        foreach (var pair in frame.QueueScopes) {
          foreach (var scope in pair.Value) {
            if (!scope.IsEmitting && scope.Entries.Count > 0) {
              (unemitted ??= new SortedSet<string>(StringComparer.Ordinal)).Add(pair.Key);
            }
          }
        }
      }
    }

    if (unemitted != null && unemitted.Count > 0) {
      var list = string.Join(", ", unemitted.Select(n => $"'{n}'"));
      throw new InvalidOperationException(
          $"Queue(s) {list} had items deferred via WDeferWithin/DeferToQueue but were never emitted.");
    }
  }
}

