using System;

using schema.util.symbols;


namespace schema.binary.text;

public static class SchemaGeneratorUtil {
  public static bool TryToGetLabelForMethodWithoutCast(IMemberType memberType,
    out string label) {
    if (memberType is IPrimitiveMemberType { UseAltFormat: true } ||
        memberType is IFloatMemberType { FixedPoint: not null } ||
        memberType is IKnownStructMemberType { IsColumnMajor: true } ||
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