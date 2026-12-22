using System.Linq;

using schema.binary.attributes;


namespace schema.binary.dependencies;

public static class DependencyExtensions {
  public static bool DependsOnSequenceImports(
      this IBinarySchemaContainer container)
    => container
       .Members
       .OfType<ISchemaValueMember>()
       .Any(member => UsesSequenceUtil_(member.MemberType));

  private static bool UsesSequenceUtil_(IMemberType? memberType) {
    if (memberType is IGenericMemberType generic) {
      memberType = generic.ConstraintType;
    }

    if (memberType is not ISequenceMemberType seq) {
      return false;
    }

    if (seq.IsStructOfArrays || seq.SequenceType == SequenceType.IMMUTABLE_ARRAY) {
      return true;
    }

    if (seq.NextOffset != null) {
      return false;
    }

    if (seq.SwitchOnElements != null) {
      return seq.SequenceType == SequenceType.MUTABLE_LIST &&
             !seq.IsByteLength &&
             seq.SwitchOnElements.EndTagLiteral == null &&
             seq.LengthSourceType is SequenceCountType.ConstLength
                                  or SequenceCountType.ImmediateValue
                                  or SequenceCountType.OtherMember;
    }

    if (seq.LengthSourceType == SequenceCountType.UntilEndOfStream) {
      var usesFallbackListLoop =
          seq.SequenceType is not (SequenceType.MUTABLE_ARRAY
                                   or SequenceType.MEMORY
                                   or SequenceType.READ_ONLY_MEMORY
                                   or SequenceType.IMMUTABLE_ARRAY);
      return usesFallbackListLoop &&
             ((seq.ElementAlignStart == null &&
               seq.ElementAlignEnd == null &&
               SizeUtil.TryGetSizeOfType(seq.ElementType, out var elemSize) &&
               elemSize > 0) ||
              (seq.SequenceType == SequenceType.MUTABLE_LIST &&
               seq.ElementAlignStart == null &&
               seq.ElementAlignEnd == null &&
               ((seq.ElementType is IKnownStructMemberType ksDyn && ksDyn.DynamicFormatNumberChain != null) ||
                (seq.ElementType is IFloatMemberType { FixedPoint: null } flDyn && flDyn.DynamicFormatNumberChain != null) ||
                (seq.ElementType is IIntegerMemberType { BomBigEndian: null } intDyn && intDyn.DynamicFormatWidthChain != null))));
    }

    if (seq.LengthSourceType == SequenceCountType.UntilSentinel) {
      return false;
    }

    if (!seq.IsLengthConst &&
        seq.LengthSourceType is not (SequenceCountType.ReadOnly
                                     or SequenceCountType.Unspecified)) {
      return true;
    }

    if (seq.ElementType is ISequenceMemberType {
            LengthSourceType: SequenceCountType.ReadOnly
                              or SequenceCountType.Unspecified
        }) {
      return false;
    }

    return UsesSequenceUtil_(seq.ElementType);
  }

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
                member.MemberType is ISequenceMemberType {
                    ElementType: IIntegerMemberType {
                        ByteLengthOfStringMembers: { Count: > 0 } seqByteStrTargets
                    }
                } &&
                seqByteStrTargets.Any(t => t.StringEncoding != TextEncoding.Ascii) ||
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
                } ||
                member.MemberType is ISequenceMemberType {
                    Until.FirstMemberType: IStringType {
                        LengthSourceType: StringCountType.TerminatedBy,
                    },
                } ||
                member.MemberType is ISequenceMemberType {
                    Until.FirstMemberType: IStringType {
                        EncodingType: not TextEncoding.Ascii,
                    },
                } ||
                (member.MemberType is IUnionMemberType { Cases: var uCases, DefaultCase: var uDef } &&
                 (uCases.Any(c => c.InlineMemberType is IStringType { LengthSourceType: StringCountType.TerminatedBy } or IStringType { EncodingType: not TextEncoding.Ascii }) ||
                  uDef?.InlineMemberType is IStringType { LengthSourceType: StringCountType.TerminatedBy } or IStringType { EncodingType: not TextEncoding.Ascii })) ||
                (member.MemberType is ISequenceMemberType { SwitchOnElements: { Cases: var sCases, DefaultCase: var sDef } } &&
                 (sCases.Any(c => c.InlineMemberType is IStringType { LengthSourceType: StringCountType.TerminatedBy } or IStringType { EncodingType: not TextEncoding.Ascii }) ||
                  sDef?.InlineMemberType is IStringType { LengthSourceType: StringCountType.TerminatedBy } or IStringType { EncodingType: not TextEncoding.Ascii })));

  public static bool DependsOnSchemaUtil(this IBinarySchemaContainer container)
    => container
       .Members
       .OfType<ISchemaValueMember>()
       .Any(member => member.MemberType is IFloatMemberType {
                          FixedPoint: not null
                      } ||
                      member.MemberType is ISequenceMemberType {
                          ElementType: IFloatMemberType { FixedPoint: not null }
                      } ||
                      member.MemberType is ISequenceMemberType {
                          Until.FirstMemberType: IFloatMemberType { FixedPoint: not null }
                      });

  public static bool DependsOnReaderAsserts(
      this IBinarySchemaContainer container)
    => container.AssertMethods.Any(a => a.IsValid) ||
       container
           .Members
           .OfType<ISchemaValueMember>()
           .Any(member => member.ValidateRange is { IsValid: true } ||
                          member.AssertMethods.Any(a => a.IsValid) ||
                          member.MemberType is IPrimitiveMemberType {
                              IsReadOnly: true,
                              NullIf: not null,
                          } ||
                          member.MemberType is ISequenceMemberType {
                              IsByteLength: true,
                          } ||
                          member.MemberType is IPrimitiveMemberType {
                              IsReadOnly: true,
                              NullIf: not null,
                          } ||
                          member.MemberType is ISequenceMemberType {
                              IsStructOfArrays: true,
                              LengthSourceType: SequenceCountType.UntilEndOfStream,
                          } ||
                          member.MemberType is ISequenceMemberType {
                              IsStructOfArrays: true,
                              LengthSourceType: SequenceCountType.ReadOnly,
                              SequenceType: SequenceType.IMMUTABLE_ARRAY or SequenceType.READ_ONLY_MEMORY,
                          } ||
                          member.MemberType is IPrimitiveMemberType {
                              IsReadOnly: true,
                              NullIf: not null,
                          } ||
                          member.MemberType is ISequenceMemberType {
                              ElementType: ISequenceMemberType {
                                  IsByteLength: true,
                              },
                          } ||
                          member.MemberType is IPrimitiveMemberType {
                              IsReadOnly: true,
                              NullIf: not null,
                          } ||
                          member.MemberType is ISequenceMemberType {
                              ScopedToNextOffset: not null,
                          } ||
                          member.MemberType is IPrimitiveMemberType {
                              IsReadOnly: true,
                              NullIf: not null,
                          } ||
                          member.MemberType is ISequenceMemberType {
                              NextOffset: not null,
                              LengthSourceType: SequenceCountType.OtherMember or SequenceCountType.ImmediateValue,
                          } ||
                          member.MemberType is IPrimitiveMemberType {
                              IsReadOnly: true,
                              NullIf: not null,
                          } ||
                          member.MemberType is ISequenceMemberType {
                              ElementType: IKnownStructMemberType { IsReadOnly: true },
                          } ||
                          member.MemberType is ITupleMemberType { IsReadOnly: true } ||
                          member.MemberType is IPrimitiveMemberType {
                              IsReadOnly: true,
                              NullIf: not null,
                          } ||
                          member.MemberType is ISequenceMemberType {
                              ElementType: ITupleMemberType { IsReadOnly: true },
                          } ||
                          member.Offset is { OffsetMemberIsSequence: true } ||
                          member.Offset is { ResolverChain: not null, NullValue: null } ||
                          member.MemberType is IPrimitiveMemberType {
                              IsReadOnly: true,
                              NullIf: not null,
                          } ||
                          member.MemberType is ISequenceMemberType {
                              PointersToElements: { ResolverChain: not null, NullValue: null }
                          } ||
                          (member.IsPosition &&
                           member.MemberType.IsReadOnly &&
                           container.ReadNewModel is { UsesReadNewConstruction: true }));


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
                              or IIntegerMemberType { HasValueTargets.Count: > 1 }
                              or ISequenceMemberType {
                                  ElementType: IIntegerMemberType {
                                      PointerToAttribute: not null
                                  }
                              }
                              or ISequenceMemberType {
                                  ElementType: IIntegerMemberType {
                                      LengthOfStringMembers.Count: > 1
                                  }
                              }
                              or ISequenceMemberType {
                                  ElementType: IIntegerMemberType {
                                      ByteLengthOfStringMembers.Count: > 1
                                  }
                              }
                              or ISequenceMemberType {
                                  ElementType: IIntegerMemberType {
                                      LengthOfSequenceMembers.Count: > 1
                                  }
                              }
                              or ISequenceMemberType {
                                  ElementType: IIntegerMemberType {
                                      ByteLengthOfSequenceMembers.Count: > 1
                                  }
                              }
                              or ISequenceMemberType { IsByteLength: true }
                              or ISequenceMemberType {
                                  ElementType: ISequenceMemberType { IsByteLength: true },
                              }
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
                               }
                               or {
                                   MemberType: ISequenceMemberType,
                                   MinRemainingBytes: not null,
                               });
}