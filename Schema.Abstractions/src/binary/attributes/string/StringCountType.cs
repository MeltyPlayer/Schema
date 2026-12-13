namespace schema.binary.attributes;

/// <summary>
/// Specifies how a string's length or termination is determined.
/// </summary>
public enum StringCountType {
  Unspecified,
  ImmediateValue,
  OtherMember,
  Const,
  NullTerminated,
  TerminatedBy,
}

