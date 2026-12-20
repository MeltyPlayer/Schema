using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary.attributes;
using schema.binary.parser;
using schema.binary.text;
using schema.binary.validators;
using schema.util.diagnostics;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary.bitfield;

public static class BitFieldParser {
  public static BitFieldContainerModel Parse(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol) {
    ValidatorManager.EnsureInitialized();

    var containerSymbol = containerBetterSymbol.TypedSymbol;
    var typeDecl = TypeDeclarationModel.FromSymbol(containerSymbol);
    if (containerBetterSymbol.GetAttribute<BitFieldSchemaAttribute>() is not { } bitFieldAttr) {
      return Stub(containerBetterSymbol);
    }

    var needsRead = (containerSymbol.Implements<IBinaryDeserializable>() ||
                     containerSymbol.ImplementsGenericBinaryDeserializable()) &&
                    containerSymbol.MemberNames.All(m => m != "Read");
    var needsWrite = containerSymbol.Implements<IBinarySerializable>() &&
                     containerSymbol.MemberNames.All(m => m != "Write");

    var isPartialStruct =
        containerSymbol.IsStruct() && containerSymbol.IsPartial();
    if (!isPartialStruct) {
      Report_(
          containerBetterSymbol,
          containerSymbol,
          BitFieldValidator.BITFIELD_REQUIRES_PARTIAL_STRUCT_RULE,
          containerSymbol.Name);
    }

    var currentContainingSymbol = containerBetterSymbol.GetContainingType();
    while (currentContainingSymbol != null) {
      if (!currentContainingSymbol.TypedSymbol.IsPartial()) {
        Report_(
            containerBetterSymbol,
            currentContainingSymbol.Symbol,
            GeneratedSchemaTypeMustBePartialValidator.WRAPPING_TYPE_MUST_BE_PARTIAL_RULE,
            currentContainingSymbol.Name);
      }

      currentContainingSymbol = currentContainingSymbol.GetContainingType();
    }

    if (containerSymbol.IsReadOnly) {
      Report_(
          containerBetterSymbol,
          containerSymbol,
          BitFieldValidator.BITFIELD_CANNOT_BE_READONLY_RULE,
          containerSymbol.Name);
    }

    if (containerBetterSymbol.HasAttribute<BinarySchemaAttribute>()) {
      Report_(
          containerBetterSymbol,
          containerSymbol,
          BitFieldValidator.BITFIELD_CANNOT_COMBINE_WITH_BINARY_SCHEMA_RULE,
          containerSymbol.Name);
    }

    var backingType = bitFieldAttr.BackingType;
    if (!TryGetBackingInfo_(
            backingType,
            out var backingCSharpTypeName,
            out var backingByteSize,
            out var backingBitWidth)) {
      var badBackingName = backingType.ToString();
      var rawBitFieldAttr = containerSymbol.GetAttributeData<BitFieldSchemaAttribute>()
                                           .FirstOrDefault();
      if (rawBitFieldAttr != null &&
          WireTypeSymbolConverter.TryGetTypeArgumentOrTypeof(
              rawBitFieldAttr,
              out var badTypeSymbol)) {
        badBackingName = badTypeSymbol?.ToDisplayString() ?? "<null>";
      }
      Report_(
          containerBetterSymbol,
          containerSymbol,
          BitFieldValidator.BITFIELD_BACKING_TYPE_INVALID_RULE,
          containerSymbol.Name,
          badBackingName);
      return new BitFieldContainerModel(
          containerBetterSymbol.DiagnosticModels.ToEquatableArray(),
          typeDecl,
          backingType,
          "uint",
          4,
          32,
          needsRead,
          needsWrite,
          null,
          EquatableArray<BitFieldMemberModel>.Empty);
    }

    var endiannessAttrs =
        containerBetterSymbol.GetAttributes<EndiannessAttribute>().ToArray();
    if (endiannessAttrs.Any(a => a.IsDynamic) ||
        containerBetterSymbol.HasAttribute<BomEndiannessAttribute>()) {
      Report_(
          containerBetterSymbol,
          containerSymbol,
          EndiannessValidator.BITFIELD_REQUIRES_STATIC_ENDIANNESS_RULE,
          containerSymbol.Name);
    } else if (endiannessAttrs.Length > 1 &&
               endiannessAttrs.Select(a => a.Endianness).Distinct().Count() > 1) {
      Report_(
          containerBetterSymbol,
          containerSymbol,
          EndiannessValidator.CONFLICTING_ENDIANNESS_RULE,
          containerSymbol.Name);
    }

    var rawEndiannessAttr = endiannessAttrs.FirstOrDefault(a => !a.IsDynamic);
    Endianness? endianness = rawEndiannessAttr?.Endianness;
    var isMsbFirst = bitFieldAttr.BitOrder == BitOrder.MsbFirst;

    ulong occupiedMask = 0;
    var sequentialCursor = 0;
    var accountedBitCount = 0;
    var memberModels = new List<BitFieldMemberModel>();
    var layoutEntries = new List<BitFieldLayoutEntry>();

    foreach (var staticMember in containerSymbol.GetMembers()) {
      if (!staticMember.IsStatic ||
          staticMember is not (IFieldSymbol or IPropertySymbol) ||
          staticMember.Name.Contains("<") ||
          staticMember.Name.Contains(">")) {
        continue;
      }

      if (staticMember.HasAttribute<BitsAttribute>() ||
          staticMember.HasAttribute<PadBitsAttribute>()) {
        Report_(
            containerBetterSymbol,
            staticMember,
            BitFieldValidator.BITFIELD_MEMBER_MUST_BE_PARTIAL_PROPERTY_RULE,
            staticMember.Name,
            containerSymbol.Name);
      }
    }

    foreach (var memberSymbol in containerSymbol.GetInstanceMembers()) {
      if (memberSymbol is IMethodSymbol) {
        continue;
      }

      if (memberSymbol is IPropertySymbol { IsIndexer: true }) {
        continue;
      }

      // Primary constructor params / generated backing fields.
      if (memberSymbol.Name.Contains('<') || memberSymbol.Name.Contains('>')) {
        continue;
      }

      if (memberSymbol.Name is "RawValue" or BinarySchemaOffsetsGenerator.SCHEMA_SIZE_NAME) {
        Report_(
            containerBetterSymbol,
            memberSymbol,
            BitFieldValidator.BITFIELD_RESERVED_MEMBER_NAME_RULE,
            memberSymbol.Name,
            containerSymbol.Name);
        continue;
      }

      var memberBetter = containerBetterSymbol.GetMember(memberSymbol);
      if (memberBetter.HasAttribute<IgnoreAttribute>()) {
        continue;
      }

      var bitsAttr = memberBetter.GetAttribute<BitsAttribute>();
      var padBitsAttr = memberBetter.GetAttribute<PadBitsAttribute>();

      if (bitsAttr == null) {
        if (padBitsAttr != null) {
          Report_(
              containerBetterSymbol,
              memberSymbol,
              BitFieldValidator.BITFIELD_PROPERTY_MUST_HAVE_BITS_ATTRIBUTE_RULE,
              memberSymbol.Name,
              containerSymbol.Name);
        } else {
          Report_(
              containerBetterSymbol,
              memberSymbol,
              BitFieldValidator.BITFIELD_PROPERTY_MUST_HAVE_BITS_ATTRIBUTE_RULE,
              memberSymbol.Name,
              containerSymbol.Name);
        }
        continue;
      }

      if (memberSymbol is not IPropertySymbol propSymbol ||
          !IsPartialProperty_(propSymbol) ||
          propSymbol.GetMethod == null) {
        Report_(
            containerBetterSymbol,
            memberSymbol,
            BitFieldValidator.BITFIELD_MEMBER_MUST_BE_PARTIAL_PROPERTY_RULE,
            memberSymbol.Name,
            containerSymbol.Name);
        continue;
      }

      if (!TryClassifyPropertyType_(
              containerSymbol,
              propSymbol.Type,
              out var kind,
              out var underlyingTypeName,
              out var underlyingBitWidth,
              out var underlyingIsSigned,
              out var propTypeQualifiedName)) {
        Report_(
            containerBetterSymbol,
            propSymbol,
            BitFieldValidator.BITFIELD_UNSUPPORTED_MEMBER_TYPE_RULE,
            propSymbol.Name,
            propSymbol.Type.ToDisplayString());
        continue;
      }

      var isFloatKind = kind == BitFieldMemberKind.UNORM;
      var count = bitsAttr.Count;
      if (count == 0 || count > backingBitWidth) {
        Report_(
            containerBetterSymbol,
            propSymbol,
            BitFieldValidator.BITFIELD_COUNT_OUT_OF_RANGE_RULE,
            propSymbol.Name);
        continue;
      }

      if (kind == BitFieldMemberKind.BOOL && count != 1) {
        Report_(
            containerBetterSymbol,
            propSymbol,
            BitFieldValidator.BITFIELD_BOOL_MUST_BE_ONE_BIT_RULE,
            propSymbol.Name,
            count);
        continue;
      }

      if (!isFloatKind && count > underlyingBitWidth) {
        Report_(
            containerBetterSymbol,
            propSymbol,
            BitFieldValidator.BITFIELD_COUNT_OUT_OF_RANGE_RULE,
            propSymbol.Name);
        continue;
      }

      FixedPointModel? fixedPointModel = null;
      var fixedPointAttr = memberBetter.GetAttribute<FixedPointAttribute>();
      if (fixedPointAttr != null) {
        if (!isFloatKind) {
          Report_(
              containerBetterSymbol,
              propSymbol,
              BitFieldValidator.BITFIELD_FIXED_POINT_REQUIRES_FLOAT_RULE,
              propSymbol.Name);
          continue;
        }

        var totalFpBits = fixedPointAttr.SignBits +
                          fixedPointAttr.IntegerBits +
                          fixedPointAttr.FractionBits;
        if (fixedPointAttr.SignBits < 0 ||
            fixedPointAttr.IntegerBits < 0 ||
            fixedPointAttr.FractionBits < 0 ||
            totalFpBits != count) {
          Report_(
              containerBetterSymbol,
              propSymbol,
              BitFieldValidator.BITFIELD_FIXED_POINT_BIT_COUNT_MISMATCH_RULE,
              propSymbol.Name,
              fixedPointAttr.SignBits,
              fixedPointAttr.IntegerBits,
              fixedPointAttr.FractionBits,
              count);
          continue;
        }

        kind = BitFieldMemberKind.FIXED_POINT;
        fixedPointModel = new FixedPointModel(
            fixedPointAttr.SignBits,
            fixedPointAttr.IntegerBits,
            fixedPointAttr.FractionBits,
            fixedPointAttr.IntegerType);
      } else if (isFloatKind && bitsAttr.SignExtend) {
        if (count < 2) {
          Report_(
              containerBetterSymbol,
              propSymbol,
              BitFieldValidator.BITFIELD_SNORM_MUST_BE_AT_LEAST_TWO_BITS_RULE,
              propSymbol.Name,
              count);
          continue;
        }

        kind = BitFieldMemberKind.SNORM;
      }

      var shouldSignExtend =
          kind == BitFieldMemberKind.SIGNED ||
          (kind == BitFieldMemberKind.ENUM &&
           underlyingIsSigned &&
           (bitsAttr.SignExtend || HasNegativeEnumMember_(propSymbol.Type)));

      if (shouldSignExtend && count < 2) {
        Report_(
            containerBetterSymbol,
            propSymbol,
            BitFieldValidator.BITFIELD_SIGNED_MUST_BE_AT_LEAST_TWO_BITS_RULE,
            propSymbol.Name,
            count);
        continue;
      }

      if (padBitsAttr != null && bitsAttr.HasExplicitOffset) {
        Report_(
            containerBetterSymbol,
            propSymbol,
            BitFieldValidator.BITFIELD_PAD_BITS_CANNOT_COMBINE_WITH_EXPLICIT_OFFSET_RULE,
            propSymbol.Name);
        continue;
      }

      byte lsbShift;
      if (bitsAttr.HasExplicitOffset) {
        var explicitOffset = (int) bitsAttr.Offset;
        if (explicitOffset + count > backingBitWidth) {
          Report_(
              containerBetterSymbol,
              propSymbol,
              BitFieldValidator.BITFIELD_COUNT_OUT_OF_RANGE_RULE,
              propSymbol.Name);
          continue;
        }

        lsbShift = isMsbFirst
            ? (byte) (backingBitWidth - explicitOffset - count)
            : bitsAttr.Offset;
      } else {
        var padCount = (int) (padBitsAttr?.Count ?? 0);
        if (sequentialCursor + padCount + count > backingBitWidth) {
          Report_(
              containerBetterSymbol,
              propSymbol,
              BitFieldValidator.BITFIELD_COUNT_OUT_OF_RANGE_RULE,
              propSymbol.Name);
          continue;
        }

        if (padCount > 0) {
          var padLsbStart = isMsbFirst
              ? backingBitWidth - sequentialCursor - padCount
              : sequentialCursor;
          var padMask = ComputeRangeMask_(padLsbStart, padCount);
          if ((occupiedMask & padMask) != 0) {
            Report_(
                containerBetterSymbol,
                propSymbol,
                BitFieldValidator.BITFIELD_BITS_OVERLAP_RULE,
                propSymbol.Name,
                containerSymbol.Name);
            continue;
          }
          occupiedMask |= padMask;
          accountedBitCount += padCount;
          layoutEntries.Add(new BitFieldLayoutEntry(
              IsPadding: true,
              Name: "[PadBits]",
              LsbShift: (byte) padLsbStart,
              Count: (byte) padCount,
              PropertyTypeQualifiedName: null));
        }

        var seqOffset = sequentialCursor + padCount;
        lsbShift = isMsbFirst
            ? (byte) (backingBitWidth - seqOffset - count)
            : (byte) seqOffset;
        sequentialCursor = seqOffset + count;
      }

      var rangeMask = ComputeRangeMask_(lsbShift, count);
      if ((occupiedMask & rangeMask) != 0) {
        Report_(
            containerBetterSymbol,
            propSymbol,
            BitFieldValidator.BITFIELD_BITS_OVERLAP_RULE,
            propSymbol.Name,
            containerSymbol.Name);
        continue;
      }

      occupiedMask |= rangeMask;
      accountedBitCount += count;

      var getModifierPrefix = "";
      if (propSymbol.GetMethod is { } getMethod) {
        if (getMethod.DeclaredAccessibility != Accessibility.NotApplicable &&
            getMethod.DeclaredAccessibility != propSymbol.DeclaredAccessibility) {
          getModifierPrefix += $"{FormatAccessibility_(getMethod.DeclaredAccessibility)} ";
        }
        if (getMethod.IsReadOnly) {
          getModifierPrefix += "readonly ";
        }
      }

      var setModifierPrefix = "";
      var isInitOnly = false;
      if (propSymbol.SetMethod is { } setMethod) {
        isInitOnly = setMethod.IsInitOnly;
        if (setMethod.DeclaredAccessibility != Accessibility.NotApplicable &&
            setMethod.DeclaredAccessibility != propSymbol.DeclaredAccessibility) {
          setModifierPrefix = $"{FormatAccessibility_(setMethod.DeclaredAccessibility)} ";
        }
      }

      memberModels.Add(new BitFieldMemberModel(
          AccessibilityText: FormatAccessibility_(propSymbol.DeclaredAccessibility),
          Name: propSymbol.Name,
          PropertyTypeQualifiedName: propTypeQualifiedName,
          Kind: kind,
          UnderlyingTypeName: underlyingTypeName,
          UnderlyingBitWidth: underlyingBitWidth,
          UnderlyingIsSigned: underlyingIsSigned,
          ShouldSignExtend: shouldSignExtend,
          LsbShift: lsbShift,
          Count: count,
          HasGetter: propSymbol.GetMethod != null,
          GetModifierPrefix: getModifierPrefix,
          HasSetter: propSymbol.SetMethod != null,
          SetModifierPrefix: setModifierPrefix,
          IsInitOnly: isInitOnly,
          FixedPoint: fixedPointModel));
      layoutEntries.Add(new BitFieldLayoutEntry(
          IsPadding: false,
          Name: propSymbol.Name,
          LsbShift: lsbShift,
          Count: count,
          PropertyTypeQualifiedName: propTypeQualifiedName));
    }

    if (!bitFieldAttr.AllowUnusedBits &&
        accountedBitCount != backingBitWidth &&
        containerBetterSymbol.DiagnosticModels.Count == 0) {
      Report_(
          containerBetterSymbol,
          containerSymbol,
          BitFieldValidator.BITFIELD_UNUSED_BITS_RULE,
          containerSymbol.Name,
          accountedBitCount,
          backingBitWidth);
    }

    return new BitFieldContainerModel(
        containerBetterSymbol.DiagnosticModels.ToEquatableArray(),
        typeDecl,
        backingType,
        backingCSharpTypeName,
        backingByteSize,
        backingBitWidth,
        needsRead,
        needsWrite,
        endianness,
        memberModels.ToEquatableArray(),
        bitFieldAttr.BitOrder,
        layoutEntries.ToEquatableArray());
  }

  public static BitFieldContainerModel Stub(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol) {
    var containerSymbol = containerBetterSymbol.TypedSymbol;
    return new BitFieldContainerModel(
        containerBetterSymbol.DiagnosticModels.ToEquatableArray(),
        TypeDeclarationModel.FromSymbol(containerSymbol),
        IntegerType.UInt32,
        "uint",
        4,
        32,
        false,
        false,
        null,
        EquatableArray<BitFieldMemberModel>.Empty);
  }

  private static void Report_(
      IBetterSymbol<INamedTypeSymbol> reporter,
      ISymbol targetSymbol,
      Rule rule,
      params object[] args) {
    reporter.ReportDiagnosticModel(
        DiagnosticModel.Create(
            rule.DiagnosticDescriptor,
            targetSymbol.Locations.FirstOrDefault() ?? Location.None,
            args.Select(a => a?.ToString() ?? "").ToArray()));
  }

  private static ulong ComputeRangeMask_(int lsbShift, int count) {
    var widthMask = count >= 64 ? ulong.MaxValue : ((1UL << count) - 1);
    return lsbShift >= 64 ? 0UL : widthMask << lsbShift;
  }

  private static bool TryGetBackingInfo_(
      IntegerType backingType,
      out string csharpTypeName,
      out int byteSize,
      out int bitWidth) {
    switch (backingType) {
      case IntegerType.Byte:
        csharpTypeName = "byte";
        byteSize = 1;
        bitWidth = 8;
        return true;
      case IntegerType.UInt16:
        csharpTypeName = "ushort";
        byteSize = 2;
        bitWidth = 16;
        return true;
      case IntegerType.UInt24:
        csharpTypeName = "uint";
        byteSize = 3;
        bitWidth = 24;
        return true;
      case IntegerType.UInt32:
        csharpTypeName = "uint";
        byteSize = 4;
        bitWidth = 32;
        return true;
      case IntegerType.UInt64:
        csharpTypeName = "ulong";
        byteSize = 8;
        bitWidth = 64;
        return true;
      default:
        csharpTypeName = "";
        byteSize = 0;
        bitWidth = 0;
        return false;
    }
  }

  private static bool TryClassifyPropertyType_(
      INamedTypeSymbol containerSymbol,
      ITypeSymbol typeSymbol,
      out BitFieldMemberKind kind,
      out string? underlyingTypeName,
      out int underlyingBitWidth,
      out bool underlyingIsSigned,
      out string qualifiedName) {
    if (typeSymbol.NullableAnnotation == NullableAnnotation.Annotated ||
        typeSymbol.IsType(typeof(Nullable<>))) {
      kind = default;
      underlyingTypeName = null;
      underlyingBitWidth = 0;
      underlyingIsSigned = false;
      qualifiedName = "";
      return false;
    }

    if (typeSymbol.IsEnum(out var enumUnderlying)) {
      kind = BitFieldMemberKind.ENUM;
      qualifiedName = containerSymbol.GetQualifiedNameFromCurrentSymbol(typeSymbol);
      return TryGetIntInfoFromSchemaInt_(
          enumUnderlying,
          out underlyingTypeName,
          out underlyingBitWidth,
          out underlyingIsSigned);
    }

    switch (typeSymbol.SpecialType) {
      case SpecialType.System_Boolean:
        kind = BitFieldMemberKind.BOOL;
        qualifiedName = "bool";
        underlyingTypeName = "bool";
        underlyingBitWidth = 1;
        underlyingIsSigned = false;
        return true;
      case SpecialType.System_Byte:
        kind = BitFieldMemberKind.UNSIGNED;
        qualifiedName = "byte";
        underlyingTypeName = "byte";
        underlyingBitWidth = 8;
        underlyingIsSigned = false;
        return true;
      case SpecialType.System_SByte:
        kind = BitFieldMemberKind.SIGNED;
        qualifiedName = "sbyte";
        underlyingTypeName = "sbyte";
        underlyingBitWidth = 8;
        underlyingIsSigned = true;
        return true;
      case SpecialType.System_UInt16:
        kind = BitFieldMemberKind.UNSIGNED;
        qualifiedName = "ushort";
        underlyingTypeName = "ushort";
        underlyingBitWidth = 16;
        underlyingIsSigned = false;
        return true;
      case SpecialType.System_Int16:
        kind = BitFieldMemberKind.SIGNED;
        qualifiedName = "short";
        underlyingTypeName = "short";
        underlyingBitWidth = 16;
        underlyingIsSigned = true;
        return true;
      case SpecialType.System_UInt32:
        kind = BitFieldMemberKind.UNSIGNED;
        qualifiedName = "uint";
        underlyingTypeName = "uint";
        underlyingBitWidth = 32;
        underlyingIsSigned = false;
        return true;
      case SpecialType.System_Int32:
        kind = BitFieldMemberKind.SIGNED;
        qualifiedName = "int";
        underlyingTypeName = "int";
        underlyingBitWidth = 32;
        underlyingIsSigned = true;
        return true;
      case SpecialType.System_UInt64:
        kind = BitFieldMemberKind.UNSIGNED;
        qualifiedName = "ulong";
        underlyingTypeName = "ulong";
        underlyingBitWidth = 64;
        underlyingIsSigned = false;
        return true;
      case SpecialType.System_Int64:
        kind = BitFieldMemberKind.SIGNED;
        qualifiedName = "long";
        underlyingTypeName = "long";
        underlyingBitWidth = 64;
        underlyingIsSigned = true;
        return true;
      case SpecialType.System_Single:
        kind = BitFieldMemberKind.UNORM;
        qualifiedName = "float";
        underlyingTypeName = "float";
        underlyingBitWidth = 32;
        underlyingIsSigned = false;
        return true;
      case SpecialType.System_Double:
        kind = BitFieldMemberKind.UNORM;
        qualifiedName = "double";
        underlyingTypeName = "double";
        underlyingBitWidth = 64;
        underlyingIsSigned = false;
        return true;
      default:
        if (IsSystemHalf_(typeSymbol)) {
          kind = BitFieldMemberKind.UNORM;
          qualifiedName = "System.Half";
          underlyingTypeName = "System.Half";
          underlyingBitWidth = 16;
          underlyingIsSigned = false;
          return true;
        }
        kind = default;
        qualifiedName = "";
        underlyingTypeName = null;
        underlyingBitWidth = 0;
        underlyingIsSigned = false;
        return false;
    }
  }

  private static bool IsSystemHalf_(ITypeSymbol typeSymbol)
    => typeSymbol is INamedTypeSymbol {
        Name: "Half",
        ContainingNamespace: {
            Name: "System",
            ContainingNamespace.IsGlobalNamespace: true
        }
    };

  private static bool TryGetIntInfoFromSchemaInt_(
      IntegerType intType,
      out string csharpTypeName,
      out int bitWidth,
      out bool isSigned) {
    switch (intType) {
      case IntegerType.Byte:
        csharpTypeName = "byte"; bitWidth = 8; isSigned = false; return true;
      case IntegerType.SByte:
        csharpTypeName = "sbyte"; bitWidth = 8; isSigned = true; return true;
      case IntegerType.UInt16:
        csharpTypeName = "ushort"; bitWidth = 16; isSigned = false; return true;
      case IntegerType.Int16:
        csharpTypeName = "short"; bitWidth = 16; isSigned = true; return true;
      case IntegerType.UInt32:
        csharpTypeName = "uint"; bitWidth = 32; isSigned = false; return true;
      case IntegerType.Int32:
        csharpTypeName = "int"; bitWidth = 32; isSigned = true; return true;
      case IntegerType.UInt64:
        csharpTypeName = "ulong"; bitWidth = 64; isSigned = false; return true;
      case IntegerType.Int64:
        csharpTypeName = "long"; bitWidth = 64; isSigned = true; return true;
      default:
        csharpTypeName = ""; bitWidth = 0; isSigned = false; return false;
    }
  }

  private static string FormatAccessibility_(Accessibility accessibility)
    => accessibility switch {
        Accessibility.Public             => "public",
        Accessibility.Internal           => "internal",
        Accessibility.Private            => "private",
        Accessibility.Protected          => "protected",
        Accessibility.ProtectedOrInternal => "protected internal",
        Accessibility.ProtectedAndInternal => "private protected",
        _                                => "public",
    };

  private static bool HasNegativeEnumMember_(ITypeSymbol enumType) {
    foreach (var member in enumType.GetMembers().OfType<IFieldSymbol>()) {
      if (!member.IsConst || member.ConstantValue == null) {
        continue;
      }

      switch (member.ConstantValue) {
        case sbyte sb when sb < 0:
        case short sh when sh < 0:
        case int i when i < 0:
        case long l when l < 0:
          return true;
      }
    }

    return false;
  }

  private static bool IsPartialProperty_(IPropertySymbol propSymbol)
    => propSymbol.DeclaringSyntaxReferences.Any(
        r => r.GetSyntax() is PropertyDeclarationSyntax propDecl &&
             propDecl.Modifiers.Any(
                 m => m.IsKind(SyntaxKind.PartialKeyword)));
}
