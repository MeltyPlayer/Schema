using System;
using System.Collections.Generic;

using schema.binary.io;


namespace schema.binary;

internal sealed class RelocationFixupTable {
  private enum FixupKind {
    STREAM_LENGTH,
    LABEL_RELATIVE_TO_BASE,
    LABEL_RELATIVE_TO_MEMBER,
    LABEL_RELATIVE_TO_QUEUE,
    MEMBER_SIZE,
    MEMBER_START_RELATIVE_TO_BASE,
    MEMBER_START_RELATIVE_TO_MEMBER,
    MEMBER_START_RELATIVE_TO_QUEUE,
  }

  private readonly struct Fixup {
    public WriterPatch Patch { get; init; }
    public FixupKind Kind { get; init; }
    public long BasePosition { get; init; }
    public WriterLabel TargetLabel { get; init; }
    public int TargetScopeNodeId { get; init; }
    public string? TargetMemberPath { get; init; }
    public int TargetParentScopeHops { get; init; }
    public int BaseScopeNodeId { get; init; }
    public string? BaseMemberPath { get; init; }
    public int BaseParentScopeHops { get; init; }
    public WriterLabel BaseQueueLabel { get; init; }
  }

  private readonly List<Fixup> fixups_ = [];

  public void AddStreamLength(WriterPatch patch)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.STREAM_LENGTH,
        });

  public void AddLabelPointerRelativeToBase(
      WriterPatch patch,
      WriterLabel label,
      long basePosition)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.LABEL_RELATIVE_TO_BASE,
            TargetLabel = label,
            BasePosition = basePosition,
        });

  public void AddLabelPointerRelativeToMember(
      WriterPatch patch,
      WriterLabel label,
      int baseScopeNodeId,
      string baseMemberPath,
      int baseParentScopeHops)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.LABEL_RELATIVE_TO_MEMBER,
            TargetLabel = label,
            BaseScopeNodeId = baseScopeNodeId,
            BaseMemberPath = baseMemberPath,
            BaseParentScopeHops = baseParentScopeHops,
        });

  public void AddLabelPointerRelativeToQueue(
      WriterPatch patch,
      WriterLabel label,
      WriterLabel queueLabel)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.LABEL_RELATIVE_TO_QUEUE,
            TargetLabel = label,
            BaseQueueLabel = queueLabel,
        });

  public void AddMemberSize(
      WriterPatch patch,
      int targetScopeNodeId,
      string memberPath,
      int parentScopeHops)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.MEMBER_SIZE,
            TargetScopeNodeId = targetScopeNodeId,
            TargetMemberPath = memberPath,
            TargetParentScopeHops = parentScopeHops,
        });

  public void AddMemberPointerRelativeToBase(
      WriterPatch patch,
      int targetScopeNodeId,
      string memberPath,
      int parentScopeHops,
      long basePosition)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.MEMBER_START_RELATIVE_TO_BASE,
            TargetScopeNodeId = targetScopeNodeId,
            TargetMemberPath = memberPath,
            TargetParentScopeHops = parentScopeHops,
            BasePosition = basePosition,
        });

  public void AddMemberPointerRelativeToMember(
      WriterPatch patch,
      int targetScopeNodeId,
      string targetMemberPath,
      int targetParentScopeHops,
      int baseScopeNodeId,
      string baseMemberPath,
      int baseParentScopeHops)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.MEMBER_START_RELATIVE_TO_MEMBER,
            TargetScopeNodeId = targetScopeNodeId,
            TargetMemberPath = targetMemberPath,
            TargetParentScopeHops = targetParentScopeHops,
            BaseScopeNodeId = baseScopeNodeId,
            BaseMemberPath = baseMemberPath,
            BaseParentScopeHops = baseParentScopeHops,
        });

  public void AddMemberPointerRelativeToQueue(
      WriterPatch patch,
      int targetScopeNodeId,
      string targetMemberPath,
      int targetParentScopeHops,
      WriterLabel queueLabel)
    => this.fixups_.Add(
        new Fixup {
            Patch = patch,
            Kind = FixupKind.MEMBER_START_RELATIVE_TO_QUEUE,
            TargetScopeNodeId = targetScopeNodeId,
            TargetMemberPath = targetMemberPath,
            TargetParentScopeHops = targetParentScopeHops,
            BaseQueueLabel = queueLabel,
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
          resolvedValue = totalLength;
          break;
        }
        case FixupKind.LABEL_RELATIVE_TO_BASE: {
          resolvedValue =
              labels.ResolvePosition(fixup.TargetLabel, "pointer target") -
              fixup.BasePosition;
          break;
        }
        case FixupKind.LABEL_RELATIVE_TO_MEMBER: {
          var targetPos =
              labels.ResolvePosition(fixup.TargetLabel, "pointer target");
          var (baseStart, _) = scopes.GetMemberLabels(
              fixup.BaseScopeNodeId,
              fixup.BaseMemberPath!,
              fixup.BaseParentScopeHops);
          var basePos = labels.ResolvePosition(
              baseStart,
              $"member '{fixup.BaseMemberPath}'");
          resolvedValue = targetPos - basePos;
          break;
        }
        case FixupKind.LABEL_RELATIVE_TO_QUEUE: {
          var targetPos =
              labels.ResolvePosition(fixup.TargetLabel, "pointer target");
          var basePos =
              labels.ResolvePosition(fixup.BaseQueueLabel, "queue start");
          resolvedValue = targetPos - basePos;
          break;
        }
        case FixupKind.MEMBER_SIZE: {
          var (startLabel, endLabel) = scopes.GetMemberLabels(
              fixup.TargetScopeNodeId,
              fixup.TargetMemberPath!,
              fixup.TargetParentScopeHops);
          var startPos = labels.ResolvePosition(
              startLabel,
              $"member '{fixup.TargetMemberPath}' start");
          var endPos = labels.ResolvePosition(
              endLabel,
              $"member '{fixup.TargetMemberPath}' end");
          resolvedValue = endPos - startPos;
          break;
        }
        case FixupKind.MEMBER_START_RELATIVE_TO_BASE: {
          var (startLabel, _) = scopes.GetMemberLabels(
              fixup.TargetScopeNodeId,
              fixup.TargetMemberPath!,
              fixup.TargetParentScopeHops);
          var targetPos = labels.ResolvePosition(
              startLabel,
              $"member '{fixup.TargetMemberPath}'");
          resolvedValue = targetPos - fixup.BasePosition;
          break;
        }
        case FixupKind.MEMBER_START_RELATIVE_TO_MEMBER: {
          var (targetStart, _) = scopes.GetMemberLabels(
              fixup.TargetScopeNodeId,
              fixup.TargetMemberPath!,
              fixup.TargetParentScopeHops);
          var targetPos = labels.ResolvePosition(
              targetStart,
              $"member '{fixup.TargetMemberPath}'");
          var (baseStart, _) = scopes.GetMemberLabels(
              fixup.BaseScopeNodeId,
              fixup.BaseMemberPath!,
              fixup.BaseParentScopeHops);
          var basePos = labels.ResolvePosition(
              baseStart,
              $"member '{fixup.BaseMemberPath}'");
          resolvedValue = targetPos - basePos;
          break;
        }
        case FixupKind.MEMBER_START_RELATIVE_TO_QUEUE: {
          var (targetStart, _) = scopes.GetMemberLabels(
              fixup.TargetScopeNodeId,
              fixup.TargetMemberPath!,
              fixup.TargetParentScopeHops);
          var targetPos = labels.ResolvePosition(
              targetStart,
              $"member '{fixup.TargetMemberPath}'");
          var basePos =
              labels.ResolvePosition(fixup.BaseQueueLabel, "queue start");
          resolvedValue = targetPos - basePos;
          break;
        }
        default:
          throw new ArgumentOutOfRangeException(nameof(fixup.Kind));
      }

      outputStream.PatchIntegerSlot(fixup.Patch, resolvedValue);
    }
  }
}

