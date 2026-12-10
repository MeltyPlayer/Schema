using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using schema.util.asserts;


namespace schema.binary;

internal sealed class WriteContext {
  private sealed class LocalSpaceFrame(Task<long> localBaseTask) {
    public Task<long> LocalBaseTask { get; } = localBaseTask;

    public Dictionary<string, Stack<List<SectionEntry>>> SectionScopes { get; } =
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

  public void PushLocalSpace(Task<long> absolutePositionTask)
    => this.localSpaceFrames_.Push(new LocalSpaceFrame(absolutePositionTask));

  public void PopLocalSpace() {
    Asserts.True(this.localSpaceFrames_.Count >= 2);
    var closing = this.localSpaceFrames_.Pop();

    foreach (var pair in closing.UnemittedSections) {
      if (pair.Value.Count > 0) {
        this.unemittedLocalSpaceSectionNames_.Add(pair.Key);
      }
    }

    foreach (var pair in closing.SectionScopes) {
      foreach (var queue in pair.Value) {
        if (queue.Count > 0) {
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
      stack = new Stack<List<SectionEntry>>();
      frame.SectionScopes[sectionName] = stack;
    }

    stack.Push([]);
  }

  public void AddToSection(
      string sectionName,
      Action<IBinaryWriter> write,
      (EndiannessSource Source, Endianness Endianness)? endiannessFrame) {
    var frame = this.localSpaceFrames_.Peek();
    List<SectionEntry> targetQueue;
    if (frame.SectionScopes.TryGetValue(sectionName, out var stack) &&
        stack.Count > 0) {
      targetQueue = stack.Peek();
    } else {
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

    var entries = stack.Pop();
    foreach (var entry in entries) {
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
        foreach (var queue in pair.Value) {
          if (queue.Count > 0) {
            unemitted.Add(pair.Key);
          }
        }
      }
    }

    if (unemitted.Count > 0) {
      var list = string.Join(", ", unemitted.Select(n => $"'{n}'"));
      throw new InvalidOperationException(
          $"Section(s) {list} had items added via WAddToSection/AddToSection but were never emitted.");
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
