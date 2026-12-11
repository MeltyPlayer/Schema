namespace schema.binary.attributes;

public interface IIfAttribute {
  IfSourceType SourceType { get; }
  SchemaIntegerType ImmediateBooleanType { get; }
  IMemberReference? OtherMember { get; }
}

/// <summary>
///   Bound form of <see cref="IfAttribute"/> and
///   <see cref="RIfAttribute"/>.
/// </summary>
public sealed record BoundIf(
    IfSourceType SourceType,
    SchemaIntegerType ImmediateBooleanType,
    IMemberReference? OtherMember) : IIfAttribute;

