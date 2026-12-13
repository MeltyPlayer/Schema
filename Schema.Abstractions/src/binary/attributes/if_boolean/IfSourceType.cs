namespace schema.binary.attributes;

/// <summary>
///   Specifies whether a conditional presence check reads an immediate flag or references another member.
/// </summary>
public enum IfSourceType {
  Unspecified,
  ImmediateValue,
  OtherMember,
}

