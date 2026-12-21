using System;

namespace schema.binary.attributes;

/// <summary>
/// Generates public Struct-of-Arrays helper methods on a <see cref="BinarySchemaAttribute"/> type so
/// other assemblies can reference it via <see cref="StructOfArraysAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public sealed class GenerateStructOfArraysAttribute : Attribute;

