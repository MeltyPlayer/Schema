using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

using Microsoft.CodeAnalysis;

using schema.binary.analysis;
using schema.binary.attributes;
using schema.util.asserts;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary.parser;

internal static class MemberReferenceUtil {
  public static IMemberType WrapTypeInfoWithMemberType(
      ITypeInfo memberTypeInfo,
      ITypeSymbol sourceTypeSymbol,
      BetterSymbolCache symbolCache) {
    switch (memberTypeInfo) {
      case IIntegerTypeInfo:
      case IBoolTypeInfo:
      case ICharTypeInfo:
      case IEnumTypeInfo: {
        var primitiveTypeInfo =
            Asserts.CastNonnull(memberTypeInfo as IPrimitiveTypeInfo);
        var enumQualifiedName =
            primitiveTypeInfo.PrimitiveType == SchemaPrimitiveType.Enum
                ? sourceTypeSymbol.GetQualifiedNameFromCurrentSymbol(
                    primitiveTypeInfo.TypeSymbol)
                : "";
        byte enumUnderlyingByteSize = 0;
        var enumIsSigned = false;
        var useAltFormat = false;
        NumberType altFormat = default;
        if (primitiveTypeInfo.PrimitiveType == SchemaPrimitiveType.Enum &&
            primitiveTypeInfo.TypeSymbol.IsEnum(out var enumUnderlying)) {
          enumUnderlyingByteSize = (byte) SizeUtil.GetSize(enumUnderlying);
          enumIsSigned = enumUnderlying is IntegerType.SByte
                                        or IntegerType.Int16
                                        or IntegerType.Int24
                                        or IntegerType.Int32
                                        or IntegerType.Int64;
          useAltFormat = true;
          altFormat = enumUnderlying.AsNumberType();
        }
        return new IntegerMemberType(
            PrimitiveType: primitiveTypeInfo.PrimitiveType,
            IsReadOnly: primitiveTypeInfo.IsReadOnly,
            IsNullable: primitiveTypeInfo.IsNullable,
            UseAltFormat: useAltFormat,
            AltFormat: altFormat,
            EnumQualifiedName: enumQualifiedName,
            SizeOfStream: false,
            LengthOfStringMembers: EquatableArray<IMemberReference>.Empty,
            LengthOfSequenceMembers: EquatableArray<IMemberReference>.Empty,
            AccessChainToSizeOf: null,
            PointerToAttribute: null,
            EnumUnderlyingByteSize: enumUnderlyingByteSize,
            EnumIsSigned: enumIsSigned);
      }
      case INumberTypeInfo: {
        var primitiveTypeInfo =
            Asserts.CastNonnull(memberTypeInfo as IPrimitiveTypeInfo);
        return new FloatMemberType(
            PrimitiveType: primitiveTypeInfo.PrimitiveType,
            IsReadOnly: primitiveTypeInfo.IsReadOnly,
            IsNullable: primitiveTypeInfo.IsNullable,
            UseAltFormat: false,
            AltFormat: default,
            EnumQualifiedName: "",
            FixedPoint: null);
      }
      case IStringTypeInfo stringTypeInfo: {
        return new StringType(
            IsReadOnly: stringTypeInfo.IsReadOnly,
            IsNullable: stringTypeInfo.IsNullable,
            EncodingType: default,
            IsNullTerminated: false,
            LengthSourceType: default,
            ImmediateLengthType: default,
            LengthMember: null,
            ConstLength: 0,
            Terminator: default);
      }
      case IContainerTypeInfo containerTypeInfo: {
        var nonNullableTypeSymbol = containerTypeInfo.TypeSymbol.AsNonNullable();
        var nonNullableQualifiedName =
            sourceTypeSymbol.GetQualifiedNameFromCurrentSymbol(
                nonNullableTypeSymbol);

        if (IsKnownStruct(containerTypeInfo.TypeSymbol, out var knownStruct)) {
          return new KnownStructMemberType(
              IsReadOnly: containerTypeInfo.IsReadOnly,
              IsNullable: containerTypeInfo.IsNullable,
              KnownStruct: knownStruct,
              NonNullableQualifiedName: nonNullableQualifiedName);
        }

        int? staticSizeInBytes =
            nonNullableTypeSymbol is INamedTypeSymbol namedContainerSymbol &&
            SizeUtil.TryGetSizeOfContainer(namedContainerSymbol,
                                           symbolCache,
                                           out var size)
                ? size
                : null;

        var namedContainer = nonNullableTypeSymbol as INamedTypeSymbol;
        var isGenericOnly =
            nonNullableTypeSymbol.ImplementsGenericBinaryDeserializable() &&
            !nonNullableTypeSymbol.Implements<IBinaryDeserializable>();
        var usesReadNewOnly =
            isGenericOnly ||
            (namedContainer != null &&
             namedContainer.HasAttribute<BinarySchemaAttribute>() &&
             ReadNewParser.AnalyzePreMemberParse(namedContainer).UsesReadNewConstruction);
        var hasStaticReadNew =
            usesReadNewOnly ||
            (nonNullableTypeSymbol.IsBinaryDeserializable() &&
             (nonNullableTypeSymbol.HasAttribute<BinarySchemaAttribute>() ||
              nonNullableTypeSymbol.ImplementsGenericBinaryDeserializable()));

        var bulk = namedContainer != null && containerTypeInfo.TypeSymbol.IsStruct()
            ? BulkStructClassifier.Classify(namedContainer, symbolCache)
            : default;
        var isSpanFastPathReadEligible =
            namedContainer != null &&
            SpanFastPathClassifier.IsNestedSymbolEligible(
                namedContainer,
                bulk,
                forRead: true,
                symbolCache: symbolCache);
        var isSpanFastPathWriteEligible =
            namedContainer != null &&
            SpanFastPathClassifier.IsNestedSymbolEligible(
                namedContainer,
                bulk,
                forRead: false,
                symbolCache: symbolCache);

        var hasUniformSoaStride =
            staticSizeInBytes != null &&
            namedContainer != null &&
            !namedContainer.HasAttribute<BitFieldSchemaAttribute>() &&
            HasUniformSoaStride_(namedContainer);
        var hasSoaHelpers =
            namedContainer == null ||
            namedContainer.Locations.Any(l => l.IsInSource) ||
            namedContainer.HasAttribute<GenerateStructOfArraysAttribute>();
        var sourceNamed = sourceTypeSymbol as INamedTypeSymbol;
        var containerDiCtor = namedContainer != null && sourceNamed != null
            ? attributes.DiConstructorParser.TryParseContainerDiConstructor(
                namedContainer,
                sourceNamed)
            : null;
        var hasAccessibleParameterlessCtor =
            namedContainer == null ||
            attributes.DiConstructorParser.HasAccessibleParameterlessConstructor(
                namedContainer,
                sourceNamed);

        return new ContainerMemberType(
            IsReadOnly: containerTypeInfo.IsReadOnly,
            IsNullable: containerTypeInfo.IsNullable,
            IsChild: false,
            IsStruct: containerTypeInfo.TypeSymbol.IsStruct(),
            IsIndexed: containerTypeInfo.TypeSymbol.IsIndexed(),
            NonNullableQualifiedName: nonNullableQualifiedName,
            StaticSizeInBytes: staticSizeInBytes,
            ImplementsInstanceRead: !usesReadNewOnly,
            HasStaticReadNew: hasStaticReadNew,
            BulkStructKind: bulk.Kind,
            BulkComponentStride: bulk.ComponentStride,
            BulkFixedEndianness: bulk.FixedEndianness,
            BitFieldBackingType: bulk.BitFieldBackingType,
            IsSpanFastPathReadEligible: isSpanFastPathReadEligible,
            IsSpanFastPathWriteEligible: isSpanFastPathWriteEligible,
            HasUniformSoaStride: hasUniformSoaStride,
            HasSoaHelpers: hasSoaHelpers,
            DiConstructor: containerDiCtor,
            HasAccessibleParameterlessCtor: hasAccessibleParameterlessCtor);
      }
      case IGenericTypeInfo genericTypeInfo: {
        var rawConstraintTypeInfos = genericTypeInfo.ConstraintTypeInfos;
        var rawConstraintTypeSymbols = rawConstraintTypeInfos
                                       .Select(
                                           typeInfo => typeInfo.TypeSymbol)
                                       .ToArray();

        var isBinarySerializable = rawConstraintTypeSymbols.Any(
            t => t.IsBinarySerializable());
        var isBinaryDeserializable = rawConstraintTypeSymbols.Any(
            t => t.IsBinaryDeserializable());

        ITypeSymbol? constraintTypeSymbol = null;
        if (isBinarySerializable && isBinaryDeserializable) {
          constraintTypeSymbol = symbolCache.GetBinaryConvertibleTypeSymbol();
        } else if (isBinarySerializable) {
          constraintTypeSymbol = symbolCache.GetBinarySerializableTypeSymbol();
        } else if (isBinaryDeserializable) {
          constraintTypeSymbol = symbolCache.GetBinaryDeserializableTypeSymbol();
        }

        IMemberType? constraintMemberType = null;
        if (constraintTypeSymbol != null) {
          TypeInfoParser.Instance.ParseTypeSymbol(constraintTypeSymbol,
                                                  genericTypeInfo.IsReadOnly,
                                                  out var constraintTypeInfo);
          constraintMemberType =
              MemberReferenceUtil
                  .WrapTypeInfoWithMemberType(constraintTypeInfo!,
                                              sourceTypeSymbol,
                                              symbolCache);
        }

        return new GenericMemberType(
            IsReadOnly: genericTypeInfo.IsReadOnly,
            IsNullable: genericTypeInfo.IsNullable,
            ConstraintType: constraintMemberType,
            NonNullableQualifiedName:
            sourceTypeSymbol.GetQualifiedNameFromCurrentSymbol(
                genericTypeInfo.TypeSymbol.AsNonNullable()));
      }
      case ISequenceTypeInfo sequenceTypeInfo: {
        var nonNullableSequenceName =
            sourceTypeSymbol.GetQualifiedNameFromCurrentSymbol(
                sequenceTypeInfo.TypeSymbol.AsNonNullable());
        var elementQualifiedName =
            sourceTypeSymbol.GetQualifiedNameFromCurrentSymbol(
                sequenceTypeInfo.ElementTypeInfo.TypeSymbol);
        var elementNonNullableQualifiedName =
            sourceTypeSymbol.GetQualifiedNameFromCurrentSymbol(
                sequenceTypeInfo.ElementTypeInfo.TypeSymbol.AsNonNullable());

        return new SequenceMemberType(
            IsReadOnly: sequenceTypeInfo.IsReadOnly,
            IsNullable: sequenceTypeInfo.IsNullable,
            SequenceType: sequenceTypeInfo.SequenceType,
            IsLengthConst: sequenceTypeInfo.IsLengthConst,
            LengthName: sequenceTypeInfo.LengthName,
            NonNullableQualifiedName: nonNullableSequenceName,
            ElementQualifiedName: elementQualifiedName,
            ElementNonNullableQualifiedName: elementNonNullableQualifiedName,
            LengthSourceType:
            sequenceTypeInfo.IsLengthConst
                ? SequenceCountType.ReadOnly
                : sequenceTypeInfo
                  .TypeSymbol
                  .HasAttribute<RUntilEofAttribute>()
                    ? SequenceCountType.UntilEndOfStream
                    : SequenceCountType.Unspecified,
            ImmediateLengthType: default,
            LengthMember: null,
            ConstLength: 0,
            ElementType: WrapTypeInfoWithMemberType(
                sequenceTypeInfo.ElementTypeInfo,
                sourceTypeSymbol,
                symbolCache),
            PointersToElements: null,
            Until: null,
            ArrayRank: sequenceTypeInfo.ArrayRank);
      }
      case ITupleTypeInfo tupleTypeInfo: {
        var nonNullableTupleName =
            sourceTypeSymbol.GetQualifiedNameFromCurrentSymbol(
                tupleTypeInfo.TypeSymbol.AsNonNullable());
        var elements = new List<TupleElementModel>(tupleTypeInfo.Elements.Length);
        var hasUnsupportedElement = false;
        var hasUniformSoaStride = true;

        foreach (var elemInfo in tupleTypeInfo.Elements) {
          var elemNonNullableName =
              sourceTypeSymbol.GetQualifiedNameFromCurrentSymbol(
                  elemInfo.TypeSymbol.AsNonNullable());
          if (elemInfo.TypeInfo == null) {
            hasUnsupportedElement = true;
            hasUniformSoaStride = false;
            elements.Add(new TupleElementModel(
                Name: elemInfo.Name,
                NonNullableQualifiedName: elemNonNullableName,
                MemberType: null));
            continue;
          }

          var elemMemberType = WrapTypeInfoWithMemberType(
              elemInfo.TypeInfo,
              sourceTypeSymbol,
              symbolCache);
          if (!IsSupportedTupleElementMemberType_(elemMemberType)) {
            hasUnsupportedElement = true;
          }
          if (!HasUniformSoaStrideForMemberType_(elemMemberType)) {
            hasUniformSoaStride = false;
          }

          elements.Add(new TupleElementModel(
              Name: elemInfo.Name,
              NonNullableQualifiedName: elemNonNullableName,
              MemberType: elemMemberType));
        }

        return new TupleMemberType(
            IsReadOnly: tupleTypeInfo.IsReadOnly,
            IsNullable: tupleTypeInfo.IsNullable,
            NonNullableQualifiedName: nonNullableTupleName,
            Elements: elements.ToEquatableArray(),
            HasUnsupportedElement: hasUnsupportedElement,
            HasUniformSoaStride: hasUniformSoaStride);
      }

      default: throw new ArgumentOutOfRangeException(nameof(memberTypeInfo));
    }
  }

  private static bool IsSupportedTupleElementMemberType_(IMemberType memberType) {
    if (memberType.IsNullable) {
      return false;
    }

    return memberType switch {
        IPrimitiveMemberType prim => prim.PrimitiveType != SchemaPrimitiveType.Boolean,
        IKnownStructMemberType => true,
        IContainerMemberType cm => cm is { IsChild: false, IsIndexed: false },
        ITupleMemberType nested => !nested.HasUnsupportedElement,
        _ => false,
    };
  }

  internal static bool HasUniformSoaStrideForMemberType_(IMemberType memberType) {
    if (memberType.IsNullable) {
      return false;
    }

    return memberType switch {
        IPrimitiveMemberType prim =>
            prim.PrimitiveType != SchemaPrimitiveType.Boolean &&
            prim.DynamicFormatNumberChain == null &&
            prim is not IIntegerMemberType { DynamicFormatWidthChain: not null },
        IKnownStructMemberType ks =>
            ks.KnownStruct != KnownStruct.GUID &&
            ks.DynamicFormatNumberChain == null,
        IContainerMemberType cm =>
            cm.HasUniformSoaStride && cm.BitFieldBackingType == null,
        ITupleMemberType t => t.HasUniformSoaStride,
        _ => false,
    };
  }

  public static bool IsKnownStruct(this ITypeSymbol typeSymbol,
                                   out KnownStruct knownStruct) {
    if (typeSymbol is not INamedTypeSymbol) {
      knownStruct = default;
      return false;
    }

    if (typeSymbol.IsType<Vector2>()) {
      knownStruct = KnownStruct.VECTOR2;
      return true;
    }

    if (typeSymbol.IsType<Vector3>()) {
      knownStruct = KnownStruct.VECTOR3;
      return true;
    }

    if (typeSymbol.IsType<Vector4>()) {
      knownStruct = KnownStruct.VECTOR4;
      return true;
    }

    if (typeSymbol.IsType<Matrix3x2>()) {
      knownStruct = KnownStruct.MATRIX3X2;
      return true;
    }


    if (typeSymbol.IsType<Matrix4x4>()) {
      knownStruct = KnownStruct.MATRIX4X4;
      return true;
    }

    if (typeSymbol.IsType<Quaternion>()) {
      knownStruct = KnownStruct.QUATERNION;
      return true;
    }

    if (typeSymbol.IsType<Guid>()) {
      knownStruct = KnownStruct.GUID;
      return true;
    }

    knownStruct = default;
    return false;
  }

  private static bool HasUniformSoaStride_(INamedTypeSymbol namedContainer) {
    for (var cur = namedContainer;
         cur != null &&
         cur.SpecialType is not (SpecialType.System_Object or SpecialType.System_ValueType);
         cur = cur.BaseType) {
      if (cur.HasAttribute<AlignEndAttribute>() ||
          cur.HasAttribute<PadEndAttribute>() ||
          cur.HasAttribute<FixedSizeAttribute>() ||
          cur.HasAttribute<BomEndiannessAttribute>() ||
          cur.HasAttribute<ScopedSizeAttribute>() ||
          cur.HasAttribute<StreamTransformAttribute>() ||
          cur.HasAttribute<SelectStreamTransformAttribute>()) {
        return false;
      }

      if (cur.GetAttributeData<EndiannessAttribute>().Any(
              a => a.ConstructorArguments.Any(c => c.Value is string))) {
        return false;
      }

      foreach (var m in cur.GetMembers()) {
        if (m.IsStatic || m is not (IFieldSymbol or IPropertySymbol)) {
          continue;
        }
        if (m is IFieldSymbol f && f.AssociatedSymbol != null) {
          continue;
        }
        if (m.HasAttribute<IgnoreAttribute>() ||
            m.HasAttribute<InjectFromContextAttribute>() ||
            m.HasAttribute<SwitchTagAttribute>()) {
          continue;
        }
        if (m.HasAttribute<AlignStartAttribute>() ||
            m.HasAttribute<AlignEndAttribute>() ||
            m.HasAttribute<PadStartAttribute>() ||
            m.HasAttribute<PadEndAttribute>() ||
            m.HasAttribute<FixedSizeAttribute>() ||
            m.HasAttribute<SkipToPositionAttribute>() ||
            m.HasAttribute<RIfAttribute>() ||
            m.HasAttribute<RIfNotAttribute>() ||
            m.HasAttribute<RIfFlagAttribute>() ||
            m.HasAttribute<RIfNotFlagAttribute>() ||
            m.HasAttribute<RIfNotEofAttribute>() ||
            m.HasAttribute<RIfRemainingBytesAtLeastAttribute>() ||
            m.HasAttribute<NullIfAttribute>() ||
            m.HasAttribute<RAtPointerAttribute>() ||
            m.HasAttribute<RAtPointerOrNullAttribute>() ||
            m.HasAttribute<WPointerToAttribute>() ||
            m.HasAttribute<WPointerToOrNullAttribute>() ||
            m.HasAttribute<BomEndiannessAttribute>()) {
          return false;
        }
        if (m.GetAttributeData<EndiannessAttribute>().Any(
                a => a.ConstructorArguments.Any(c => c.Value is string))) {
          return false;
        }
      }
    }
    return true;
  }
}