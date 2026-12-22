using System;

namespace schema.binary.attributes;

/// <summary>
///   Selects an <see cref="IStreamTransform"/> dynamically at read and write time
///   by invoking the named method returning <see cref="IStreamTransform"/> (or <c>null</c>
///   for zero-copy raw pass-through).
/// </summary>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct | AttributeTargets.Field | AttributeTargets.Property)]
public sealed class SelectStreamTransformAttribute(string methodName) : Attribute {
  public string MethodName { get; } = methodName;
}

