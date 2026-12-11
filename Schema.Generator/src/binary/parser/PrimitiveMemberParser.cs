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

    return memberType;
  }

  public static IMemberType ApplyElementFormats(
      IBetterSymbol memberBetterSymbol,
      ITypeInfo targetTypeInfo,
      IMemberType targetMemberType) {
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

    var formatNumberType = SchemaNumberType.Undefined;
    var formatIntegerType = SchemaIntegerType.Undefined;

    if (targetTypeInfo.TypeSymbol.IsEnum(out var underlyingType)) {
      formatIntegerType = underlyingType;
    }

    var numberFormatAttribute =
        memberBetterSymbol.GetAttribute<NumberFormatAttribute>();
    if (numberFormatAttribute != null) {
      formatNumberType = numberFormatAttribute.NumberType;

      if (!(targetMemberType is IPrimitiveMemberType &&
            targetPrimitiveType.CanBeReadAsNumber())) {
        memberBetterSymbol.ReportDiagnostic(Rules.UnexpectedAttribute);
      }
    }

    var integerFormatAttribute =
        memberBetterSymbol.GetAttribute<IntegerFormatAttribute>();
    if (integerFormatAttribute != null) {
      formatIntegerType = integerFormatAttribute.IntegerType;

      if (!(targetMemberType is IntegerMemberType or FloatMemberType &&
            targetPrimitiveType.CanBeReadAsInteger())) {
        memberBetterSymbol.ReportDiagnostic(Rules.UnexpectedAttribute);
      }
    }

    if (formatNumberType == SchemaNumberType.Undefined &&
        formatIntegerType != SchemaIntegerType.Undefined) {
      formatNumberType = formatIntegerType.AsNumberType();
    }

    if (formatNumberType == SchemaNumberType.Undefined) {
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
        _ => targetMemberType,
    };
  }
}
