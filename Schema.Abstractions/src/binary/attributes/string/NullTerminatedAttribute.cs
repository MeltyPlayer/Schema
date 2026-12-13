using System;


namespace schema.binary.attributes;

/// <summary>
/// Reads and writes a null-terminated string.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public class NullTerminatedAttribute : Attribute;

