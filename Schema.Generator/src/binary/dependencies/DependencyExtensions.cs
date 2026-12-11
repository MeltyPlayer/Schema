using System.Linq;

using schema.binary.attributes;


namespace schema.binary.dependencies;

public static class DependencyExtensions {
  public static bool DependsOnSequenceImports(
      this IBinarySchemaContainer container)
    => container
       .Members
       .OfType<ISchemaValueMember>()
       .Any(member => member.MemberType is ISequenceMemberType {
           LengthSourceType: not (SequenceLengthType.UNTIL_END_OF_STREAM
               or SequenceLengthType.UNTIL_SENTINEL),
           IsLengthConst: false,
       });

  public static bool DependsOnSchemaAttributes(
      this IBinarySchemaContainer container)
    => container
       .Members
       .OfType<ISchemaValueMember>()
       .Any(member =>
                member.MemberType is IStringType {
                    LengthSourceType: StringLengthType.TERMINATED_BY,
                } ||
                member.MemberType is IStringType {
                    EncodingType: not StringEncodingType.ASCII,
                } ||
                member.MemberType is ISequenceMemberType {
                    ElementType: IStringType {
                        LengthSourceType: StringLengthType.TERMINATED_BY,
                    },
                } ||
                member.MemberType is ISequenceMemberType {
                    ElementType: IStringType {
                        EncodingType: not StringEncodingType.ASCII,
                    },
                } ||
                (member.MemberType is IIntegerMemberType {
                     LengthOfStringMembers: var strMembers
                 } &&
                 strMembers.Any(
                     m => m.StringEncoding != StringEncodingType.ASCII)));

  public static bool DependsOnSchemaUtil(this IBinarySchemaContainer container)
    => container
       .Members
       .OfType<ISchemaValueMember>()
       .Any(member => member.MemberType is IFloatMemberType {
           FixedPoint: not null
       });


  public static bool DependsOnSchemaUtilAsserts(
      this IBinarySchemaContainer container)
    => container
       .Members
       .OfType<ISchemaValueMember>()
       .Any(member => member.ScopedSize is {
                          Method: ScopedSizeType.CONST_SIZE,
                      } ||
                      member.MemberType is
                IIntegerMemberType { LengthOfStringMembers.Count: > 1 }
                or IIntegerMemberType { LengthOfSequenceMembers.Count: > 1 }
                or ISequenceMemberType {
                    LengthSourceType: SequenceLengthType.UNTIL_SENTINEL,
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
                                       SequenceLengthType.UNTIL_END_OF_STREAM
                                       or SequenceLengthType.UNTIL_SENTINEL
                                   }
                               }
                               or {
                                   MemberType: ISequenceMemberType,
                                   If: { },
                               });
}