namespace schema.binary.attributes;

/// <summary>
/// Specifies how a sequence's length or termination is determined.
/// </summary>
public enum SequenceCountType {
  Unspecified,
  ImmediateValue,
  OtherMember,
  ConstLength,
  ReadOnly,
  UntilEndOfStream,
  UntilSentinel,
}

