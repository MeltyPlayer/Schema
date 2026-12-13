using System;

namespace schema.binary.attributes;

/// <summary>
///   Constrains reading of the annotated member or sequence to a bounded byte window sized by another member, advancing past the window afterward.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class RScopedSizeAttribute(
    string otherMemberName,
    int includedHeaderBytes = 0) : Attribute {
  public ScopedSizeType Method => ScopedSizeType.OtherMember;
  public string OtherMemberName { get; } = otherMemberName;
  public int IncludedHeaderBytes { get; set; } = includedHeaderBytes;
  public uint BytesPerUnit { get; set; } = 1;
}

