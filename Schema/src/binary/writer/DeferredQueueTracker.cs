using System;
using System.Collections.Generic;
using System.Linq;

using schema.binary.io;
using schema.util.asserts;


namespace schema.binary;

internal sealed class DeferredQueueTracker {
  private abstract class DeferredCallBase {
    public abstract void Invoke(IBinaryWriter writer);
    public abstract void Return();
  }

  private sealed class TypedDeferredCall<TState> : DeferredCallBase {
    [ThreadStatic]
    private static Stack<TypedDeferredCall<TState>>? t_pool_;

    private Action<IBinaryWriter, TState>? write_;
    private TState state_ = default!;

    public static TypedDeferredCall<TState> Rent(
        TState state,
        Action<IBinaryWriter, TState> write) {
      var node = t_pool_ is { Count: > 0 } pool ? pool.Pop() : new();
      node.state_ = state;
      node.write_ = write;
      return node;
    }

    public override void Invoke(IBinaryWriter writer) => this.write_!(writer, this.state_);

    public override void Return() {
      this.write_ = null;
      this.state_ = default!;
      var pool = t_pool_ ??= new();
      if (pool.Count < 64) {
        pool.Push(this);
      }
    }
  }

  private sealed class QueueScope {
    public WriterLabel StartLabel { get; set; }
    public List<QueueEntry> Entries { get; } = [];
    public bool IsEmitting { get; set; }
  }

  private sealed class PositionScopeFrame {
    public long LocalBase { get; set; }
    public WriterLabel EndLabel { get; set; }

    public Dictionary<SchemaKey, Stack<QueueScope>>? QueueScopes { get; set; }

    public Dictionary<SchemaKey, List<QueueEntry>>? UnemittedQueues { get; set; }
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
      DeferredCallBase? UnboxedCall,
      int CapturedContainerNodeId,
      int CapturedMemberNodeId,
      bool CapturedIsTracked,
      (EndiannessSource Source, Endianness Endianness)? CapturedEndiannessFrame,
      ProvidedNode? CapturedProvidedHead);

  private readonly WriterLabelTable labels_;
  private readonly Stack<PositionScopeFrame> frames_ = new();
  private Stack<QueueScope>? queueScopePool_;
  private Stack<List<QueueEntry>>? entryListPool_;
  private Stack<PositionScopeFrame>? framePool_;
  private HashSet<SchemaKey>? unemittedPositionScopeQueueKeys_;

  public DeferredQueueTracker(WriterLabelTable labels) {
    this.labels_ = labels;
    this.frames_.Push(this.RentFrame_(0L, default));
  }

  private PositionScopeFrame RentFrame_(long localBase, WriterLabel endLabel) {
    var frame = this.framePool_ is { Count: > 0 } pool
        ? pool.Pop()
        : new PositionScopeFrame();
    frame.LocalBase = localBase;
    frame.EndLabel = endLabel;
    return frame;
  }

  private void ReturnEntriesList_(List<QueueEntry> list) {
    for (var i = 0; i < list.Count; ++i) {
      list[i].UnboxedCall?.Return();
    }
    list.Clear();
    var pool = this.entryListPool_ ??= new();
    if (pool.Count < 32) {
      pool.Push(list);
    }
  }

  private void ReturnScope_(QueueScope scope) {
    for (var i = 0; i < scope.Entries.Count; ++i) {
      scope.Entries[i].UnboxedCall?.Return();
    }
    scope.Entries.Clear();
    scope.IsEmitting = false;
    var pool = this.queueScopePool_ ??= new();
    if (pool.Count < 32) {
      pool.Push(scope);
    }
  }

  private void ReturnFrame_(PositionScopeFrame frame) {
    if (frame.UnemittedQueues != null) {
      foreach (var pair in frame.UnemittedQueues) {
        this.ReturnEntriesList_(pair.Value);
      }
      frame.UnemittedQueues.Clear();
    }
    if (frame.QueueScopes != null) {
      foreach (var pair in frame.QueueScopes) {
        while (pair.Value.Count > 0) {
          this.ReturnScope_(pair.Value.Pop());
        }
      }
      frame.QueueScopes.Clear();
    }
    var pool = this.framePool_ ??= new();
    if (pool.Count < 16) {
      pool.Push(frame);
    }
  }

  public void Reset() {
    while (this.frames_.Count > 0) {
      this.ReturnFrame_(this.frames_.Pop());
    }
    this.frames_.Push(this.RentFrame_(0L, default));
    this.unemittedPositionScopeQueueKeys_?.Clear();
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
    => this.frames_.Push(this.RentFrame_(absolutePosition, this.labels_.Create()));

  public void PopBasePositionScope(long absolutePosition) {
    Asserts.True(this.frames_.Count >= 2);
    var closing = this.frames_.Pop();
    this.labels_.Mark(closing.EndLabel, absolutePosition);

    if (closing.UnemittedQueues != null) {
      foreach (var pair in closing.UnemittedQueues) {
        if (pair.Value.Count > 0) {
          (this.unemittedPositionScopeQueueKeys_ ??= new()).Add(pair.Key);
        }
      }
    }

    if (closing.QueueScopes != null) {
      foreach (var pair in closing.QueueScopes) {
        foreach (var scope in pair.Value) {
          if (!scope.IsEmitting && scope.Entries.Count > 0) {
            (this.unemittedPositionScopeQueueKeys_ ??= new()).Add(pair.Key);
          }
        }
      }
    }

    this.ReturnFrame_(closing);
  }

  public void PushQueueScope(SchemaKey queueKey) {
    var frame = this.frames_.Peek();
    var queueScopes = frame.QueueScopes ??= new();
    if (!queueScopes.TryGetValue(queueKey, out var stack)) {
      stack = new Stack<QueueScope>();
      queueScopes[queueKey] = stack;
    }

    var scope = this.queueScopePool_ is { Count: > 0 } pool
        ? pool.Pop()
        : new QueueScope();
    scope.StartLabel = this.labels_.Create();
    scope.IsEmitting = false;
    stack.Push(scope);
  }

  public void DeferToQueue(
      SchemaKey queueKey,
      Action<IBinaryWriter> write,
      int containerNodeId,
      int memberNodeId,
      bool isTracked,
      (EndiannessSource Source, Endianness Endianness)? endiannessFrame,
      ProvidedNode? providedHead)
    => this.GetOrCreateQueueEntryList_(queueKey).Add(
        new QueueEntry(
            write,
            null,
            null,
            null,
            null,
            containerNodeId,
            memberNodeId,
            isTracked,
            endiannessFrame,
            providedHead));

  public void DeferToQueue<TState>(
      SchemaKey queueKey,
      TState state,
      Action<IBinaryWriter, TState> write,
      int containerNodeId,
      int memberNodeId,
      bool isTracked,
      (EndiannessSource Source, Endianness Endianness)? endiannessFrame,
      ProvidedNode? providedHead) {
    if (typeof(TState).IsValueType) {
      this.GetOrCreateQueueEntryList_(queueKey).Add(
          new QueueEntry(
              null,
              null,
              null,
              null,
              TypedDeferredCall<TState>.Rent(state, write),
              containerNodeId,
              memberNodeId,
              isTracked,
              endiannessFrame,
              providedHead));
      return;
    }

    this.GetOrCreateQueueEntryList_(queueKey).Add(
        new QueueEntry(
            null,
            write,
            state,
            QueueInvoker<TState>.Invoke,
            null,
            containerNodeId,
            memberNodeId,
            isTracked,
            endiannessFrame,
            providedHead));
  }

  private List<QueueEntry> GetOrCreateQueueEntryList_(SchemaKey queueKey) {
    var frame = this.frames_.Peek();
    List<QueueEntry>? targetQueue = null;
    if (frame.QueueScopes != null &&
        frame.QueueScopes.TryGetValue(queueKey, out var stack) &&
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
      var unemittedQueues = frame.UnemittedQueues ??= new();
      if (!unemittedQueues.TryGetValue(queueKey, out targetQueue!)) {
        targetQueue = this.entryListPool_ is { Count: > 0 } pool
            ? pool.Pop()
            : [];
        unemittedQueues[queueKey] = targetQueue;
      }
    }

    return targetQueue;
  }

  public void PopAndEmitQueueScope(
      SchemaKey queueKey,
      IBinaryWriter writer,
      long absolutePosition,
      MemberScopeTree? scopes,
      ProvidedStack? provided,
      DelayedContentOutputStream outputStream,
      WriteContext writeContext) {
    var frame = this.frames_.Peek();
    Stack<QueueScope>? stack = null;
    if (frame.QueueScopes == null ||
        !frame.QueueScopes.TryGetValue(queueKey, out stack) ||
        stack.Count == 0) {
      Asserts.Fail($"Expected an active queue scope for {queueKey.FormatForMessage()}.");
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
          } else if (entry.UnboxedCall != null) {
            entry.UnboxedCall.Invoke(writer);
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
      this.ReturnScope_(stack.Pop());
    }
  }

  public WriterLabel GetQueueStartLabel(SchemaKey queueKey) {
    var frame = this.frames_.Peek();
    if (frame.QueueScopes != null &&
        frame.QueueScopes.TryGetValue(queueKey, out var stack) &&
        stack.Count > 0) {
      return stack.Peek().StartLabel;
    }

    throw new InvalidOperationException(
        $"Queue {queueKey.FormatForMessage()} has no active scope in the current position scope.");
  }

  public void AssertAllQueuesEmitted() {
    SortedSet<string>? unemitted = null;
    if (this.unemittedPositionScopeQueueKeys_ is { Count: > 0 }) {
      unemitted = new SortedSet<string>(StringComparer.Ordinal);
      foreach (var key in this.unemittedPositionScopeQueueKeys_) {
        unemitted.Add(key.FormatForMessage());
      }
    }

    foreach (var frame in this.frames_) {
      if (frame.UnemittedQueues != null) {
        foreach (var pair in frame.UnemittedQueues) {
          if (pair.Value.Count > 0) {
            (unemitted ??= new SortedSet<string>(StringComparer.Ordinal)).Add(
                pair.Key.FormatForMessage());
          }
        }
      }

      if (frame.QueueScopes != null) {
        foreach (var pair in frame.QueueScopes) {
          foreach (var scope in pair.Value) {
            if (!scope.IsEmitting && scope.Entries.Count > 0) {
              (unemitted ??= new SortedSet<string>(StringComparer.Ordinal)).Add(
                  pair.Key.FormatForMessage());
            }
          }
        }
      }
    }

    if (unemitted != null && unemitted.Count > 0) {
      var list = string.Join(", ", unemitted);
      throw new InvalidOperationException(
          $"Queue(s) {list} had items deferred via WDeferTo/DeferToQueue but were never emitted.");
    }
  }
}

