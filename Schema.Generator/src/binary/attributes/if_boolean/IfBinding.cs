namespace schema.binary.attributes;

public interface IIfAttribute {
  IfSourceType SourceType { get; }
  IntegerType ImmediateBooleanType { get; }
  IMemberReference? OtherMember { get; }
  IfConditionKind ConditionKind { get; }
  IfCompare CompareOp { get; }
  string? CompareLiteral { get; }
  string? EnumUnderlyingTypeName { get; }
}

/// <summary>
///   Bound form of <see cref="IfAttribute"/>, <see cref="RIfAttribute"/>,
///   <see cref="RIfNotAttribute"/>, <see cref="RIfFlagAttribute"/>,
///   and <see cref="RIfNotFlagAttribute"/>.
/// </summary>
public sealed record BoundIf(
    IfSourceType SourceType,
    IntegerType ImmediateBooleanType,
    IMemberReference? OtherMember,
    IfConditionKind ConditionKind = IfConditionKind.BooleanTrue,
    IfCompare CompareOp = IfCompare.Equal,
    string? CompareLiteral = null,
    string? EnumUnderlyingTypeName = null) : IIfAttribute;

