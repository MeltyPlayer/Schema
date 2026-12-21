using System;
using System.Collections.Generic;

using schema.binary.io;
using schema.util.asserts;


namespace schema.binary;

internal sealed class DeferredTracker {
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

  private sealed class DeferredScope {
    public WriterLabel StartLabel { get; set; }
    public List<DeferredEntry> Entries { get; } = [];
    public bool IsEmitting { get; set; }
  }

  private sealed class PositionScopeFrame {
    public long LocalBase { get; set; }
    public WriterLabel EndLabel { get; set; }

    public Dictionary<SchemaKey, Stack<DeferredScope>>? DeferredScopes { get; set; }
    public Dictionary<SchemaKey, List<DeferredEntry>>? UnemittedDeferreds { get; set; }
    public Dictionary<SchemaKey, WriterLabel>? LastEmittedDeferredLabels { get; set; }
    public Dictionary<SchemaKey, WriterLabel>? NamedLabels { get; set; }
  }

  private static class DeferredInvoker<TState> {
    public static readonly Action<IBinaryWriter, Delegate, object?> Invoke =
        static (writer, del, state) => ((Action<IBinaryWriter, TState>) del)(
            writer,
            (TState) state!);
  }

  private readonly record struct DeferredEntry(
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
  private Stack<DeferredScope>? scopePool_;
  private Stack<List<DeferredEntry>>? entryListPool_;
  private Stack<PositionScopeFrame>? framePool_;
  private HashSet<SchemaKey>? unemittedPositionScopeKeys_;

  public DeferredTracker(WriterLabelTable labels) {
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

  private void ReturnEntriesList_(List<DeferredEntry> list) {
    for (var i = 0; i < list.Count; ++i) {
      list[i].UnboxedCall?.Return();
    }
    list.Clear();
    var pool = this.entryListPool_ ??= new();
    if (pool.Count < 32) {
      pool.Push(list);
    }
  }

  private void ReturnScope_(DeferredScope scope) {
    for (var i = 0; i < scope.Entries.Count; ++i) {
      scope.Entries[i].UnboxedCall?.Return();
    }
    scope.Entries.Clear();
    scope.IsEmitting = false;
    var pool = this.scopePool_ ??= new();
    if (pool.Count < 32) {
      pool.Push(scope);
    }
  }

  private void ReturnFrame_(PositionScopeFrame frame) {
    if (frame.UnemittedDeferreds != null) {
      foreach (var pair in frame.UnemittedDeferreds) {
        this.ReturnEntriesList_(pair.Value);
      }
      frame.UnemittedDeferreds.Clear();
    }
    if (frame.DeferredScopes != null) {
      foreach (var pair in frame.DeferredScopes) {
        while (pair.Value.Count > 0) {
          this.ReturnScope_(pair.Value.Pop());
        }
      }
      frame.DeferredScopes.Clear();
    }
    frame.LastEmittedDeferredLabels?.Clear();
    frame.NamedLabels?.Clear();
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
    this.unemittedPositionScopeKeys_?.Clear();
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

    if (closing.UnemittedDeferreds != null) {
      foreach (var pair in closing.UnemittedDeferreds) {
        if (pair.Value.Count > 0) {
          (this.unemittedPositionScopeKeys_ ??= new()).Add(pair.Key);
        }
      }
    }

    if (closing.DeferredScopes != null) {
      foreach (var pair in closing.DeferredScopes) {
        foreach (var scope in pair.Value) {
          if (!scope.IsEmitting && scope.Entries.Count > 0) {
            (this.unemittedPositionScopeKeys_ ??= new()).Add(pair.Key);
          }
        }
      }
    }

    this.ReturnFrame_(closing);
  }

  public WriterLabel GetOrCreateNamedLabel(SchemaKey labelKey) {
    var frame = this.frames_.Peek();
    var namedLabels = frame.NamedLabels ??= new();
    if (!namedLabels.TryGetValue(labelKey, out var label)) {
      label = this.labels_.Create();
      namedLabels[labelKey] = label;
    }

    return label;
  }

  public void MarkNamedLabel(SchemaKey labelKey, long absolutePosition) {
    var label = this.GetOrCreateNamedLabel(labelKey);
    if (this.labels_.IsDirectlyMarked(label)) {
      throw new InvalidOperationException(
          $"Label {labelKey.FormatForMessage()} was already marked in the current position scope.");
    }

    this.labels_.Mark(label, absolutePosition);
  }

  public void PushDeferredScope(SchemaKey deferredKey) {
    var frame = this.frames_.Peek();
    var deferredScopes = frame.DeferredScopes ??= new();
    if (!deferredScopes.TryGetValue(deferredKey, out var stack)) {
      stack = new Stack<DeferredScope>();
      deferredScopes[deferredKey] = stack;
    }

    var scope = this.scopePool_ is { Count: > 0 } pool
        ? pool.Pop()
        : new DeferredScope();
    scope.StartLabel = this.labels_.Create();
    scope.IsEmitting = false;
    stack.Push(scope);
  }

  public void DeferTo(
      SchemaKey deferredKey,
      Action<IBinaryWriter> write,
      int containerNodeId,
      int memberNodeId,
      bool isTracked,
      (EndiannessSource Source, Endianness Endianness)? endiannessFrame,
      ProvidedNode? providedHead)
    => this.GetOrCreateEntryList_(deferredKey).Add(
        new DeferredEntry(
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

  public void DeferTo<TState>(
      SchemaKey deferredKey,
      TState state,
      Action<IBinaryWriter, TState> write,
      int containerNodeId,
      int memberNodeId,
      bool isTracked,
      (EndiannessSource Source, Endianness Endianness)? endiannessFrame,
      ProvidedNode? providedHead) {
    if (typeof(TState).IsValueType) {
      this.GetOrCreateEntryList_(deferredKey).Add(
          new DeferredEntry(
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

    this.GetOrCreateEntryList_(deferredKey).Add(
        new DeferredEntry(
            null,
            write,
            state,
            DeferredInvoker<TState>.Invoke,
            null,
            containerNodeId,
            memberNodeId,
            isTracked,
            endiannessFrame,
            providedHead));
  }

  private List<DeferredEntry> GetOrCreateEntryList_(SchemaKey deferredKey) {
    var frame = this.frames_.Peek();
    List<DeferredEntry>? targetList = null;
    if (frame.DeferredScopes != null &&
        frame.DeferredScopes.TryGetValue(deferredKey, out var stack) &&
        stack.Count > 0) {
      foreach (var scope in stack) {
        if (!scope.IsEmitting) {
          targetList = scope.Entries;
          break;
        }
      }

      if (targetList == null) {
        targetList = stack.Peek().Entries;
      }
    }

    if (targetList == null) {
      var unemittedDeferreds = frame.UnemittedDeferreds ??= new();
      if (!unemittedDeferreds.TryGetValue(deferredKey, out targetList!)) {
        targetList = this.entryListPool_ is { Count: > 0 } pool
            ? pool.Pop()
            : [];
        unemittedDeferreds[deferredKey] = targetList;
      }
    }

    return targetList;
  }

  public void PopAndEmitDeferredScope(
      SchemaKey deferredKey,
      IBinaryWriter writer,
      MemberScopeTree? scopes,
      ProvidedStack? provided,
      DelayedContentOutputStream outputStream,
      WriteContext writeContext,
      uint align = 0) {
    var frame = this.frames_.Peek();
    Stack<DeferredScope>? stack = null;
    if (frame.DeferredScopes == null ||
        !frame.DeferredScopes.TryGetValue(deferredKey, out stack) ||
        stack.Count == 0) {
      Asserts.Fail($"Expected an active deferred scope for {deferredKey.FormatForMessage()}.");
    }

    var scope = stack!.Peek();
    (frame.LastEmittedDeferredLabels ??= new())[deferredKey] = scope.StartLabel;

    if (scope.Entries.Count == 0) {
      this.labels_.Mark(scope.StartLabel, outputStream.Position, isEmpty: true);
      this.ReturnScope_(stack.Pop());
      return;
    }

    if (align > 1) {
      writer.Align(align);
    }

    scope.IsEmitting = true;
    this.labels_.Mark(scope.StartLabel, outputStream.Position, isEmpty: false);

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

  public WriterLabel GetDeferredStartLabel(SchemaKey deferredKey) {
    var frame = this.frames_.Peek();
    if (frame.DeferredScopes != null &&
        frame.DeferredScopes.TryGetValue(deferredKey, out var stack) &&
        stack.Count > 0) {
      return stack.Peek().StartLabel;
    }

    if (frame.LastEmittedDeferredLabels != null &&
        frame.LastEmittedDeferredLabels.TryGetValue(deferredKey, out var lastLabel)) {
      return lastLabel;
    }

    throw new InvalidOperationException(
        $"Deferred block {deferredKey.FormatForMessage()} has no active scope in the current position scope.");
  }

  public void AssertAllDeferredEmitted() {
    SortedSet<string>? unemitted = null;
    if (this.unemittedPositionScopeKeys_ is { Count: > 0 }) {
      unemitted = new SortedSet<string>(StringComparer.Ordinal);
      foreach (var key in this.unemittedPositionScopeKeys_) {
        unemitted.Add(key.FormatForMessage());
      }
    }

    foreach (var frame in this.frames_) {
      if (frame.UnemittedDeferreds != null) {
        foreach (var pair in frame.UnemittedDeferreds) {
          if (pair.Value.Count > 0) {
            (unemitted ??= new SortedSet<string>(StringComparer.Ordinal)).Add(
                pair.Key.FormatForMessage());
          }
        }
      }

      if (frame.DeferredScopes != null) {
        foreach (var pair in frame.DeferredScopes) {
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
          $"Deferred block(s) {list} had items deferred via WDeferTo/DeferTo but were never emitted.");
    }
  }
}

