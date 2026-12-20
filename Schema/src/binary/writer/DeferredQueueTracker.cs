using System;
using System.Collections.Generic;
using System.Linq;

using schema.binary.io;
using schema.util.asserts;


namespace schema.binary;

internal sealed class DeferredQueueTracker {
  private sealed class QueueScope(WriterLabel startLabel) {
    public WriterLabel StartLabel { get; } = startLabel;
    public List<QueueEntry> Entries { get; } = [];
    public bool IsEmitting { get; set; }
  }

  private sealed class PositionScopeFrame(long localBase, WriterLabel endLabel) {
    public long LocalBase { get; } = localBase;
    public WriterLabel EndLabel { get; } = endLabel;

    public Dictionary<string, Stack<QueueScope>>? QueueScopes { get; set; }

    public Dictionary<string, List<QueueEntry>>? UnemittedQueues { get; set; }
  }

  private static class QueueInvoker<TState> {
    public static readonly Action<IBinaryWriter, Delegate, object?> Invoke =
        static (writer, del, state) => ((Action<IBinaryWriter, TState>) del)(
            writer,
            (TState) state!);
  }

  private readonly record struct QueueEntry(
      Action<IBinaryWriter>? Write,
      Delegate? WriteWithState,
      object? State,
      Action<IBinaryWriter, Delegate, object?>? Invoker,
      int CapturedContainerNodeId,
      int CapturedMemberNodeId,
      bool CapturedIsTracked,
      (EndiannessSource Source, Endianness Endianness)? CapturedEndiannessFrame,
      ProvidedNode? CapturedProvidedHead);

  private readonly WriterLabelTable labels_;
  private readonly Stack<PositionScopeFrame> frames_ = new();
  private HashSet<string>? unemittedPositionScopeQueueNames_;

  public DeferredQueueTracker(WriterLabelTable labels) {
    this.labels_ = labels;
    this.frames_.Push(new PositionScopeFrame(0L, default));
  }

  public void Reset() {
    this.frames_.Clear();
    this.frames_.Push(new PositionScopeFrame(0L, default));
    this.unemittedPositionScopeQueueNames_?.Clear();
  }

  public long CurrentLocalBase => this.frames_.Peek().LocalBase;

  public (long LocalBase, WriterLabel EndLabel) GetCurrentPositionScopeBounds() {
    if (this.frames_.Count < 2) {
      throw new InvalidOperationException(
          "WriteSizeOfBasePositionScope requires an active base position scope pushed via [BasePositionScope] or PushBasePositionScope().");
    }

    var frame = this.frames_.Peek();
    return (frame.LocalBase, frame.EndLabel);
  }

  public long GetLocalPosition(long absolutePosition)
    => absolutePosition - this.frames_.Peek().LocalBase;

  public void PushBasePositionScope(long absolutePosition)
    => this.frames_.Push(new PositionScopeFrame(absolutePosition, this.labels_.Create()));

  public void PopBasePositionScope(long absolutePosition) {
    Asserts.True(this.frames_.Count >= 2);
    var closing = this.frames_.Pop();
    this.labels_.Mark(closing.EndLabel, absolutePosition);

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
      bool isTracked,
      (EndiannessSource Source, Endianness Endianness)? endiannessFrame,
      ProvidedNode? providedHead)
    => this.GetOrCreateQueueEntryList_(queueName).Add(
        new QueueEntry(
            write,
            null,
            null,
            null,
            containerNodeId,
            memberNodeId,
            isTracked,
            endiannessFrame,
            providedHead));

  public void DeferToQueue<TState>(
      string queueName,
      TState state,
      Action<IBinaryWriter, TState> write,
      int containerNodeId,
      int memberNodeId,
      bool isTracked,
      (EndiannessSource Source, Endianness Endianness)? endiannessFrame,
      ProvidedNode? providedHead)
    => this.GetOrCreateQueueEntryList_(queueName).Add(
        new QueueEntry(
            null,
            write,
            state,
            QueueInvoker<TState>.Invoke,
            containerNodeId,
            memberNodeId,
            isTracked,
            endiannessFrame,
            providedHead));

  private List<QueueEntry> GetOrCreateQueueEntryList_(string queueName) {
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

    return targetQueue;
  }

  public void PopAndEmitQueueScope(
      string queueName,
      IBinaryWriter writer,
      long absolutePosition,
      MemberScopeTree? scopes,
      ProvidedStack? provided,
      DelayedContentOutputStream outputStream,
      WriteContext writeContext) {
    var frame = this.frames_.Peek();
    Stack<QueueScope>? stack = null;
    if (frame.QueueScopes == null ||
        !frame.QueueScopes.TryGetValue(queueName, out stack) ||
        stack.Count == 0) {
      Asserts.Fail($"Expected an active queue scope for '{queueName}'.");
    }

    var scope = stack!.Peek();
    scope.IsEmitting = true;
    this.labels_.Mark(scope.StartLabel, absolutePosition);

    try {
      for (var i = 0; i < scope.Entries.Count; ++i) {
        var entry = scope.Entries[i];
        var prevProvided = provided != null
            ? provided.SwapHead(entry.CapturedProvidedHead)
            : (entry.CapturedProvidedHead != null
                ? writeContext.Provided.SwapHead(entry.CapturedProvidedHead)
                : null);
        var activeProvided = provided ?? (entry.CapturedProvidedHead != null ? writeContext.Provided : null);
        var prevTracked = writeContext.SwapCurrentScopeTracked(entry.CapturedIsTracked);
        var prevNodeId = scopes != null ? scopes.CurrentNodeId : 0;
        if (scopes != null) {
          scopes.PushCapturedScope(
              entry.CapturedContainerNodeId,
              entry.CapturedMemberNodeId);
        }
        outputStream.PushEndiannessFrame(entry.CapturedEndiannessFrame);
        try {
          if (entry.Write != null) {
            entry.Write(writer);
          } else {
            entry.Invoker!(writer, entry.WriteWithState!, entry.State);
          }
        } finally {
          outputStream.PopEndianness();
          if (scopes != null) {
            scopes.PopCapturedScope(prevNodeId);
          }
          writeContext.SwapCurrentScopeTracked(prevTracked);
          activeProvided?.SwapHead(prevProvided);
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
          $"Queue(s) {list} had items deferred via WDeferTo/DeferToQueue but were never emitted.");
    }
  }
}

