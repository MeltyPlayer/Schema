namespace schema.binary.attributes;

public interface IIfAttribute {
  IfSourceType SourceType { get; }
  SchemaIntegerType ImmediateBooleanType { get; }
  IMemberReference? OtherMember { get; }
  IfConditionKind ConditionKind { get; }
  IfCompare CompareOp { get; }
  string? CompareLiteral { get; }
  string? EnumUnderlyingTypeName { get; }
}

/// <summary>
///   Bound form of <see cref="IfAttribute"/>, <see cref="RIfAttribute"/>,
///   <see cref="RIfNotAttribute"/>, and <see cref="RIfFlagAttribute"/>.
/// </summary>
public sealed record BoundIf(
    IfSourceType SourceType,
    SchemaIntegerType ImmediateBooleanType,
    IMemberReference? OtherMember,
    IfConditionKind ConditionKind = IfConditionKind.BooleanTrue,
    IfCompare CompareOp = IfCompare.Equal,
    string? CompareLiteral = null,
    string? EnumUnderlyingTypeName = null) : IIfAttribute;

