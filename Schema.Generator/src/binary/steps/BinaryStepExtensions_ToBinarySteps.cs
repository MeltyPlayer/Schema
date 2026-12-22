using System;
using System.Collections.Generic;
using System.Linq;

using schema.binary.attributes;
using schema.util.generators;

namespace schema.binary.steps;

public static partial class BinaryStepExtensions {
  public static EquatableArray<IBinaryStep> ToBinarySteps(
      this IBinarySchemaContainer container) {
    var steps = new List<IBinaryStep>();

    foreach (var member in container.Members) {
      if (member is ISchemaValueMember {
              IsSkipped: false,
              MemberType: IUnionMemberType { IsTagIgnored: false } unionType
          } unionMember) {
        steps.Add(new UnionTagSyncBinaryStep {
            Member = unionMember,
            UnionMemberType = unionType,
        });
      }
    }

    AddPushDeferredScopeSteps_(container, steps);

    var containerEndianness = container.Endianness;
    int? endiannessSplitStepIdx = null;
    foreach (var exp in container.ContainerExpectations) {
      steps.Add(new FixedExpectationBinaryStep { Expectation = exp });
    }

    var allowSkippedProvideSteps =
        container.ReadNewModel is not { UsesReadNewConstruction: true };

    foreach (var member in container.Members) {
      foreach (var emitDef in member.EmitDeferredBefore) {
        if (!emitDef.DeferredKey.IsEmpty) {
          steps.Add(new EmitDeferredBinaryStep {
              DeferredKey = emitDef.DeferredKey,
              Align = emitDef.Align,
          });
        }
      }

      if (member is ISchemaProvideMember provideOnlyMember) {
        if (allowSkippedProvideSteps && provideOnlyMember.Provides.Count > 0) {
          steps.Add(new ProvideBinaryStep {
              MemberName = provideOnlyMember.Name,
              Provides = provideOnlyMember.Provides,
              RequiresNullCheck = provideOnlyMember.ProvideRequiresNullCheck,
          });
        }
        continue;
      }

      if (member is ISchemaValueMember { IsChunkMember: true }) {
        continue;
      }

      if (member is ISchemaValueMember { IsSkipped: true } skippedMember) {
        if (allowSkippedProvideSteps && skippedMember.Provides.Count > 0) {
          steps.Add(new ProvideBinaryStep {
              MemberName = skippedMember.Name,
              Provides = skippedMember.Provides,
              RequiresNullCheck = skippedMember.ProvideRequiresNullCheck,
          });
        }
        continue;
      }

      List<IBinaryStep> memberSteps = new();

      if (member is ISchemaValueMember valueMember) {
        var resolvedMemberType = valueMember.MemberType is IGenericMemberType gen
            ? gen.ConstraintType
            : valueMember.MemberType;
        var isPointersToElements =
            resolvedMemberType is ISequenceMemberType { PointersToElements: not null };
        var hasSectionWrapper =
            !valueMember.DeferredKey.IsEmpty && !isPointersToElements;
        var wrapInlineShared =
            valueMember.IsShared && !hasSectionWrapper && !isPointersToElements;
        var wrapSectionShared = valueMember.IsShared && hasSectionWrapper;
        var isInBandNullIf =
            resolvedMemberType is IPrimitiveMemberType { NullIf: not null };
        var hasConditionalRead =
            valueMember.If != null ||
            valueMember.IsNotEof ||
            valueMember.MinRemainingBytes != null;
        var shouldSkipWhenNull =
            valueMember.MemberType.IsNullable &&
            !isInBandNullIf &&
            (resolvedMemberType is not IContainerMemberType ||
             wrapInlineShared ||
             valueMember.MarkLabels.Count > 0) &&
            !hasConditionalRead &&
            valueMember.DeferredKey.IsEmpty;
        var guardExpectationsForNullableContainer =
            resolvedMemberType is IContainerMemberType &&
            valueMember.MemberType.IsNullable &&
            !shouldSkipWhenNull;

        var innerMemberSteps = new List<IBinaryStep>();
        if (valueMember.Expectations.Count > 0) {
          var expSteps = new List<IBinaryStep>(valueMember.Expectations.Count);
          foreach (var exp in valueMember.Expectations) {
            expSteps.Add(new FixedExpectationBinaryStep { Expectation = exp });
          }

          if (guardExpectationsForNullableContainer) {
            innerMemberSteps.Add(new NullableGuardBinaryStep {
                MemberName = valueMember.Name,
                EmitEmptyTrackInElse = false,
                Children = expSteps.ToEquatableArray(),
            });
          } else {
            innerMemberSteps.AddRange(expSteps);
          }
        }

        if (valueMember.CaptureReadPosition) {
          innerMemberSteps.Add(
              new CapturePositionBinaryStep {
                  MemberName = valueMember.Name,
                  IsSequence = resolvedMemberType is ISequenceMemberType,
              });
        }

        var hasSequenceImmediateLength =
            resolvedMemberType is ISequenceMemberType {
                LengthSourceType: SequenceCountType.ImmediateValue
            };
        if (hasSequenceImmediateLength && valueMember.Expectations.Count > 0) {
          innerMemberSteps.Add(new WriteSequenceImmediateLengthBinaryStep {
              Member = valueMember,
              SequenceMemberType = (ISequenceMemberType) resolvedMemberType!,
          });
        }

        innerMemberSteps.Add(new MemberBinaryStep { Member = valueMember });

        var wrappedCore = new List<IBinaryStep>();
        var usesInlineNullConditionalWrite =
            valueMember.MemberType.IsNullable &&
            !isInBandNullIf &&
            !wrapInlineShared &&
            !hasConditionalRead &&
            valueMember.DeferredKey.IsEmpty &&
            valueMember.MarkLabels.Count == 0;
        if (!valueMember.IsPosition &&
            resolvedMemberType is IContainerMemberType {
                IsChild: true,
                IsStruct: false
            } &&
            !usesInlineNullConditionalWrite &&
            valueMember.Expectations.Count == 0) {
          wrappedCore.Add(
              new AssignParentBinaryStep { MemberName = valueMember.Name });
        }

        if (hasSequenceImmediateLength && valueMember.Expectations.Count == 0) {
          wrappedCore.Add(new WriteSequenceImmediateLengthBinaryStep {
              Member = valueMember,
              SequenceMemberType = (ISequenceMemberType) resolvedMemberType!,
          });
        }

        wrappedCore.Add(new MemberTrackingBinaryStep {
            MemberName = valueMember.Name,
            Children = innerMemberSteps.ToEquatableArray(),
        });

        if (wrapInlineShared || wrapSectionShared) {
          wrappedCore = [
              new SharedMemberBeginEndBinaryStep {
                  Member = valueMember,
                  Children = wrappedCore.ToEquatableArray(),
              }
          ];
        }

        if (wrapInlineShared) {
          wrappedCore = [
              new SharedMemberBinaryStep {
                  Member = valueMember,
                  Children = wrappedCore.ToEquatableArray(),
              }
          ];
        }

        if (shouldSkipWhenNull && valueMember.MarkLabels.Count > 0) {
          var labelInsertIdx = 0;
          foreach (var labelKey in valueMember.MarkLabels) {
            if (!labelKey.IsEmpty) {
              wrappedCore.Insert(
                  labelInsertIdx++,
                  new MarkLabelBinaryStep { LabelKey = labelKey });
            }
          }
        }

        if (shouldSkipWhenNull) {
          wrappedCore = [
              new NullableGuardBinaryStep {
                  MemberName = valueMember.Name,
                  EmitEmptyTrackInElse = valueMember.Expectations.Count > 0,
                  Children = wrappedCore.ToEquatableArray(),
              }
          ];
        }

        memberSteps.AddRange(wrappedCore);
      } else {
        if (member is ISchemaMethodMember { IsWriteLogic: true, MarkLabels.Count: > 0 }) {
          foreach (var labelKey in member.MarkLabels) {
            if (!labelKey.IsEmpty) {
              memberSteps.Add(new MarkLabelBinaryStep { LabelKey = labelKey });
            }
          }
        }
        memberSteps.Add(new MemberBinaryStep { Member = member });
      }

      if (member is ISchemaValueMember outerValueMember) {
        if (outerValueMember.ValidateRange != null ||
            outerValueMember.AssertMethods.Count > 0) {
          memberSteps = [
              new ValidateMemberBinaryStep {
                  Member = outerValueMember,
                  Children = memberSteps.ToEquatableArray(),
              }
          ];
        }

        if (outerValueMember.Transform is { IsValid: true } memberTransform) {
          memberSteps = [
              new TransformBinaryStep {
                  Transform = memberTransform,
                  Children = memberSteps.ToEquatableArray(),
              }
          ];
        }

        if (outerValueMember.ScopedSize is { } scopedSize) {
          memberSteps = [
              new ScopedSizeBinaryStep {
                  MemberName = outerValueMember.Name,
                  Attribute = scopedSize,
                  Children = memberSteps.ToEquatableArray(),
              }
          ];
        }

        if (outerValueMember.AlignStart is { } alignStart) {
          memberSteps.Insert(0, new AlignStartBinaryStep { Attribute = alignStart });
        }

        if (outerValueMember.SkipToPosition is { } skipToPosition) {
          memberSteps.Insert(
              outerValueMember.AlignStart != null ? 1 : 0,
              new SkipToPositionBinaryStep {
                  ConstBytePosition = skipToPosition.ConstBytePosition,
                  DynamicBytePositionChain = skipToPosition.DynamicBytePositionChain,
                  DynamicBytePositionRawName = skipToPosition.DynamicBytePositionRawName,
                  DynamicBytePositionIsUInt64 = skipToPosition.DynamicBytePositionIsUInt64,
                  FillByte = skipToPosition.FillByte,
                  MemberName = outerValueMember.Name,
              });
        } else if (outerValueMember.PadStart is > 0 and var padStart) {
          var padStartStep = new PadStartBinaryStep {
              Count = padStart,
              FillByte = outerValueMember.PadStartFillByte,
          };
          memberSteps.Insert(outerValueMember.AlignStart != null ? 1 : 0, padStartStep);
        }

        if (outerValueMember.FixedSize is { } memberFixedSize) {
          var captureIdx =
              (outerValueMember.AlignStart != null ? 1 : 0) +
              (outerValueMember.SkipToPosition != null || outerValueMember.PadStart is > 0 ? 1 : 0);
          memberSteps.Insert(
              captureIdx,
              new CaptureMemberStartBinaryStep { MemberName = outerValueMember.Name });
          memberSteps.Add(new FixedSizeBinaryStep {
              ConstSizeBytes = memberFixedSize.ConstSizeBytes,
              DynamicSizeChain = memberFixedSize.DynamicSizeChain,
              DynamicSizeRawName = memberFixedSize.DynamicSizeRawName,
              DynamicSizeIsUInt64 = memberFixedSize.DynamicSizeIsUInt64,
              FillByte = memberFixedSize.FillByte,
              AlignEnd = memberFixedSize.AlignEnd,
              MemberName = outerValueMember.Name,
          });
        }

        var skipInlineLabelInsert =
            outerValueMember.MemberType.IsNullable &&
            outerValueMember.MemberType is not IPrimitiveMemberType { NullIf: not null } &&
            outerValueMember.If == null &&
            !outerValueMember.IsNotEof &&
            outerValueMember.MinRemainingBytes == null &&
            outerValueMember.DeferredKey.IsEmpty;
        if (!skipInlineLabelInsert && outerValueMember.MarkLabels.Count > 0) {
          var labelIdx =
              (outerValueMember.AlignStart != null ? 1 : 0) +
              (outerValueMember.SkipToPosition != null || outerValueMember.PadStart is > 0 ? 1 : 0) +
              (outerValueMember.FixedSize != null ? 1 : 0);
          foreach (var labelKey in outerValueMember.MarkLabels) {
            if (!labelKey.IsEmpty) {
              memberSteps.Insert(
                  labelIdx++,
                  new MarkLabelBinaryStep { LabelKey = labelKey });
            }
          }
        }

        if (outerValueMember.PadEnd is > 0 and var padEnd) {
          memberSteps.Add(new PadEndBinaryStep {
              Count = padEnd,
              FillByte = outerValueMember.PadEndFillByte,
          });
        }

        if (outerValueMember.AlignEnd is { } memberAlignEnd) {
          memberSteps.Add(new AlignEndBinaryStep { Attribute = memberAlignEnd });
        }

        if (outerValueMember.Offset is { } offset) {
          memberSteps = [
              new AtPositionBinarySteps {
                  Offset = offset,
                  ValidOffsetChildren = memberSteps.ToEquatableArray(),
                  InvalidValidOffsetChildren = new IBinaryStep[] {
                      new ClearMemberBinaryStep { Member = outerValueMember }
                  }.ToEquatableArray()
              }
          ];
        }

        if (member is ISchemaValueMember { Endianness: { } memberEndianness }) {
          memberSteps = [
              new MemberEndiannessBinaryStep {
                  Endianness = memberEndianness,
                  Children = memberSteps.ToEquatableArray()
              }
          ];
        }

        if (!outerValueMember.DeferredKey.IsEmpty &&
            outerValueMember.MemberType is not ISequenceMemberType {
                PointersToElements: not null
            }) {
          memberSteps = [
              new DeferredBinaryStep {
                  Member = outerValueMember,
                  DeferredKey = outerValueMember.DeferredKey,
                  Children = memberSteps.ToEquatableArray()
              }
          ];

          if (outerValueMember.IsShared) {
            memberSteps = [
                new SharedMemberBinaryStep {
                    Member = outerValueMember,
                    Children = memberSteps.ToEquatableArray(),
                }
            ];
          }

          if (outerValueMember.MemberType.IsNullable &&
              outerValueMember.MemberType is not IPrimitiveMemberType { NullIf: not null } &&
              outerValueMember.If == null &&
              !outerValueMember.IsNotEof &&
              outerValueMember.MinRemainingBytes == null) {
            memberSteps = [
                new NullableGuardBinaryStep {
                    MemberName = outerValueMember.Name,
                    EmitEmptyTrackInElse = false,
                    Children = memberSteps.ToEquatableArray(),
                }
            ];
          }
        }

        if (outerValueMember.If is { } ifAttribute) {
          memberSteps = [
              new IfBinarySteps {
                  Attribute = ifAttribute,
                  Member = outerValueMember,
                  TrueChildren = memberSteps.ToEquatableArray(),
                  FalseChildren = new IBinaryStep[] {
                      new ClearMemberBinaryStep { Member = outerValueMember }
                  }.ToEquatableArray()
              }
          ];
        } else if (outerValueMember.IsNotEof ||
                   outerValueMember.MinRemainingBytes != null) {
          memberSteps = [
              new IfBinarySteps {
                  Attribute = null,
                  IsNotEof = outerValueMember.IsNotEof,
                  MinRemainingBytes = outerValueMember.MinRemainingBytes,
                  Member = outerValueMember,
                  TrueChildren = memberSteps.ToEquatableArray(),
                  FalseChildren = new IBinaryStep[] {
                      new ClearMemberBinaryStep { Member = outerValueMember }
                  }.ToEquatableArray()
              }
          ];
        }

        if (outerValueMember.Provides.Count > 0) {
          memberSteps.Add(new ProvideBinaryStep {
              MemberName = outerValueMember.Name,
              Provides = outerValueMember.Provides,
              RequiresNullCheck = outerValueMember.ProvideRequiresNullCheck,
          });
        }
      }

      steps.AddRange(memberSteps);

      if (containerEndianness is {
              Kind: EndiannessBindingKind.DYNAMIC_MEMBER,
              DynamicMemberIsSelfSerialized: true,
              DynamicSelfMemberName: { } splitMemberName
          } &&
          member.Name == splitMemberName) {
        endiannessSplitStepIdx = steps.Count;
      }
    }

    if (container.Chunks is { } chunks) {
      steps.Add(new ChunksBinaryStep { Chunks = chunks });
    }

    AddEmitDeferredSteps_(container, steps);

    if (container.PadEnd is > 0 and var containerPadEnd) {
      steps.Add(new PadEndBinaryStep {
          Count = containerPadEnd,
          FillByte = container.PadEndFillByte,
      });
    }

    if (container.AlignEnd != null) {
      steps.Add(new AlignEndBinaryStep { Attribute = container.AlignEnd.Value });
    }

    if (container.FixedSize is { } fixedSize) {
      steps.Add(new FixedSizeBinaryStep {
          ConstSizeBytes = fixedSize.ConstSizeBytes,
          DynamicSizeChain = fixedSize.DynamicSizeChain,
          DynamicSizeRawName = fixedSize.DynamicSizeRawName,
          DynamicSizeIsUInt64 = fixedSize.DynamicSizeIsUInt64,
          FillByte = fixedSize.FillByte,
          AlignEnd = fixedSize.AlignEnd,
      });
    }

    var needsContainerStart =
        container.FixedSize != null ||
        container.Members.Any(
            m => m is ISchemaValueMember { IsSkipped: false, SkipToPosition: not null });
    if (needsContainerStart) {
      steps.Insert(0, new CaptureContainerStartBinaryStep());
      if (endiannessSplitStepIdx != null) {
        endiannessSplitStepIdx++;
      }
    }

    if (containerEndianness != null) {
      if (endiannessSplitStepIdx is { } splitIdx && splitIdx < steps.Count) {
        var prefixSteps = steps.Take(splitIdx).ToList();
        prefixSteps.Add(new ContainerEndiannessBinaryStep {
            Endianness = containerEndianness,
            Children = steps.Skip(splitIdx).ToEquatableArray()
        });
        steps = prefixSteps;
      } else {
        steps = [
            new ContainerEndiannessBinaryStep {
                Endianness = containerEndianness,
                Children = steps.ToEquatableArray()
            }
        ];
      }
    }

    if (container.HasBasePositionScope) {
      steps = [new PositionScopeBinaryStep { Children = steps.ToEquatableArray() }];
    }

    if (container.Transform is { IsValid: true } containerTransform) {
      steps = [
          new TransformBinaryStep {
              Transform = containerTransform,
              Children = steps.ToEquatableArray(),
          }
      ];
    }

    return steps.ToEquatableArray();
  }

  private static void AddPushDeferredScopeSteps_(
      IBinarySchemaContainer container,
      List<IBinaryStep> steps) {
    var pushedKeys = new HashSet<string>(StringComparer.Ordinal);
    foreach (var emitDef in container.EmitDeferred.Concat(
                 container.Members.SelectMany(m => m.EmitDeferredBefore))) {
      var deferredKey = emitDef.DeferredKey;
      if (deferredKey.IsEmpty) {
        continue;
      }

      if (pushedKeys.Add(deferredKey.CanonicalKey)) {
        steps.Add(new PushDeferredScopeBinaryStep { DeferredKey = deferredKey });
      }
    }
  }

  private static void AddEmitDeferredSteps_(
      IBinarySchemaContainer container,
      List<IBinaryStep> steps) {
    var emittedKeys = new HashSet<string>(StringComparer.Ordinal);
    foreach (var emitDef in container.EmitDeferred) {
      var deferredKey = emitDef.DeferredKey;
      if (deferredKey.IsEmpty) {
        continue;
      }

      if (emittedKeys.Add(deferredKey.CanonicalKey)) {
        steps.Add(new EmitDeferredBinaryStep {
            DeferredKey = deferredKey,
            Align = emitDef.Align,
        });
      }
    }
  }
}