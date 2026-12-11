using System;


namespace schema.binary.attributes;

/// <summary>
///   Marks an out-of-line member or pointer sequence so identical stream
///   addresses reuse a single deserialized instance on read, and identical
///   reference instances are serialized once and aliased on write.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class SharedReferenceAttribute : Attribute;

