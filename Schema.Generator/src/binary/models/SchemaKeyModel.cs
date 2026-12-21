namespace schema.binary;

public enum SchemaKeyKind {
  NONE = 0,
  STRING = 1,
  ENUM = 2,
}

public readonly record struct SchemaKeyModel(
    SchemaKeyKind Kind,
    string? StringValue,
    string? EnumTypeKey,
    string? EnumQualifiedTypeName,
    string? EnumUnderlyingQualifiedName,
    ulong EnumBits,
    string? EnumDisplayName) {
  public static SchemaKeyModel None => default;

  public bool IsEmpty => this.Kind == SchemaKeyKind.NONE;
  public bool IsString => this.Kind == SchemaKeyKind.STRING;
  public bool IsEnum => this.Kind == SchemaKeyKind.ENUM;

  public string CanonicalKey
    => this.Kind switch {
        SchemaKeyKind.NONE => string.Empty,
        SchemaKeyKind.STRING => $"s:{this.StringValue}",
        SchemaKeyKind.ENUM => $"e:{this.EnumTypeKey}:{this.EnumBits}",
        _ => string.Empty,
    };

  public string FormatForValidatorArg()
    => this.Kind switch {
        SchemaKeyKind.STRING => this.StringValue!,
        SchemaKeyKind.ENUM => this.EnumDisplayName ?? $"{this.EnumTypeKey}({this.EnumBits})",
        _ => "(default)",
    };

  public string FormatForDisplay()
    => this.Kind switch {
        SchemaKeyKind.STRING => $"\"{this.StringValue}\"",
        SchemaKeyKind.ENUM => this.EnumDisplayName ?? $"{this.EnumTypeKey}({this.EnumBits})",
        _ => "(default)",
    };

  public string FormatEnumExpression() {
    var literal = this.EnumBits <= 9
        ? this.EnumBits.ToString()
        : $"0x{this.EnumBits:X}UL";
    return $"(({this.EnumQualifiedTypeName})unchecked(({this.EnumUnderlyingQualifiedName}){literal}))";
  }
}

