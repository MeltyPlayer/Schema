using System.Linq;

using schema.binary.attributes;


namespace schema.binary.dependencies;

public static class DependencyExtensions {
  public static bool DependsOnSequenceImports(
      this IBinarySchemaContainer container)
    => container
       .Members
       .OfType<ISchemaValueMember>()
       .Any(member =>
                member.MemberType is ISequenceMemberType {
                    LengthSourceType: not (SequenceLengthType.UntilEndOfStream
                        or SequenceLengthType.UntilSentinel),
                    IsLengthConst: false,
                } ||
                member.MemberType is ISequenceMemberType {
                    SequenceType: SequenceType.IMMUTABLE_ARRAY,
                    LengthSourceType: SequenceLengthType.UntilEndOfStream,
                } immUntilEof &&
                SizeUtil.TryGetSizeOfType(immUntilEof.ElementType, out _));

  public static bool DependsOnSchemaAttributes(
      this IBinarySchemaContainer container)
    => container.ContainerExpectations.Any(
           e => e is {
               Kind: FixedExpectationKind.MAGIC_STRING,
               MagicEncoding: not StringEncodingType.Ascii,
           }) ||
       container
       .Members
       .OfType<ISchemaValueMember>()
       .Any(member =>
                member.Expectations.Any(
                    e => e is {
                        Kind: FixedExpectationKind.MAGIC_STRING,
                        MagicEncoding: not StringEncodingType.Ascii,
                    }) ||
                member.MemberType is IStringType {
                    LengthSourceType: StringLengthType.TerminatedBy,
                } ||
                member.MemberType is IStringType {
                    EncodingType: not StringEncodingType.Ascii,
                } ||
                member.MemberType is ISequenceMemberType {
                    ElementType: IStringType {
                        LengthSourceType: StringLengthType.TerminatedBy,
                    },
                } ||
                member.MemberType is ISequenceMemberType {
                    ElementType: IStringType {
                        EncodingType: not StringEncodingType.Ascii,
                    },
                });

  public static bool DependsOnSchemaUtil(this IBinarySchemaContainer container)
    => container
       .Members
       .OfType<ISchemaValueMember>()
       .Any(member => member.MemberType is IFloatMemberType {
                          FixedPoint: not null
                      } ||
                      member.MemberType is ISequenceMemberType {
                          ElementType: IFloatMemberType { FixedPoint: not null }
                      });

  public static bool DependsOnReaderAsserts(
      this IBinarySchemaContainer container)
    => container
       .Members
       .OfType<ISchemaValueMember>()
       .Any(member => member.MemberType is ISequenceMemberType {
           IsByteLength: true,
       });


  public static bool DependsOnSchemaUtilAsserts(
      this IBinarySchemaContainer container)
    => container
       .Members
       .OfType<ISchemaValueMember>()
       .Any(member => member.ScopedSize is {
                          Method: ScopedSizeType.ConstSize,
                      } ||
                      member.ScopedSize is {
                          BytesPerUnit: > 1,
                      } ||
                      member.MemberType is
                IIntegerMemberType { LengthOfStringMembers.Count: > 1 }
                or IIntegerMemberType { LengthOfSequenceMembers.Count: > 1 }
                or IIntegerMemberType { ByteLengthOfSequenceMembers.Count: > 1 }
                or IIntegerMemberType { HasValueMembers.Count: > 1 }
                or ISequenceMemberType { IsByteLength: true }
                or ISequenceMemberType {
                    LengthSourceType: SequenceLengthType.UntilSentinel,
                    Until.IncludeTerminator: true,
                });


  public static bool DependsOnCollectionsImports(
      this IBinarySchemaContainer container)
    => container
       .Members
       .OfType<ISchemaValueMember>()
       .Any(
           member => member is {
                                   MemberType: ISequenceMemberType {
                                       LengthSourceType:
                                       SequenceLengthType.UntilEndOfStream
                                       or SequenceLengthType.UntilSentinel
                                   }
                               }
                               or {
                                   MemberType: ISequenceMemberType,
                                   If: { },
                               });
}