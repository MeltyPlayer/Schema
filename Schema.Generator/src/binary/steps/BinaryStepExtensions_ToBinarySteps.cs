using System;
using System.Collections.Generic;
using System.Linq;

using schema.util.generators;

namespace schema.binary.steps;

public static partial class BinaryStepExtensions {
  public static EquatableArray<IBinaryStep> ToBinarySteps(
      this IBinarySchemaContainer container) {
    var steps = new List<IBinaryStep>();
    AddPushSectionScopeSteps_(container, steps);

    foreach (var exp in container.ContainerExpectations) {
      steps.Add(new FixedExpectationBinaryStep { Expectation = exp });
    }

    foreach (var member in container.Members) {
      foreach (var queueName in member.EmitQueuesBefore) {
        if (!string.IsNullOrWhiteSpace(queueName)) {
          steps.Add(new EmitQueueBinaryStep { QueueName = queueName });
        }
      }

      if (member is ISchemaProvideMember provideOnlyMember) {
        if (provideOnlyMember.Provides.Count > 0) {
          steps.Add(new ProvideBinaryStep {
              MemberName = provideOnlyMember.Name,
              Provides = provideOnlyMember.Provides,
              RequiresNullCheck = provideOnlyMember.ProvideRequiresNullCheck,
          });
        }
        continue;
      }

      if (member is ISchemaValueMember { IsSkipped: true } skippedMember) {
        if (skippedMember.Provides.Count > 0) {
          steps.Add(new ProvideBinaryStep {
              MemberName = skippedMember.Name,
              Provides = skippedMember.Provides,
              RequiresNullCheck = skippedMember.ProvideRequiresNullCheck,
          });
        }
        continue;
      }

      List<IBinaryStep> memberSteps = new();

      if (member is ISchemaValueMember { AlignStart: { } alignStart }) {
        memberSteps.Add(new AlignStartBinaryStep { Attribute = alignStart });
      }

      if (member is ISchemaValueMember { PadStart: > 0 and var padStart } padStartMember) {
        memberSteps.Add(new PadStartBinaryStep {
            Count = padStart,
            FillByte = padStartMember.PadStartFillByte,
        });
      }

      memberSteps.Add(new MemberBinaryStep { Member = member });

      if (member is ISchemaValueMember { PadEnd: > 0 and var padEnd } padEndMember) {
        memberSteps.Add(new PadEndBinaryStep {
            Count = padEnd,
            FillByte = padEndMember.PadEndFillByte,
        });
      }

      if (member is ISchemaValueMember { AlignEnd: { } memberAlignEnd }) {
        memberSteps.Add(new AlignEndBinaryStep { Attribute = memberAlignEnd });
      }

      if (member is ISchemaValueMember valueMember) {
        if (valueMember.ScopedSize is { } scopedSize) {
          memberSteps = [
              new ScopedSizeBinaryStep {
                  MemberName = valueMember.Name,
                  Attribute = scopedSize,
                  Children = memberSteps.ToEquatableArray(),
              }
          ];
        }

        if (valueMember.Offset is { } offset) {
          memberSteps = [
              new AtPositionBinarySteps {
                  Offset = offset,
                  ValidOffsetChildren = memberSteps.ToEquatableArray(),
                  InvalidValidOffsetChildren = new IBinaryStep[] {
                      new ClearMemberBinaryStep { Member = valueMember }
                  }.ToEquatableArray()
              }
          ];
        }

        if (valueMember.Endianness != null) {
          memberSteps = [
              new MemberEndiannessBinaryStep {
                  Endianness = valueMember.Endianness.Value,
                  Children = memberSteps.ToEquatableArray()
              }
          ];
        }

        if (valueMember.SectionName is { } sectionName &&
            valueMember.MemberType is not ISequenceMemberType {
                PointersToElements: not null
            }) {
          memberSteps = [
              new QueueBinaryStep {
                  Member = valueMember,
                  QueueName = sectionName,
                  Children = memberSteps.ToEquatableArray()
              }
          ];
        }

        if (valueMember.If is { } ifAttribute) {
          memberSteps = [
              new IfBinarySteps {
                  Attribute = ifAttribute,
                  Member = valueMember,
                  TrueChildren = memberSteps.ToEquatableArray(),
                  FalseChildren = new IBinaryStep[] {
                      new ClearMemberBinaryStep { Member = valueMember }
                  }.ToEquatableArray()
              }
          ];
        }

        if (valueMember.Provides.Count > 0) {
          memberSteps.Add(new ProvideBinaryStep {
              MemberName = valueMember.Name,
              Provides = valueMember.Provides,
              RequiresNullCheck = valueMember.ProvideRequiresNullCheck,
          });
        }
      }

      steps.AddRange(memberSteps);
    }

    AddEmitSectionSteps_(container, steps);

    if (container.PadEnd is > 0 and var containerPadEnd) {
      steps.Add(new PadEndBinaryStep {
          Count = containerPadEnd,
          FillByte = container.PadEndFillByte,
      });
    }

    if (container.AlignEnd != null) {
      steps.Add(new AlignEndBinaryStep { Attribute = container.AlignEnd.Value });
    }

    var containerEndianness = container.Endianness;
    if (containerEndianness != null) {
      steps = [
          new ContainerEndiannessBinaryStep {
              Endianness = containerEndianness.Value,
              Children = steps.ToEquatableArray()
          }
      ];
    }

    if (container.LocalPositions) {
      steps = [new PositionScopeBinaryStep { Children = steps.ToEquatableArray() }];
    }

    return steps.ToEquatableArray();
  }

  private static void AddPushSectionScopeSteps_(
      IBinarySchemaContainer container,
      List<IBinaryStep> steps) {
    var pushedNames = new HashSet<string>(StringComparer.Ordinal);
    foreach (var sectionName in container.EmitSections.Concat(
                 container.Members.SelectMany(m => m.EmitQueuesBefore))) {
      if (string.IsNullOrWhiteSpace(sectionName)) {
        continue;
      }

      if (pushedNames.Add(sectionName)) {
        steps.Add(new PushQueueScopeBinaryStep { QueueName = sectionName });
      }
    }
  }

  private static void AddEmitSectionSteps_(
      IBinarySchemaContainer container,
      List<IBinaryStep> steps) {
    var emittedNames = new HashSet<string>(StringComparer.Ordinal);
    foreach (var sectionName in container.EmitSections) {
      if (string.IsNullOrWhiteSpace(sectionName)) {
        continue;
      }

      if (emittedNames.Add(sectionName)) {
        steps.Add(new EmitQueueBinaryStep { QueueName = sectionName });
      }
    }
  }
}