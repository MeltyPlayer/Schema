using System;


namespace schema.binary.attributes;

/// <summary>
///   Seeks to the stream offset specified by a pointer member or constant before reading the annotated member, then restores the prior stream position.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class RAtPointerAttribute : Attribute, IAtPointerAttribute {
  public RAtPointerAttribute(string offsetName) {
    this.OffsetName = offsetName;
  }

  public RAtPointerAttribute(long offset) {
    this.ConstOffset = offset;
  }

  public string? OffsetName { get; }
  public long? ConstOffset { get; }
  public long? NullValue => null;
  public string? Base { get; set; }
  public bool SelfRelative { get; set; }
  public bool FromEnd { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
  public long OffsetBias { get; set; }
  public long PointerOrigin { get; set; }
  public string? PointerOriginMember { get; set; }
  bool IAtPointerAttribute.NullIfZeroResolved => false;
  public ulong AddressMask { get; set; }
  public string? Resolver { get; set; }
  public string? Index { get; set; }
  public uint Stride { get; set; }
}