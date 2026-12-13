using System;

namespace schema.binary.attributes;

/// <summary>
///   Marks a method to run during writing at its declaration order within the container.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class WLogicAttribute : Attribute { }

