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
  UNORM,
  SNORM,
  FIXED_POINT,
}

public sealed record BitFieldLayoutEntry(
    bool IsPadding,
    string Name,
    byte LsbShift,
    byte Count,
    string? PropertyTypeQualifiedName);

public sealed record BitFieldMemberModel(
    string AccessibilityText,
    string Name,
    string PropertyTypeQualifiedName,
    BitFieldMemberKind Kind,
    string? UnderlyingTypeName,
    int UnderlyingBitWidth,
    bool UnderlyingIsSigned,
    bool ShouldSignExtend,
    byte LsbShift,
    byte Count,
    bool HasGetter,
    string GetModifierPrefix,
    bool HasSetter,
    string SetModifierPrefix,
    bool IsInitOnly,
    FixedPointModel? FixedPoint = null);

public sealed record BitFieldContainerModel(
    EquatableArray<DiagnosticModel> DiagnosticModels,
    TypeDeclarationModel Type,
    IntegerType BackingType,
    string BackingCSharpTypeName,
    int BackingByteSize,
    int BackingBitWidth,
    bool NeedsRead,
    bool NeedsWrite,
    Endianness? Endianness,
    EquatableArray<BitFieldMemberModel> Members,
    BitOrder BitOrder = BitOrder.LsbFirst,
    EquatableArray<BitFieldLayoutEntry> LayoutEntries = default) {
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
        this.Members,
        this.BitOrder,
        this.LayoutEntries);
}
