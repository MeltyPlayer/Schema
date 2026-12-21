using System;


namespace schema.binary.attributes;

public interface IWPointerToAttribute {
  string OtherMemberName { get; }
  long? NullValue { get; }
  string? Base { get; }
  object? BaseDeferred { get; }
  object? BaseLabel { get; }
  bool SelfRelative { get; }
  uint BytesPerUnit { get; }
  long OffsetBias { get; }
  long PointerOrigin { get; }
  string? PointerOriginMember { get; }
  bool NullWhenEmpty { get; }
  string? NullWhen { get; }
  string? NullIfNot { get; }
}

/// <summary>
///   Pointer that encodes the relative difference between some address and
///   a base offset (by default, the start of the containing position scope/stream).
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class WPointerToAttribute : Attribute, IWPointerToAttribute {
  public WPointerToAttribute(string otherMemberName) {
    this.OtherMemberName = otherMemberName;
  }

  public string OtherMemberName { get; }
  long? IWPointerToAttribute.NullValue => null;
  public string? Base { get; set; }
  public object? BaseDeferred { get; set; }
  public object? BaseLabel { get; set; }
  public bool SelfRelative { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
  public long OffsetBias { get; set; }
  public long PointerOrigin { get; set; }
  public string? PointerOriginMember { get; set; }
  bool IWPointerToAttribute.NullWhenEmpty => false;
  string? IWPointerToAttribute.NullWhen => null;
  string? IWPointerToAttribute.NullIfNot => null;
}