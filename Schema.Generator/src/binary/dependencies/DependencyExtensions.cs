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
                (member.MemberType is ISequenceMemberType {
                    LengthSourceType: not (SequenceCountType.UntilEndOfStream
                        or SequenceCountType.UntilSentinel),
                    IsLengthConst: false,
                    SwitchOnElements: null,
                }) ||
                (member.MemberType is ISequenceMemberType {
                    ElementType: ISequenceMemberType {
                        LengthSourceType: not (SequenceCountType.UntilEndOfStream
                            or SequenceCountType.UntilSentinel
                            or SequenceCountType.Unspecified),
                        IsLengthConst: false,
                    },
                }) ||
                member.MemberType is ISequenceMemberType {
                    SequenceType: SequenceType.IMMUTABLE_ARRAY,
                    LengthSourceType: SequenceCountType.UntilEndOfStream,
                } immUntilEof &&
                SizeUtil.TryGetSizeOfType(immUntilEof.ElementType, out _));

  public static bool DependsOnSchemaAttributes(
      this IBinarySchemaContainer container)
    => container.ContainerExpectations.Any(
           e => e is {
               Kind: FixedExpectationKind.MAGIC_STRING,
               MagicEncoding: not TextEncoding.Ascii,
           }) ||
       container
       .Members
       .OfType<ISchemaValueMember>()
       .Any(member =>
                member.Expectations.Any(
                    e => e is {
                        Kind: FixedExpectationKind.MAGIC_STRING,
                        MagicEncoding: not TextEncoding.Ascii,
                    }) ||
                member.MemberType is IIntegerMemberType {
                    ByteLengthOfStringMembers: { Count: > 0 } byteStrTargets
                } &&
                byteStrTargets.Any(t => t.StringEncoding != TextEncoding.Ascii) ||
                member.MemberType is IStringType {
                    LengthSourceType: StringCountType.TerminatedBy,
                } ||
                member.MemberType is IStringType {
                    EncodingType: not TextEncoding.Ascii,
                } ||
                member.MemberType is ISequenceMemberType {
                    ElementType: IStringType {
                        LengthSourceType: StringCountType.TerminatedBy,
                    },
                } ||
                member.MemberType is ISequenceMemberType {
                    ElementType: IStringType {
                        EncodingType: not TextEncoding.Ascii,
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
    => container.AssertMethods.Any(a => a.IsValid) ||
       container
           .Members
           .OfType<ISchemaValueMember>()
           .Any(member => member.ValidateRange is { IsValid: true } ||
                          member.AssertMethods.Any(a => a.IsValid) ||
                          member.MemberType is ISequenceMemberType {
                              IsByteLength: true,
                          } ||
                          member.MemberType is ISequenceMemberType {
                              ScopedToNextOffset: not null,
                          });


  public static bool DependsOnSchemaUtilAsserts(
      this IBinarySchemaContainer container)
    => container.AssertMethods.Any(a => a.IsValid) ||
       container
           .Members
           .OfType<ISchemaValueMember>()
           .Any(member => member.ValidateRange is { IsValid: true } ||
                          member.AssertMethods.Any(a => a.IsValid) ||
                          member.ScopedSize is {
                              Method: ScopedSizeType.ConstSize,
                          } ||
                          member.ScopedSize is {
                              BytesPerUnit: > 1,
                          } ||
                          member.MemberType is
                              IIntegerMemberType { LengthOfStringMembers.Count: > 1 }
                              or IIntegerMemberType { ByteLengthOfStringMembers.Count: > 1 }
                              or IIntegerMemberType { LengthOfSequenceMembers.Count: > 1 }
                              or IIntegerMemberType { ByteLengthOfSequenceMembers.Count: > 1 }
                              or IIntegerMemberType { HasValueMembers.Count: > 1 }
                              or ISequenceMemberType { IsByteLength: true }
                              or ISequenceMemberType { ScopedToNextOffset: not null }
                              or ISequenceMemberType {
                                  LengthSourceType: SequenceCountType.UntilSentinel,
                                  Until.IncludeTerminator: true,
                              });


  public static bool DependsOnCollectionsImports(
      this IBinarySchemaContainer container)
    => container.Chunks != null ||
       container
           .Members
           .OfType<ISchemaValueMember>()
           .Any(
           member => member is {
                                   MemberType: ISequenceMemberType {
                                       LengthSourceType:
                                       SequenceCountType.UntilEndOfStream
                                       or SequenceCountType.UntilSentinel
                                   }
                               }
                               or {
                                   MemberType: ISequenceMemberType {
                                       SwitchOnElements: not null,
                                   }
                               }
                               or {
                                   MemberType: ISequenceMemberType {
                                       ElementType: ISequenceMemberType {
                                           LengthSourceType:
                                           SequenceCountType.UntilEndOfStream
                                           or SequenceCountType.UntilSentinel
                                       }
                                   }
                               }
                               or {
                                   MemberType: ISequenceMemberType,
                                   If: { },
                               }
                               or {
                                   MemberType: ISequenceMemberType,
                                   IsNotEof: true,
                               });
}