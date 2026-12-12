using System.Collections.Generic;

using schema.binary.attributes;

namespace schema.binary.steps;

public interface IStepOffset {
  int? Offset { get; }
}

public sealed record MemberOffset : IStepOffset {
  public required ISchemaMember Member { get; init; }
  public required int? Offset { get; init; }

  public override string ToString()
    => $"{this.Member.Name}: {(this.Offset == null ? "(indeterminate)" : $"0x{this.Offset:X}")}";
}

public sealed record LabelledOffset : IStepOffset {
  public required string Text { get; init; }
  public required int? Offset { get; init; }

  public override string ToString()
    => $"{this.Text}: {(this.Offset == null ? "(indeterminate)" : $"0x{this.Offset:X}")}";
}

public static partial class BinaryStepExtensions {

  public static void TryToGetMemberOffsetsAndContainerSize(
      this IReadOnlyList<IBinaryStep> steps,
      out IReadOnlyList<IStepOffset> outStepOffsets,
      out int? containerSize) {
    var stepOffsets = new List<IStepOffset>();
    containerSize = 0;

    TryToGetStepOffsetsAndContainerSizeImpl_(
        steps,
        stepOffsets,
        ref containerSize);

    outStepOffsets = stepOffsets;
  }

  private static void TryToGetStepOffsetsAndContainerSizeImpl_(
      IReadOnlyList<IBinaryStep> steps,
      List<IStepOffset> stepOffsets,
      ref int? containerSize,
      bool onlyFirstIsDeterminate = false) {
    foreach (var step in steps) {
      switch (step) {
        case IfBinarySteps ifStep: {
          var ifAttribute = ifStep.Attribute;
          if (ifAttribute.SourceType is IfSourceType
                  .ImmediateValue) {
            stepOffsets.Add(new LabelledOffset {
                Text = "If (Immediate)",
                Offset = containerSize
            });
            if (SizeUtil.TryGetSize(ifAttribute.ImmediateBooleanType, out var boolSize)) {
              containerSize += boolSize;
            } else {
              containerSize = null;
            }
          }

          TryToGetStepOffsetsAndContainerSizeImpl_(
              ifStep.TrueChildren,
              stepOffsets,
              ref containerSize,
              true);

          containerSize = null;
          break;
        }
        case AlignStartBinaryStep or AlignEndBinaryStep: {
          stepOffsets.Add(new LabelledOffset {
              Text = "Align",
              Offset = containerSize
          });
          containerSize = null;
          break;
        }
        case PadStartBinaryStep padStartStep: {
          containerSize += (int) padStartStep.Count;
          break;
        }
        case PadEndBinaryStep padEndStep: {
          containerSize += (int) padEndStep.Count;
          break;
        }
        case FixedExpectationBinaryStep expStep: {
          var exp = expStep.Expectation;
          var labelText = exp.Kind == FixedExpectationKind.MAGIC_STRING
              ? $"Magic({schema.binary.text.CodegenFormatting.FormatStringLiteral(exp.MagicValue ?? "")})"
              : "AssertBytes";
          stepOffsets.Add(new LabelledOffset {
              Text = labelText,
              Offset = containerSize
          });
          if (SizeUtil.TryGetFixedExpectationByteCount(exp, out var expBytes)) {
            containerSize += expBytes;
          } else {
            containerSize = null;
          }
          break;
        }
        case ClearMemberBinaryStep or AtPositionBinarySteps
            or PushQueueScopeBinaryStep or ProvideBinaryStep
            or QueueBinaryStep: {
          // (Doesn't impact sequential stream size, skip.)
          break;
        }
        case EmitQueueBinaryStep: {
          containerSize = null;
          break;
        }
        case PositionScopeBinaryStep positionScopeBinaryStep: {
          TryToGetStepOffsetsAndContainerSizeImpl_(
              positionScopeBinaryStep.Children,
              stepOffsets,
              ref containerSize);
          break;
        }
        case ContainerEndiannessBinaryStep containerEndiannessBinaryStep: {
          TryToGetStepOffsetsAndContainerSizeImpl_(
              containerEndiannessBinaryStep.Children,
              stepOffsets,
              ref containerSize);
          break;
        }
        case MemberEndiannessBinaryStep memberEndiannessBinaryStep: {
          TryToGetStepOffsetsAndContainerSizeImpl_(
              memberEndiannessBinaryStep.Children,
              stepOffsets,
              ref containerSize);
          break;
        }
        case ScopedSizeBinaryStep scopedSizeStep: {
          var scopedSizeAttr = scopedSizeStep.Attribute;
          if (scopedSizeAttr.Method == ScopedSizeType.ImmediateValue) {
            stepOffsets.Add(new LabelledOffset {
                Text = $"{scopedSizeStep.MemberName}.Size",
                Offset = containerSize
            });
            if (SizeUtil.TryGetSize(scopedSizeAttr.SizeType, out var sizeTypeBytes)) {
              containerSize += sizeTypeBytes;
            } else {
              containerSize = null;
            }
          }

          var startBeforeChildren = containerSize;
          TryToGetStepOffsetsAndContainerSizeImpl_(
              scopedSizeStep.Children,
              stepOffsets,
              ref containerSize);

          if (scopedSizeAttr.Method == ScopedSizeType.ConstSize) {
            containerSize = startBeforeChildren != null
                ? startBeforeChildren.Value + (int) scopedSizeAttr.ConstSize
                : null;
          } else {
            containerSize = null;
          }
          break;
        }
        case MemberBinaryStep memberBinaryStep: {
          var valueMember = memberBinaryStep.Member as ISchemaValueMember;

          if (valueMember != null) {
            foreach (var exp in valueMember.Expectations) {
              var labelText = exp.Kind == FixedExpectationKind.MAGIC_STRING
                  ? $"Magic({schema.binary.text.CodegenFormatting.FormatStringLiteral(exp.MagicValue ?? "")})"
                  : "AssertBytes";
              stepOffsets.Add(new LabelledOffset {
                  Text = labelText,
                  Offset = containerSize
              });
              if (SizeUtil.TryGetFixedExpectationByteCount(exp, out var expBytes)) {
                containerSize += expBytes;
              } else {
                containerSize = null;
              }
            }
          }

          if (valueMember?.MemberType is IStringType {
                  LengthSourceType: StringLengthType.ImmediateValue,
                  ImmediateLengthType: var immediateStringLengthType,
              }) {
            stepOffsets.Add(new LabelledOffset {
                Text = $"{valueMember.Name}.Length",
                Offset = containerSize
            });
            if (SizeUtil.TryGetSize(immediateStringLengthType, out var strLenSize)) {
              containerSize += strLenSize;
            } else {
              containerSize = null;
            }
          }
          if (valueMember?.MemberType is ISequenceMemberType {
                  LengthSourceType: SequenceLengthType.ImmediateValue,
                  ImmediateLengthType: var immediateSequenceLengthType,
              }) {
            stepOffsets.Add(new LabelledOffset {
                Text = $"{valueMember.Name}.Length",
                Offset = containerSize
            });
            if (SizeUtil.TryGetSize(immediateSequenceLengthType, out var seqLenSize)) {
              containerSize += seqLenSize;
            } else {
              containerSize = null;
            }
          }

          stepOffsets.Add(new MemberOffset {
              Member = memberBinaryStep.Member,
              Offset = containerSize
          });

          if (valueMember != null) {
            if (valueMember.IsPosition) {
              // [RPosition] inspects br.Position without consuming bytes.
            } else if (valueMember.MemberType is ISequenceMemberType {
                           PointersToElements: { } pointersToElements,
                           LengthSourceType: SequenceLengthType.ConstLength,
                       } ptrSequenceType &&
                       SizeUtil.TryGetSize(
                           pointersToElements.PointerType,
                           out var ptrSize)) {
              if (valueMember.SectionName != null) {
                containerSize += (int) ptrSequenceType.ConstLength * ptrSize;
              } else if (pointersToElements.NullValue == null &&
                         !ptrSequenceType.ElementType.IsNullable &&
                         SizeUtil.TryGetSizeOfType(
                             ptrSequenceType.ElementType,
                             out var pointedElemSize)) {
                containerSize +=
                    (int) ptrSequenceType.ConstLength *
                    (ptrSize + pointedElemSize);
              } else {
                containerSize = null;
              }
            } else if (SizeUtil.TryGetSizeOfType(
                           valueMember.MemberType!,
                           out var memberSize)) {
              containerSize += memberSize;
            } else {
              containerSize = null;
            }
          } else {
            containerSize = null;
          }

          break;
        }
      }

      if (onlyFirstIsDeterminate &&
          step is not (PadStartBinaryStep or FixedExpectationBinaryStep)) {
        containerSize = null;
      }
    }
  }
}