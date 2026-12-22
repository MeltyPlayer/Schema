using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.binary.steps;
using schema.util;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.analysis;

internal static class SpanFastPathClassifier {
  public static bool IsNestedSymbolEligible(
      INamedTypeSymbol symbol,
      BulkStructClassification bulk,
      bool forRead,
      HashSet<INamedTypeSymbol>? visited = null,
      bool allowAbstract = false,
      BetterSymbolCache? symbolCache = null) {
    if (symbol.IsInterface() ||
        (!allowAbstract && symbol.IsAbstract) ||
        symbol.IsGenericType) {
      return false;
    }

    if (bulk.Kind != BulkStructKind.NONE) {
      return true;
    }

    if (forRead &&
        !symbol.IsValueType &&
        !symbol.Constructors.Any(c => !c.IsStatic && c.Parameters.Length == 0) &&
        !symbol.ImplementsGenericBinaryDeserializable()) {
      return false;
    }

    if (forRead &&
        symbol.Constructors.Any(c =>
            !c.IsStatic &&
            c.Parameters.Any(p => p.HasAttribute<InjectFromContextAttribute>()))) {
      return false;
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
        if (SchemaAttributeCatalog.IsSpanNestedContainerAttributeDisqualified(attr)) {
          return false;
        }
      }

      foreach (var ctor in cur.InstanceConstructors) {
        if (!ctor.IsStatic &&
            (ctor.Parameters.Any(p => p.HasAttribute<SwitchTagAttribute>()) ||
             (forRead && ctor.Parameters.Any(p => p.HasAttribute<InjectFromContextAttribute>())))) {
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
        bool hasSeqLenAttr = false;
        bool hasRSequenceByteCount = false;
        TextEncoding? stringEnc = null;
        foreach (var attr in member.GetAttributes()) {
          if (SchemaAttributeCatalog.IsSpanNestedMemberAttributeDisqualified(
                  attr,
                  forRead)) {
            return false;
          }

          var name = attr.AttributeClass?.Name;
          if (!forRead) {
            if (name is nameof(WHasValueAttribute) or nameof(WIsNullAttribute) &&
                ++wHasValueCount > 1) {
              return false;
            }
            if (name == nameof(WElementCountOfAttribute) && ++wElemCountOfCount > 1) {
              return false;
            }
            if (name == nameof(WSequenceByteCountOfAttribute) && ++wSeqByteCountOfCount > 1) {
              return false;
            }
          }

          if (name == nameof(EndiannessAttribute) &&
              attr.ConstructorArguments.Any(a => a.Value is string)) {
            return false;
          }

          if (name is nameof(ElementCountAttribute)
                    or nameof(RElementCountAttribute)
                    or nameof(SequenceByteCountAttribute)
                    or nameof(RSequenceByteCountAttribute)
                    or nameof(RUntilEofAttribute)) {
            hasSeqLenAttr = true;
          }

          if (name == nameof(RSequenceByteCountAttribute)) {
            hasRSequenceByteCount = true;
            var path = AttributeUtil.GetFirstStringMemberPathArgument(attr, cur);
            if (path != null && path.Contains('.')) {
              return false;
            }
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
            if (attr.AttributeClass?.IsGenericType == true ||
                attr.ConstructorArguments.Length != 1 ||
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
          if (!hasSeqLenAttr) {
            return false;
          }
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

        if (memberType is INamedTypeSymbol namedMember &&
            !IsNestedMemberTypeSymbolEligible_(
                namedMember,
                hasRSequenceByteCount,
                forRead,
                visited,
                symbolCache)) {
          return false;
        }
      }
    }

    visited.Remove(symbol);
    if (HasFixedSizeOrSkipInHierarchy_(symbol)) {
      var cache = symbolCache ?? new BetterSymbolCache();
      var nestedContainer = cache.GetOrParseContainer(
          symbol,
          BinarySchemaContainerParser.Instance);
      var nestedSteps = nestedContainer.ToBinarySteps();
      var nestedFixups = ConstantFixupResolver.ComputeConstantFixups(
          nestedContainer,
          nestedSteps);
      EvaluateContainer(
          nestedContainer,
          nestedSteps,
          nestedFixups,
          out var nestedRead,
          out var nestedWrite,
          ignoreAbstract: allowAbstract);
      return forRead ? nestedRead : nestedWrite;
    }

    return true;
  }

  private static bool HasFixedSizeOrSkipInHierarchy_(INamedTypeSymbol symbol) {
    for (var cur = symbol;
         cur != null &&
         cur.SpecialType is not (SpecialType.System_Object or SpecialType.System_ValueType);
         cur = cur.BaseType) {
      if (cur.HasAttribute<FixedSizeAttribute>()) {
        return true;
      }

      foreach (var member in cur.GetMembers()) {
        if (member is (IPropertySymbol or IFieldSymbol) &&
            !member.IsStatic &&
            (member.HasAttribute<SkipToPositionAttribute>() ||
             member.HasAttribute<FixedSizeAttribute>())) {
          return true;
        }
      }
    }

    return false;
  }

  private static bool IsNestedMemberTypeSymbolEligible_(
      INamedTypeSymbol namedMember,
      bool hasRSequenceByteCount,
      bool forRead,
      HashSet<INamedTypeSymbol> visited,
      BetterSymbolCache? symbolCache) {
    if (hasRSequenceByteCount &&
        namedMember.SpecialType == SpecialType.System_String) {
      return false;
    }

    if (namedMember.NullableAnnotation == NullableAnnotation.Annotated &&
        namedMember.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
        namedMember.TypeArguments.Length == 1 &&
        namedMember.TypeArguments[0] is INamedTypeSymbol innerNamed) {
      namedMember = innerNamed;
    }

    if (namedMember.IsTupleType) {
      foreach (var elem in namedMember.TupleElements) {
        if (elem.Type is not INamedTypeSymbol elemNamed ||
            !IsNestedMemberTypeSymbolEligible_(
                elemNamed,
                hasRSequenceByteCount: false,
                forRead,
                visited,
                symbolCache)) {
          return false;
        }
      }
      return true;
    }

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
                                or SpecialType.System_String ||
        namedMember.TypeKind == TypeKind.Enum ||
        IsKnownFloatStructSymbol_(namedMember)) {
      return true;
    }

    if (namedMember.AsNonNullable() is INamedTypeSymbol unmasked) {
      if (unmasked.IsStruct() && unmasked.HasAttribute<BitFieldSchemaAttribute>()) {
        return !unmasked.MemberNames.Any(mn => mn is "Read" or "Write");
      }
      if (unmasked.HasAttribute<BinarySchemaAttribute>()) {
        return IsNestedSymbolEligible(unmasked, default, forRead, visited, allowAbstract: false, symbolCache);
      }
    }

    return false;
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
        container.SwitchTagMember != null ||
        container.ChildOfParentTypeName != null ||
        container.Chunks != null ||
        container.Transform != null ||
        container.EmitDeferred.Count > 0 ||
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
      if (!ExpectationEncoder.TryGetRawBytes(exp, out _)) {
        return;
      }
    }

    var canRead = container.NeedsRead &&
                  !(container.ReadNewModel is {
                      UsesReadNewConstruction: false,
                      NeedsInstanceRead: false,
                  });
    if (container.DiConstructor is { HasDiConstructor: true } ||
        container.ReadNewModel?.ConstructorParams.Any(p => p.IsInjected) == true) {
      canRead = false;
    }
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

    bool AreStepsEligible(
        IReadOnlyList<IBinaryStep> list,
        bool forRead,
        ref int? knownOffset) {
      foreach (var step in list) {
        switch (step) {
          case AtPositionBinarySteps or DeferredBinaryStep
              or PushDeferredScopeBinaryStep or EmitDeferredBinaryStep
              or PositionScopeBinaryStep or ScopedSizeBinaryStep
              or TransformBinaryStep or UnionTagSyncBinaryStep
              or ProvideBinaryStep or SharedMemberBinaryStep
              or SharedMemberBeginEndBinaryStep or AssignParentBinaryStep
              or CapturePositionBinaryStep or ChunksBinaryStep:
            return false;
          case MarkLabelBinaryStep:
            if (!forRead) {
              return false;
            }
            break;
          case CaptureContainerStartBinaryStep:
            break;
          case CaptureMemberStartBinaryStep:
            return false;
          case SkipToPositionBinaryStep skipStep:
            if (!TryAdvanceStaticSkipStep(skipStep, ref knownOffset, out _)) {
              return false;
            }
            break;
          case FixedSizeBinaryStep fixedStep:
            if (!TryAdvanceStaticFixedSizeStep(fixedStep, ref knownOffset, out _)) {
              return false;
            }
            break;
          case AlignStartBinaryStep alignStart:
            if (!IsAlignEligible_(alignStart.Attribute.Method, alignStart.Attribute.OtherMember)) {
              return false;
            }
            knownOffset = null;
            break;
          case AlignEndBinaryStep alignEnd:
            if (!IsAlignEligible_(alignEnd.Attribute.Method, alignEnd.Attribute.OtherMember)) {
              return false;
            }
            knownOffset = null;
            break;
          case PadStartBinaryStep or PadEndBinaryStep or ClearMemberBinaryStep
              or WriteSequenceImmediateLengthBinaryStep or FixedExpectationBinaryStep:
            if (step is FixedExpectationBinaryStep expStep &&
                !ExpectationEncoder.TryGetRawBytes(expStep.Expectation, out _)) {
              return false;
            }
            AdvanceNonGroupSpanOffset(step, ref knownOffset);
            break;
          case MemberEndiannessBinaryStep memberEndStep:
            if (memberEndStep.Endianness.Kind != EndiannessBindingKind.STATIC ||
                !AreStepsEligible(memberEndStep.Children, forRead, ref knownOffset)) {
              return false;
            }
            break;
          case ContainerEndiannessBinaryStep containerEndStep:
            if (containerEndStep.Endianness.Kind != EndiannessBindingKind.STATIC ||
                !AreStepsEligible(containerEndStep.Children, forRead, ref knownOffset)) {
              return false;
            }
            break;
          case MemberTrackingBinaryStep trackingStep:
            if (!AreStepsEligible(trackingStep.Children, forRead, ref knownOffset)) {
              return false;
            }
            break;
          case ValidateMemberBinaryStep valStep:
            if (!AreStepsEligible(valStep.Children, forRead, ref knownOffset)) {
              return false;
            }
            break;
          case NullableGuardBinaryStep nullGuardStep:
            if (!AreStepsEligible(nullGuardStep.Children, forRead, ref knownOffset)) {
              return false;
            }
            break;
          case IfBinarySteps ifStep: {
            int? trueOffset = knownOffset;
            int? falseOffset = knownOffset;
            if (!IsIfStepEligible_(ifStep) ||
                !AreStepsEligible(ifStep.TrueChildren, forRead, ref trueOffset) ||
                !AreStepsEligible(ifStep.FalseChildren, forRead, ref falseOffset)) {
              return false;
            }
            knownOffset = trueOffset != null && trueOffset == falseOffset
                ? trueOffset
                : null;
            break;
          }
          case MemberBinaryStep { Member: ISchemaValueMember vm }:
            if (!IsMemberEligible_(vm, forRead, constantFixups)) {
              return false;
            }
            AdvanceMemberSpanOffset(vm, ref knownOffset);
            break;
          case MemberBinaryStep { Member: ISchemaMethodMember }:
            return false;
          default:
            return false;
        }
      }
      return true;
    }

    int? readOffset = 0;
    eligibleRead = canRead && AreStepsEligible(steps, forRead: true, ref readOffset);
    int? writeOffset = 0;
    eligibleWrite = canWrite && AreStepsEligible(steps, forRead: false, ref writeOffset);
  }

  public static bool TryAdvanceStaticSkipStep(
      SkipToPositionBinaryStep step,
      ref int? knownOffset,
      out uint gapBytes) {
    if (step.IsDynamic ||
        step.ConstBytePosition is not { } constBytePos ||
        knownOffset is not { } curOffset ||
        constBytePos < curOffset ||
        constBytePos > int.MaxValue) {
      gapBytes = 0;
      return false;
    }

    var target = checked((int) constBytePos);
    gapBytes = checked((uint) (target - curOffset));
    knownOffset = target;
    return true;
  }

  public static bool TryAdvanceStaticFixedSizeStep(
      FixedSizeBinaryStep step,
      ref int? knownOffset,
      out uint tailBytes) {
    if (step.IsDynamic ||
        step.AlignEnd > 0 ||
        step.MemberName != null ||
        step.ConstSizeBytes is not { } constSizeBytes ||
        knownOffset is not { } curOffset ||
        constSizeBytes < curOffset ||
        constSizeBytes > int.MaxValue) {
      tailBytes = 0;
      return false;
    }

    var target = checked((int) constSizeBytes);
    tailBytes = checked((uint) (target - curOffset));
    knownOffset = target;
    return true;
  }

  public static void AdvanceNonGroupSpanOffset(
      IBinaryStep step,
      ref int? knownOffset) {
    switch (step) {
      case PadStartBinaryStep padStart:
        if (knownOffset != null) {
          knownOffset += checked((int) padStart.Count);
        }
        break;
      case PadEndBinaryStep padEnd:
        if (knownOffset != null) {
          knownOffset += checked((int) padEnd.Count);
        }
        break;
      case FixedExpectationBinaryStep expStep:
        if (knownOffset != null &&
            SizeUtil.TryGetFixedExpectationByteCount(expStep.Expectation, out var expBytes)) {
          knownOffset += expBytes;
        } else {
          knownOffset = null;
        }
        break;
      case WriteSequenceImmediateLengthBinaryStep writeLenStep:
        if (knownOffset != null &&
            SizeUtil.TryGetSize(writeLenStep.SequenceMemberType.ImmediateLengthType, out var lenBytes)) {
          knownOffset += lenBytes;
        } else {
          knownOffset = null;
        }
        break;
      case AlignStartBinaryStep or AlignEndBinaryStep:
        knownOffset = null;
        break;
    }
  }

  public static void AdvanceMemberSpanOffset(
      ISchemaValueMember vm,
      ref int? knownOffset) {
    if (knownOffset == null || vm.IsSkipped || vm.IsPosition) {
      return;
    }

    if (vm.MemberType is IStringType {
            LengthSourceType: StringCountType.ImmediateValue,
            ImmediateLengthType: var immediateStrLenType
        } strImmediate) {
      if (strImmediate.ConstLength > 0 &&
          SizeUtil.TryGetSize(immediateStrLenType, out var lenSize) &&
          SizeUtil.TryGetSizeOfType(vm.MemberType, out var strSize)) {
        knownOffset += lenSize + strSize;
      } else {
        knownOffset = null;
      }
      return;
    }

    if (SizeUtil.TryGetSizeOfType(vm.MemberType, out var memberSize)) {
      knownOffset += memberSize;
    } else {
      knownOffset = null;
    }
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
    if (ifStep.IsNotEof || ifStep.MinRemainingBytes != null) {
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

    if (!vm.DeferredKey.IsEmpty ||
        (!forRead && vm.MarkLabels.Count > 0) ||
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
          intType.HasValueTargets.Count > 1 ||
          intType.HasInvalidHasValueFlags ||
          intType.HasValueFlags.Any(f => f.Target.Name.Contains('.'))) {
        return false;
      }

      if ((intType.AccessChainToSizeOf != null ||
           intType.PointerToAttribute != null ||
           intType.KeyedPointer != null ||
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
      bool allowReadOnly = false) {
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
        return (!str.IsReadOnly || allowReadOnly) &&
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
      case ITupleMemberType tuple:
        if (forRead && tuple.IsReadOnly && !allowReadOnly) {
          return false;
        }
        foreach (var elem in tuple.Elements) {
          if (elem.MemberType == null ||
              !IsMemberTypeEligible_(elem.MemberType, forRead, allowReadOnly: true)) {
            return false;
          }
        }
        return true;
      case IContainerMemberType child:
        return !child.IsChild &&
               !child.IsIndexed &&
               (forRead ? child.IsSpanFastPathReadEligible : child.IsSpanFastPathWriteEligible) &&
               (!child.IsNullable || child.ImplementsInstanceRead || !forRead);
      case ISequenceMemberType seq:
        if (seq.ArrayRank > 1 ||
            seq.IsStructOfArrays ||
            seq.ElementType is ISequenceMemberType ||
            seq.PointersToElements != null ||
            seq.ScopedToNextOffset != null ||
            seq.SwitchOnElements != null ||
            seq.ElementAlignStart != null ||
            seq.ElementAlignEnd != null ||
            seq.Until != null ||
            seq.HasInvalidLengthWidth ||
            seq.LengthWidthChain != null ||
            seq.LengthMember is { IsSequence: true } ||
            seq.LengthSourceType == SequenceCountType.ReadOnly) {
          return false;
        }
        if (!forRead &&
            seq.ElementType is IIntegerMemberType {
                PointerToAttribute: not null
            } or IIntegerMemberType {
                LengthOfStringMembers.Count: > 0
            } or IIntegerMemberType {
                ByteLengthOfStringMembers.Count: > 0
            } or IIntegerMemberType {
                LengthOfSequenceMembers.Count: > 0
            } or IIntegerMemberType {
                ByteLengthOfSequenceMembers.Count: > 0
            }) {
          return false;
        }
        if (seq.ElementType is IStringType {
                LengthMember.IsSequence: true
            }) {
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
        return IsMemberTypeEligible_(seq.ElementType, forRead, allowReadOnly: isTempArraySeq);
      default:
        return false;
    }
  }
}
