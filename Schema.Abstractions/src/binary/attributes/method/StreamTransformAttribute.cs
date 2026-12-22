using System;

namespace schema.binary.attributes;

/// <summary>
///   Wraps reads and writes of this member or container in an encoded/compressed
///   sub-stream using <see cref="IStreamTransform"/>.
/// </summary>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Property)]
public class StreamTransformAttribute(Type transformType) : Attribute {
  public Type TransformType { get; } = transformType;
}

#if NET7_0_OR_GREATER
/// <inheritdoc cref="StreamTransformAttribute"/>
/// <typeparam name="TTransform">An <see cref="IStreamTransform"/> type used to decode reads and encode writes.</typeparam>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Property)]
public sealed class StreamTransformAttribute<TTransform>()
    : StreamTransformAttribute(typeof(TTransform))
    where TTransform : IStreamTransform;
#endif

