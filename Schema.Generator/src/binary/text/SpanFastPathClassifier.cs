using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.binary.steps;
using schema.binary.text.emitters;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.text;

internal static class SpanFastPathClassifier {
  public static bool IsNestedSymbolEligible(
      INamedTypeSymbol symbol,
      BulkStructClassification bulk,
      bool forRead,
      HashSet<INamedTypeSymbol>? visited = null,
      bool allowAbstract = false) {
    if (symbol.IsInterface() ||
        (!allowAbstract && symbol.IsAbstract) ||
        symbol.IsGenericType) {
      return false;
    }

    if (bulk.Kind != BulkStructKind.NONE) {
      return true;
    }

    if (symbol.Locations.All(l => !l.IsInSource)) {
      if (forRead) {
        return symbol.Interfaces.Any(
            i => i.Name is "ISchemaSpanFastMutableReadable"
                        or "ISchemaSpanFastReadable");
      }
      return symbol.Interfaces.Any(i => i.Name == "ISchemaSpanFastWritable");
    }

    if (!symbol.HasAttribute<BinarySchemaAttribute>()) {
      return false;
    }

    if (symbol.IsChild(out _) || symbol.IsIndexed()) {
      return false;
    }

    visited ??= new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
    if (!visited.Add(symbol)) {
      return false;
    }

    for (var cur = symbol;
         cur != null &&
         cur.SpecialType is not (SpecialType.System_Object or SpecialType.System_ValueType);
         cur = cur.BaseType) {
      if (cur != symbol) {
        if (cur.IsGenericType ||
            cur.IsChild(out _) ||
            cur.IsIndexed() ||
            (!cur.HasAttribute<BinarySchemaAttribute>() && cur.Implements<IBinary>())) {
          return false;
        }
      }

      if (cur.MemberNames.Any(m => m is "Read" or "Write")) {
        return false;
      }

      foreach (var attr in cur.GetAttributes()) {
        var name = attr.AttributeClass?.Name;
        if (name is nameof(ChunksAttribute)
                 or nameof(BasePositionScopeAttribute)
                 or nameof(BomEndiannessAttribute)
                 or nameof(TransformAttribute)
                 or nameof(ProvideToContextAttribute)
                 or nameof(ScopedSizeAttribute)
                 or nameof(WEmitDeferredAtEndAttribute)
                 or nameof(AssertAttribute)) {
          return false;
        }
        if (name == nameof(EndiannessAttribute) &&
            attr.ConstructorArguments.Any(a => a.Value is string)) {
          return false;
        }
      }

      foreach (var member in cur.GetMembers()) {
        if (member is IMethodSymbol m &&
            (m.HasAttribute<RLogicAttribute>() || m.HasAttribute<WLogicAttribute>())) {
          return false;
        }

        if (member is not (IPropertySymbol or IFieldSymbol) || member.IsStatic) {
          continue;
        }

        if (member is IFieldSymbol f && f.AssociatedSymbol != null) {
          continue;
        }

        if (member.HasAttribute<IgnoreAttribute>()) {
          continue;
        }

        int wHasValueCount = 0;
        int wElemCountOfCount = 0;
        int wSeqByteCountOfCount = 0;
        bool hasCharCount = false;
        TextEncoding? stringEnc = null;
        foreach (var attr in member.GetAttributes()) {
          var name = attr.AttributeClass?.Name;
          if (name is nameof(RAtPointerAttribute)
                   or nameof(RAtPointerOrNullAttribute)
                   or nameof(WPointerToAttribute)
                   or nameof(WPointerToOrNullAttribute)
                   or nameof(PointersToElementsAttribute)
                   or nameof(PointersToElementsOrNullAttribute)
                   or nameof(RPointersToElementsAttribute)
                   or nameof(RPointersToElementsOrNullAttribute)
                   or nameof(WSizeOfMemberAttribute)
                   or nameof(WSizeOfStreamAttribute)
                   or nameof(WSizeOfBasePositionScopeAttribute)
                   or nameof(WChecksumAttribute)
                   or nameof(WDeferToAttribute)
                   or nameof(WEmitDeferredAtAttribute)
                   or nameof(ElementAlignStartAttribute)
                   or nameof(ElementAlignEndAttribute)
                   or nameof(ScopedSizeAttribute)
                   or nameof(RScopedSizeAttribute)
                   or nameof(RScopedToNextOffsetAttribute)
                   or nameof(TransformAttribute)
                   or nameof(ProvideToContextAttribute)
                   or nameof(InjectFromContextAttribute)
                   or nameof(SharedReferenceAttribute)
                   or nameof(BinaryConverterAttribute)
                   or nameof(SwitchOnAttribute)
                   or nameof(SwitchOnElementsAttribute)
                   or nameof(ChunkCaseAttribute)
                   or nameof(ChunkDefaultAttribute)
                   or nameof(ValidateRangeAttribute)
                   or nameof(AssertAttribute)
                   or nameof(BomEndiannessAttribute)
                   or nameof(RLogicAttribute)
                   or nameof(WLogicAttribute)
                   or nameof(NumberFormatAttribute)
                   or nameof(IntegerFormatAttribute)
                   or nameof(FixedPointAttribute)
                   or nameof(UntilSentinelAttribute)
                   or nameof(UntilPredicateAttribute)
                   or nameof(TerminatedByAttribute)
                   or nameof(ColumnMajorAttribute)
                   or nameof(RCharCountAttribute)
                   or nameof(WCharCountOfAttribute)
                   or nameof(WStringByteCountOfAttribute)
                   or nameof(StringByteCountAttribute)
                   or nameof(RStringByteCountAttribute)
                   or nameof(RSequenceByteCountAttribute)) {
            return false;
          }

          if (name == nameof(WHasValueAttribute) && ++wHasValueCount > 1) {
            return false;
          }
          if (name == nameof(WElementCountOfAttribute) && ++wElemCountOfCount > 1) {
            return false;
          }
          if (name == nameof(WSequenceByteCountOfAttribute) && ++wSeqByteCountOfCount > 1) {
            return false;
          }

          if (name == nameof(EndiannessAttribute) &&
              attr.ConstructorArguments.Any(a => a.Value is string)) {
            return false;
          }

          if (name is nameof(ElementCountAttribute) or nameof(SequenceByteCountAttribute)) {
            if (attr.ConstructorArguments.Any(a => a.Value is string)) {
              return false;
            }
            if (attr.ConstructorArguments.Length > 0 &&
                attr.ConstructorArguments[0].Type?.Name == nameof(IntegerType) &&
                attr.ConstructorArguments[0].Value is int intTypeVal &&
                (IntegerType) intTypeVal is not (IntegerType.Byte
                                              or IntegerType.SByte
                                              or IntegerType.Int16
                                              or IntegerType.UInt16
                                              or IntegerType.Int32
                                              or IntegerType.UInt32
                                              or IntegerType.Int64
                                              or IntegerType.UInt64)) {
              return false;
            }
          }

          if (name == nameof(CharCountAttribute)) {
            hasCharCount = true;
            if (attr.ConstructorArguments.Length > 0 &&
                attr.ConstructorArguments[0].Value is not uint) {
              return false;
            }
          }

          if (name == nameof(StringEncodingAttribute) &&
              attr.ConstructorArguments.Length > 0 &&
              attr.ConstructorArguments[0].Value is int encVal) {
            var enc = (TextEncoding) encVal;
            stringEnc = enc;
            if (enc is not (TextEncoding.Ascii
                         or TextEncoding.Utf8
                         or TextEncoding.Latin1)) {
              return false;
            }
          }
        }

        if (hasCharCount && stringEnc == TextEncoding.Utf8) {
          return false;
        }

        var memberType = member switch {
            IPropertySymbol p => p.Type,
            IFieldSymbol fs   => fs.Type,
            _                 => null,
        };
        if (memberType != null && memberType.IsSequence(out var seqElem, out var seqKind)) {
          if (seqKind is not (SequenceType.MUTABLE_ARRAY
                           or SequenceType.IMMUTABLE_ARRAY
                           or SequenceType.MUTABLE_LIST
                           or SequenceType.MEMORY
                           or SequenceType.READ_ONLY_MEMORY)) {
            return false;
          }
          if ((memberType is IArrayTypeSymbol arr && arr.Rank > 1) ||
              seqElem!.IsSequence(out _, out _)) {
            return false;
          }
          memberType = seqElem;
        }

        if (memberType is INamedTypeSymbol namedMember) {
          if (namedMember.SpecialType is SpecialType.System_Byte
                                      or SpecialType.System_SByte
                                      or SpecialType.System_Int16
                                      or SpecialType.System_UInt16
                                      or SpecialType.System_Int32
                                      or SpecialType.System_UInt32
                                      or SpecialType.System_Int64
                                      or SpecialType.System_UInt64
                                      or SpecialType.System_Single
                                      or SpecialType.System_Double
                                      or SpecialType.System_Boolean
                                      or SpecialType.System_String) {
            continue;
          }

          if (namedMember.TypeKind == TypeKind.Enum) {
            continue;
          }

          if (namedMember.NullableAnnotation == NullableAnnotation.Annotated &&
              namedMember.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
              namedMember.TypeArguments.Length == 1) {
            namedMember = namedMember.TypeArguments[0] as INamedTypeSymbol ?? namedMember;
            if (namedMember.SpecialType is SpecialType.System_Byte
                                        or SpecialType.System_SByte
                                        or SpecialType.System_Int16
                                        or SpecialType.System_UInt16
                                        or SpecialType.System_Int32
                                        or SpecialType.System_UInt32
                                        or SpecialType.System_Int64
                                        or SpecialType.System_UInt64
                                        or SpecialType.System_Single
                                        or SpecialType.System_Double
                                        or SpecialType.System_Boolean ||
                namedMember.TypeKind == TypeKind.Enum) {
              continue;
            }
          }

          if (IsKnownFloatStructSymbol_(namedMember)) {
            continue;
          }

          if (namedMember.AsNonNullable() is INamedTypeSymbol unmasked) {
            if (unmasked.IsStruct() && unmasked.HasAttribute<BitFieldSchemaAttribute>()) {
              if (unmasked.MemberNames.Any(mn => mn is "Read" or "Write")) {
                return false;
              }
              continue;
            }
            if (unmasked.HasAttribute<BinarySchemaAttribute>()) {
              if (!IsNestedSymbolEligible(unmasked, default, forRead, visited)) {
                return false;
              }
              continue;
            }
          }

          return false;
        }
      }
    }

    visited.Remove(symbol);
    return true;
  }

  private static bool IsKnownFloatStructSymbol_(INamedTypeSymbol symbol)
    => symbol.ContainingNamespace.ToDisplayString() == "System.Numerics" &&
       symbol.Name is "Vector2" or "Vector3" or "Vector4"
                   or "Matrix3x2" or "Matrix4x4" or "Quaternion";

  public static void EvaluateContainer(
      IBinarySchemaContainer container,
      EquatableArray<IBinaryStep> steps,
      IReadOnlyDictionary<string, long> constantFixups,
      out bool eligibleRead,
      out bool eligibleWrite,
      bool ignoreAbstract = false) {
    eligibleRead = false;
    eligibleWrite = false;

    if ((container.IsAbstract && !ignoreAbstract) ||
        container.IsGeneric ||
        container.HasBaseCustomOrIneligibleSchema ||
        container.HasBasePositionScope ||
        container.HasAnyProvides ||
        container.InjectedMembers.Count > 0 ||
        container.ChildOfParentTypeName != null ||
        container.Chunks != null ||
        container.Transform != null ||
        container.EmitQueues.Count > 0 ||
        container.AssertMethods.Count > 0 ||
        container.Endianness is {
            Kind: EndiannessBindingKind.BOM or EndiannessBindingKind.DYNAMIC_MEMBER
        }) {
      return;
    }

    if (container.Members.Any(
            m => m is ISchemaValueMember { MemberType: IContainerMemberType { IsIndexed: true } } ||
                 m is ISchemaMethodMember)) {
      return;
    }

    foreach (var exp in container.ContainerExpectations) {
      if (!PrimitiveCodegen.TryGetExpectationRawBytes(exp, out _, out _)) {
        return;
      }
    }

    var canRead = container.NeedsRead &&
                  !(container.ReadNewModel is {
                      UsesReadNewConstruction: false,
                      NeedsInstanceRead: false,
                  });
    var canWrite = container.NeedsWrite;
    if (!canRead && !canWrite) {
      return;
    }

    if (container.ReadNewModel is {
            UsesReadNewConstruction: true,
        } &&
        (container.ReadNewModel.HasMissingConstructor ||
         container.ReadNewModel.HasSelfProvideError ||
         container.ReadNewModel.HasChildParentCycleError ||
         container.ReadNewModel.HasNonStaticMethodError ||
         container.ReadNewModel.HasReadLogicError)) {
      canRead = false;
    }

    bool AreStepsEligible(IReadOnlyList<IBinaryStep> list, bool forRead) {
      foreach (var step in list) {
        switch (step) {
          case AtPositionBinarySteps or QueueBinaryStep
              or PushQueueScopeBinaryStep or EmitQueueBinaryStep
              or PositionScopeBinaryStep or ScopedSizeBinaryStep
              or TransformBinaryStep or UnionTagSyncBinaryStep
              or ProvideBinaryStep or SharedMemberBinaryStep
              or SharedMemberBeginEndBinaryStep or AssignParentBinaryStep
              or CapturePositionBinaryStep or ChunksBinaryStep:
            return false;
          case AlignStartBinaryStep alignStart:
            if (!IsAlignEligible_(alignStart.Attribute.Method, alignStart.Attribute.OtherMember)) {
              return false;
            }
            break;
          case AlignEndBinaryStep alignEnd:
            if (!IsAlignEligible_(alignEnd.Attribute.Method, alignEnd.Attribute.OtherMember)) {
              return false;
            }
            break;
          case PadStartBinaryStep or PadEndBinaryStep or ClearMemberBinaryStep
              or WriteSequenceImmediateLengthBinaryStep:
            break;
          case FixedExpectationBinaryStep expStep:
            if (!PrimitiveCodegen.TryGetExpectationRawBytes(expStep.Expectation, out _, out _)) {
              return false;
            }
            break;
          case MemberEndiannessBinaryStep memberEndStep:
            if (memberEndStep.Endianness.Kind != EndiannessBindingKind.STATIC ||
                !AreStepsEligible(memberEndStep.Children, forRead)) {
              return false;
            }
            break;
          case ContainerEndiannessBinaryStep containerEndStep:
            if (containerEndStep.Endianness.Kind != EndiannessBindingKind.STATIC ||
                !AreStepsEligible(containerEndStep.Children, forRead)) {
              return false;
            }
            break;
          case MemberTrackingBinaryStep trackingStep:
            if (!AreStepsEligible(trackingStep.Children, forRead)) {
              return false;
            }
            break;
          case ValidateMemberBinaryStep valStep:
            if (!AreStepsEligible(valStep.Children, forRead)) {
              return false;
            }
            break;
          case NullableGuardBinaryStep nullGuardStep:
            if (!AreStepsEligible(nullGuardStep.Children, forRead)) {
              return false;
            }
            break;
          case IfBinarySteps ifStep:
            if (!IsIfStepEligible_(ifStep) ||
                !AreStepsEligible(ifStep.TrueChildren, forRead) ||
                !AreStepsEligible(ifStep.FalseChildren, forRead)) {
              return false;
            }
            break;
          case MemberBinaryStep { Member: ISchemaValueMember vm }:
            if (!IsMemberEligible_(vm, forRead, constantFixups)) {
              return false;
            }
            break;
          case MemberBinaryStep { Member: ISchemaMethodMember }:
            return false;
          default:
            return false;
        }
      }
      return true;
    }

    eligibleRead = canRead && AreStepsEligible(steps, forRead: true);
    eligibleWrite = canWrite && AreStepsEligible(steps, forRead: false);
  }

  private static bool IsAlignEligible_(
      AlignSourceType method,
      IMemberReference? otherMember)
    => method switch {
        AlignSourceType.Const => true,
        AlignSourceType.OtherMember =>
            otherMember is { Name: var n } && !n.Contains('.'),
        _ => false,
    };

  private static bool IsIfStepEligible_(IfBinarySteps ifStep) {
    if (ifStep.IsNotEof) {
      return true;
    }

    var attr = ifStep.Attribute;
    if (attr == null) {
      return false;
    }

    return attr.SourceType switch {
        IfSourceType.ImmediateValue =>
            attr.ImmediateBooleanType is IntegerType.Byte or IntegerType.SByte
                                      or IntegerType.Int16 or IntegerType.UInt16
                                      or IntegerType.Int32 or IntegerType.UInt32
                                      or IntegerType.Int64 or IntegerType.UInt64,
        IfSourceType.OtherMember => attr.OtherMember is { Name: var n } && !n.Contains('.'),
        _                        => false,
    };
  }

  private static bool IsMemberEligible_(
      ISchemaValueMember vm,
      bool forRead,
      IReadOnlyDictionary<string, long> constantFixups) {
    if (vm.IsSkipped) {
      return true;
    }

    if (vm.QueueName != null ||
        vm.IsShared ||
        vm.Offset != null ||
        vm.Transform != null ||
        vm.ScopedSize != null ||
        vm.Endianness is { Kind: not EndiannessBindingKind.STATIC } ||
        vm.ValidateRange is { IsValid: true } ||
        vm.AssertMethods.Count > 0 ||
        vm.Provides.Count > 0 ||
        vm.MemberType is IGenericMemberType) {
      return false;
    }

    if (!forRead &&
        vm.MemberType is IIntegerMemberType intType) {
      if (intType.Checksum != null ||
          intType.SizeOfStream ||
          intType.LengthOfStringMembers.Count > 1 ||
          intType.ByteLengthOfStringMembers.Count > 0 ||
          intType.LengthOfSequenceMembers.Count > 1 ||
          intType.ByteLengthOfSequenceMembers.Count > 1 ||
          intType.HasValueMembers.Count > 1) {
        return false;
      }

      if ((intType.AccessChainToSizeOf != null ||
           intType.PointerToAttribute != null ||
           intType.SizeOfBasePositionScope) &&
          !constantFixups.ContainsKey(vm.Name)) {
        return false;
      }
    }

    return IsMemberTypeEligible_(vm.MemberType, forRead);
  }

  private static bool IsMemberTypeEligible_(
      IMemberType memberType,
      bool forRead,
      bool ignoreStringReadOnly = false) {
    switch (memberType) {
      case IFloatMemberType { FixedPoint: not null }:
        return false;
      case IPrimitiveMemberType prim:
        if (prim is IIntegerMemberType {
                DynamicFormatWidthChain: not null,
            } or IIntegerMemberType {
                BomBigEndian: not null,
            } ||
            prim.DynamicFormatNumberChain != null) {
          return false;
        }
        if (prim.PrimitiveType is SchemaPrimitiveType.Boolean or SchemaPrimitiveType.Enum) {
          if (!prim.UseAltFormat) {
            return prim.PrimitiveType == SchemaPrimitiveType.Boolean;
          }
          return prim.AltFormat.AsPrimitiveType() is SchemaPrimitiveType.Byte
                                                  or SchemaPrimitiveType.SByte
                                                  or SchemaPrimitiveType.Int16
                                                  or SchemaPrimitiveType.UInt16
                                                  or SchemaPrimitiveType.Int32
                                                  or SchemaPrimitiveType.UInt32
                                                  or SchemaPrimitiveType.Int64
                                                  or SchemaPrimitiveType.UInt64;
        }
        if (prim.UseAltFormat) {
          return false;
        }
        return prim.PrimitiveType is SchemaPrimitiveType.Byte
                                  or SchemaPrimitiveType.SByte
                                  or SchemaPrimitiveType.Int16
                                  or SchemaPrimitiveType.UInt16
                                  or SchemaPrimitiveType.Int32
                                  or SchemaPrimitiveType.UInt32
                                  or SchemaPrimitiveType.Int64
                                  or SchemaPrimitiveType.UInt64
                                  or SchemaPrimitiveType.Single
                                  or SchemaPrimitiveType.Double;
      case IKnownStructMemberType ks:
        return ks.DynamicFormatNumberChain == null &&
               !ks.IsColumnMajor &&
               ks.NumberFormat is NumberType.Undefined or NumberType.Single &&
               ks.KnownStruct != KnownStruct.GUID;
      case IStringType str:
        return (!str.IsReadOnly || ignoreStringReadOnly) &&
               str.Terminator == '\0' &&
               ((str.LengthSourceType == StringCountType.NullTerminated &&
                 str.EncodingType is TextEncoding.Ascii
                                  or TextEncoding.Utf8
                                  or TextEncoding.Latin1) ||
                (str.LengthSourceType == StringCountType.Const &&
                 (str.IsByteLength
                     ? str.EncodingType is TextEncoding.Ascii
                                        or TextEncoding.Utf8
                                        or TextEncoding.Latin1
                     : str.EncodingType is TextEncoding.Ascii
                                        or TextEncoding.Latin1)));
      case IContainerMemberType child:
        return !child.IsChild &&
               !child.IsIndexed &&
               (forRead ? child.IsSpanFastPathReadEligible : child.IsSpanFastPathWriteEligible) &&
               (!child.IsNullable || child.ImplementsInstanceRead || !forRead);
      case ISequenceMemberType seq:
        if (seq.ArrayRank > 1 ||
            seq.ElementType is ISequenceMemberType ||
            seq.PointersToElements != null ||
            seq.ScopedToNextOffset != null ||
            seq.SwitchOnElements != null ||
            seq.ElementAlignStart != null ||
            seq.ElementAlignEnd != null ||
            seq.Until != null ||
            seq.HasInvalidLengthWidth ||
            seq.LengthWidthChain != null ||
            seq.LengthSourceType == SequenceCountType.ReadOnly) {
          return false;
        }
        if (seq.SequenceType is not (SequenceType.MUTABLE_ARRAY
                                     or SequenceType.IMMUTABLE_ARRAY
                                     or SequenceType.MUTABLE_LIST
                                     or SequenceType.MEMORY
                                     or SequenceType.READ_ONLY_MEMORY)) {
          return false;
        }
        if (seq.LengthSourceType is not (SequenceCountType.ConstLength
                                         or SequenceCountType.ImmediateValue
                                         or SequenceCountType.OtherMember
                                         or SequenceCountType.UntilEndOfStream)) {
          return false;
        }
        if (seq.LengthSourceType == SequenceCountType.ImmediateValue &&
            seq.ImmediateLengthType is not (IntegerType.Byte
                                            or IntegerType.SByte
                                            or IntegerType.Int16
                                            or IntegerType.UInt16
                                            or IntegerType.Int32
                                            or IntegerType.UInt32
                                            or IntegerType.Int64
                                            or IntegerType.UInt64)) {
          return false;
        }
        if (seq.IsByteLength &&
            (!SizeUtil.TryGetSizeOfType(seq.ElementType, out var eb) || eb <= 0)) {
          return false;
        }
        if (seq.LengthSourceType == SequenceCountType.UntilEndOfStream &&
            !SizeUtil.TryGetSizeOfType(seq.ElementType, out _)) {
          return false;
        }
        var isTempArraySeq = seq.SequenceType is SequenceType.IMMUTABLE_ARRAY
                                              or SequenceType.READ_ONLY_MEMORY;
        if (forRead && (isTempArraySeq ? seq.IsReadOnly : seq.ElementType.IsReadOnly)) {
          return false;
        }
        return IsMemberTypeEligible_(seq.ElementType, forRead, ignoreStringReadOnly: isTempArraySeq);
      default:
        return false;
    }
  }
}
