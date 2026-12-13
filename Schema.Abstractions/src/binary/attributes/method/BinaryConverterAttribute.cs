using System;

namespace schema.binary.attributes;

/// <summary>
///   Uses an <see cref="IBinaryConverter{T}"/> implementation to read and write a
///   single member directly without writing manual [RLogic]/[WLogic] pairs.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class BinaryConverterAttribute(Type converterType) : Attribute {
  public Type ConverterType { get; } = converterType;
}

#if NET7_0_OR_GREATER
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class BinaryConverterAttribute<TConverter>()
    : BinaryConverterAttribute(typeof(TConverter));
#endif

