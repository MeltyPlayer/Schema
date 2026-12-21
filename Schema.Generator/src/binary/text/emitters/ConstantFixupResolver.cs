using System;
using System.Collections.Generic;

using schema.binary.attributes;
using schema.binary.steps;

namespace schema.binary.text.emitters;

internal static class ConstantFixupResolver {
  public static IReadOnlyDictionary<string, long> ComputeConstantFixups(
      IBinarySchemaContainer container,
      IReadOnlyList<IBinaryStep> steps) {
    var result = new Dictionary<string, long>(StringComparer.Ordinal);
    if (steps.Count == 0) {
      return result;
    }

    var memberSpans = new Dictionary<string, (int SegmentId, long StartOffset, int? TrackedSize)>(
        StringComparer.Ordinal);
    var hasQueues = container.EmitQueues.Count > 0;
    var fixupCandidates = new List<(ISchemaValueMember Member, IIntegerMemberType IntType, int SegmentId, long StartOffset)>();

    var segmentId = 0;
    long offsetInSegment = 0;
    var hasRootStartOffset = container.HasBasePositionScope;

    bool TryScanMemberSpan(IReadOnlyList<IBinaryStep> innerSteps, out int fixedBytes) {
      fixedBytes = 0;
      foreach (var inner in innerSteps) {
        switch (inner) {
          case FixedExpectationBinaryStep expStep: {
            if (!SizeUtil.TryGetFixedExpectationByteCount(expStep.Expectation, out var expBytes)) {
              return false;
            }
            fixedBytes += expBytes;
            break;
          }
          case ValidateMemberBinaryStep valStep: {
            if (!TryScanMemberSpan(valStep.Children, out var subBytes)) {
              return false;
            }
            fixedBytes += subBytes;
            break;
          }
          case MemberBinaryStep mStep: {
            if (mStep.Member is not ISchemaValueMember vm ||
                vm.IsSkipped ||
                vm.IsPosition ||
                !SizeUtil.TryGetSizeOfType(vm.MemberType, out var mSize) ||
                mSize < 0) {
              return false;
            }
            fixedBytes += mSize;
            break;
          }
          case MemberEndiannessBinaryStep endStep: {
            if (!TryScanMemberSpan(endStep.Children, out var subBytes)) {
              return false;
            }
            fixedBytes += subBytes;
            break;
          }
          default: {
            return false;
          }
        }
      }
      return true;
    }

    void CollectCandidatesOnly(IReadOnlyList<IBinaryStep> innerSteps) {
      foreach (var inner in innerSteps) {
        switch (inner) {
          case QueueBinaryStep or PushQueueScopeBinaryStep or EmitQueueBinaryStep:
            hasQueues = true;
            if (inner is IGroupBinaryStep qg) {
              CollectCandidatesOnly(qg.Children);
            }
            break;
          case IfBinarySteps ifs:
            CollectCandidatesOnly(ifs.TrueChildren);
            CollectCandidatesOnly(ifs.FalseChildren);
            break;
          case AtPositionBinarySteps ats:
            CollectCandidatesOnly(ats.ValidOffsetChildren);
            CollectCandidatesOnly(ats.InvalidValidOffsetChildren);
            break;
          case IGroupBinaryStep g:
            CollectCandidatesOnly(g.Children);
            break;
          case MemberBinaryStep { Member: ISchemaValueMember vm }: {
            var mt = vm.MemberType is IGenericMemberType gen ? gen.ConstraintType : vm.MemberType;
            if (mt is IIntegerMemberType intType &&
                intType.AccessChainToSizeOf is { ParentScopeHops: 0 }) {
              fixupCandidates.Add((vm, intType, -1, 0));
            }
            break;
          }
        }
      }
    }

    void ScanTop(IReadOnlyList<IBinaryStep> list, bool allowScopeFold) {
      foreach (var step in list) {
        switch (step) {
          case MemberTrackingBinaryStep trackingStep: {
            var startSeg = segmentId;
            var startOff = offsetInSegment;
            var candidateBefore = fixupCandidates.Count;

            void ScanTrackedChildren(IReadOnlyList<IBinaryStep> children) {
              foreach (var c in children) {
                switch (c) {
                  case ValidateMemberBinaryStep valStep:
                    ScanTrackedChildren(valStep.Children);
                    break;
                  case MemberEndiannessBinaryStep endStep:
                    ScanTrackedChildren(endStep.Children);
                    break;
                  case FixedExpectationBinaryStep expStep:
                    if (SizeUtil.TryGetFixedExpectationByteCount(expStep.Expectation, out var eb)) {
                      offsetInSegment += eb;
                    } else {
                      segmentId++;
                      offsetInSegment = 0;
                    }
                    break;
                  case MemberBinaryStep { Member: ISchemaValueMember vm }: {
                    var mt = vm.MemberType is IGenericMemberType gen ? gen.ConstraintType : vm.MemberType;
                    if (mt is IIntegerMemberType intType &&
                        (intType.AccessChainToSizeOf != null ||
                         intType.PointerToAttribute != null ||
                         intType.SizeOfBasePositionScope)) {
                      fixupCandidates.Add((vm, intType, startSeg, startOff));
                    }
                    if (!vm.IsSkipped &&
                        !vm.IsPosition &&
                        SizeUtil.TryGetSizeOfType(vm.MemberType, out var mSize) &&
                        mSize >= 0) {
                      offsetInSegment += mSize;
                    } else if (!vm.IsSkipped && !vm.IsPosition) {
                      segmentId++;
                      offsetInSegment = 0;
                    }
                    break;
                  }
                  default:
                    CollectCandidatesOnly([c]);
                    segmentId++;
                    offsetInSegment = 0;
                    break;
                }
              }
            }

            ScanTrackedChildren(trackingStep.Children);
            int? fixedTrackedSize = segmentId == startSeg
                ? checked((int) (offsetInSegment - startOff))
                : null;
            memberSpans[trackingStep.MemberName] = (startSeg, startOff, fixedTrackedSize);
            _ = candidateBefore;
            break;
          }
          case ValidateMemberBinaryStep valStep: {
            ScanTop(valStep.Children, allowScopeFold);
            break;
          }
          case MemberEndiannessBinaryStep endStep: {
            ScanTop(endStep.Children, allowScopeFold);
            break;
          }
          case ContainerEndiannessBinaryStep containerEndStep: {
            if (containerEndStep.Endianness.Kind == EndiannessBindingKind.BOM) {
              offsetInSegment += 2;
            }
            ScanTop(containerEndStep.Children, allowScopeFold);
            break;
          }
          case PositionScopeBinaryStep posScopeStep: {
            ScanTop(posScopeStep.Children, allowScopeFold);
            break;
          }
          case MemberBinaryStep { Member: ISchemaValueMember vm }: {
            var startSeg = segmentId;
            var startOff = offsetInSegment;
            var mt = vm.MemberType is IGenericMemberType gen ? gen.ConstraintType : vm.MemberType;
            if (mt is IIntegerMemberType intType &&
                (intType.AccessChainToSizeOf != null ||
                 intType.PointerToAttribute != null ||
                 intType.SizeOfBasePositionScope)) {
              fixupCandidates.Add((vm, intType, startSeg, startOff));
            }
            int? fixedSize = null;
            if (!vm.IsSkipped &&
                !vm.IsPosition &&
                SizeUtil.TryGetSizeOfType(vm.MemberType, out var mSize) &&
                mSize >= 0) {
              offsetInSegment += mSize;
              fixedSize = mSize;
            } else if (!vm.IsSkipped && !vm.IsPosition) {
              segmentId++;
              offsetInSegment = 0;
            }
            memberSpans[vm.Name] = (startSeg, startOff, fixedSize);
            break;
          }
          case PadStartBinaryStep padStart: {
            offsetInSegment += padStart.Count;
            break;
          }
          case PadEndBinaryStep padEnd: {
            offsetInSegment += padEnd.Count;
            break;
          }
          case FixedExpectationBinaryStep expStep: {
            if (SizeUtil.TryGetFixedExpectationByteCount(expStep.Expectation, out var eb)) {
              offsetInSegment += eb;
            } else {
              segmentId++;
              offsetInSegment = 0;
            }
            break;
          }
          case WriteSequenceImmediateLengthBinaryStep seqLenStep: {
            if (SizeUtil.TryGetSize(seqLenStep.SequenceMemberType.ImmediateLengthType, out var sb)) {
              offsetInSegment += sb;
            } else {
              segmentId++;
              offsetInSegment = 0;
            }
            break;
          }
          case QueueBinaryStep or PushQueueScopeBinaryStep or EmitQueueBinaryStep: {
            hasQueues = true;
            if (step is IGroupBinaryStep qg) {
              CollectCandidatesOnly(qg.Children);
            }
            segmentId++;
            offsetInSegment = 0;
            break;
          }
          case AlignStartBinaryStep alignStart: {
            if (hasRootStartOffset &&
                !hasQueues &&
                segmentId == 0 &&
                alignStart.Attribute.Method == AlignSourceType.Const &&
                alignStart.Attribute.ConstAlign > 0) {
              var a = alignStart.Attribute.ConstAlign;
              var rem = offsetInSegment % a;
              if (rem != 0) {
                offsetInSegment += a - rem;
              }
            } else {
              segmentId++;
              offsetInSegment = 0;
            }
            break;
          }
          case AlignEndBinaryStep alignEnd: {
            if (hasRootStartOffset &&
                !hasQueues &&
                segmentId == 0 &&
                alignEnd.Attribute.Method == AlignSourceType.Const &&
                alignEnd.Attribute.ConstAlign > 0) {
              var a = alignEnd.Attribute.ConstAlign;
              var rem = offsetInSegment % a;
              if (rem != 0) {
                offsetInSegment += a - rem;
              }
            } else {
              segmentId++;
              offsetInSegment = 0;
            }
            break;
          }
          case IfBinarySteps ifs: {
            CollectCandidatesOnly(ifs.TrueChildren);
            CollectCandidatesOnly(ifs.FalseChildren);
            segmentId++;
            offsetInSegment = 0;
            break;
          }
          case AtPositionBinarySteps ats: {
            CollectCandidatesOnly(ats.ValidOffsetChildren);
            CollectCandidatesOnly(ats.InvalidValidOffsetChildren);
            segmentId++;
            offsetInSegment = 0;
            break;
          }
          case ClearMemberBinaryStep or CapturePositionBinaryStep
              or UnionTagSyncBinaryStep or AssignParentBinaryStep
              or ProvideBinaryStep: {
            break;
          }
          default: {
            if (step is IGroupBinaryStep g) {
              CollectCandidatesOnly(g.Children);
            }
            segmentId++;
            offsetInSegment = 0;
            break;
          }
        }
      }
    }

    ScanTop(steps, true);
    var totalFixedContainerSize = !hasQueues && segmentId == 0 ? offsetInSegment : (long?) null;

    foreach (var (vm, intType, ptrSeg, ptrOff) in fixupCandidates) {
      var writeIntType = (intType.UseAltFormat
          ? intType.AltFormat.AsPrimitiveType()
          : intType.PrimitiveType).AsIntegerType();
      if (intType.Checksum != null) {
        continue;
      }

      if (intType.AccessChainToSizeOf is {
              ParentScopeHops: 0,
              Path: var sizePath
          } &&
          sizePath.IndexOf('.') < 0 &&
          memberSpans.TryGetValue(sizePath, out var targetSpan) &&
          targetSpan.TrackedSize is { } targetFixedSize) {
        var bpu = intType.SizeOfMemberBytesPerUnit;
        if (bpu > 0) {
          long rawVal = (long) targetFixedSize + intType.SizeOfMemberIncludedHeaderBytes;
          if (rawVal % bpu == 0) {
            var finalVal = rawVal / bpu;
            if (FitsInIntegerType(writeIntType, finalVal)) {
              result[vm.Name] = finalVal;
            }
          }
        }
      } else if (intType.PointerToAttribute is { } ptrAttr &&
                 ptrAttr.AccessChainToOtherMember is {
                     ParentScopeHops: 0,
                     Path: var targetPath
                 } &&
                 targetPath.IndexOf('.') < 0 &&
                 memberSpans.TryGetValue(targetPath, out var targetPos)) {
        long? relBaseDiff = null;
        if (ptrAttr.SelfRelative &&
            ptrSeg >= 0 &&
            targetPos.SegmentId == ptrSeg) {
          relBaseDiff = targetPos.StartOffset - ptrOff;
        } else if (ptrAttr.AccessChainToBaseMember is {
                       ParentScopeHops: 0,
                       Path: var basePath
                   } &&
                   basePath.IndexOf('.') < 0 &&
                   memberSpans.TryGetValue(basePath, out var basePos) &&
                   targetPos.SegmentId == basePos.SegmentId) {
          relBaseDiff = targetPos.StartOffset - basePos.StartOffset;
        } else if (container.HasBasePositionScope &&
                   !hasQueues &&
                   ptrAttr.AccessChainToBaseMember == null &&
                   ptrAttr.BaseQueue == null &&
                   targetPos.SegmentId == 0) {
          relBaseDiff = targetPos.StartOffset;
        }

        if (relBaseDiff is { } rawDiff) {
          var bpu = ptrAttr.BytesPerUnit;
          if (bpu > 0) {
            var adjusted = rawDiff - ptrAttr.OffsetBias + ptrAttr.PointerOrigin;
            if (adjusted % bpu == 0) {
              var finalVal = adjusted / bpu;
              if (FitsInIntegerType(writeIntType, finalVal)) {
                result[vm.Name] = finalVal;
              }
            }
          }
        }
      } else if (intType.SizeOfBasePositionScope &&
                 container.HasBasePositionScope &&
                 !hasQueues &&
                 totalFixedContainerSize is { } baseScopeSize) {
        var bpu = intType.SizeOfBasePositionScopeBytesPerUnit;
        if (bpu > 0) {
          long rawVal = baseScopeSize + intType.SizeOfBasePositionScopeIncludedHeaderBytes;
          if (rawVal % bpu == 0) {
            var finalVal = rawVal / bpu;
            if (FitsInIntegerType(writeIntType, finalVal)) {
              result[vm.Name] = finalVal;
            }
          }
        }
      }
    }

    return result;
  }

  public static bool FitsInIntegerType(IntegerType type, long value)
    => type switch {
        IntegerType.Byte   => value is >= byte.MinValue and <= byte.MaxValue,
        IntegerType.SByte  => value is >= sbyte.MinValue and <= sbyte.MaxValue,
        IntegerType.Int16  => value is >= short.MinValue and <= short.MaxValue,
        IntegerType.UInt16 => value is >= ushort.MinValue and <= ushort.MaxValue,
        IntegerType.Int24  => value is >= -8388608 and <= 8388607,
        IntegerType.UInt24 => value is >= 0 and <= 16777215,
        IntegerType.Int32  => value is >= int.MinValue and <= int.MaxValue,
        IntegerType.UInt32 => value is >= uint.MinValue and <= uint.MaxValue,
        IntegerType.Int64  => true,
        IntegerType.UInt64 => value >= 0,
        _                  => false,
    };

  public static string FormatConstantWriteCall(
      IntegerType type,
      long value,
      string writerName) {
    var label = SchemaGeneratorUtil.GetIntLabel(type);
    var arg = type switch {
        IntegerType.Byte   => $"(byte) {value}",
        IntegerType.SByte  => $"(sbyte) {value}",
        IntegerType.Int16  => $"(short) {value}",
        IntegerType.UInt16 => $"(ushort) {value}",
        IntegerType.Int24  => $"{value}",
        IntegerType.UInt24 => $"{value}u",
        IntegerType.Int32  => $"{value}",
        IntegerType.UInt32 => $"{value}u",
        IntegerType.Int64  => $"{value}L",
        IntegerType.UInt64 => $"{value}UL",
        _                  => $"{value}",
    };
    return $"{writerName}.Write{label}({arg})";
  }
}
