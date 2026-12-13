using System;

namespace schema.binary.attributes;

/// <summary>
///   Writes a computed checksum over <see cref="StartMemberName"/> (or from
///   <see cref="StartMemberName"/> through <see cref="EndMember"/>) after serialization.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class WChecksumAttribute(
    string computeMethodName,
    string startMemberName) : Attribute {
  public string ComputeMethodName { get; } = computeMethodName;
  public string StartMemberName { get; } = startMemberName;
  public string? EndMember { get; set; }
}

