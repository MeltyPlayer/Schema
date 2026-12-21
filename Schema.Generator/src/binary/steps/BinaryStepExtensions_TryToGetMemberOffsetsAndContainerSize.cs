using System.Collections.Generic;
using System.Collections.Immutable;

using schema.binary.attributes;

namespace schema.binary.steps;

public interface IStepOffset {
  int? Offset { get; }
}

public enum RawControlOffsetKind {
  IF_IMMEDIATE,
  ALIGN,
  PAD,
  EXPECTATION,
  CHUNKS,
  SKIP_TO_POSITION,
  FIXED_SIZE,
  EMIT_QUEUE,
  BOM,
  SCOPED_SIZE_IMMEDIATE,
  STRING_IMMEDIATE_LENGTH,
  SEQUENCE_IMMEDIATE_LENGTH,
}

public readonly record struct RawIfCondition(
    bool IsNotEof,
    IIfAttribute? Attribute,
    uint? MinRemainingBytes = null);

public sealed record RawMemberOffset : IStepOffset {
  public required ISchemaMember Member { get; init; }
  public required int? Offset { get; init; }
  public Endianness? OverriddenEndianness { get; init; }
  public IReadOnlyList<RawIfCondition> Conditions { get; init; } = [];
}

public sealed record RawControlOffset : IStepOffset {
  public required RawControlOffsetKind Kind { get; init; }
  public required int? Offset { get; init; }
  public int? ByteCount { get; init; }
  public long? Value { get; init; }
  public string? Name { get; init; }
  public byte FillByte { get; init; }
  public IntegerType IntType { get; init; }
  public bool IsByteLength { get; init; }
  public bool IsDynamicWidth { get; init; }
  public FixedExpectationModel? Expectation { get; init; }
}

public sealed record RawOutOfLineEntry(
    string MemberName,
    IOffset? Offset,
    string? QueueName,
    ISchemaMember Member,
    Endianness? OverriddenEndianness,
    IReadOnlyList<RawIfCondition> Conditions);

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
    IReadOnlyList<RawOutOfLineEntry> OutOfLineEntries);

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
    var outOfLineEntries = new List<RawOutOfLineEntry>();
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
      List<RawOutOfLineEntry> outOfLineEntries,
      ref int? containerSize,
      ref int minSize,
      bool onlyFirstIsDeterminate = false,
      bool inBasePosition = false,
      Endianness? overriddenEndianness = null,
      ImmutableArray<RawIfCondition> activeConditions = default,
      List<LayoutIssue>? layoutIssues = null) {
    if (activeConditions.IsDefault) {
      activeConditions = ImmutableArray<RawIfCondition>.Empty;
    }

    int? savedMemberStartSize = null;
    var savedMemberStartMin = 0;
    for (var stepIdx = 0; stepIdx < steps.Count; ++stepIdx) {
      var step = steps[stepIdx];
      switch (step) {
        case IfBinarySteps ifStep: {
          var ifAttribute = ifStep.Attribute;
          if (!ifStep.IsNotEof &&
              ifStep.MinRemainingBytes == null &&
              ifAttribute?.SourceType is IfSourceType.ImmediateValue) {
            var hasBoolSize = SizeUtil.TryGetSize(
                ifAttribute.ImmediateBooleanType,
                out var boolSize);
            stepOffsets.Add(new RawControlOffset {
                Kind = RawControlOffsetKind.IF_IMMEDIATE,
                Offset = containerSize,
                ByteCount = hasBoolSize ? boolSize : null,
                IntType = ifAttribute.ImmediateBooleanType,
            });
            if (hasBoolSize) {
              containerSize += boolSize;
              minSize += boolSize;
            } else {
              containerSize = null;
            }
          }

          var isRemainingCheck = ifStep.IsNotEof || ifStep.MinRemainingBytes != null;
          var combinedCond = activeConditions.Add(
              new RawIfCondition(
                  ifStep.IsNotEof,
                  isRemainingCheck ? null : ifAttribute,
                  ifStep.MinRemainingBytes));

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
              activeConditions: combinedCond,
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
          stepOffsets.Add(new RawControlOffset {
              Kind = RawControlOffsetKind.PAD,
              Offset = containerSize,
              ByteCount = count,
              FillByte = padStartStep.FillByte,
          });
          containerSize += count;
          minSize += count;
          break;
        }
        case PadEndBinaryStep padEndStep: {
          var count = checked((int) padEndStep.Count);
          stepOffsets.Add(new RawControlOffset {
              Kind = RawControlOffsetKind.PAD,
              Offset = containerSize,
              ByteCount = count,
              FillByte = padEndStep.FillByte,
          });
          containerSize += count;
          minSize += count;
          break;
        }
        case FixedExpectationBinaryStep expStep: {
          var exp = expStep.Expectation;
          var hasExpBytes =
              SizeUtil.TryGetFixedExpectationByteCount(exp, out var expBytes);
          stepOffsets.Add(new RawControlOffset {
              Kind = RawControlOffsetKind.EXPECTATION,
              Offset = containerSize,
              ByteCount = hasExpBytes ? expBytes : null,
              Expectation = exp,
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
              activeConditions: activeConditions);
          break;
        }
        case DeferredBinaryStep defStep: {
          CollectOutOfLineMembers_(
              defStep.Children,
              outOfLineEntries,
              offset: null,
              queueName: defStep.DeferredKey.FormatForDisplay(),
              overriddenEndianness: overriddenEndianness,
              activeConditions: activeConditions);
          break;
        }
        case ChunksBinaryStep: {
          stepOffsets.Add(new RawControlOffset {
              Kind = RawControlOffsetKind.CHUNKS,
              Offset = containerSize,
          });
          containerSize = null;
          break;
        }
        case CaptureMemberStartBinaryStep: {
          savedMemberStartSize = containerSize;
          savedMemberStartMin = minSize;
          break;
        }
        case SkipToPositionBinaryStep skipStep: {
          if (!skipStep.IsDynamic &&
              skipStep.ConstBytePosition is { } constPos &&
              constPos >= 0 &&
              constPos <= int.MaxValue) {
            var target = checked((int) constPos);
            if (minSize > target) {
              layoutIssues?.Add(new LayoutIssue(
                  LayoutIssueKind.SKIP_TO_POSITION_OVERLAP,
                  skipStep.MemberName,
                  target,
                  minSize));
            }
            stepOffsets.Add(new RawControlOffset {
                Kind = RawControlOffsetKind.SKIP_TO_POSITION,
                Offset = containerSize,
                ByteCount = containerSize is { } curSize && curSize <= target
                    ? target - curSize
                    : null,
                Value = constPos,
                FillByte = skipStep.FillByte,
            });
            containerSize = target;
            if (minSize < target) {
              minSize = target;
            }
          } else {
            stepOffsets.Add(new RawControlOffset {
                Kind = RawControlOffsetKind.SKIP_TO_POSITION,
                Offset = containerSize,
                ByteCount = null,
                Value = skipStep.ConstBytePosition,
                Name = skipStep.DynamicBytePositionChain?.RawPath ?? skipStep.DynamicBytePositionRawName,
                FillByte = skipStep.FillByte,
            });
            containerSize = null;
          }
          break;
        }
        case FixedSizeBinaryStep fixedStep: {
          var isMemberFrame = fixedStep.MemberName != null;
          var frameStartSize = isMemberFrame ? savedMemberStartSize : 0;
          var frameStartMin = isMemberFrame ? savedMemberStartMin : 0;
          if (!fixedStep.IsDynamic &&
              fixedStep.AlignEnd == 0 &&
              fixedStep.ConstSizeBytes is { } constSize &&
              constSize <= int.MaxValue) {
            var constInt = checked((int) constSize);
            var innerMinConsumed = minSize - frameStartMin;
            if (innerMinConsumed > constInt) {
              layoutIssues?.Add(new LayoutIssue(
                  LayoutIssueKind.FIXED_SIZE_OVERFLOW,
                  fixedStep.MemberName,
                  constInt,
                  innerMinConsumed));
            }
            var targetEnd = frameStartSize is { } startOff
                ? checked(startOff + constInt)
                : (int?) null;
            stepOffsets.Add(new RawControlOffset {
                Kind = RawControlOffsetKind.FIXED_SIZE,
                Offset = containerSize,
                ByteCount = containerSize is { } curSize &&
                            targetEnd is { } te &&
                            curSize <= te
                    ? te - curSize
                    : null,
                Value = constSize,
                FillByte = fixedStep.FillByte,
            });
            containerSize = targetEnd;
            if (minSize < frameStartMin + constInt) {
              minSize = frameStartMin + constInt;
            }
          } else {
            var rawExpr = fixedStep.DynamicSizeChain?.RawPath ?? fixedStep.DynamicSizeRawName;
            var displayName = rawExpr ?? (fixedStep.ConstSizeBytes?.ToString() ?? "?");
            if (fixedStep.AlignEnd > 0) {
              displayName = $"{displayName}, AlignEnd = 0x{fixedStep.AlignEnd:X}";
            }
            stepOffsets.Add(new RawControlOffset {
                Kind = RawControlOffsetKind.FIXED_SIZE,
                Offset = containerSize,
                ByteCount = null,
                Value = fixedStep.ConstSizeBytes,
                Name = displayName,
                FillByte = fixedStep.FillByte,
            });
            containerSize = null;
          }
          break;
        }
        case ClearMemberBinaryStep
            or PushDeferredScopeBinaryStep
            or MarkLabelBinaryStep
            or ProvideBinaryStep
            or CapturePositionBinaryStep
            or CaptureContainerStartBinaryStep
            or UnionTagSyncBinaryStep
            or AssignParentBinaryStep
            or WriteSequenceImmediateLengthBinaryStep: {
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
              activeConditions: activeConditions,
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
              activeConditions: activeConditions,
              layoutIssues: layoutIssues);
          containerSize = null;
          minSize = minBeforeTransform;
          break;
        }
        case EmitDeferredBinaryStep emitDefStep: {
          var hasSubsequentStreamStep = false;
          for (var j = stepIdx + 1; j < steps.Count; ++j) {
            if (steps[j] is not (EmitDeferredBinaryStep or AlignEndBinaryStep
                    or PadEndBinaryStep or ClearMemberBinaryStep
                    or ProvideBinaryStep or MarkLabelBinaryStep)) {
              hasSubsequentStreamStep = true;
              break;
            }
          }
          if (hasSubsequentStreamStep) {
            stepOffsets.Add(new RawControlOffset {
                Kind = RawControlOffsetKind.EMIT_QUEUE,
                Offset = containerSize,
                Name = emitDefStep.DeferredKey.FormatForDisplay(),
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
              activeConditions: activeConditions,
              layoutIssues: layoutIssues);
          break;
        }
        case ContainerEndiannessBinaryStep containerEndiannessBinaryStep: {
          if (containerEndiannessBinaryStep.Endianness.Kind == EndiannessBindingKind.BOM) {
            var bomVal = containerEndiannessBinaryStep.Endianness.BigEndianBom;
            stepOffsets.Add(new RawControlOffset {
                Kind = RawControlOffsetKind.BOM,
                Offset = containerSize,
                Value = bomVal,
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
              activeConditions: activeConditions,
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
              activeConditions: activeConditions,
              layoutIssues: layoutIssues);
          break;
        }
        case ScopedSizeBinaryStep scopedSizeStep: {
          var scopedSizeAttr = scopedSizeStep.Attribute;
          if (scopedSizeAttr.Method == ScopedSizeType.ImmediateValue) {
            var hasSizeBytes =
                SizeUtil.TryGetSize(scopedSizeAttr.SizeType, out var sizeTypeBytes);
            stepOffsets.Add(new RawControlOffset {
                Kind = RawControlOffsetKind.SCOPED_SIZE_IMMEDIATE,
                Offset = containerSize,
                ByteCount = hasSizeBytes ? sizeTypeBytes : null,
                Name = scopedSizeStep.MemberName,
                IntType = scopedSizeAttr.SizeType,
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
              activeConditions: activeConditions,
              layoutIssues: layoutIssues);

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
            stepOffsets.Add(new RawControlOffset {
                Kind = RawControlOffsetKind.STRING_IMMEDIATE_LENGTH,
                Offset = containerSize,
                ByteCount = hasLen ? strLenSize : null,
                Name = valueMember.Name,
                IntType = immediateStringLengthType,
                IsByteLength = strImmediate.IsByteLength,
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
            stepOffsets.Add(new RawControlOffset {
                Kind = RawControlOffsetKind.SEQUENCE_IMMEDIATE_LENGTH,
                Offset = containerSize,
                ByteCount = hasLen ? seqLenSize : null,
                Name = valueMember.Name,
                IntType = immediateSequenceLengthType,
                IsByteLength = seqImmediate.IsByteLength,
                IsDynamicWidth = seqImmediate.LengthWidthChain != null,
            });
            if (hasLen) {
              containerSize += seqLenSize;
              minSize += seqLenSize;
            } else {
              containerSize = null;
            }
          }

          stepOffsets.Add(new RawMemberOffset {
              Member = memberBinaryStep.Member,
              Offset = containerSize,
              OverriddenEndianness = overriddenEndianness,
              Conditions = activeConditions,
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
    if (inBasePosition &&
        containerSize != null &&
        method == AlignSourceType.Const &&
        constAlign > 0) {
      var align = checked((int) constAlign);
      var aligned = ((containerSize.Value + align - 1) / align) * align;
      var pad = aligned - containerSize.Value;
      stepOffsets.Add(new RawControlOffset {
          Kind = RawControlOffsetKind.ALIGN,
          Offset = containerSize,
          ByteCount = pad,
          Value = constAlign,
          Name = otherMemberName,
          FillByte = fillByte,
      });
      containerSize = aligned;
      minSize += pad;
    } else {
      stepOffsets.Add(new RawControlOffset {
          Kind = RawControlOffsetKind.ALIGN,
          Offset = containerSize,
          Value = method == AlignSourceType.Const ? constAlign : null,
          Name = otherMemberName,
          FillByte = fillByte,
      });
      containerSize = null;
    }
  }

  private static void CollectOutOfLineMembers_(
      IReadOnlyList<IBinaryStep> steps,
      List<RawOutOfLineEntry> outOfLineEntries,
      IOffset? offset,
      string? queueName,
      Endianness? overriddenEndianness,
      ImmutableArray<RawIfCondition> activeConditions) {
    int? savedMemberStartSize = null;
    var savedMemberStartMin = 0;
    for (var stepIdx = 0; stepIdx < steps.Count; ++stepIdx) {
      var step = steps[stepIdx];
      switch (step) {
        case MemberBinaryStep memberStep: {
          outOfLineEntries.Add(new RawOutOfLineEntry(
              memberStep.Member.Name,
              offset,
              queueName,
              memberStep.Member,
              overriddenEndianness,
              activeConditions));
          break;
        }
        case AtPositionBinarySteps innerAtPos:
          CollectOutOfLineMembers_(
              innerAtPos.ValidOffsetChildren,
              outOfLineEntries,
              offset: innerAtPos.Offset,
              queueName: queueName,
              overriddenEndianness: overriddenEndianness,
              activeConditions: activeConditions);
          break;
        case DeferredBinaryStep innerDef:
          CollectOutOfLineMembers_(
              innerDef.Children,
              outOfLineEntries,
              offset,
              innerDef.DeferredKey.FormatForDisplay(),
              overriddenEndianness,
              activeConditions);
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
              activeConditions);
          break;
        }
        case ScopedSizeBinaryStep scopedStep:
          CollectOutOfLineMembers_(
              scopedStep.Children,
              outOfLineEntries,
              offset,
              queueName,
              overriddenEndianness,
              activeConditions);
          break;
        case IGroupBinaryStep groupStep:
          CollectOutOfLineMembers_(
              groupStep.Children,
              outOfLineEntries,
              offset,
              queueName,
              overriddenEndianness,
              activeConditions);
          break;
      }
    }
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
      if (!valueMember.DeferredKey.IsEmpty) {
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
}
