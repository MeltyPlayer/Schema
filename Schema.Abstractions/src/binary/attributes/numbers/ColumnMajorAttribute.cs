using System;


namespace schema.binary.attributes;

/// <summary>
///   Indicates that a Matrix4x4 or Matrix3x2 member (or sequence elements) is
///   stored in column-major order in the binary stream rather than row-major
///   order, transposing on read and write.
/// </summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class ColumnMajorAttribute : Attribute { }

