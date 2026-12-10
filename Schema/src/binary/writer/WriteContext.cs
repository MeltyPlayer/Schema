using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

using schema.util.asserts;


namespace schema.binary;

internal sealed class WriteContext {
  private sealed class ObjectReferenceEqualityComparer : IEqualityComparer<object> {
    public static ObjectReferenceEqualityComparer Instance { get; } = new();

    public new bool Equals(object? x, object? y) => object.ReferenceEquals(x, y);

    public int GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
  }

  private sealed class SharedWriteEntry {
    public TaskCompletionSource<long> StartTcs { get; } = new();
    public TaskCompletionSource<long> EndTcs { get; } = new();
  }

  private sealed class SectionScope {
    public TaskCompletionSource<long> StartTcs { get; } = new();
    public List<SectionEntry> Entries { get; } = [];
    public bool IsEmitting { get; set; }
  }

  private sealed class LocalSpaceFrame(Task<long> localBaseTask) {
    public Task<long> LocalBaseTask { get; } = localBaseTask;

    public Dictionary<string, Stack<SectionScope>> SectionScopes { get; } =
      new(StringComparer.Ordinal);

    public Dictionary<string, List<SectionEntry>> UnemittedSections { get; } =
      new(StringComparer.Ordinal);
  }

  private sealed class MemberScopeNode(
      MemberScopeNode? parent,
      bool isAnonymousScope = false) {
    public MemberScopeNode? Parent { get; } = parent;
    public bool IsAnonymousScope { get; } = isAnonymousScope;

    public Dictionary<string, MemberScopeNode> Children { get; } =
      new(StringComparer.Ordinal);

    public TaskCompletionSource<long>? StartPosition { get; private set; }
    public TaskCompletionSource<long>? EndPosition { get; private set; }

    public MemberScopeNode GetOrCreateChild(string name) {
      if (!this.Children.TryGetValue(name, out var child)) {
        child = new MemberScopeNode(this);
        this.Children[name] = child;
      }

      return child;
    }

    public TaskCompletionSource<long> GetOrCreateStartPosition()
      => this.StartPosition ??= new TaskCompletionSource<long>();

    public TaskCompletionSource<long> GetOrCreateEndPosition()
      => this.EndPosition ??= new TaskCompletionSource<long>();
  }

  private readonly record struct SectionEntry(
      Action<IBinaryWriter> Write,
      MemberScopeNode CapturedMemberScope,
      (EndiannessSource Source, Endianness Endianness)? CapturedEndiannessFrame,
      ProvidedNode? CapturedProvidedHead);

  private readonly Stack<LocalSpaceFrame> localSpaceFrames_ = new();
  private readonly HashSet<string> unemittedLocalSpaceSectionNames_ =
      new(StringComparer.Ordinal);
  private readonly Dictionary<object, SharedWriteEntry> sharedObjects_ =
      new(ObjectReferenceEqualityComparer.Instance);

  private MemberScopeNode currentMemberScope_ = new(null);

  public ProvidedStack Provided { get; } = new();

  public WriteContext() {
    this.localSpaceFrames_.Push(new LocalSpaceFrame(Task.FromResult(0L)));
  }

  public Task<long> GetLocalPosition(Task<long> absolutePositionTask) {
    var localBaseTask = this.localSpaceFrames_.Peek().LocalBaseTask;
    return Task.WhenAll(absolutePositionTask, localBaseTask)
               .ContinueWith(task => {
                               var result = task.Result;
                               return result[0] - result[1];
                             });
  }

  public void PushPositionScope(Task<long> absolutePositionTask)
    => this.localSpaceFrames_.Push(new LocalSpaceFrame(absolutePositionTask));

  public void PopPositionScope() {
    Asserts.True(this.localSpaceFrames_.Count >= 2);
    var closing = this.localSpaceFrames_.Pop();

    foreach (var pair in closing.UnemittedSections) {
      if (pair.Value.Count > 0) {
        this.unemittedLocalSpaceSectionNames_.Add(pair.Key);
      }
    }

    foreach (var pair in closing.SectionScopes) {
      foreach (var scope in pair.Value) {
        if (!scope.IsEmitting && scope.Entries.Count > 0) {
          this.unemittedLocalSpaceSectionNames_.Add(pair.Key);
        }
      }
    }
  }

  public void MarkStartOfMember(
      string memberName,
      Task<long> localPositionTask) {
    var child = this.currentMemberScope_.GetOrCreateChild(memberName);
    this.currentMemberScope_ = child;
    CompleteWhenReady_(child.GetOrCreateStartPosition(), localPositionTask);
  }

  public void MarkEndOfMember(Task<long> localPositionTask) {
    var current = this.currentMemberScope_;
    Asserts.Nonnull(current.Parent);
    CompleteWhenReady_(current.GetOrCreateEndPosition(), localPositionTask);
    this.currentMemberScope_ = current.Parent!;
  }

  public void PushMemberScope() {
    this.currentMemberScope_ =
        new MemberScopeNode(this.currentMemberScope_, isAnonymousScope: true);
  }

  public void PopMemberScope() {
    Asserts.True(this.currentMemberScope_.IsAnonymousScope);
    Asserts.Nonnull(this.currentMemberScope_.Parent);
    this.currentMemberScope_ = this.currentMemberScope_.Parent!;
  }

  public Task<long> GetPointerToMemberRelativeToScope(
      string memberPath,
      int parentScopeHops) {
    var targetNode = this.ResolveMemberNode_(memberPath, parentScopeHops);
    return targetNode.GetOrCreateStartPosition().Task;
  }

  public Task<long> GetPointerRelativeToMember(
      string targetMemberPath,
      string baseMemberPath,
      int parentScopeHops) {
    var targetTask =
        this.GetPointerToMemberRelativeToScope(targetMemberPath, parentScopeHops);
    var baseTask =
        this.GetPointerToMemberRelativeToScope(baseMemberPath, parentScopeHops);
    return GetRelativePointer(targetTask, baseTask);
  }

  public Task<long> GetPointerToMemberRelativeToSection(
      string targetMemberPath,
      string sectionName,
      int parentScopeHops) {
    var targetTask =
        this.GetPointerToMemberRelativeToScope(targetMemberPath, parentScopeHops);
    var sectionStartTask = this.GetSectionStartPosition(sectionName);
    return GetRelativePointer(targetTask, sectionStartTask);
  }

  public static Task<long> GetRelativePointer(
      Task<long> targetPositionTask,
      Task<long> basePositionTask)
    => Task.WhenAll(targetPositionTask, basePositionTask)
           .ContinueWith(task => {
             var result = task.Result;
             return result[0] - result[1];
           });

  public Task<long> GetSectionStartPosition(string sectionName) {
    var frame = this.localSpaceFrames_.Peek();
    if (frame.SectionScopes.TryGetValue(sectionName, out var stack) &&
        stack.Count > 0) {
      return stack.Peek().StartTcs.Task;
    }

    throw new InvalidOperationException(
        $"Section '{sectionName}' has no active scope in the current local space.");
  }

  public bool TryBeginSharedWrite(
      object instance,
      out Task<long> absoluteStartPosition,
      out Task<long> absoluteEndPosition) {
    if (this.sharedObjects_.TryGetValue(instance, out var existing)) {
      absoluteStartPosition = existing.StartTcs.Task;
      absoluteEndPosition = existing.EndTcs.Task;
      return false;
    }

    var created = new SharedWriteEntry();
    this.sharedObjects_[instance] = created;
    absoluteStartPosition = created.StartTcs.Task;
    absoluteEndPosition = created.EndTcs.Task;
    return true;
  }

  public void CompleteSharedWrite(
      object instance,
      Task<long> absoluteStartPosition,
      Task<long> absoluteEndPosition) {
    if (!this.sharedObjects_.TryGetValue(instance, out var entry)) {
      throw new InvalidOperationException(
          "CompleteSharedWrite called for an instance that was not started via TryBeginSharedWrite.");
    }

    CompleteWhenReady_(entry.StartTcs, absoluteStartPosition);
    CompleteWhenReady_(entry.EndTcs, absoluteEndPosition);
  }

  public void MarkSharedMember(
      string memberName,
      Task<long> localStartPosition,
      Task<long> localEndPosition) {
    var child = this.currentMemberScope_.GetOrCreateChild(memberName);
    CompleteWhenReady_(child.GetOrCreateStartPosition(), localStartPosition);
    CompleteWhenReady_(child.GetOrCreateEndPosition(), localEndPosition);
  }

  public Task<long> GetSizeOfMemberRelativeToScope(
      string memberPath,
      int parentScopeHops) {
    var targetNode = this.ResolveMemberNode_(memberPath, parentScopeHops);
    var startTask = targetNode.GetOrCreateStartPosition().Task;
    var endTask = targetNode.GetOrCreateEndPosition().Task;
    return Task.WhenAll(startTask, endTask)
               .ContinueWith(_ => endTask.Result - startTask.Result);
  }

  public void PushSectionScope(string sectionName) {
    var frame = this.localSpaceFrames_.Peek();
    if (!frame.SectionScopes.TryGetValue(sectionName, out var stack)) {
      stack = new Stack<SectionScope>();
      frame.SectionScopes[sectionName] = stack;
    }

    stack.Push(new SectionScope());
  }

  public void AddToSection(
      string sectionName,
      Action<IBinaryWriter> write,
      (EndiannessSource Source, Endianness Endianness)? endiannessFrame) {
    var frame = this.localSpaceFrames_.Peek();
    List<SectionEntry>? targetQueue = null;
    if (frame.SectionScopes.TryGetValue(sectionName, out var stack)) {
      foreach (var scope in stack) {
        if (!scope.IsEmitting) {
          targetQueue = scope.Entries;
          break;
        }
      }
    }

    if (targetQueue == null) {
      if (!frame.UnemittedSections.TryGetValue(sectionName,
                                               out targetQueue!)) {
        targetQueue = [];
        frame.UnemittedSections[sectionName] = targetQueue;
      }
    }

    targetQueue.Add(
        new SectionEntry(
            write,
            this.currentMemberScope_,
            endiannessFrame,
            this.Provided.Head));
  }

  public void PopAndEmitSectionScope(
      string sectionName,
      IBinaryWriter writer,
      Action<(EndiannessSource Source, Endianness Endianness)?> pushEndiannessFrame,
      Action popEndianness) {
    var frame = this.localSpaceFrames_.Peek();
    Asserts.True(
        frame.SectionScopes.TryGetValue(sectionName, out var stack) &&
        stack.Count > 0,
        $"Expected an active section scope for '{sectionName}'.");

    var scope = stack.Peek();
    scope.IsEmitting = true;
    CompleteWhenReady_(scope.StartTcs, writer.GetLocalPosition());

    try {
      foreach (var entry in scope.Entries) {
        var prevScope = this.currentMemberScope_;
        var prevProvided = this.Provided.SwapHead(entry.CapturedProvidedHead);
        this.currentMemberScope_ = entry.CapturedMemberScope;
        pushEndiannessFrame(entry.CapturedEndiannessFrame);
        try {
          entry.Write(writer);
        } finally {
          popEndianness();
          this.currentMemberScope_ = prevScope;
          this.Provided.SwapHead(prevProvided);
        }
      }
    } finally {
      stack.Pop();
    }
  }

  public void AssertAllSectionsEmitted() {
    var unemitted = new SortedSet<string>(
        this.unemittedLocalSpaceSectionNames_,
        StringComparer.Ordinal);

    foreach (var frame in this.localSpaceFrames_) {
      foreach (var pair in frame.UnemittedSections) {
        if (pair.Value.Count > 0) {
          unemitted.Add(pair.Key);
        }
      }

      foreach (var pair in frame.SectionScopes) {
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
          $"Section(s) {list} had items added via WDeferToQueue/AddToSection but were never emitted.");
    }
  }

  private MemberScopeNode ResolveMemberNode_(
      string memberPath,
      int parentScopeHops) {
    var node = this.currentMemberScope_;
    for (var i = 0; i < parentScopeHops; ++i) {
      Asserts.Nonnull(node.Parent);
      node = node.Parent!;
    }

    if (string.IsNullOrEmpty(memberPath)) {
      return node;
    }

    foreach (var segment in memberPath.Split('.')) {
      node = node.GetOrCreateChild(segment);
    }

    return node;
  }

  private static void CompleteWhenReady_(
      TaskCompletionSource<long> target,
      Task<long> source) {
    if (source.Status == TaskStatus.RanToCompletion) {
      target.SetResult(source.Result);
      return;
    }

    source.ContinueWith(
        t => target.SetResult(t.Result),
        TaskContinuationOptions.ExecuteSynchronously);
  }
}
