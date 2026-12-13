namespace schema.binary;

public enum EndiannessBindingKind {
  STATIC,
  DYNAMIC_MEMBER,
  BOM,
}

public enum DynamicEndiannessValueKind {
  ENDIANNESS_ENUM,
  BOOL_IS_BIG_ENDIAN,
  BOM_UINT16,
}

public sealed record EndiannessModel(
    EndiannessBindingKind Kind,
    Endianness StaticEndianness = default,
    string? DynamicMemberPath = null,
    DynamicEndiannessValueKind DynamicValueKind = default,
    bool DynamicMemberIsSelfSerialized = false,
    string? DynamicSelfMemberName = null,
    ushort BigEndianBom = 0xFEFF);

