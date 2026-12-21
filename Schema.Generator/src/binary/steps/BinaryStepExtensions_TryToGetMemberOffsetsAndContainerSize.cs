using System;
using System.Collections.Generic;
using System.Linq;

using schema.binary.attributes;
using schema.binary.text;


namespace schema.binary.steps;

public interface IStepOffset {
  int? Offset { get; }
}

public sealed record MemberOffset : IStepOffset {
  public required ISchemaMember Member { get; init; }
  public required int? Offset { get; init; }
  public string SizeText { get; init; } = "";
  public string? DetailsText { get; init; }

  public override string ToString() {
    var inner = string.IsNullOrEmpty(this.DetailsText)
        ? this.SizeText
        : string.IsNullOrEmpty(this.SizeText)
            ? this.DetailsText
            : $"{this.SizeText}, {this.DetailsText}";
    var suffix = string.IsNullOrEmpty(inner) ? "" : $" ({inner})";
    return $"{SchemaRemarksFormatting.FormatOffset(this.Offset)}: {this.Member.Name}{suffix}";
  }
}

public sealed record LabelledOffset : IStepOffset {
  public required string Text { get; init; }
  public required int? Offset { get; init; }
  public string? SizeText { get; init; }
  public string? DetailsText { get; init; }

  public override string ToString() {
    var inner = string.IsNullOrEmpty(this.DetailsText)
        ? this.SizeText
        : string.IsNullOrEmpty(this.SizeText)
            ? this.DetailsText
            : $"{this.SizeText}, {this.DetailsText}";
    var suffix = string.IsNullOrEmpty(inner) ? "" : $" ({inner})";
    return $"{SchemaRemarksFormatting.FormatOffset(this.Offset)}: {this.Text}{suffix}";
  }
}

public sealed record OutOfLineLayoutEntry(
    string MemberName,
    string LocationText,
    string SizeText,
    string? DetailsText) {
  public override string ToString() {
    var inner = string.IsNullOrEmpty(this.DetailsText)
        ? this.SizeText
        : string.IsNullOrEmpty(this.SizeText)
            ? this.DetailsText
            : $"{this.SizeText}, {this.DetailsText}";
    var suffix = string.IsNullOrEmpty(inner) ? "" : $" ({inner})";
    return $"{this.MemberName}: {this.LocationText}{suffix}";
  }
}

public enum LayoutIssueKind {
  SKIP_TO_POSITION_OVERLAP,
  FIXED_SIZE_OVERFLOW,
}

public readonly record struct LayoutIssue(
    LayoutIssueKind Kind,
    string? MemberName,
    int TargetBytes,
    int RequiredMinBytes);

public sealed record ContainerLayoutSpec(
    int? ContainerSize,
    int MinSize,
    IReadOnlyList<IStepOffset> StepOffsets,
    IReadOnlyList<OutOfLineLayoutEntry> OutOfLineEntries);

public static partial class BinaryStepExtensions {
  public static void TryToGetMemberOffsetsAndContainerSize(
      this IReadOnlyList<IBinaryStep> steps,
      out IReadOnlyList<IStepOffset> outStepOffsets,
      out int? containerSize) {
    var spec = steps.BuildLayoutSpec();
    outStepOffsets = spec.StepOffsets;
    containerSize = spec.ContainerSize;
  }

  public static void TryToGetMemberOffsetsAndContainerSize(
      this IReadOnlyList<IBinaryStep> steps,
      out IReadOnlyList<IStepOffset> outStepOffsets,
      out int? containerSize,
      out int minSize,
      out IReadOnlyList<LayoutIssue> layoutIssues) {
    var issues = new List<LayoutIssue>();
    var spec = BuildLayoutSpec_(steps, issues);
    outStepOffsets = spec.StepOffsets;
    containerSize = spec.ContainerSize;
    minSize = spec.MinSize;
    layoutIssues = issues;
  }

  public static ContainerLayoutSpec BuildLayoutSpec(
      this IReadOnlyList<IBinaryStep> steps)
    => BuildLayoutSpec_(steps, layoutIssues: null);

  private static ContainerLayoutSpec BuildLayoutSpec_(
      IReadOnlyList<IBinaryStep> steps,
      List<LayoutIssue>? layoutIssues) {
    var stepOffsets = new List<IStepOffset>();
    var outOfLineEntries = new List<OutOfLineLayoutEntry>();
    int? containerSize = 0;
    var minSize = 0;

    TryToGetStepOffsetsAndContainerSizeImpl_(
        steps,
        stepOffsets,
        outOfLineEntries,
        ref containerSize,
        ref minSize,
        layoutIssues: layoutIssues);

    return new ContainerLayoutSpec(
        containerSize,
        minSize,
        stepOffsets,
        outOfLineEntries);
  }

  private static void TryToGetStepOffsetsAndContainerSizeImpl_(
      IReadOnlyList<IBinaryStep> steps,
      List<IStepOffset> stepOffsets,
      List<OutOfLineLayoutEntry> outOfLineEntries,
      ref int? containerSize,
      ref int minSize,
      bool onlyFirstIsDeterminate = false,
      bool inBasePosition = false,
      Endianness? overriddenEndianness = null,
      string? activeCondition = null,
      List<LayoutIssue>? layoutIssues = null) {
    for (var stepIdx = 0; stepIdx < steps.Count; ++stepIdx) {
      var step = steps[stepIdx];
      switch (step) {
        case IfBinarySteps ifStep: {
          var ifAttribute = ifStep.Attribute;
          if (!ifStep.IsNotEof && ifAttribute?.SourceType is IfSourceType.ImmediateValue) {
            var hasBoolSize = SizeUtil.TryGetSize(
                ifAttribute.ImmediateBooleanType,
                out var boolSize);
            stepOffsets.Add(new LabelledOffset {
                Text = "If (Immediate)",
                Offset = containerSize,
                SizeText = hasBoolSize
                    ? SchemaRemarksFormatting.FormatByteCount(boolSize)
                    : "variable",
                DetailsText =
                    $"{SchemaRemarksFormatting.FormatIntegerType(ifAttribute.ImmediateBooleanType)} -> bool",
            });
            if (hasBoolSize) {
              containerSize += boolSize;
              minSize += boolSize;
            } else {
              containerSize = null;
            }
          }

          var condLabel = ifStep.IsNotEof
              ? "!Eof"
              : FormatIfConditionLabel_(ifAttribute!);
          var combinedCond = activeCondition == null
              ? condLabel
              : $"{activeCondition} && {condLabel}";

          var minBeforeIf = minSize;
          TryToGetStepOffsetsAndContainerSizeImpl_(
              ifStep.TrueChildren,
              stepOffsets,
              outOfLineEntries,
              ref containerSize,
              ref minSize,
              onlyFirstIsDeterminate: true,
              inBasePosition: inBasePosition,
              overriddenEndianness: overriddenEndianness,
              activeCondition: combinedCond,
              layoutIssues: layoutIssues);

          // The false branch consumes 0 bytes, so the true branch cannot increase MinSize.
          minSize = minBeforeIf;
          containerSize = null;
          break;
        }
        case AlignStartBinaryStep alignStartStep: {
          HandleAlignStep_(
              alignStartStep.Attribute.Method,
              alignStartStep.Attribute.ConstAlign,
              alignStartStep.Attribute.OtherMember?.Name,
              alignStartStep.Attribute.FillByte,
              stepOffsets,
              ref containerSize,
              ref minSize,
              inBasePosition);
          break;
        }
        case AlignEndBinaryStep alignEndStep: {
          HandleAlignStep_(
              alignEndStep.Attribute.Method,
              alignEndStep.Attribute.ConstAlign,
              alignEndStep.Attribute.OtherMember?.Name,
              alignEndStep.Attribute.FillByte,
              stepOffsets,
              ref containerSize,
              ref minSize,
              inBasePosition);
          break;
        }
        case PadStartBinaryStep padStartStep: {
          var count = checked((int) padStartStep.Count);
          stepOffsets.Add(new LabelledOffset {
              Text = "[Pad]",
              Offset = containerSize,
              SizeText = SchemaRemarksFormatting.FormatByteCount(count),
              DetailsText = padStartStep.FillByte != 0
                  ? $"fill 0x{padStartStep.FillByte:X2}"
                  : null,
          });
          containerSize += count;
          minSize += count;
          break;
        }
        case PadEndBinaryStep padEndStep: {
          var count = checked((int) padEndStep.Count);
          stepOffsets.Add(new LabelledOffset {
              Text = "[Pad]",
              Offset = containerSize,
              SizeText = SchemaRemarksFormatting.FormatByteCount(count),
              DetailsText = padEndStep.FillByte != 0
                  ? $"fill 0x{padEndStep.FillByte:X2}"
                  : null,
          });
          containerSize += count;
          minSize += count;
          break;
        }
        case FixedExpectationBinaryStep expStep: {
          var exp = expStep.Expectation;
          var hasExpBytes =
              SizeUtil.TryGetFixedExpectationByteCount(exp, out var expBytes);
          string labelText;
          string? detailsText;
          if (exp.Kind == FixedExpectationKind.MAGIC_STRING) {
            labelText =
                $"Magic({CodegenFormatting.FormatStringLiteral(exp.MagicValue ?? "")})";
            detailsText =
                SchemaRemarksFormatting.FormatEncoding(exp.MagicEncoding) +
                (exp.MagicNullTerminated ? ", null-terminated" : "");
          } else {
            labelText = "AssertBytes";
            detailsText = null;
          }

          stepOffsets.Add(new LabelledOffset {
              Text = labelText,
              Offset = containerSize,
              SizeText = hasExpBytes
                  ? SchemaRemarksFormatting.FormatByteCount(expBytes)
                  : "variable",
              DetailsText = detailsText,
          });
          if (hasExpBytes) {
            containerSize += expBytes;
            minSize += expBytes;
          } else {
            containerSize = null;
          }
          break;
        }
        case AtPositionBinarySteps atPosStep: {
          CollectOutOfLineMembers_(
              atPosStep.ValidOffsetChildren,
              outOfLineEntries,
              offset: atPosStep.Offset,
              queueName: null,
              overriddenEndianness: overriddenEndianness,
              activeCondition: activeCondition);
          break;
        }
        case QueueBinaryStep queueStep: {
          CollectOutOfLineMembers_(
              queueStep.Children,
              outOfLineEntries,
              offset: null,
              queueName: queueStep.QueueName,
              overriddenEndianness: overriddenEndianness,
              activeCondition: activeCondition);
          break;
        }
        case ChunksBinaryStep: {
          stepOffsets.Add(new LabelledOffset {
              Text = "Chunks",
              Offset = containerSize,
              SizeText = "variable",
              DetailsText = "chunk loop",
          });
          containerSize = null;
          break;
        }
        case SkipToPositionBinaryStep skipStep: {
          if (skipStep.BytePosition >= 0) {
            var target = checked((int) skipStep.BytePosition);
            if (minSize > target) {
              layoutIssues?.Add(new LayoutIssue(
                  LayoutIssueKind.SKIP_TO_POSITION_OVERLAP,
                  skipStep.MemberName,
                  target,
                  minSize));
            }
            var sizeText = containerSize is { } curSize && curSize <= target
                ? SchemaRemarksFormatting.FormatByteCount(target - curSize)
                : "dynamic";
            stepOffsets.Add(new LabelledOffset {
                Text = $"[SkipToPosition({skipStep.BytePosition})]",
                Offset = containerSize,
                SizeText = sizeText,
                DetailsText = skipStep.FillByte != 0
                    ? $"fill 0x{skipStep.FillByte:X2}"
                    : null,
            });
            containerSize = target;
            if (minSize < target) {
              minSize = target;
            }
          } else {
            containerSize = null;
          }
          break;
        }
        case FixedSizeBinaryStep fixedStep: {
          var target = checked((int) fixedStep.SizeBytes);
          if (minSize > target) {
            layoutIssues?.Add(new LayoutIssue(
                LayoutIssueKind.FIXED_SIZE_OVERFLOW,
                null,
                target,
                minSize));
          }
          var sizeText = containerSize is { } curSize && curSize <= target
              ? SchemaRemarksFormatting.FormatByteCount(target - curSize)
              : "dynamic";
          stepOffsets.Add(new LabelledOffset {
              Text = $"[FixedSize({fixedStep.SizeBytes})]",
              Offset = containerSize,
              SizeText = sizeText,
              DetailsText = fixedStep.FillByte != 0
                  ? $"fill 0x{fixedStep.FillByte:X2}"
                  : null,
          });
          containerSize = target;
          if (minSize < target) {
            minSize = target;
          }
          break;
        }
        case ClearMemberBinaryStep
            or PushQueueScopeBinaryStep
            or ProvideBinaryStep
            or CapturePositionBinaryStep
            or CaptureContainerStartBinaryStep
            or UnionTagSyncBinaryStep
            or AssignParentBinaryStep
            or WriteSequenceImmediateLengthBinaryStep: {
          // (Doesn't impact sequential stream size, skip.)
          break;
        }
        case MemberTrackingBinaryStep or SharedMemberBinaryStep
            or SharedMemberBeginEndBinaryStep or NullableGuardBinaryStep
            or ValidateMemberBinaryStep: {
          TryToGetStepOffsetsAndContainerSizeImpl_(
              ((IGroupBinaryStep) step).Children,
              stepOffsets,
              outOfLineEntries,
              ref containerSize,
              ref minSize,
              onlyFirstIsDeterminate: onlyFirstIsDeterminate,
              inBasePosition: inBasePosition,
              overriddenEndianness: overriddenEndianness,
              activeCondition: activeCondition,
              layoutIssues: layoutIssues);
          break;
        }
        case TransformBinaryStep transformStep: {
          var minBeforeTransform = minSize;
          TryToGetStepOffsetsAndContainerSizeImpl_(
              transformStep.Children,
              stepOffsets,
              outOfLineEntries,
              ref containerSize,
              ref minSize,
              onlyFirstIsDeterminate: onlyFirstIsDeterminate,
              inBasePosition: inBasePosition,
              overriddenEndianness: overriddenEndianness,
              activeCondition: activeCondition);
          containerSize = null;
          minSize = minBeforeTransform;
          break;
        }
        case EmitQueueBinaryStep emitQueueStep: {
          var hasSubsequentStreamStep = false;
          for (var j = stepIdx + 1; j < steps.Count; ++j) {
            if (steps[j] is not (EmitQueueBinaryStep or AlignEndBinaryStep
                    or PadEndBinaryStep or ClearMemberBinaryStep
                    or ProvideBinaryStep)) {
              hasSubsequentStreamStep = true;
              break;
            }
          }
          if (hasSubsequentStreamStep) {
            stepOffsets.Add(new LabelledOffset {
                Text = $"[EmitQueue(\"{emitQueueStep.QueueName}\")]",
                Offset = containerSize,
            });
          }
          containerSize = null;
          break;
        }
        case PositionScopeBinaryStep positionScopeBinaryStep: {
          TryToGetStepOffsetsAndContainerSizeImpl_(
              positionScopeBinaryStep.Children,
              stepOffsets,
              outOfLineEntries,
              ref containerSize,
              ref minSize,
              inBasePosition: true,
              overriddenEndianness: overriddenEndianness,
              activeCondition: activeCondition,
              layoutIssues: layoutIssues);
          break;
        }
        case ContainerEndiannessBinaryStep containerEndiannessBinaryStep: {
          if (containerEndiannessBinaryStep.Endianness.Kind == EndiannessBindingKind.BOM) {
            var bomVal = containerEndiannessBinaryStep.Endianness.BigEndianBom;
            stepOffsets.Add(new LabelledOffset {
                Text = "[BOM]",
                Offset = containerSize,
                SizeText = SchemaRemarksFormatting.FormatByteCount(2),
                DetailsText = $"0x{bomVal:X4}",
            });
            containerSize += 2;
            minSize += 2;
          }
          TryToGetStepOffsetsAndContainerSizeImpl_(
              containerEndiannessBinaryStep.Children,
              stepOffsets,
              outOfLineEntries,
              ref containerSize,
              ref minSize,
              inBasePosition: inBasePosition,
              overriddenEndianness: overriddenEndianness,
              activeCondition: activeCondition,
              layoutIssues: layoutIssues);
          break;
        }
        case MemberEndiannessBinaryStep memberEndiannessBinaryStep: {
          Endianness? staticEnd =
              memberEndiannessBinaryStep.Endianness.Kind == EndiannessBindingKind.STATIC
                  ? memberEndiannessBinaryStep.Endianness.StaticEndianness
                  : null;
          TryToGetStepOffsetsAndContainerSizeImpl_(
              memberEndiannessBinaryStep.Children,
              stepOffsets,
              outOfLineEntries,
              ref containerSize,
              ref minSize,
              inBasePosition: inBasePosition,
              overriddenEndianness: staticEnd ?? overriddenEndianness,
              activeCondition: activeCondition,
              layoutIssues: layoutIssues);
          break;
        }
        case ScopedSizeBinaryStep scopedSizeStep: {
          var scopedSizeAttr = scopedSizeStep.Attribute;
          if (scopedSizeAttr.Method == ScopedSizeType.ImmediateValue) {
            var hasSizeBytes =
                SizeUtil.TryGetSize(scopedSizeAttr.SizeType, out var sizeTypeBytes);
            stepOffsets.Add(new LabelledOffset {
                Text = $"{scopedSizeStep.MemberName}.Size",
                Offset = containerSize,
                SizeText = hasSizeBytes
                    ? SchemaRemarksFormatting.FormatByteCount(sizeTypeBytes)
                    : "variable",
                DetailsText =
                    SchemaRemarksFormatting.FormatIntegerType(scopedSizeAttr.SizeType),
            });
            if (hasSizeBytes) {
              containerSize += sizeTypeBytes;
              minSize += sizeTypeBytes;
            } else {
              containerSize = null;
            }
          }

          var startBeforeChildren = containerSize;
          var minBeforeChildren = minSize;
          TryToGetStepOffsetsAndContainerSizeImpl_(
              scopedSizeStep.Children,
              stepOffsets,
              outOfLineEntries,
              ref containerSize,
              ref minSize,
              inBasePosition: inBasePosition,
              overriddenEndianness: overriddenEndianness,
              activeCondition: activeCondition);

          if (scopedSizeAttr.Method == ScopedSizeType.ConstSize) {
            var constBytes = checked((int) scopedSizeAttr.ConstSize);
            containerSize = startBeforeChildren != null
                ? startBeforeChildren.Value + constBytes
                : null;
            minSize = minBeforeChildren + constBytes;
          } else {
            containerSize = null;
          }
          break;
        }
        case MemberBinaryStep memberBinaryStep: {
          var valueMember = memberBinaryStep.Member as ISchemaValueMember;

          if (valueMember?.MemberType is IStringType {
                  LengthSourceType: StringCountType.ImmediateValue,
                  ImmediateLengthType: var immediateStringLengthType,
              } strImmediate) {
            var hasLen =
                SizeUtil.TryGetSize(immediateStringLengthType, out var strLenSize);
            var strLenSuffix = strImmediate.IsByteLength ? ", byte count" : "";
            stepOffsets.Add(new LabelledOffset {
                Text = $"{valueMember.Name}.Length",
                Offset = containerSize,
                SizeText = hasLen
                    ? SchemaRemarksFormatting.FormatByteCount(strLenSize)
                    : "variable",
                DetailsText =
                    $"{SchemaRemarksFormatting.FormatIntegerType(immediateStringLengthType)}{strLenSuffix}",
            });
            if (hasLen) {
              containerSize += strLenSize;
              minSize += strLenSize;
            } else {
              containerSize = null;
            }
          }

          if (valueMember?.MemberType is ISequenceMemberType {
                  LengthSourceType: SequenceCountType.ImmediateValue,
                  ImmediateLengthType: var immediateSequenceLengthType,
              } seqImmediate) {
            var hasLen =
                SizeUtil.TryGetSize(immediateSequenceLengthType, out var seqLenSize);
            var lenSuffix = seqImmediate.IsByteLength ? ", byte count" : "";
            var dynLenDetails = seqImmediate.LengthWidthChain != null
                ? "dynamic"
                : SchemaRemarksFormatting.FormatIntegerType(immediateSequenceLengthType);
            stepOffsets.Add(new LabelledOffset {
                Text = $"{valueMember.Name}.Length",
                Offset = containerSize,
                SizeText = hasLen
                    ? SchemaRemarksFormatting.FormatByteCount(seqLenSize)
                    : "variable",
                DetailsText =
                    $"{dynLenDetails}{lenSuffix}",
            });
            if (hasLen) {
              containerSize += seqLenSize;
              minSize += seqLenSize;
            } else {
              containerSize = null;
            }
          }

          var (sizeText, detailsText) = DescribeMember_(
              memberBinaryStep.Member,
              overriddenEndianness,
              activeCondition,
              deferredQueueName: null);

          stepOffsets.Add(new MemberOffset {
              Member = memberBinaryStep.Member,
              Offset = containerSize,
              SizeText = sizeText,
              DetailsText = detailsText,
          });

          AdvanceMemberSizes_(
              valueMember,
              ref containerSize,
              ref minSize);
          break;
        }
      }

      if (onlyFirstIsDeterminate &&
          step is not (PadStartBinaryStep or FixedExpectationBinaryStep
              or AssignParentBinaryStep or CapturePositionBinaryStep
              or CaptureContainerStartBinaryStep
              or WriteSequenceImmediateLengthBinaryStep
              or UnionTagSyncBinaryStep)) {
        containerSize = null;
      }
    }
  }

  private static void HandleAlignStep_(
      AlignSourceType method,
      uint constAlign,
      string? otherMemberName,
      byte fillByte,
      List<IStepOffset> stepOffsets,
      ref int? containerSize,
      ref int minSize,
      bool inBasePosition) {
    var alignArg = method == AlignSourceType.Const
        ? constAlign.ToString()
        : otherMemberName ?? "?";
    var label = $"Align({alignArg})";
    var detailParts = new List<string>();

    if (inBasePosition &&
        containerSize != null &&
        method == AlignSourceType.Const &&
        constAlign > 0) {
      var align = checked((int) constAlign);
      var aligned = ((containerSize.Value + align - 1) / align) * align;
      var pad = aligned - containerSize.Value;
      detailParts.Add($"+{SchemaRemarksFormatting.FormatByteCount(pad)}");
      if (fillByte != 0) {
        detailParts.Add($"fill 0x{fillByte:X2}");
      }

      stepOffsets.Add(new LabelledOffset {
          Text = label,
          Offset = containerSize,
          SizeText = string.Join(", ", detailParts),
      });
      containerSize = aligned;
      minSize += pad;
    } else {
      if (fillByte != 0) {
        detailParts.Add($"fill 0x{fillByte:X2}");
      }

      stepOffsets.Add(new LabelledOffset {
          Text = label,
          Offset = containerSize,
          DetailsText = detailParts.Count > 0 ? string.Join(", ", detailParts) : null,
      });
      containerSize = null;
    }
  }

  private static void CollectOutOfLineMembers_(
      IReadOnlyList<IBinaryStep> steps,
      List<OutOfLineLayoutEntry> outOfLineEntries,
      IOffset? offset,
      string? queueName,
      Endianness? overriddenEndianness,
      string? activeCondition) {
    for (var stepIdx = 0; stepIdx < steps.Count; ++stepIdx) {
      var step = steps[stepIdx];
      switch (step) {
        case MemberBinaryStep memberStep: {
          var (sizeText, detailsText) = DescribeMember_(
              memberStep.Member,
              overriddenEndianness,
              activeCondition,
              deferredQueueName: queueName);
          var locationText = FormatOutOfLineLocation_(offset, queueName);
          outOfLineEntries.Add(new OutOfLineLayoutEntry(
              memberStep.Member.Name,
              locationText,
              sizeText,
              detailsText));
          break;
        }
        case AtPositionBinarySteps innerAtPos:
          CollectOutOfLineMembers_(
              innerAtPos.ValidOffsetChildren,
              outOfLineEntries,
              offset: innerAtPos.Offset,
              queueName: queueName,
              overriddenEndianness: overriddenEndianness,
              activeCondition: activeCondition);
          break;
        case QueueBinaryStep innerQueue:
          CollectOutOfLineMembers_(
              innerQueue.Children,
              outOfLineEntries,
              offset,
              innerQueue.QueueName,
              overriddenEndianness,
              activeCondition);
          break;
        case MemberEndiannessBinaryStep innerEnd: {
          Endianness? staticEnd =
              innerEnd.Endianness.Kind == EndiannessBindingKind.STATIC
                  ? innerEnd.Endianness.StaticEndianness
                  : null;
          CollectOutOfLineMembers_(
              innerEnd.Children,
              outOfLineEntries,
              offset,
              queueName,
              staticEnd ?? overriddenEndianness,
              activeCondition);
          break;
        }
        case ScopedSizeBinaryStep scopedStep:
          CollectOutOfLineMembers_(
              scopedStep.Children,
              outOfLineEntries,
              offset,
              queueName,
              overriddenEndianness,
              activeCondition);
          break;
        case IGroupBinaryStep groupStep:
          CollectOutOfLineMembers_(
              groupStep.Children,
              outOfLineEntries,
              offset,
              queueName,
              overriddenEndianness,
              activeCondition);
          break;
      }
    }
  }

  private static string FormatOutOfLineLocation_(
      IOffset? offset,
      string? queueName) {
    if (offset != null) {
      var target = offset.ConstOffset != null
          ? $"0x{offset.ConstOffset.Value:X}"
          : offset.OffsetMemberName ?? "?";
      return $"@{target}";
    }

    if (queueName != null) {
      return $"deferred -> \"{queueName}\"";
    }

    return "@(out-of-line)";
  }

  private static void AdvanceMemberSizes_(
      ISchemaValueMember? valueMember,
      ref int? containerSize,
      ref int minSize) {
    if (valueMember == null) {
      containerSize = null;
      return;
    }

    if (valueMember.IsPosition) {
      // [RPosition] inspects stream Position without consuming bytes.
      return;
    }

    if (valueMember.MemberType is ISequenceMemberType {
            PointersToElements: { } pointersToElements,
            LengthSourceType: SequenceCountType.ConstLength,
        } ptrSequenceType &&
        SizeUtil.TryGetSize(pointersToElements.PointerType, out var ptrSize)) {
      var ptrTableBytes = checked((int) ptrSequenceType.ConstLength) * ptrSize;
      if (valueMember.QueueName != null) {
        containerSize += ptrTableBytes;
        minSize += ptrTableBytes;
      } else if (pointersToElements.NullValue == null &&
                 !ptrSequenceType.ElementType.IsNullable &&
                 SizeUtil.TryGetSizeOfType(
                     ptrSequenceType.ElementType,
                     out var pointedElemSize)) {
        var total = ptrTableBytes + checked((int) ptrSequenceType.ConstLength) * pointedElemSize;
        containerSize += total;
        minSize += total;
      } else {
        minSize += ptrTableBytes;
        containerSize = null;
      }
      return;
    }

    if (SizeUtil.TryGetSizeOfType(valueMember.MemberType!, out var memberSize)) {
      containerSize += memberSize;
      minSize += memberSize;
      return;
    }

    if (valueMember.MemberType is IStringType strType) {
      if (strType.LengthSourceType is StringCountType.NullTerminated or StringCountType.TerminatedBy) {
        minSize += strType.EncodingType switch {
            TextEncoding.Utf16 => 2,
            TextEncoding.Utf32 => 4,
            _                  => 1,
        };
      }
    }

    containerSize = null;
  }

  private static (string sizeText, string? detailsText) DescribeMember_(
      ISchemaMember member,
      Endianness? overriddenEndianness,
      string? activeCondition,
      string? deferredQueueName) {
    if (member is not ISchemaValueMember valueMember) {
      return ("method", activeCondition != null ? $"if {activeCondition}" : null);
    }

    string sizeText;
    if (valueMember.IsPosition) {
      sizeText = "0 B";
    } else if (valueMember.MemberType is ISequenceMemberType {
                   PointersToElements: { } pointersToElements,
                   LengthSourceType: SequenceCountType.ConstLength,
               } ptrSeq &&
               SizeUtil.TryGetSize(pointersToElements.PointerType, out var ptrSize)) {
      if (valueMember.QueueName != null) {
        sizeText = SchemaRemarksFormatting.FormatByteCount(
            checked((int) ptrSeq.ConstLength) * ptrSize);
      } else if (pointersToElements.NullValue == null &&
                 !ptrSeq.ElementType.IsNullable &&
                 SizeUtil.TryGetSizeOfType(ptrSeq.ElementType, out var elemSize)) {
        sizeText = SchemaRemarksFormatting.FormatByteCount(
            checked((int) ptrSeq.ConstLength) * (ptrSize + elemSize));
      } else {
        sizeText = "variable";
      }
    } else if (SizeUtil.TryGetSizeOfType(valueMember.MemberType!, out var fixedBytes)) {
      sizeText = SchemaRemarksFormatting.FormatByteCount(fixedBytes);
    } else {
      sizeText = "variable";
    }

    var details = new List<string>();
    var wireFormat = FormatMemberWireType_(valueMember);
    if (!string.IsNullOrEmpty(wireFormat)) {
      details.Add(wireFormat!);
    }

    if (overriddenEndianness is { } end) {
      details.Add(end == Endianness.BigEndian ? "[BE]" : "[LE]");
    }

    if (valueMember.Offset is { } off) {
      if (off.SelfRelative) {
        details.Add("self-relative");
      }
      if (off.BaseChain != null) {
        details.Add($"base {off.BaseChain.Path}");
      }
    }

    var effectiveQueue = deferredQueueName ?? valueMember.QueueName;
    if (!string.IsNullOrWhiteSpace(effectiveQueue) &&
        !(valueMember.Offset == null && deferredQueueName != null &&
          valueMember.MemberType is not ISequenceMemberType { PointersToElements: not null })) {
      details.Add($"deferred -> \"{effectiveQueue}\"");
    } else if (valueMember.MemberType is ISequenceMemberType { PointersToElements: not null } &&
               !string.IsNullOrWhiteSpace(valueMember.QueueName)) {
      details.Add($"deferred -> \"{valueMember.QueueName}\"");
    }

    if (valueMember.MemberType is IIntegerMemberType intMember) {
      if (intMember.PointerToAttribute is { } ptrAttr) {
        details.Add($"pointer -> {ptrAttr.AccessChainToOtherMember.Path}");
      }
      if (intMember.SizeOfStream) {
        details.Add("size -> stream");
      }
      if (intMember.AccessChainToSizeOf is { } sizeChain) {
        details.Add($"size -> {sizeChain.Path}");
      }
      if (intMember.LengthOfSequenceMembers.Count > 0) {
        details.Add(
            $"count -> {string.Join(", ", intMember.LengthOfSequenceMembers.Select(m => m.Name))}");
      }
      if (intMember.ByteLengthOfSequenceMembers.Count > 0) {
        details.Add(
            $"byte count -> {string.Join(", ", intMember.ByteLengthOfSequenceMembers.Select(m => m.Name))}");
      }
      if (intMember.LengthOfStringMembers.Count > 0) {
        details.Add(
            $"char count -> {string.Join(", ", intMember.LengthOfStringMembers.Select(m => m.Name))}");
      }
      if (intMember.ByteLengthOfStringMembers.Count > 0) {
        details.Add(
            $"byte count -> {string.Join(", ", intMember.ByteLengthOfStringMembers.Select(m => m.Name))}");
      }
      if (intMember.HasValueMembers.Count > 0) {
        details.Add(
            $"hasValue -> {string.Join(", ", intMember.HasValueMembers.Select(m => m.Name))}");
      }
    }

    if (valueMember.Provides.Count > 0) {
      details.Add("provides");
    }

    if (!string.IsNullOrEmpty(activeCondition)) {
      details.Add($"if {activeCondition}");
    }

    return (sizeText, details.Count > 0 ? string.Join(", ", details) : null);
  }

  private static string? FormatMemberWireType_(ISchemaValueMember valueMember) {
    if (valueMember.IsPosition) {
      return "[RPosition]";
    }

    return FormatType_(valueMember.MemberType);
  }

  private static string? FormatType_(IMemberType? memberType) {
    switch (memberType) {
      case IFloatMemberType { FixedPoint: { } fp }:
        return $"Q{fp.SignBits}.{fp.IntegerBits}.{fp.FractionBits}";
      case IPrimitiveMemberType prim: {
        if (prim is IIntegerMemberType { BomBigEndian: { } bomVal }) {
          return $"BOM (0x{bomVal:X4})";
        }

        if (prim.DynamicFormatNumberChain is { } dynNumChain) {
          return $"{dynNumChain.Path} -> {FormatClrFriendly_(prim.PrimitiveType)}";
        }

        if (prim is IIntegerMemberType { DynamicFormatWidthChain: { } dynWidthChain }) {
          return $"{dynWidthChain.Path} -> {FormatClrFriendly_(prim.PrimitiveType)}";
        }

        if (prim.PrimitiveType == SchemaPrimitiveType.Boolean) {
          var wireTag = prim.UseAltFormat
              ? SchemaRemarksFormatting.FormatNumberType(prim.AltFormat)
              : "bool";
          return $"{wireTag} -> bool";
        }

        var wire = prim.UseAltFormat
            ? SchemaRemarksFormatting.FormatNumberType(prim.AltFormat)
            : SchemaRemarksFormatting.FormatPrimitiveType(prim.PrimitiveType);
        if (!string.IsNullOrEmpty(prim.EnumQualifiedName)) {
          return $"{wire} -> {SchemaRemarksFormatting.FormatShortTypeName(prim.EnumQualifiedName)}";
        }

        if (prim.UseAltFormat &&
            prim.AltFormat.AsPrimitiveType() != prim.PrimitiveType) {
          return $"{wire} -> {FormatClrFriendly_(prim.PrimitiveType)}";
        }

        return wire;
      }
      case IStringType strType: {
        var enc = SchemaRemarksFormatting.FormatEncoding(strType.EncodingType);
        var modeText = strType.LengthSourceType switch {
            StringCountType.NullTerminated => $"{enc}, null-terminated",
            StringCountType.TerminatedBy   => $"{enc}, terminated '{strType.Terminator}'",
            StringCountType.Const          => strType.IsByteLength
                ? $"{enc}, {strType.ConstLength} bytes"
                : $"{enc}, {strType.ConstLength} chars",
            _ => strType.IsByteLength ? $"{enc}, byte count" : enc,
        };
        return strType.PadChar != '\0'
            ? $"{modeText}, pad '{strType.PadChar}'"
            : modeText;
      }
      case ISequenceMemberType seq: {
        var elemKs = seq.ElementType as IKnownStructMemberType;
        var elemLabel = elemKs != null
            ? FormatKnownStructName_(elemKs.KnownStruct, elemKs.NonNullableQualifiedName)
            : FormatElementShort_(seq.ElementType, seq.ElementNonNullableQualifiedName);
        var suffix = seq.PointersToElements is { } ptrs
            ? $"[], pointers: {SchemaRemarksFormatting.FormatIntegerType(ptrs.PointerType)}"
            : seq.LengthSourceType == SequenceCountType.ConstLength
                ? $"[{seq.ConstLength}]"
                : "[]";
        var seqParts = new List<string> { $"{elemLabel}{suffix}" };
        if (elemKs?.DynamicFormatNumberChain is { } ksDynNumChain) {
          seqParts.Add(ksDynNumChain.Path);
        } else if (elemKs?.NumberFormat is { } seqNumFmt &&
                   seqNumFmt is not (NumberType.Undefined or NumberType.Single)) {
          seqParts.Add(SchemaRemarksFormatting.FormatNumberType(seqNumFmt));
        }
        if (elemKs is { IsColumnMajor: true }) {
          seqParts.Add("column-major");
        }
        if (seq.IsStructOfArrays) {
          seqParts.Add("SoA");
        }
        return string.Join(", ", seqParts);
      }
      case IKnownStructMemberType known: {
        var name = FormatKnownStructName_(known.KnownStruct, known.NonNullableQualifiedName);
        if (known.DynamicFormatNumberChain is { } dynKsNumChain) {
          name = $"{name} ({dynKsNumChain.Path})";
        } else if (known.NumberFormat is not (NumberType.Undefined or NumberType.Single)) {
          name = $"{name} ({SchemaRemarksFormatting.FormatNumberType(known.NumberFormat)})";
        }
        return known.IsColumnMajor ? $"{name}, column-major" : name;
      }
      case IContainerMemberType container: {
        var shortName = SchemaRemarksFormatting.FormatShortTypeName(
            container.NonNullableQualifiedName);
        if (container.IsChild) {
          return $"{shortName}, child";
        }
        if (container.IsIndexed) {
          return $"{shortName}, indexed";
        }
        return shortName;
      }
      case IUnionMemberType unionType:
        return $"switch on {unionType.AccessChainToTag.Path}";
      case IGenericMemberType gen:
        return FormatType_(gen.ConstraintType) ??
               SchemaRemarksFormatting.FormatShortTypeName(gen.NonNullableQualifiedName);
      case IConverterMemberType conv:
        return SchemaRemarksFormatting.FormatShortTypeName(conv.ValueQualifiedName);
      case ITupleMemberType tupleType: {
        var elemLabels = new List<string>(tupleType.Elements.Count);
        for (var i = 0; i < tupleType.Elements.Count; ++i) {
          var el = tupleType.Elements[i];
          var elType = el.MemberType != null
              ? FormatType_(el.MemberType) ??
                SchemaRemarksFormatting.FormatShortTypeName(el.NonNullableQualifiedName)
              : SchemaRemarksFormatting.FormatShortTypeName(el.NonNullableQualifiedName);
          var defaultName = $"Item{1 + i}";
          elemLabels.Add(!string.IsNullOrEmpty(el.Name) && el.Name != defaultName
              ? $"{elType} {el.Name}"
              : elType);
        }
        return $"({string.Join(", ", elemLabels)})";
      }
      default:
        return null;
    }
  }

  private static string FormatKnownStructName_(
      KnownStruct knownStruct,
      string fallbackQualifiedName)
    => knownStruct switch {
        KnownStruct.VECTOR2    => "Vector2",
        KnownStruct.VECTOR3    => "Vector3",
        KnownStruct.VECTOR4    => "Vector4",
        KnownStruct.MATRIX4X4  => "Matrix4x4",
        KnownStruct.MATRIX3X2  => "Matrix3x2",
        KnownStruct.QUATERNION => "Quaternion",
        KnownStruct.GUID       => "Guid",
        _                      => fallbackQualifiedName,
    };

  private static string FormatClrFriendly_(SchemaPrimitiveType primitiveType)
    => primitiveType switch {
        SchemaPrimitiveType.SByte   => "sbyte",
        SchemaPrimitiveType.Byte    => "byte",
        SchemaPrimitiveType.Int16   => "short",
        SchemaPrimitiveType.UInt16  => "ushort",
        SchemaPrimitiveType.Int32   => "int",
        SchemaPrimitiveType.UInt32  => "uint",
        SchemaPrimitiveType.Int64   => "long",
        SchemaPrimitiveType.UInt64  => "ulong",
        SchemaPrimitiveType.Single  => "float",
        SchemaPrimitiveType.Double  => "double",
        SchemaPrimitiveType.Decimal => "decimal",
        SchemaPrimitiveType.Half    => "Half",
        SchemaPrimitiveType.Boolean => "bool",
        SchemaPrimitiveType.Char    => "char",
        _                           => SchemaRemarksFormatting.FormatPrimitiveType(primitiveType),
    };

  private static string FormatElementShort_(
      IMemberType elemType,
      string fallbackQualifiedName)
    => FormatType_(elemType) ??
       SchemaRemarksFormatting.FormatShortTypeName(fallbackQualifiedName);

  private static string FormatIfConditionLabel_(IIfAttribute ifAttribute) {
    if (ifAttribute.SourceType == IfSourceType.ImmediateValue) {
      return "Immediate";
    }

    var name = ifAttribute.OtherMember?.Name ?? "?";
    return ifAttribute.ConditionKind switch {
        IfConditionKind.BooleanTrue  => name,
        IfConditionKind.BooleanFalse => $"!{name}",
        IfConditionKind.FlagSet      => $"({name} & {ifAttribute.CompareLiteral}) != 0",
        IfConditionKind.Compare =>
            $"{name} {FormatCompareOp_(ifAttribute.CompareOp)} {ifAttribute.CompareLiteral}",
        _ => name,
    };
  }

  private static string FormatCompareOp_(IfCompare op)
    => op switch {
        IfCompare.Equal          => "==",
        IfCompare.NotEqual       => "!=",
        IfCompare.Less           => "<",
        IfCompare.LessOrEqual    => "<=",
        IfCompare.Greater        => ">",
        IfCompare.GreaterOrEqual => ">=",
        _                        => "==",
    };
}
