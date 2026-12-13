using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary.parser;
using schema.util.diagnostics;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.attributes;

internal static class ExtensionFeatureParsers {
  public static TransformModel? ParseTransform(
      IBetterSymbol targetSymbol,
      INamedTypeSymbol containerSymbol) {
    var attrData = targetSymbol.Symbol
                               .GetAttributeData<TransformAttribute>()
                               .FirstOrDefault();
    if (attrData == null) {
      return null;
    }

    if (!WireTypeSymbolConverter.TryGetTypeArgumentOrTypeof(
            attrData,
            out var rawType) ||
        rawType == null) {
      return new TransformModel("", IsValid: false);
    }

    var transformType = rawType.AsNonNullable();
    var qualified = containerSymbol.GetQualifiedNameFromCurrentSymbol(transformType);
    var isValid =
        transformType is INamedTypeSymbol named &&
        named.TypeKind is TypeKind.Class or TypeKind.Struct &&
        !named.IsAbstract &&
        !named.IsUnboundGenericType &&
        named.Implements<IBinaryTransform>() &&
        HasAccessibleParameterlessCtor_(named);
    return new TransformModel(qualified, isValid);
  }

  public static ConverterMemberType? TryParseConverter(
      IBetterSymbol memberSymbol,
      ITypeInfo memberTypeInfo,
      INamedTypeSymbol containerSymbol) {
    var attrData = memberSymbol.Symbol
                               .GetAttributeData<BinaryConverterAttribute>()
                               .FirstOrDefault();
    if (attrData == null) {
      return null;
    }

    var memberQualified =
        containerSymbol.GetQualifiedNameFromCurrentSymbol(memberTypeInfo.TypeSymbol);

    if (!WireTypeSymbolConverter.TryGetTypeArgumentOrTypeof(
            attrData,
            out var rawConverterType) ||
        rawConverterType == null) {
      return new ConverterMemberType(
          memberTypeInfo.IsReadOnly,
          memberTypeInfo.IsNullable,
          memberQualified,
          "",
          IsConverterValid: false);
    }

    var converterType = rawConverterType.AsNonNullable();
    var converterQualified =
        containerSymbol.GetQualifiedNameFromCurrentSymbol(converterType);

    var isValid = false;
    if (converterType is INamedTypeSymbol namedConverter &&
        namedConverter.TypeKind is TypeKind.Class or TypeKind.Struct &&
        !namedConverter.IsAbstract &&
        !namedConverter.IsUnboundGenericType &&
        HasAccessibleParameterlessCtor_(namedConverter)) {
      isValid = namedConverter.AllInterfaces.Any(iface =>
          iface.Name == "IBinaryConverter" &&
          iface.TypeArguments.Length == 1 &&
          SymbolEqualityComparer.Default.Equals(
              iface.TypeArguments[0],
              memberTypeInfo.TypeSymbol));
    }

    return new ConverterMemberType(
        memberTypeInfo.IsReadOnly,
        memberTypeInfo.IsNullable,
        memberQualified,
        converterQualified,
        IsConverterValid: isValid);
  }

  public static IMemberType ParseChecksum(
      IBetterSymbol memberBetterSymbol,
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      ITypeInfo memberTypeInfo,
      IMemberType memberType) {
    var attr = memberBetterSymbol.GetAttribute<WChecksumAttribute>();
    if (attr == null ||
        memberTypeInfo is not IIntegerTypeInfo ||
        memberType is not IntegerMemberType intMember) {
      return memberType;
    }

    var containerSymbol = containerBetterSymbol.TypedSymbol;
    var computeMethod = FindChecksumMethod_(containerSymbol, attr.ComputeMethodName);
    var hasInvalidCompute = computeMethod == null;
    var isComputeStatic = computeMethod?.IsStatic ?? false;
    var returnsLong =
        computeMethod?.ReturnType.SpecialType == SpecialType.System_Int64;

    var hasValidStart =
        AccessChainUtil.TryGetAccessChainForRelativeMember(
            NullDiagnosticReporter.INSTANCE,
            containerBetterSymbol,
            attr.StartMemberName,
            memberBetterSymbol.Name,
            assertOrder: false,
            assertAllUseSchema: true,
            out var startChain);

    IChain<IAccessChainNode>? endChain = null;
    var hasValidEnd = true;
    if (!string.IsNullOrWhiteSpace(attr.EndMember)) {
      hasValidEnd =
          AccessChainUtil.TryGetAccessChainForRelativeMember(
              NullDiagnosticReporter.INSTANCE,
              containerBetterSymbol,
              attr.EndMember!,
              memberBetterSymbol.Name,
              assertOrder: false,
              assertAllUseSchema: true,
              out endChain);
    }

    var hasInvalidTarget = !hasValidStart || !hasValidEnd;
    if (hasInvalidTarget || startChain == null) {
      return intMember with {
          Checksum = new ChecksumModel(
              attr.ComputeMethodName,
              isComputeStatic,
              returnsLong,
              startChain!,
              endChain,
              HasInvalidCompute: hasInvalidCompute,
              HasInvalidTarget: true),
      };
    }

    AccessChainUtil.AssertAllNodesInTypeChainUntilTargetUseBinarySchema(
        memberBetterSymbol,
        startChain);
    if (endChain != null) {
      AccessChainUtil.AssertAllNodesInTypeChainUntilTargetUseBinarySchema(
          memberBetterSymbol,
          endChain);
    }

    return intMember with {
        Checksum = new ChecksumModel(
            attr.ComputeMethodName,
            isComputeStatic,
            returnsLong,
            startChain,
            endChain,
            HasInvalidCompute: hasInvalidCompute,
            HasInvalidTarget: false),
    };
  }

  public static ValidateRangeModel? ParseValidateRange(
      IBetterSymbol memberSymbol,
      IMemberType memberType) {
    var attrData = memberSymbol.Symbol
                               .GetAttributeData<ValidateRangeAttribute>()
                               .FirstOrDefault();
    if (attrData == null || attrData.ConstructorArguments.Length != 2) {
      return null;
    }

    var minArg = attrData.ConstructorArguments[0].Value;
    var maxArg = attrData.ConstructorArguments[1].Value;
    if (minArg == null ||
        maxArg == null ||
        memberType is not IPrimitiveMemberType {
            PrimitiveType: not (SchemaPrimitiveType.Boolean
                            or SchemaPrimitiveType.Char
                            or SchemaPrimitiveType.Enum
                            or SchemaPrimitiveType.Undefined)
        }) {
      return new ValidateRangeModel("", "", IsValid: false);
    }

    if (!UntilHelper.TryFormatSentinelLiteral(minArg, memberType, out var minLit, out _) ||
        !UntilHelper.TryFormatSentinelLiteral(maxArg, memberType, out var maxLit, out _)) {
      return new ValidateRangeModel("", "", IsValid: false);
    }

    var isOrderedValid = true;
    try {
      var minDec = Convert.ToDouble(minArg, CultureInfo.InvariantCulture);
      var maxDec = Convert.ToDouble(maxArg, CultureInfo.InvariantCulture);
      if (double.IsNaN(minDec) || double.IsNaN(maxDec) || minDec > maxDec) {
        isOrderedValid = false;
      }
    } catch {
      isOrderedValid = false;
    }

    return new ValidateRangeModel(minLit!, maxLit!, isOrderedValid);
  }

  public static EquatableArray<AssertMethodModel> ParseAssertMethods(
      IBetterSymbol targetSymbol,
      INamedTypeSymbol containerSymbol,
      ITypeSymbol? memberTypeSymbol) {
    var results = new List<AssertMethodModel>();
    foreach (var attr in targetSymbol.GetAttributes<AssertAttribute>()) {
      var methodName = attr.PredicateMethodName;
      if (string.IsNullOrWhiteSpace(methodName)) {
        results.Add(new AssertMethodModel("", false, false, IsValid: false));
        continue;
      }

      var matched = FindAssertMethod_(containerSymbol, methodName, memberTypeSymbol);
      if (matched == null) {
        results.Add(new AssertMethodModel(methodName, false, false, IsValid: false));
      } else {
        results.Add(new AssertMethodModel(
            matched.Name,
            matched.Parameters.Length == 1,
            matched.IsStatic,
            IsValid: true));
      }
    }
    return results.ToEquatableArray();
  }

  public static (bool IsBlittable, BlittableErrorFlags Errors) AnalyzeBlittable(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      IReadOnlyList<(ISchemaMember Member, IBetterSymbol BetterSymbol, ITypeInfo? TypeInfo, BoundMemberAttributes? BoundAttributes)> membersWithSymbols,
      bool hasBasePositionScope,
      EndiannessModel? endianness,
      AlignEndModel? alignEnd,
      uint? padEnd,
      int emitQueuesCount,
      int expectationsCount,
      ChunkLoopModel? chunkLoop,
      TransformModel? containerTransform) {
    var containerSymbol = containerBetterSymbol.TypedSymbol;
    if (!containerSymbol.Implements<IBinaryBlittable>()) {
      return (false, BlittableErrorFlags.NONE);
    }

    var errors = BlittableErrorFlags.NONE;
    if (!containerSymbol.IsValueType || !containerSymbol.IsUnmanagedType) {
      errors |= BlittableErrorFlags.NOT_UNMANAGED_STRUCT;
    }

    if (!HasSequentialPack1Layout_(containerSymbol)) {
      errors |= BlittableErrorFlags.MISSING_SEQUENTIAL_PACK1_LAYOUT;
    }

    if (hasBasePositionScope ||
        endianness != null ||
        alignEnd != null ||
        padEnd != null ||
        emitQueuesCount > 0 ||
        expectationsCount > 0 ||
        chunkLoop != null ||
        containerTransform != null) {
      errors |= BlittableErrorFlags.HAS_UNSUPPORTED_MEMBERS_OR_MODIFIERS;
    }

    var hasMember = false;
    foreach (var (member, _, _, _) in membersWithSymbols) {
      if (member is ISchemaMethodMember or ISchemaProvideMember) {
        errors |= BlittableErrorFlags.HAS_UNSUPPORTED_MEMBERS_OR_MODIFIERS;
        continue;
      }

      if (member is not ISchemaValueMember vm) {
        continue;
      }
      if (vm.IsSkipped) {
        continue;
      }

      hasMember = true;
      if (vm.IsNotEof ||
          vm.IsChunkMember ||
          vm.If != null ||
          vm.Offset != null ||
          vm.ScopedSize != null ||
          vm.QueueName != null ||
          vm.Transform != null ||
          vm.AlignStart != null ||
          vm.AlignEnd != null ||
          vm.PadStart != null ||
          vm.PadEnd != null ||
          vm.Endianness != null ||
          vm.IsPosition ||
          vm.IsShared ||
          vm.Expectations.Count > 0 ||
          !IsMemberTypeBlittable_(vm.MemberType)) {
        errors |= BlittableErrorFlags.HAS_UNSUPPORTED_MEMBERS_OR_MODIFIERS;
      }
    }

    if (!hasMember) {
      errors |= BlittableErrorFlags.HAS_UNSUPPORTED_MEMBERS_OR_MODIFIERS;
    }

    return (errors == BlittableErrorFlags.NONE, errors);
  }

  private static bool IsMemberTypeBlittable_(IMemberType memberType) {
    if (memberType.IsNullable || memberType.IsReadOnly) {
      return false;
    }

    switch (memberType) {
      case IIntegerMemberType intMem:
        if (intMem.DynamicFormatWidthChain != null ||
            intMem.BomBigEndian != null ||
            intMem.PointerToAttribute != null ||
            intMem.AccessChainToSizeOf != null ||
            intMem.SizeOfStream ||
            intMem.SizeOfBasePositionScope ||
            intMem.Checksum != null ||
            intMem.HasValueMembers.Count > 0 ||
            intMem.LengthOfSequenceMembers.Count > 0 ||
            intMem.ByteLengthOfSequenceMembers.Count > 0 ||
            intMem.LengthOfStringMembers.Count > 0 ||
            intMem.ByteLengthOfStringMembers.Count > 0) {
          return false;
        }
        if (intMem.PrimitiveType == SchemaPrimitiveType.Enum) {
          return true;
        }
        return !intMem.UseAltFormat &&
               intMem.PrimitiveType is SchemaPrimitiveType.Byte
                                    or SchemaPrimitiveType.SByte
                                    or SchemaPrimitiveType.Int16
                                    or SchemaPrimitiveType.UInt16
                                    or SchemaPrimitiveType.Int32
                                    or SchemaPrimitiveType.UInt32
                                    or SchemaPrimitiveType.Int64
                                    or SchemaPrimitiveType.UInt64;
      case IFloatMemberType floatMem:
        return floatMem.FixedPoint == null &&
               !floatMem.UseAltFormat &&
               floatMem.PrimitiveType is SchemaPrimitiveType.Single
                                      or SchemaPrimitiveType.Double;
      case IKnownStructMemberType knownMem:
        return !knownMem.IsColumnMajor &&
               knownMem.NumberFormat is NumberType.Undefined or NumberType.Single;
      case IContainerMemberType contMem:
        return contMem.IsStruct && contMem.IsBlittable && !contMem.IsChild;
      default:
        return false;
    }
  }

  private static bool HasSequentialPack1Layout_(INamedTypeSymbol symbol) {
    foreach (var attr in symbol.GetAttributes()) {
      if (attr.AttributeClass?.Name == nameof(StructLayoutAttribute) &&
          attr.ConstructorArguments.Length > 0 &&
          attr.ConstructorArguments[0].Value is int kind &&
          kind == (int) LayoutKind.Sequential) {
        foreach (var namedArg in attr.NamedArguments) {
          if (namedArg.Key == nameof(StructLayoutAttribute.Pack) &&
              namedArg.Value.Value is int pack &&
              pack == 1) {
            return true;
          }
        }
      }
    }

    foreach (var syntaxRef in symbol.DeclaringSyntaxReferences) {
      if (syntaxRef.GetSyntax() is not TypeDeclarationSyntax tds) {
        continue;
      }

      foreach (var attrList in tds.AttributeLists) {
        foreach (var attrSyntax in attrList.Attributes) {
          var nameText = attrSyntax.Name.ToString();
          if (!nameText.EndsWith("StructLayout", StringComparison.Ordinal) &&
              !nameText.EndsWith("StructLayoutAttribute", StringComparison.Ordinal)) {
            continue;
          }

          var args = attrSyntax.ArgumentList?.Arguments;
          if (args == null || args.Value.Count < 2) {
            continue;
          }

          var firstText = args.Value[0].ToString();
          var hasSequential = firstText.EndsWith("Sequential", StringComparison.Ordinal) ||
                              firstText == "0";
          if (!hasSequential) {
            continue;
          }

          foreach (var arg in args.Value.Skip(1)) {
            if (arg.NameEquals?.Name.Identifier.ValueText == "Pack" &&
                arg.Expression.ToString() == "1") {
              return true;
            }
          }
        }
      }
    }

    return false;
  }

  private static IMethodSymbol? FindChecksumMethod_(
      INamedTypeSymbol containerSymbol,
      string methodName) {
    var current = containerSymbol;
    while (current != null && current.SpecialType != SpecialType.System_Object) {
      foreach (var m in current.GetMembers(methodName).OfType<IMethodSymbol>()) {
        if (m.Parameters.Length == 1 &&
            m.Parameters[0].Type is INamedTypeSymbol { Name: "ReadOnlySpan", TypeArguments.Length: 1 } spanType &&
            spanType.TypeArguments[0].SpecialType == SpecialType.System_Byte &&
            m.ReturnType.SpecialType is SpecialType.System_Byte
                                     or SpecialType.System_SByte
                                     or SpecialType.System_Int16
                                     or SpecialType.System_UInt16
                                     or SpecialType.System_Int32
                                     or SpecialType.System_UInt32
                                     or SpecialType.System_Int64
                                     or SpecialType.System_UInt64) {
          return m;
        }
      }
      current = current.BaseType;
    }
    return null;
  }

  private static IMethodSymbol? FindAssertMethod_(
      INamedTypeSymbol containerSymbol,
      string methodName,
      ITypeSymbol? memberTypeSymbol) {
    IMethodSymbol? fallbackZeroArg = null;
    var current = containerSymbol;
    while (current != null && current.SpecialType != SpecialType.System_Object) {
      foreach (var m in current.GetMembers(methodName).OfType<IMethodSymbol>()) {
        if (m.ReturnType.SpecialType != SpecialType.System_Boolean) {
          continue;
        }

        if (memberTypeSymbol != null &&
            m.Parameters.Length == 1 &&
            SymbolEqualityComparer.Default.Equals(m.Parameters[0].Type, memberTypeSymbol)) {
          return m;
        }

        if (m.Parameters.Length == 0 && fallbackZeroArg == null) {
          fallbackZeroArg = m;
        }
      }
      current = current.BaseType;
    }
    return fallbackZeroArg;
  }

  private static bool HasAccessibleParameterlessCtor_(INamedTypeSymbol type)
    => type.TypeKind == TypeKind.Struct ||
       type.InstanceConstructors.Any(c =>
           c.Parameters.Length == 0 &&
           c.DeclaredAccessibility is Accessibility.Public or Accessibility.Internal);
}
