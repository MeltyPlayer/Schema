using System;

namespace schema.binary.attributes;

/// <summary>
///   Wraps reads and writes of this member or container in an encoded/compressed
///   sub-stream using <see cref="IBinaryTransform"/>.
/// </summary>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Property)]
public class TransformAttribute(Type transformType) : Attribute {
  public Type TransformType { get; } = transformType;
}

#if NET7_0_OR_GREATER
/// <inheritdoc cref="TransformAttribute"/>
/// <typeparam name="TTransform">An <see cref="IBinaryTransform"/> type used to decode reads and encode writes.</typeparam>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Property)]
public sealed class TransformAttribute<TTransform>()
    : TransformAttribute(typeof(TTransform))
    where TTransform : IBinaryTransform, new();
#endif

