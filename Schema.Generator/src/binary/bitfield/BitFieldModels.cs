using System.Linq;
using schema.binary.attributes;
using schema.util.diagnostics;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary.bitfield;

public enum BitFieldMemberKind {
  BOOL,
  UNSIGNED,
  SIGNED,
  ENUM,
}

public sealed record BitFieldMemberModel(
    string AccessibilityText,
    string Name,
    string PropertyTypeQualifiedName,
    BitFieldMemberKind Kind,
    string? UnderlyingTypeName,
    int UnderlyingBitWidth,
    bool UnderlyingIsSigned,
    byte LsbShift,
    byte Count,
    bool HasGetter,
    bool HasSetter);

public sealed record BitFieldContainerModel(
    EquatableArray<DiagnosticModel> DiagnosticModels,
    TypeDeclarationModel Type,
    SchemaIntegerType BackingType,
    string BackingCSharpTypeName,
    int BackingByteSize,
    int BackingBitWidth,
    bool NeedsRead,
    bool NeedsWrite,
    Endianness? Endianness,
    EquatableArray<BitFieldMemberModel> Members) {
  public BitFieldContainerModel WithExtraDiagnostics(
      System.Collections.Generic.IEnumerable<DiagnosticModel> extras)
    => new(
        this.DiagnosticModels.Concat(extras).ToEquatableArray(),
        this.Type,
        this.BackingType,
        this.BackingCSharpTypeName,
        this.BackingByteSize,
        this.BackingBitWidth,
        this.NeedsRead,
        this.NeedsWrite,
        this.Endianness,
        this.Members);
}
