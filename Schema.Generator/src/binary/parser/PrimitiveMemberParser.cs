using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.util.symbols;


namespace schema.binary.parser;

internal static class PrimitiveMemberParser {
  private static readonly IAttributeParser[] OUTER_PARSERS_ = [
      new FixedPointParser(),
      new WLengthOfSequenceParser(),
      new WLengthOfStringParser(),
      new WHasValueParser(),
      new WPointerToParser(),
      new WSizeOfMemberParser(),
  ];

  public static IMemberType ParseOuterAttributes(
      IBetterSymbol memberBetterSymbol,
      ITypeInfo memberTypeInfo,
      IMemberType memberType,
      BoundMemberAttributes boundAttributes) {
    foreach (var parser in OUTER_PARSERS_) {
      memberType = parser.ParseIntoMemberType(
          memberBetterSymbol,
          memberTypeInfo,
          memberType,
          boundAttributes);
    }

    if (memberBetterSymbol.GetAttribute<WSizeOfStreamAttribute>() is { } streamSizeAttr &&
        memberTypeInfo is IIntegerTypeInfo &&
        memberType is IntegerMemberType integerMemberType) {
      memberType = integerMemberType with {
          SizeOfStream = true,
          SizeOfStreamBytesPerUnit = streamSizeAttr.BytesPerUnit,
          SizeOfStreamIncludedHeaderBytes = streamSizeAttr.IncludedHeaderBytes,
      };
    }

    if (memberBetterSymbol.GetAttribute<WSizeOfBasePositionScopeAttribute>() is { } baseScopeSizeAttr &&
        memberTypeInfo is IIntegerTypeInfo &&
        memberType is IntegerMemberType integerMemberType2) {
      memberType = integerMemberType2 with {
          SizeOfBasePositionScope = true,
          SizeOfBasePositionScopeBytesPerUnit = baseScopeSizeAttr.BytesPerUnit,
          SizeOfBasePositionScopeIncludedHeaderBytes = baseScopeSizeAttr.IncludedHeaderBytes,
      };
    }

    if (memberBetterSymbol.GetAttribute<BomEndiannessAttribute>() is { } bomAttr &&
        !memberType.IsNullable &&
        memberType is IntegerMemberType integerMemberType3 &&
        ((integerMemberType3.PrimitiveType == SchemaPrimitiveType.Enum &&
          memberTypeInfo.TypeSymbol.IsType<Endianness>()) ||
         integerMemberType3.PrimitiveType == SchemaPrimitiveType.UInt16)) {
      memberType = integerMemberType3 with {
          BomBigEndian = bomAttr.BigEndianBom,
      };
    }

    return memberType;
  }

  public static IMemberType ParsePostFormatAttributes(
      IBetterSymbol memberBetterSymbol,
      ITypeInfo memberTypeInfo,
      IMemberType memberType,
      BoundMemberAttributes boundAttributes) {
    var hasValueFlags = boundAttributes.GetHasValueFlags(
        memberTypeInfo,
        memberType,
        out var flagStatus);
    if ((hasValueFlags.Count > 0 || flagStatus != HasValueFlagValidationStatus.OK) &&
        memberType is IntegerMemberType flagIntType) {
      memberType = flagIntType with {
          HasValueFlags = hasValueFlags,
          HasInvalidHasValueFlags = flagStatus != HasValueFlagValidationStatus.OK,
      };
    }

    var nullIf = boundAttributes.GetNullIf(
        memberTypeInfo,
        memberType,
        out var nullIfStatus);
    if (nullIf != null && nullIfStatus == NullIfValidationStatus.OK) {
      memberType = memberType switch {
          IntegerMemberType im => im with { NullIf = nullIf },
          FloatMemberType fm   => fm with { NullIf = nullIf },
          _                    => memberType,
      };
    }

    return memberType;
  }

  public static IMemberType ApplyElementFormats(
      IBetterSymbol memberBetterSymbol,
      ITypeInfo targetTypeInfo,
      IMemberType targetMemberType,
      IBetterSymbol<INamedTypeSymbol>? containerBetterSymbol = null) {
    if (targetTypeInfo is ISequenceTypeInfo nestedSeqTypeInfo &&
        targetMemberType is SequenceMemberType nestedSeqMemberType) {
      var updatedInnerElem = ApplyElementFormats(
          memberBetterSymbol,
          nestedSeqTypeInfo.ElementTypeInfo,
          nestedSeqMemberType.ElementType,
          containerBetterSymbol);
      return nestedSeqMemberType with { ElementType = updatedInnerElem };
    }

    if (memberBetterSymbol.HasAttribute<ColumnMajorAttribute>() &&
        targetMemberType is KnownStructMemberType {
            KnownStruct: KnownStruct.MATRIX4X4 or KnownStruct.MATRIX3X2
        } knownStructMember) {
      targetMemberType = knownStructMember with { IsColumnMajor = true };
    }

    var targetPrimitiveType = SchemaPrimitiveType.Undefined;
    if (targetMemberType is IPrimitiveMemberType primitiveType) {
      targetPrimitiveType = primitiveType.PrimitiveType;
    }

    var formatNumberType = NumberType.Undefined;
    var formatIntegerType = IntegerType.Undefined;

    if (targetTypeInfo.TypeSymbol.IsEnum(out var underlyingType)) {
      formatIntegerType = underlyingType;
    }

    var numberFormatAttribute =
        memberBetterSymbol.GetAttribute<NumberFormatAttribute>();
    if (numberFormatAttribute != null) {
      formatNumberType = numberFormatAttribute.NumberType;

      var isSupportedKnownStruct =
          targetMemberType is KnownStructMemberType ksMember &&
          SchemaTypeSpec.TryGetKnownStructComponentCount(ksMember.KnownStruct, out _);
      var isSupportedPrimitive =
          targetMemberType is IPrimitiveMemberType &&
          targetPrimitiveType.CanBeReadAsNumber();
      if (!isSupportedKnownStruct && !isSupportedPrimitive) {
        memberBetterSymbol.ReportDiagnostic(Rules.UnexpectedAttribute);
      } else if (numberFormatAttribute.FormatMemberName is { } formatMemberName &&
                 containerBetterSymbol != null) {
        if (targetMemberType is IntegerMemberType {
                PrimitiveType: SchemaPrimitiveType.Boolean or SchemaPrimitiveType.Enum
            }) {
          memberBetterSymbol.ReportDiagnostic(Rules.UnexpectedAttribute);
        } else {
          var isValidFormatChain =
              AccessChainUtil.TryGetAccessChainForRelativeMember(
                  memberBetterSymbol,
                  containerBetterSymbol,
                  formatMemberName,
                  memberBetterSymbol.Name,
                  assertOrder: true,
                  assertAllUseSchema: false,
                  out var formatChain,
                  out _,
                  out var formatTypeSymbol,
                  out _) &&
              formatTypeSymbol.IsType<NumberType>();
          return targetMemberType switch {
              KnownStructMemberType ks => isValidFormatChain
                  ? ks with { DynamicFormatNumberChain = formatChain }
                  : ks with { HasInvalidDynamicFormatNumber = true },
              FloatMemberType fl => isValidFormatChain
                  ? fl with { DynamicFormatNumberChain = formatChain }
                  : fl with { HasInvalidDynamicFormatNumber = true },
              IntegerMemberType im => isValidFormatChain
                  ? im with { DynamicFormatNumberChain = formatChain }
                  : im with { HasInvalidDynamicFormatNumber = true },
              _ => targetMemberType,
          };
        }
      }
    }

    var integerFormatAttribute =
        memberBetterSymbol.GetAttribute<IntegerFormatAttribute>();
    if (integerFormatAttribute != null) {
      if (integerFormatAttribute.WidthMemberName is { } widthMemberName &&
          containerBetterSymbol != null) {
        if (!(targetMemberType is IntegerMemberType intMemberForDyn &&
              targetPrimitiveType.CanBeReadAsInteger())) {
          memberBetterSymbol.ReportDiagnostic(Rules.UnexpectedAttribute);
        } else if (AccessChainUtil.TryGetAccessChainForRelativeMember(
                       memberBetterSymbol,
                       containerBetterSymbol,
                       widthMemberName,
                       memberBetterSymbol.Name,
                       assertOrder: true,
                       assertAllUseSchema: false,
                       out var widthChain,
                       out _,
                       out var widthTypeSymbol,
                       out _) &&
                   widthTypeSymbol.IsType<IntegerType>()) {
          return intMemberForDyn with { DynamicFormatWidthChain = widthChain };
        } else {
          return intMemberForDyn with { HasInvalidDynamicFormatWidth = true };
        }
      }

      formatIntegerType = integerFormatAttribute.IntegerType;

      if (!(targetMemberType is IntegerMemberType or FloatMemberType &&
            targetPrimitiveType.CanBeReadAsInteger())) {
        memberBetterSymbol.ReportDiagnostic(Rules.UnexpectedAttribute);
      }
    }

    if (formatNumberType == NumberType.Undefined &&
        formatIntegerType != IntegerType.Undefined) {
      formatNumberType = formatIntegerType.AsNumberType();
    }

    if (formatNumberType == NumberType.Undefined) {
      return targetMemberType;
    }

    return targetMemberType switch {
        IntegerMemberType intMember => intMember with {
            UseAltFormat = true,
            AltFormat = formatNumberType,
        },
        FloatMemberType floatMember => floatMember with {
            UseAltFormat = true,
            AltFormat = formatNumberType,
        },
        KnownStructMemberType ksMember
            when SchemaTypeSpec.TryGetKnownStructComponentCount(ksMember.KnownStruct, out _) &&
                 SchemaTypeSpec.Get(formatNumberType).ByteSize != null =>
            ksMember with {
                NumberFormat = formatNumberType,
            },
        _ => targetMemberType,
    };
  }
}
