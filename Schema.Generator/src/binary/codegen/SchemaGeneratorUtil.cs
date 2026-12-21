using System;

using schema.util.symbols;


namespace schema.binary.codegen;

public static class SchemaGeneratorUtil {
  public static bool TryToGetLabelForMethodWithoutCast(IMemberType memberType,
    out string label) {
    if (memberType is IPrimitiveMemberType { UseAltFormat: true } ||
        memberType is IPrimitiveMemberType { DynamicFormatNumberChain: not null } ||
        memberType is IIntegerMemberType { DynamicFormatWidthChain: not null } ||
        memberType is IFloatMemberType { FixedPoint: not null } ||
        memberType is IKnownStructMemberType { IsColumnMajor: true } ||
        memberType is IKnownStructMemberType { DynamicFormatNumberChain: not null } ||
        memberType is IKnownStructMemberType {
            NumberFormat: not (NumberType.Undefined or NumberType.Single)
        }) {
      label = "";
      return false;
    }

    try {
      label = GetLabelForMethod(memberType);
      return true;
    } catch { }

    label = "";
    return false;
  }

  public static bool TryGetBulkSpanMethod(
      IMemberType memberType,
      out string pluralLabel,
      out string? extraFormatArg,
      string selfAccessor = "this") {
    if (TryToGetLabelForMethodWithoutCast(memberType, out var label)) {
      pluralLabel = GetPluralLabel(label);
      extraFormatArg = null;
      return true;
    }

    if (TryGetDynamicFormatBulkMethod(
            memberType,
            selfAccessor,
            out pluralLabel,
            out var dynFormatArg)) {
      extraFormatArg = dynFormatArg;
      return true;
    }

    if (memberType is IKnownStructMemberType knownStruct) {
      if (knownStruct.IsColumnMajor) {
        pluralLabel = knownStruct.KnownStruct switch {
            KnownStruct.MATRIX4X4 => "Matrix4x4sTransposed",
            KnownStruct.MATRIX3X2 => "Matrix3x2sTransposed",
            _                     => "",
        };
        extraFormatArg = null;
        return pluralLabel.Length > 0;
      }

      if (knownStruct.NumberFormat is not (NumberType.Undefined or NumberType.Single) &&
          SchemaTypeSpec.TryGetKnownStructComponentCount(knownStruct.KnownStruct, out _)) {
        pluralLabel = GetPluralLabel(GetKnownStructName(knownStruct.KnownStruct));
        extraFormatArg = $"NumberType.{knownStruct.NumberFormat}";
        return true;
      }
    }

    if (memberType is IFloatMemberType { FixedPoint: null, UseAltFormat: true } floatMember &&
        floatMember.AltFormat != NumberType.Undefined) {
      if (floatMember.PrimitiveType == SchemaPrimitiveType.Single) {
        if (floatMember.AltFormat is NumberType.Single
                                    or NumberType.Half
                                    or NumberType.SNorm8
                                    or NumberType.UNorm8
                                    or NumberType.SNorm16
                                    or NumberType.UNorm16) {
          pluralLabel = GetPluralLabel(GetPrimitiveLabel(floatMember.AltFormat.AsPrimitiveType()));
          extraFormatArg = null;
          return true;
        }

        pluralLabel = "Singles";
        extraFormatArg = $"NumberType.{floatMember.AltFormat}";
        return true;
      }

      if (floatMember.PrimitiveType == SchemaPrimitiveType.Double) {
        pluralLabel = "Doubles";
        extraFormatArg = floatMember.AltFormat == NumberType.Double
            ? null
            : $"NumberType.{floatMember.AltFormat}";
        return true;
      }
    }

    if (memberType is IIntegerMemberType {
            UseAltFormat: true,
            BomBigEndian: null,
            DynamicFormatWidthChain: null,
        } intMember &&
        intMember.PrimitiveType is SchemaPrimitiveType.Byte
                                or SchemaPrimitiveType.SByte
                                or SchemaPrimitiveType.Int16
                                or SchemaPrimitiveType.UInt16
                                or SchemaPrimitiveType.Int32
                                or SchemaPrimitiveType.UInt32
                                or SchemaPrimitiveType.Int64
                                or SchemaPrimitiveType.UInt64) {
      var altIntType = SchemaTypeSpec.Get(intMember.AltFormat).IntegerType;
      if (altIntType != IntegerType.Undefined) {
        if (intMember.AltFormat.AsPrimitiveType() == intMember.PrimitiveType) {
          pluralLabel = GetPluralLabel(GetPrimitiveLabel(intMember.PrimitiveType));
          extraFormatArg = null;
          return true;
        }

        if (intMember.PrimitiveType == SchemaPrimitiveType.Int32 &&
            altIntType == IntegerType.Int24) {
          pluralLabel = "Int24s";
          extraFormatArg = null;
          return true;
        }

        if (intMember.PrimitiveType == SchemaPrimitiveType.UInt32 &&
            altIntType == IntegerType.UInt24) {
          pluralLabel = "UInt24s";
          extraFormatArg = null;
          return true;
        }

        pluralLabel = GetPluralLabel(GetPrimitiveLabel(intMember.PrimitiveType));
        extraFormatArg = $"IntegerType.{altIntType}";
        return true;
      }
    }

    pluralLabel = "";
    extraFormatArg = null;
    return false;
  }

  public static bool TryGetDynamicFormatBulkMethod(
      IMemberType? memberType,
      string selfAccessor,
      out string pluralLabel,
      out string formatArg) {
    var targetPrefix = CodegenFormatting.GetTargetPrefix(selfAccessor);
    if (memberType is IKnownStructMemberType {
            DynamicFormatNumberChain: { } dynKsNumChain
        } dynKs &&
        SchemaTypeSpec.TryGetKnownStructComponentCount(dynKs.KnownStruct, out _)) {
      pluralLabel = GetPluralLabel(GetKnownStructName(dynKs.KnownStruct));
      formatArg = CodegenFormatting.FormatMemberAccess(dynKsNumChain.RawPath, targetPrefix);
      return true;
    }

    if (memberType is IFloatMemberType {
            FixedPoint: null,
            DynamicFormatNumberChain: { } dynFloatNumChain,
        } dynFloat &&
        dynFloat.PrimitiveType is SchemaPrimitiveType.Single or SchemaPrimitiveType.Double) {
      pluralLabel = GetPluralLabel(GetPrimitiveLabel(dynFloat.PrimitiveType));
      formatArg = CodegenFormatting.FormatMemberAccess(dynFloatNumChain.RawPath, targetPrefix);
      return true;
    }

    if (memberType is IIntegerMemberType {
            BomBigEndian: null,
            DynamicFormatWidthChain: { } dynWidthChain,
        } dynInt &&
        dynInt.PrimitiveType is SchemaPrimitiveType.Byte
                               or SchemaPrimitiveType.SByte
                               or SchemaPrimitiveType.Int16
                               or SchemaPrimitiveType.UInt16
                               or SchemaPrimitiveType.Int32
                               or SchemaPrimitiveType.UInt32
                               or SchemaPrimitiveType.Int64
                               or SchemaPrimitiveType.UInt64) {
      pluralLabel = GetPluralLabel(GetPrimitiveLabel(dynInt.PrimitiveType));
      formatArg = CodegenFormatting.FormatMemberAccess(dynWidthChain.RawPath, targetPrefix);
      return true;
    }

    pluralLabel = "";
    formatArg = "";
    return false;
  }

  public static string GetLabelForMethod(IMemberType memberType)
    => memberType switch {
        IPrimitiveMemberType primitiveMemberType
            => SchemaGeneratorUtil
                .GetPrimitiveLabel(
                    primitiveMemberType.UseAltFormat
                        ? primitiveMemberType.AltFormat.AsPrimitiveType()
                        : primitiveMemberType.PrimitiveType),
        IKnownStructMemberType knownStructMemberType
            => SchemaGeneratorUtil.GetKnownStructName(
                knownStructMemberType.KnownStruct),
        _ => throw new NotImplementedException(),
    };

  public static string GetPrimitiveLabel(SchemaPrimitiveType type)
    => SchemaTypeSpec.Get(type).MethodLabel;

  public static string GetIntLabel(IntegerType type)
    => SchemaTypeSpec.Get(type).MethodLabel;

  public static string GetPluralLabel(string label)
    => label switch {
        "Half"       => "Halves",
        "SystemHalf" => "SystemHalves",
        _            => $"{label}s",
    };

  public static string GetTypeName(NumberType type)
    => SchemaTypeSpec.Get(type).CSharpType!;

  public static string GetEndiannessName(Endianness type)
    => type switch {
        Endianness.BigEndian => "Endianness.BigEndian",
        Endianness.LittleEndian => "Endianness.LittleEndian",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

  public static string GetKnownStructName(KnownStruct knownStruct)
    => SchemaTypeSpec.GetKnownStruct(knownStruct).Name;

  public static bool TryToGetSequenceAsSpan(
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member,
      out string text,
      bool forWrite = false,
      string selfAccessor = "this") {
    switch (sequenceMemberType.SequenceType) {
      case SequenceType.MUTABLE_ARRAY: {
        text = $"{selfAccessor}.{member.Name.EscapeKeyword()}";
        return true;
      }
      case SequenceType.IMMUTABLE_ARRAY: {
        if (!forWrite) {
          text = "";
          return false;
        }
        text = $"{selfAccessor}.{member.Name.EscapeKeyword()}.AsSpan()";
        return true;
      }
      case SequenceType.MUTABLE_LIST: {
        text = $"{selfAccessor}.{member.Name.EscapeKeyword()}.AsSpan()";
        return true;
      }
      case SequenceType.MEMORY: {
        text = $"{selfAccessor}.{member.Name.EscapeKeyword()}.Span";
        return true;
      }
      case SequenceType.READ_ONLY_MEMORY: {
        if (!forWrite) {
          text = "";
          return false;
        }
        text = $"{selfAccessor}.{member.Name.EscapeKeyword()}.Span";
        return true;
      }
      default: {
        text = "";
        return false;
      }
    }
  }
}