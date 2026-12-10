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
           LengthSourceType: not SequenceLengthSourceType
               .UNTIL_END_OF_STREAM,
           IsLengthConst: false,
       });

  public static bool DependsOnSchemaAttributes(
      this IBinarySchemaContainer container)
    => container
       .Members
       .OfType<ISchemaValueMember>()
       .Any(member =>
                member.MemberType is IStringType {
                    EncodingType: not StringEncodingType.ASCII,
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
       .Any(member => member.MemberType is
                IIntegerMemberType { LengthOfStringMembers.Count: > 1 }
                or IIntegerMemberType { LengthOfSequenceMembers.Count: > 1 });


  public static bool DependsOnSystemThreadingTasks(
      this IBinarySchemaContainer container)
    => container
       .Members
       .OfType<ISchemaValueMember>()
       .Any(member =>
                member.SubreadSize?.Method ==
                SubreadSizeSourceType.IMMEDIATE_VALUE ||
                member.MemberType is IIntegerMemberType {
                    PointerToAttribute: { NullValue: { } }
                } ||
                member.MemberType is ISequenceMemberType {
                    PointersToElements: { IsReadOnly: false }
                });

  public static bool DependsOnWriterCollectionsImports(
      this IBinarySchemaContainer container)
    => container.EmitSections.Count > 0 ||
       container
           .Members
           .OfType<ISchemaValueMember>()
           .Any(member => !member.IsSkipped && member.Section != null);

  public static bool DependsOnCollectionsImports(
      this IBinarySchemaContainer container)
    => container
       .Members
       .OfType<ISchemaValueMember>()
       .Any(
           member => member is {
                                   MemberType: ISequenceMemberType {
                                       LengthSourceType:
                                       SequenceLengthSourceType
                                           .UNTIL_END_OF_STREAM
                                   }
                               }
                               or {
                                   MemberType: ISequenceMemberType,
                                   IfBoolean: { },
                               });
}