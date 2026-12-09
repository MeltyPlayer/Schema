using System.Collections.Generic;

using schema.util.generators;

namespace schema.binary.steps;

public static partial class BinaryStepExtensions {
  public static EquatableArray<IBinaryStep> ToBinarySteps(
      this IBinarySchemaContainer container) {
    var steps = new List<IBinaryStep>();
    foreach (var member in container.Members) {
      if (member is ISchemaValueMember { IsSkipped: true }) {
        continue;
      }

      List<IBinaryStep> memberSteps = new();

      if (member is ISchemaValueMember { AlignStart: { } alignStart }) {
        memberSteps.Add(new AlignStartBinaryStep { Attribute = alignStart });
      }

      if (member is ISchemaValueMember { SkipBytes: > 0 and var skipBytes }) {
        memberSteps.Add(new SkipBytesBinaryStep { Count = skipBytes });
      }

      memberSteps.Add(new MemberBinaryStep { Member = member });

      if (member is ISchemaValueMember valueMember) {
        if (valueMember.SubreadSize is { } subreadSize) {
          memberSteps = [
              new SubreadSizeBinaryStep {
                  MemberName = valueMember.Name,
                  Attribute = subreadSize,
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

        if (valueMember.IfBoolean is { } ifBoolean) {
          memberSteps = [
              new IfBooleanBinarySteps {
                  Attribute = ifBoolean,
                  Member = valueMember,
                  TrueChildren = memberSteps.ToEquatableArray(),
                  FalseChildren = new IBinaryStep[] {
                      new ClearMemberBinaryStep { Member = valueMember }
                  }.ToEquatableArray()
              }
          ];
        }
      }

      steps.AddRange(memberSteps);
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
      steps = [new LocalSpaceBinaryStep { Children = steps.ToEquatableArray() }];
    }

    if (container.AlignEnd != null) {
      steps.Add(new AlignEndBinaryStep { Attribute = container.AlignEnd.Value });
    }

    return steps.ToEquatableArray();
  }
}