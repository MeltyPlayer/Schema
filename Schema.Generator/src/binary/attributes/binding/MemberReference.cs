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
  TextEncoding StringEncoding { get; }
  string SequenceLengthName { get; }
  int? FixedElementByteSize { get; }
  bool HasPointersToElements { get; }
  SequenceType ReferencedSequenceType { get; }
  bool SequenceElementIsInteger { get; }
  bool SequenceElementIsNullable { get; }
  SchemaPrimitiveType SequenceElementPrimitiveType { get; }
  bool SequenceElementIsSequence { get; }
  bool SequenceElementIsString { get; }
  string InnerSequenceLengthName { get; }
  int? InnerFixedElementByteSize { get; }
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
    TextEncoding StringEncoding,
    string SequenceLengthName,
    int? FixedElementByteSize = null,
    bool HasPointersToElements = false,
    SequenceType ReferencedSequenceType = default,
    bool SequenceElementIsInteger = false,
    bool SequenceElementIsNullable = false,
    SchemaPrimitiveType SequenceElementPrimitiveType = SchemaPrimitiveType.Undefined,
    bool SequenceElementIsSequence = false,
    bool SequenceElementIsString = false,
    string InnerSequenceLengthName = "",
    int? InnerFixedElementByteSize = null) : IMemberReference;

public sealed record MemberReference<T>(
    string Name,
    bool IsNullable,
    bool IsInteger,
    bool IsFloat,
    bool IsBool,
    bool IsSequence,
    bool IsString,
    SchemaPrimitiveType PrimitiveType,
    TextEncoding StringEncoding,
    string SequenceLengthName,
    int? FixedElementByteSize = null,
    bool HasPointersToElements = false,
    SequenceType ReferencedSequenceType = default,
    bool SequenceElementIsInteger = false,
    bool SequenceElementIsNullable = false,
    SchemaPrimitiveType SequenceElementPrimitiveType = SchemaPrimitiveType.Undefined,
    bool SequenceElementIsSequence = false,
    bool SequenceElementIsString = false,
    string InnerSequenceLengthName = "",
    int? InnerFixedElementByteSize = null)
    : IMemberReference<T>;
