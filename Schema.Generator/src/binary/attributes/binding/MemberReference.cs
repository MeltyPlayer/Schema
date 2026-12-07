using schema.binary.parser;

namespace schema.binary.attributes;

/// <summary>
///   Value-equatable generator-side reference to a member of a schema container,
///   resolved from a member name passed into a schema attribute.
/// </summary>
public interface IMemberReference {
  string Name { get; }
  bool IsNullable { get; }

  bool IsInteger { get; }
  bool IsFloat { get; }
  bool IsBool { get; }
  bool IsSequence { get; }
  bool IsString { get; }

  SchemaPrimitiveType PrimitiveType { get; }
  StringEncodingType StringEncoding { get; }
  string SequenceLengthName { get; }
}

public interface IMemberReference<T> : IMemberReference { }

public sealed record MemberReference(
    string Name,
    bool IsNullable,
    bool IsInteger,
    bool IsFloat,
    bool IsBool,
    bool IsSequence,
    bool IsString,
    SchemaPrimitiveType PrimitiveType,
    StringEncodingType StringEncoding,
    string SequenceLengthName) : IMemberReference;

public sealed record MemberReference<T>(
    string Name,
    bool IsNullable,
    bool IsInteger,
    bool IsFloat,
    bool IsBool,
    bool IsSequence,
    bool IsString,
    SchemaPrimitiveType PrimitiveType,
    StringEncodingType StringEncoding,
    string SequenceLengthName)
    : IMemberReference<T>;
