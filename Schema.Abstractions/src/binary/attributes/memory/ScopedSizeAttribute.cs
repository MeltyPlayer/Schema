using System;

namespace schema.binary.attributes;

/// <summary>
///   Constrains reading and writing of the annotated member or sequence to a fixed byte size or an immediate size prefix.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class ScopedSizeAttribute : Attribute {
  public ScopedSizeAttribute(IntegerType sizeType,
                             int includedHeaderBytes = 0) {
    this.Method = ScopedSizeType.ImmediateValue;
    this.SizeType = sizeType;
    this.IncludedHeaderBytes = includedHeaderBytes;
  }

  public ScopedSizeAttribute(Type sizeType,
                             int includedHeaderBytes = 0) {
    this.Method = ScopedSizeType.ImmediateValue;
    this.SizeType = WireTypeConverter.ToIntegerTypeOrUndefined(sizeType);
    this.IncludedHeaderBytes = includedHeaderBytes;
  }

  public ScopedSizeAttribute(uint constSize) {
    this.Method = ScopedSizeType.ConstSize;
    this.ConstSize = constSize;
  }

  public ScopedSizeType Method { get; }
  public IntegerType SizeType { get; }
  public uint ConstSize { get; }
  public int IncludedHeaderBytes { get; set; }
  public uint BytesPerUnit { get; set; } = 1;
}

#if NET7_0_OR_GREATER
/// <inheritdoc cref="ScopedSizeAttribute"/>
/// <typeparam name="T">The wire integer type used for the immediate size prefix.</typeparam>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class ScopedSizeAttribute<T>(int includedHeaderBytes = 0)
    : ScopedSizeAttribute(typeof(T), includedHeaderBytes);
#endif

