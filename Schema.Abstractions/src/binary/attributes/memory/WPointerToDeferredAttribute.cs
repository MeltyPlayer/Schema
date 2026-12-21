using System;

namespace schema.binary.attributes;

/// <summary>
///   Writes a non-nullable pointer to where the named deferred block is emitted.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class WPointerToDeferredAttribute : Attribute, IWKeyedPointerAttribute {
  public WPointerToDeferredAttribute(string deferredName) {
    this.DeferredName = deferredName;
    this.Key = deferredName;
  }

  public WPointerToDeferredAttribute(object deferredKey) {
    this.DeferredName = deferredKey as string ?? string.Empty;
    this.Key = deferredKey;
  }

  public string DeferredName { get; }
  string IWKeyedPointerAttribute.Name => this.DeferredName;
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
///   Writes a nullable pointer to where the named deferred block is emitted, emitting
///   <see cref="NullValue"/> when <see cref="NullWhenEmpty"/> or a null condition matches.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class WPointerToDeferredOrNullAttribute : Attribute, IWKeyedPointerAttribute {
  public WPointerToDeferredOrNullAttribute(
      string deferredName,
      long nullValue = 0) {
    this.DeferredName = deferredName;
    this.Key = deferredName;
    this.NullValue = nullValue;
  }

  public WPointerToDeferredOrNullAttribute(
      object deferredKey,
      long nullValue = 0) {
    this.DeferredName = deferredKey as string ?? string.Empty;
    this.Key = deferredKey;
    this.NullValue = nullValue;
  }

  public string DeferredName { get; }
  string IWKeyedPointerAttribute.Name => this.DeferredName;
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
  public bool NullWhenEmpty { get; set; }
  public string? NullWhen { get; set; }
  public string? NullIfNot { get; set; }
}

