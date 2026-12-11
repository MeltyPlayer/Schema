namespace schema.binary.attributes;

public interface IScopedSizeAttribute {
  ScopedSizeType Method { get; }
  SchemaIntegerType SizeType { get; }
  uint ConstSize { get; }
  IMemberReference? OtherMember { get; }
  int IncludedHeaderBytes { get; }
  uint BytesPerUnit { get; }
}

/// <summary>
///   Bound form of <see cref="ScopedSizeAttribute"/> and
///   <see cref="RScopedSizeAttribute"/>.
/// </summary>
public sealed record BoundScopedSize(
    ScopedSizeType Method,
    SchemaIntegerType SizeType,
    uint ConstSize,
    IMemberReference? OtherMember,
    int IncludedHeaderBytes = 0,
    uint BytesPerUnit = 1) : IScopedSizeAttribute;

