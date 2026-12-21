using System;

namespace schema.binary.attributes;

/// <summary>
/// Marks a property, field, or constructor parameter on a union case type to receive the enclosing
/// <see cref="SwitchOnAttribute"/> or <see cref="SwitchOnElementsAttribute"/> tag value on read
/// (without reading/writing the member inside the case type itself).
/// </summary>
[AttributeUsage(AttributeTargets.Field |
                AttributeTargets.Property |
                AttributeTargets.Parameter)]
public sealed class SwitchTagAttribute : Attribute;

