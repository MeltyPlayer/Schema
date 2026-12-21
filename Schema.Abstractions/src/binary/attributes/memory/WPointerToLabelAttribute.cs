using System;

namespace schema.binary.attributes;

public interface IWKeyedPointerAttribute {
  string Name { get; }
  object Key { get; }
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
///   Writes a non-nullable pointer to the position of a named <see cref="WMarkLabelAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class WPointerToLabelAttribute : Attribute, IWKeyedPointerAttribute {
  public WPointerToLabelAttribute(string labelName) {
    this.LabelName = labelName;
    this.Key = labelName;
  }

  public WPointerToLabelAttribute(object labelKey) {
    this.LabelName = labelKey as string ?? string.Empty;
    this.Key = labelKey;
  }

  public string LabelName { get; }
  string IWKeyedPointerAttribute.Name => this.LabelName;
  public object Key { get; }
  long? IWKeyedPointerAttribute.NullValue => null;
  public string? Base { get; set; }
  public object? BaseDeferred { get; set; }
  public object? BaseLabel { get; set; }
  public bool SelfRelative { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
  public long OffsetBias { get; set; }
  public long PointerOrigin { get; set; }
  public string? PointerOriginMember { get; set; }
  bool IWKeyedPointerAttribute.NullWhenEmpty => false;
  string? IWKeyedPointerAttribute.NullWhen => null;
  string? IWKeyedPointerAttribute.NullIfNot => null;
}

/// <summary>
///   Writes a nullable pointer to a named <see cref="WMarkLabelAttribute"/>, emitting
///   <see cref="NullValue"/> when unmarked or when a null condition matches.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class WPointerToLabelOrNullAttribute : Attribute, IWKeyedPointerAttribute {
  public WPointerToLabelOrNullAttribute(
      string labelName,
      long nullValue = 0) {
    this.LabelName = labelName;
    this.Key = labelName;
    this.NullValue = nullValue;
  }

  public WPointerToLabelOrNullAttribute(
      object labelKey,
      long nullValue = 0) {
    this.LabelName = labelKey as string ?? string.Empty;
    this.Key = labelKey;
    this.NullValue = nullValue;
  }

  public string LabelName { get; }
  string IWKeyedPointerAttribute.Name => this.LabelName;
  public object Key { get; }
  public long NullValue { get; set; }
  long? IWKeyedPointerAttribute.NullValue => this.NullValue;
  public string? Base { get; set; }
  public object? BaseDeferred { get; set; }
  public object? BaseLabel { get; set; }
  public bool SelfRelative { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
  public long OffsetBias { get; set; }
  public long PointerOrigin { get; set; }
  public string? PointerOriginMember { get; set; }
  bool IWKeyedPointerAttribute.NullWhenEmpty => false;
  public string? NullWhen { get; set; }
  public string? NullIfNot { get; set; }
}

