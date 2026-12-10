using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

using Microsoft.CodeAnalysis;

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
            primitiveTypeInfo.PrimitiveType == SchemaPrimitiveType.ENUM
                ? sourceTypeSymbol.GetQualifiedNameFromCurrentSymbol(
                    primitiveTypeInfo.TypeSymbol)
                : "";
        return new IntegerMemberType(
            PrimitiveType: primitiveTypeInfo.PrimitiveType,
            IsReadOnly: primitiveTypeInfo.IsReadOnly,
            IsNullable: primitiveTypeInfo.IsNullable,
            UseAltFormat: false,
            AltFormat: default,
            EnumQualifiedName: enumQualifiedName,
            SizeOfStream: false,
            LengthOfStringMembers: EquatableArray<IMemberReference>.Empty,
            LengthOfSequenceMembers: EquatableArray<IMemberReference>.Empty,
            AccessChainToSizeOf: null,
            PointerToAttribute: null);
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
            ConstLength: 0);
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

        var usesInternalMemberPositions =
            containerTypeInfo.TypeSymbol is INamedTypeSymbol
                positionTargetSymbol &&
            ContainerUsesInternalPositions_(
                positionTargetSymbol,
                symbolCache,
                new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default));

        return new ContainerMemberType(
            IsReadOnly: containerTypeInfo.IsReadOnly,
            IsNullable: containerTypeInfo.IsNullable,
            IsChild: false,
            IsStruct: containerTypeInfo.TypeSymbol.IsStruct(),
            IsIndexed: containerTypeInfo.TypeSymbol.IsIndexed(),
            NonNullableQualifiedName: nonNullableQualifiedName,
            StaticSizeInBytes: staticSizeInBytes,
            UsesInternalMemberPositions: usesInternalMemberPositions);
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
          constraintTypeSymbol = symbolCache.BinaryConvertibleTypeSymbol;
        } else if (isBinarySerializable) {
          constraintTypeSymbol = symbolCache.BinarySerializableTypeSymbol;
        } else if (isBinaryDeserializable) {
          constraintTypeSymbol = symbolCache.BinaryDeserializableTypeSymbol;
        }

        IMemberType? constraintMemberType = null;
        if (constraintTypeSymbol != null) {
          new TypeInfoParser().ParseTypeSymbol(constraintTypeSymbol,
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
                ? SequenceLengthType.READ_ONLY
                : sequenceTypeInfo
                  .TypeSymbol
                  .HasAttribute<RUntilEofAttribute>()
                    ? SequenceLengthType.UNTIL_END_OF_STREAM
                    : SequenceLengthType.UNSPECIFIED,
            ImmediateLengthType: default,
            LengthMember: null,
            ConstLength: 0,
            ElementType: WrapTypeInfoWithMemberType(
                sequenceTypeInfo.ElementTypeInfo,
                sourceTypeSymbol,
                symbolCache),
            PointersToElements: null);
      }

      default: throw new ArgumentOutOfRangeException(nameof(memberTypeInfo));
    }
  }

  public static bool IsKnownStruct(this ITypeSymbol typeSymbol,
                                   out KnownStruct knownStruct) {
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

    knownStruct = default;
    return false;
  }

  private static bool ContainerUsesInternalPositions_(
      INamedTypeSymbol containerSymbol,
      BetterSymbolCache symbolCache,
      HashSet<INamedTypeSymbol> visited) {
    if (!visited.Add(containerSymbol)) {
      return false;
    }

    var containerBetter = symbolCache.FromType(containerSymbol);
    foreach (var member in containerSymbol.GetMembers()) {
      if (member is not (IFieldSymbol or IPropertySymbol)) {
        continue;
      }

      var memberSymbol = containerBetter.GetMember(member);
      if (memberSymbol.HasAttribute<IgnoreAttribute>() ||
          (member.Name == nameof(IChildOf<IBinaryConvertible>.Parent) &&
           containerSymbol.IsChild(out _))) {
        continue;
      }

      var memberBetter = memberSymbol;
      if (HasInternalTargetAttr_(
              containerSymbol,
              memberBetter.GetAttribute<WPointerToAttribute>()
                          ?.OtherMemberName) ||
          HasInternalTargetAttr_(
              containerSymbol,
              memberBetter.GetAttribute<WPointerToAttribute>()
                          ?.Base) ||
          HasInternalTargetAttr_(
              containerSymbol,
              memberBetter.GetAttribute<WPointerToOrNullAttribute>()
                          ?.OtherMemberName) ||
          HasInternalTargetAttr_(
              containerSymbol,
              memberBetter.GetAttribute<WPointerToOrNullAttribute>()
                          ?.Base) ||
          HasInternalTargetAttr_(
              containerSymbol,
              memberBetter.GetAttribute<PointersToElementsAttribute>()
                          ?.Base) ||
          HasInternalTargetAttr_(
              containerSymbol,
              memberBetter.GetAttribute<PointersToElementsOrNullAttribute>()
                          ?.Base) ||
          HasInternalTargetAttr_(
              containerSymbol,
              memberBetter.GetAttribute<WSizeOfMemberAttribute>()
                          ?.OtherMemberName)) {
        return true;
      }

      var typeSymbol = member switch {
          IFieldSymbol field => field.Type,
          IPropertySymbol prop => prop.Type,
          _ => null,
      };
      if (TypeContainsInternalPositions_(typeSymbol, symbolCache, visited)) {
        return true;
      }

      foreach (var attributeData in member.GetAttributes()) {
        if (attributeData.AttributeClass?.IsType<UnionCaseAttribute>() == true &&
            attributeData.ConstructorArguments.Length == 2 &&
            attributeData.ConstructorArguments[1].Value is ITypeSymbol caseType &&
            TypeContainsInternalPositions_(
                caseType,
                symbolCache,
                visited)) {
          return true;
        }
      }
    }

    return false;
  }

  private static bool HasInternalTargetAttr_(
      INamedTypeSymbol containerSymbol,
      string? targetPath) {
    if (string.IsNullOrWhiteSpace(targetPath)) {
      return false;
    }

    var firstSegment = targetPath!.Split('.')[0];
    if (firstSegment == nameof(IChildOf<IBinaryConvertible>.Parent) &&
        containerSymbol.IsChild(out _)) {
      return false;
    }

    return containerSymbol.GetMembers(firstSegment).Length > 0;
  }

  private static bool TypeContainsInternalPositions_(
      ITypeSymbol? typeSymbol,
      BetterSymbolCache symbolCache,
      HashSet<INamedTypeSymbol> visited) {
    if (typeSymbol == null) {
      return false;
    }

    if (typeSymbol is IArrayTypeSymbol arrayType) {
      return TypeContainsInternalPositions_(
          arrayType.ElementType,
          symbolCache,
          visited);
    }

    if (typeSymbol is not INamedTypeSymbol namedType) {
      return false;
    }

    if (namedType.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T &&
        namedType.TypeArguments.Length == 1) {
      return TypeContainsInternalPositions_(
          namedType.TypeArguments[0],
          symbolCache,
          visited);
    }

    if (namedType.HasAttribute<BinarySchemaAttribute>() &&
        ContainerUsesInternalPositions_(namedType, symbolCache, visited)) {
      return true;
    }

    foreach (var typeArg in namedType.TypeArguments) {
      if (TypeContainsInternalPositions_(typeArg, symbolCache, visited)) {
        return true;
      }
    }

    return false;
  }
}