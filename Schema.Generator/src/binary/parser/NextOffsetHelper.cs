using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.parser;

internal enum NextOffsetMemberStatus {
  NONE,
  INVALID_ELEMENT_TYPE,
  NOT_FOUND,
  INACCESSIBLE,
  NOT_INTEGER,
}

internal static class NextOffsetHelper {
  public static string? GetNextOffsetMemberName(IBetterSymbol memberSymbol) {
    foreach (var attrData in memberSymbol.Symbol.GetAttributeData<RNextOffsetAttribute>()) {
      if (attrData.ConstructorArguments.Length > 0 &&
          attrData.ConstructorArguments[0].Value is string name) {
        return name;
      }
    }

    return memberSymbol.GetAttribute<RNextOffsetAttribute>()?.NextOffsetMemberName;
  }

  public static bool TryResolveNextOffsetMember(
      INamedTypeSymbol containerTypeSymbol,
      ITypeSymbol elementTypeSymbol,
      string? nextOffsetMemberName,
      out ISymbol? resolvedMember,
      out IntegerType integerType,
      out NextOffsetMemberStatus status) {
    resolvedMember = null;
    integerType = IntegerType.Undefined;

    if (elementTypeSymbol.AsNonNullable() is not INamedTypeSymbol nonNullElem ||
        nonNullElem.IsAbstract ||
        nonNullElem.TypeKind == TypeKind.Interface ||
        nonNullElem.HasAttribute<BitFieldSchemaAttribute>() ||
        (!nonNullElem.HasAttribute<BinarySchemaAttribute>() &&
         !nonNullElem.Implements<IBinaryDeserializable>())) {
      status = NextOffsetMemberStatus.INVALID_ELEMENT_TYPE;
      return false;
    }

    if (string.IsNullOrWhiteSpace(nextOffsetMemberName)) {
      status = NextOffsetMemberStatus.NOT_FOUND;
      return false;
    }

    for (var cur = nonNullElem;
         cur != null &&
         cur.SpecialType is not (SpecialType.System_Object or SpecialType.System_ValueType);
         cur = cur.BaseType) {
      foreach (var m in cur.GetMembers(nextOffsetMemberName!)) {
        if (m.IsStatic) {
          continue;
        }

        ITypeSymbol? memberType = null;
        if (m is IFieldSymbol field) {
          if (field.AssociatedSymbol != null) {
            continue;
          }
          memberType = field.Type;
        } else if (m is IPropertySymbol prop &&
                   !prop.IsIndexer &&
                   !prop.IsWriteOnly &&
                   prop.GetMethod != null) {
          memberType = prop.Type;
        }

        if (memberType == null) {
          continue;
        }

        if (!IsAccessibleFrom_(m, containerTypeSymbol)) {
          status = NextOffsetMemberStatus.INACCESSIBLE;
          return false;
        }

        if (!TryMapNonNullableIntegerType_(memberType, out integerType)) {
          status = NextOffsetMemberStatus.NOT_INTEGER;
          return false;
        }

        resolvedMember = m;
        status = NextOffsetMemberStatus.NONE;
        return true;
      }
    }

    status = NextOffsetMemberStatus.NOT_FOUND;
    return false;
  }

  public static bool TryParse(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      INamedTypeSymbol containerTypeSymbol,
      IBetterSymbol memberBetterSymbol,
      ISequenceTypeInfo seqTypeInfo,
      out NextOffsetModel? model) {
    model = null;
    var attr = memberBetterSymbol.GetAttribute<RNextOffsetAttribute>();
    if (attr == null) {
      return false;
    }

    var nextOffsetMemberName = GetNextOffsetMemberName(memberBetterSymbol);
    if (!TryResolveNextOffsetMember(
            containerTypeSymbol,
            seqTypeInfo.ElementTypeInfo.TypeSymbol,
            nextOffsetMemberName,
            out var resolvedMember,
            out var integerType,
            out _) ||
        resolvedMember == null) {
      return false;
    }

    IChain<IAccessChainNode>? baseChain = null;
    if (!string.IsNullOrWhiteSpace(attr.Base)) {
      AccessChainUtil.TryGetAccessChainForRelativeMember(
          memberBetterSymbol,
          containerBetterSymbol,
          attr.Base!,
          memberBetterSymbol.Name,
          assertOrder: true,
          assertAllUseSchema: false,
          out baseChain,
          out _,
          out _,
          out var baseTypeInfo);
      if (baseTypeInfo is not IIntegerTypeInfo {
              IntegerType: not IntegerType.Undefined,
              IsNullable: false
          }) {
        baseChain = null;
      }
    }

    model = new NextOffsetModel(
        NextOffsetMemberName: nextOffsetMemberName!,
        NextOffsetIntegerType: integerType,
        NextOffsetAccessorName: resolvedMember.Name.EscapeKeyword(),
        NullValue: attr.NullValue,
        BaseChain: baseChain,
        SelfRelative: attr.SelfRelative,
        FromEnd: attr.FromEnd,
        BytesPerUnit: attr.BytesPerUnit,
        OffsetBias: attr.OffsetBias,
        PointerOrigin: attr.PointerOrigin,
        AddressMask: attr.AddressMask);
    return true;
  }

  private static bool TryMapNonNullableIntegerType_(
      ITypeSymbol memberType,
      out IntegerType integerType) {
    if (memberType.IsNullable(out _)) {
      integerType = IntegerType.Undefined;
      return false;
    }

    integerType = memberType.SpecialType switch {
        SpecialType.System_Byte => IntegerType.Byte,
        SpecialType.System_SByte => IntegerType.SByte,
        SpecialType.System_Int16 => IntegerType.Int16,
        SpecialType.System_UInt16 => IntegerType.UInt16,
        SpecialType.System_Int32 => IntegerType.Int32,
        SpecialType.System_UInt32 => IntegerType.UInt32,
        SpecialType.System_Int64 => IntegerType.Int64,
        SpecialType.System_UInt64 => IntegerType.UInt64,
        _ => IntegerType.Undefined,
    };
    return integerType != IntegerType.Undefined;
  }

  private static bool IsAccessibleFrom_(
      ISymbol member,
      INamedTypeSymbol accessorType) {
    var memberContainingType = member.ContainingType;
    if (memberContainingType == null) {
      return false;
    }

    if (memberContainingType.DeclaredAccessibility == Accessibility.Private &&
        !IsNestedInsideOrSame_(accessorType, memberContainingType)) {
      return false;
    }

    return member.DeclaredAccessibility switch {
        Accessibility.Public => true,
        Accessibility.Internal => SymbolEqualityComparer.Default.Equals(
            member.ContainingAssembly,
            accessorType.ContainingAssembly),
        Accessibility.Protected => IsDerivedFrom_(accessorType, memberContainingType) ||
                                   IsNestedInsideOrSame_(accessorType, memberContainingType),
        Accessibility.ProtectedOrInternal => SymbolEqualityComparer.Default.Equals(
                                                 member.ContainingAssembly,
                                                 accessorType.ContainingAssembly) ||
                                             IsDerivedFrom_(accessorType, memberContainingType) ||
                                             IsNestedInsideOrSame_(accessorType, memberContainingType),
        Accessibility.ProtectedAndInternal => SymbolEqualityComparer.Default.Equals(
                                                  member.ContainingAssembly,
                                                  accessorType.ContainingAssembly) &&
                                              (IsDerivedFrom_(accessorType, memberContainingType) ||
                                               IsNestedInsideOrSame_(accessorType, memberContainingType)),
        Accessibility.Private => IsNestedInsideOrSame_(accessorType, memberContainingType),
        _ => false,
    };
  }

  private static bool IsDerivedFrom_(
      INamedTypeSymbol candidate,
      INamedTypeSymbol targetBase) {
    for (var cur = candidate; cur != null; cur = cur.BaseType) {
      if (SymbolEqualityComparer.Default.Equals(cur, targetBase)) {
        return true;
      }
    }
    return false;
  }

  private static bool IsNestedInsideOrSame_(
      INamedTypeSymbol candidate,
      INamedTypeSymbol target) {
    for (var cur = candidate; cur != null; cur = cur.ContainingType) {
      if (SymbolEqualityComparer.Default.Equals(cur, target)) {
        return true;
      }
    }
    return false;
  }
}

