namespace schema.binary.attributes;

/// <summary>
///   Specifies how a bounded read/write window size is determined.
/// </summary>
public enum ScopedSizeType {
  Unspecified,
  ImmediateValue,
  OtherMember,
  ConstSize,
}

