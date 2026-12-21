using System;

namespace schema.binary.attributes;

/// <summary>
/// Marks a sequence member to serialize/deserialize its elements in Struct-of-Arrays (SoA) layout
/// (all values of member A, then all values of member B, etc.) rather than element-by-element AoS.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class StructOfArraysAttribute : Attribute;

