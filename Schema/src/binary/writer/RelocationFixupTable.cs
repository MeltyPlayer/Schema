using System;
using System.Buffers;
using System.Collections.Generic;

using schema.binary.io;
using schema.util.asserts;


namespace schema.binary;

internal sealed class RelocationFixupTable {
  private const int MAX_STACKALLOC_BYTES_ = 4096;

  private enum FixupKind {
    STREAM_LENGTH,
    BASE_SCOPE_SIZE,
    LABEL_RELATIVE_TO_BASE,
    LABEL_RELATIVE_TO_MEMBER,
    LABEL_RELATIVE_TO_LABEL,
    MEMBER_SIZE,
    MEMBER_START_RELATIVE_TO_BASE,
    MEMBER_START_RELATIVE_TO_MEMBER,
    MEMBER_START_RELATIVE_TO_LABEL,
    COMPUTED,
    MEMBER_COMPUTED,
  }

  private readonly struct Fixup {
    public WriterPatch Patch { get; init; }
    public FixupKind Kind { get; init; }
    public uint BytesPerUnit { get; init; }
    public int IncludedHeaderBytes { get; init; }
    public long OffsetBias { get; init; }
    public long PointerOrigin { get; init; }
    public bool HasNullValue { get; init; }
    public long NullValue { get; init; }
    public bool NullWhenEmpty { get; init; }
    public long BasePosition { get; init; }
    public WriterLabel TargetLabel { get; init; }
    public WriterLabel EndLabel { get; init; }
    public ComputedFixupHandler? ComputeValue { get; init; }
    public int TargetScopeNodeId { get; init; }
    public string? TargetMemberPath { get; init; }
    public int TargetParentScopeHops { get; init; }
    public int TargetElementIndexPlusOne { get; init; }
    public int BaseScopeNodeId { get; init; }
    public string? BaseMemberPath { get; init; }
    public int BaseParentScopeHops { get; init; }
    public WriterLabel BaseAnchorLabel { get; init; }
  }

  private static readonly Comparison<(Fixup Fixup, long StartPos, long Length)>
      COMPARE_COMPUTED_BY_LENGTH_ = static (a, b) => a.Length.CompareTo(b.Length);

  private readonly List<Fixup> fixups_ = [];
  private List<Fixup>? computedFixups_;
  private List<(Fixup Fixup, long StartPos, long Length)>? resolvedComputedScratch_;

  public void Reset() {
    this.fixups_.Clear();
    this.computedFixups_?.Clear();
    this.resolvedComputedScratch_?.Clear();
  }

  private static uint ValidateBytesPerUnit_(uint bytesPerUnit) {
    if (bytesPerUnit == 0) {
      throw new ArgumentOutOfRangeException(nameof(bytesPerUnit));
    }

    return bytesPerUnit;
  }

  public void AddStreamLength(
      WriterPatch patch,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.STREAM_LENGTH,
            BytesPerUnit = ValidateBytesPerUnit_(bytesPerUnit),
            IncludedHeaderBytes = includedHeaderBytes,
        });

  public void AddBasePositionScopeSize(
      WriterPatch patch,
      long basePosition,
      WriterLabel endLabel,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.BASE_SCOPE_SIZE,
            BasePosition = basePosition,
            EndLabel = endLabel,
            BytesPerUnit = ValidateBytesPerUnit_(bytesPerUnit),
            IncludedHeaderBytes = includedHeaderBytes,
        });

  public void AddLabelPointerRelativeToBase(
      WriterPatch patch,
      WriterLabel label,
      long basePosition,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      bool hasNullValue = false,
      long nullValue = 0,
      bool nullWhenEmpty = false)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.LABEL_RELATIVE_TO_BASE,
            TargetLabel = label,
            BasePosition = basePosition,
            BytesPerUnit = ValidateBytesPerUnit_(bytesPerUnit),
            OffsetBias = offsetBias,
            PointerOrigin = pointerOrigin,
            HasNullValue = hasNullValue,
            NullValue = nullValue,
            NullWhenEmpty = nullWhenEmpty,
        });

  public void AddLabelPointerRelativeToMember(
      WriterPatch patch,
      WriterLabel label,
      int baseScopeNodeId,
      string baseMemberPath,
      int baseParentScopeHops,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      bool hasNullValue = false,
      long nullValue = 0,
      bool nullWhenEmpty = false)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.LABEL_RELATIVE_TO_MEMBER,
            TargetLabel = label,
            BaseScopeNodeId = baseScopeNodeId,
            BaseMemberPath = baseMemberPath,
            BaseParentScopeHops = baseParentScopeHops,
            BytesPerUnit = ValidateBytesPerUnit_(bytesPerUnit),
            OffsetBias = offsetBias,
            PointerOrigin = pointerOrigin,
            HasNullValue = hasNullValue,
            NullValue = nullValue,
            NullWhenEmpty = nullWhenEmpty,
        });

  public void AddLabelPointerRelativeToLabel(
      WriterPatch patch,
      WriterLabel label,
      WriterLabel baseAnchorLabel,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      bool hasNullValue = false,
      long nullValue = 0,
      bool nullWhenEmpty = false)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.LABEL_RELATIVE_TO_LABEL,
            TargetLabel = label,
            BaseAnchorLabel = baseAnchorLabel,
            BytesPerUnit = ValidateBytesPerUnit_(bytesPerUnit),
            OffsetBias = offsetBias,
            PointerOrigin = pointerOrigin,
            HasNullValue = hasNullValue,
            NullValue = nullValue,
            NullWhenEmpty = nullWhenEmpty,
        });

  public void AddMemberSize(
      WriterPatch patch,
      int targetScopeNodeId,
      string memberPath,
      int parentScopeHops,
      uint bytesPerUnit = 1,
      int includedHeaderBytes = 0)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.MEMBER_SIZE,
            TargetScopeNodeId = targetScopeNodeId,
            TargetMemberPath = memberPath,
            TargetParentScopeHops = parentScopeHops,
            BytesPerUnit = ValidateBytesPerUnit_(bytesPerUnit),
            IncludedHeaderBytes = includedHeaderBytes,
        });

  public void AddMemberPointerRelativeToBase(
      WriterPatch patch,
      int targetScopeNodeId,
      string memberPath,
      int parentScopeHops,
      long basePosition,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.MEMBER_START_RELATIVE_TO_BASE,
            TargetScopeNodeId = targetScopeNodeId,
            TargetMemberPath = memberPath,
            TargetParentScopeHops = parentScopeHops,
            TargetElementIndexPlusOne = targetElementIndex + 1,
            BasePosition = basePosition,
            BytesPerUnit = ValidateBytesPerUnit_(bytesPerUnit),
            OffsetBias = offsetBias,
            PointerOrigin = pointerOrigin,
        });

  public void AddMemberPointerRelativeToMember(
      WriterPatch patch,
      int targetScopeNodeId,
      string targetMemberPath,
      int targetParentScopeHops,
      int baseScopeNodeId,
      string baseMemberPath,
      int baseParentScopeHops,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.MEMBER_START_RELATIVE_TO_MEMBER,
            TargetScopeNodeId = targetScopeNodeId,
            TargetMemberPath = targetMemberPath,
            TargetParentScopeHops = targetParentScopeHops,
            TargetElementIndexPlusOne = targetElementIndex + 1,
            BaseScopeNodeId = baseScopeNodeId,
            BaseMemberPath = baseMemberPath,
            BaseParentScopeHops = baseParentScopeHops,
            BytesPerUnit = ValidateBytesPerUnit_(bytesPerUnit),
            OffsetBias = offsetBias,
            PointerOrigin = pointerOrigin,
        });

  public void AddMemberPointerRelativeToLabel(
      WriterPatch patch,
      int targetScopeNodeId,
      string targetMemberPath,
      int targetParentScopeHops,
      WriterLabel baseAnchorLabel,
      uint bytesPerUnit = 1,
      long offsetBias = 0,
      long pointerOrigin = 0,
      int targetElementIndex = -1)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.MEMBER_START_RELATIVE_TO_LABEL,
            TargetScopeNodeId = targetScopeNodeId,
            TargetMemberPath = targetMemberPath,
            TargetParentScopeHops = targetParentScopeHops,
            TargetElementIndexPlusOne = targetElementIndex + 1,
            BaseAnchorLabel = baseAnchorLabel,
            BytesPerUnit = ValidateBytesPerUnit_(bytesPerUnit),
            OffsetBias = offsetBias,
            PointerOrigin = pointerOrigin,
        });

  public void AddComputed(
      WriterPatch patch,
      WriterLabel startLabel,
      WriterLabel endLabel,
      ComputedFixupHandler computeValue)
    => (this.computedFixups_ ??= []).Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.COMPUTED,
            TargetLabel = startLabel,
            EndLabel = endLabel,
            ComputeValue = computeValue ?? throw new ArgumentNullException(nameof(computeValue)),
            BytesPerUnit = 1,
        });

  public void AddMemberComputed(
      WriterPatch patch,
      int startScopeNodeId,
      string startMemberPath,
      int startParentScopeHops,
      ComputedFixupHandler computeValue,
      int endScopeNodeId = 0,
      string? endMemberPath = null,
      int endParentScopeHops = 0)
    => (this.computedFixups_ ??= []).Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.MEMBER_COMPUTED,
            TargetScopeNodeId = startScopeNodeId,
            TargetMemberPath = startMemberPath,
            TargetParentScopeHops = startParentScopeHops,
            BaseScopeNodeId = endScopeNodeId,
            BaseMemberPath = endMemberPath,
            BaseParentScopeHops = endParentScopeHops,
            ComputeValue = computeValue ?? throw new ArgumentNullException(nameof(computeValue)),
            BytesPerUnit = 1,
        });

  public void ResolveAll(
      IDelayedContentOutputStream outputStream,
      WriterLabelTable labels,
      MemberScopeTree scopes) {
    var totalLength = outputStream.Position;
    foreach (var fixup in this.fixups_) {
      long resolvedValue;
      switch (fixup.Kind) {
        case FixupKind.STREAM_LENGTH: {
          resolvedValue = totalLength + fixup.IncludedHeaderBytes;
          break;
        }
        case FixupKind.BASE_SCOPE_SIZE: {
          var endPos = labels.ResolvePosition(
              fixup.EndLabel,
              "base position scope end");
          resolvedValue =
              (endPos - fixup.BasePosition) + fixup.IncludedHeaderBytes;
          break;
        }
        case FixupKind.LABEL_RELATIVE_TO_BASE: {
          if (!labels.TryResolvePosition(
                  fixup.TargetLabel,
                  out var targetPos,
                  out var errorKind,
                  out var isEmpty)) {
            if (errorKind == 2 && fixup.HasNullValue) {
              outputStream.PatchIntegerSlot(fixup.Patch, fixup.NullValue);
              continue;
            }
            throw WriterLabelTable.CreateResolveError(errorKind, "pointer target");
          }
          if (fixup.NullWhenEmpty && isEmpty) {
            outputStream.PatchIntegerSlot(fixup.Patch, fixup.NullValue);
            continue;
          }
          resolvedValue = targetPos - fixup.BasePosition;
          break;
        }
        case FixupKind.LABEL_RELATIVE_TO_MEMBER: {
          if (!labels.TryResolvePosition(
                  fixup.TargetLabel,
                  out var targetPos,
                  out var errorKind,
                  out var isEmpty)) {
            if (errorKind == 2 && fixup.HasNullValue) {
              outputStream.PatchIntegerSlot(fixup.Patch, fixup.NullValue);
              continue;
            }
            throw WriterLabelTable.CreateResolveError(errorKind, "pointer target");
          }
          if (fixup.NullWhenEmpty && isEmpty) {
            outputStream.PatchIntegerSlot(fixup.Patch, fixup.NullValue);
            continue;
          }
          var (baseStart, _) = scopes.GetMemberLabels(
              fixup.BaseScopeNodeId,
              fixup.BaseMemberPath!,
              fixup.BaseParentScopeHops);
          var basePos = labels.ResolveMemberPosition(
              baseStart,
              "member",
              fixup.BaseMemberPath);
          resolvedValue = targetPos - basePos;
          break;
        }
        case FixupKind.LABEL_RELATIVE_TO_LABEL: {
          if (!labels.TryResolvePosition(
                  fixup.TargetLabel,
                  out var targetPos,
                  out var errorKind,
                  out var isEmpty)) {
            if (errorKind == 2 && fixup.HasNullValue) {
              outputStream.PatchIntegerSlot(fixup.Patch, fixup.NullValue);
              continue;
            }
            throw WriterLabelTable.CreateResolveError(errorKind, "pointer target");
          }
          if (fixup.NullWhenEmpty && isEmpty) {
            outputStream.PatchIntegerSlot(fixup.Patch, fixup.NullValue);
            continue;
          }
          var basePos =
              labels.ResolvePosition(fixup.BaseAnchorLabel, "anchor label");
          resolvedValue = targetPos - basePos;
          break;
        }
        case FixupKind.MEMBER_SIZE: {
          var (startLabel, endLabel) = scopes.GetMemberLabels(
              fixup.TargetScopeNodeId,
              fixup.TargetMemberPath!,
              fixup.TargetParentScopeHops);
          var startPos = labels.ResolveMemberPosition(
              startLabel,
              "member",
              fixup.TargetMemberPath,
              " start");
          var endPos = labels.ResolveMemberPosition(
              endLabel,
              "member",
              fixup.TargetMemberPath,
              " end");
          resolvedValue = (endPos - startPos) + fixup.IncludedHeaderBytes;
          break;
        }
        case FixupKind.MEMBER_START_RELATIVE_TO_BASE: {
          var startLabel = scopes.GetMemberStartLabel(
              fixup.TargetScopeNodeId,
              fixup.TargetMemberPath!,
              fixup.TargetParentScopeHops,
              fixup.TargetElementIndexPlusOne - 1);
          var targetPos = labels.ResolveMemberPosition(
              startLabel,
              "member",
              fixup.TargetMemberPath);
          resolvedValue = targetPos - fixup.BasePosition;
          break;
        }
        case FixupKind.MEMBER_START_RELATIVE_TO_MEMBER: {
          var targetStart = scopes.GetMemberStartLabel(
              fixup.TargetScopeNodeId,
              fixup.TargetMemberPath!,
              fixup.TargetParentScopeHops,
              fixup.TargetElementIndexPlusOne - 1);
          var targetPos = labels.ResolveMemberPosition(
              targetStart,
              "member",
              fixup.TargetMemberPath);
          var (baseStart, _) = scopes.GetMemberLabels(
              fixup.BaseScopeNodeId,
              fixup.BaseMemberPath!,
              fixup.BaseParentScopeHops);
          var basePos = labels.ResolveMemberPosition(
              baseStart,
              "member",
              fixup.BaseMemberPath);
          resolvedValue = targetPos - basePos;
          break;
        }
        case FixupKind.MEMBER_START_RELATIVE_TO_LABEL: {
          var targetStart = scopes.GetMemberStartLabel(
              fixup.TargetScopeNodeId,
              fixup.TargetMemberPath!,
              fixup.TargetParentScopeHops,
              fixup.TargetElementIndexPlusOne - 1);
          var targetPos = labels.ResolveMemberPosition(
              targetStart,
              "member",
              fixup.TargetMemberPath);
          var basePos =
              labels.ResolvePosition(fixup.BaseAnchorLabel, "anchor label");
          resolvedValue = targetPos - basePos;
          break;
        }
        default:
          throw new ArgumentOutOfRangeException(nameof(fixup.Kind));
      }

      if (fixup.OffsetBias != 0 || fixup.PointerOrigin != 0) {
        resolvedValue = resolvedValue - fixup.OffsetBias + fixup.PointerOrigin;
      }

      if (fixup.BytesPerUnit > 1) {
        if (resolvedValue % fixup.BytesPerUnit != 0) {
          Asserts.Fail(
              $"Resolved offset/size ({resolvedValue}) is not divisible by BytesPerUnit ({fixup.BytesPerUnit}).");
        }
        resolvedValue /= fixup.BytesPerUnit;
      }

      outputStream.PatchIntegerSlot(fixup.Patch, resolvedValue);
    }

    if (this.computedFixups_ == null || this.computedFixups_.Count == 0) {
      return;
    }

    // Resolve nested/smaller computed ranges before outer ranges that enclose them.
    var resolvedComputed = this.resolvedComputedScratch_ ??=
        new List<(Fixup Fixup, long StartPos, long Length)>(
            this.computedFixups_.Count);
    resolvedComputed.Clear();
    foreach (var fixup in this.computedFixups_) {
      long startPos, endPos;
      if (fixup.Kind == FixupKind.MEMBER_COMPUTED) {
        var (memberStartLabel, memberEndLabel) = scopes.GetMemberLabels(
            fixup.TargetScopeNodeId,
            fixup.TargetMemberPath!,
            fixup.TargetParentScopeHops);
        startPos = labels.ResolveMemberPosition(
            memberStartLabel,
            "computed fixup member",
            fixup.TargetMemberPath,
            " start");
        if (fixup.BaseMemberPath != null) {
          var (_, explicitEndLabel) = scopes.GetMemberLabels(
              fixup.BaseScopeNodeId,
              fixup.BaseMemberPath,
              fixup.BaseParentScopeHops);
          endPos = labels.ResolveMemberPosition(
              explicitEndLabel,
              "computed fixup member",
              fixup.BaseMemberPath,
              " end");
        } else {
          endPos = labels.ResolveMemberPosition(
              memberEndLabel,
              "computed fixup member",
              fixup.TargetMemberPath,
              " end");
        }
      } else {
        startPos = labels.ResolvePosition(fixup.TargetLabel, "computed fixup start");
        endPos = labels.ResolvePosition(fixup.EndLabel, "computed fixup end");
      }
      if (endPos < startPos) {
        Asserts.Fail($"Computed fixup end ({endPos}) precedes start ({startPos}).");
      }
      resolvedComputed.Add((fixup, startPos, endPos - startPos));
    }

    resolvedComputed.Sort(COMPARE_COMPUTED_BY_LENGTH_);
    Span<byte> stackBuffer = stackalloc byte[MAX_STACKALLOC_BYTES_];
    foreach (var (fixup, startPos, lengthLong) in resolvedComputed) {
      var length = checked((int) lengthLong);
      long computedValue;
      if (length == 0) {
        computedValue = fixup.ComputeValue!(ReadOnlySpan<byte>.Empty);
      } else if (outputStream.TryGetRangeSpan(startPos, length, out var directSpan)) {
        computedValue = fixup.ComputeValue!(directSpan);
      } else if (length <= MAX_STACKALLOC_BYTES_) {
        var buffer = stackBuffer.Slice(0, length);
        outputStream.CopyRangeTo(startPos, buffer);
        computedValue = fixup.ComputeValue!(buffer);
      } else {
        var rented = ArrayPool<byte>.Shared.Rent(length);
        try {
          var span = rented.AsSpan(0, length);
          outputStream.CopyRangeTo(startPos, span);
          computedValue = fixup.ComputeValue!(span);
        } finally {
          ArrayPool<byte>.Shared.Return(rented);
        }
      }

      outputStream.PatchComputedIntegerSlot(fixup.Patch, computedValue);
    }
  }
}

