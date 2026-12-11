using System;


namespace schema.binary.attributes;

/// <summary>
///   Asserts a fixed sequence of raw bytes when reading and writes those exact
///   bytes when writing, without requiring a backing field or property on the
///   container.
/// </summary>
[AttributeUsage(
    AttributeTargets.Class | AttributeTargets.Struct |
    AttributeTargets.Field | AttributeTargets.Property,
    AllowMultiple = true)]
public sealed class AssertBytesAttribute : Attribute {
  public AssertBytesAttribute(params byte[] expectedBytes) {
    this.ExpectedBytes = expectedBytes ?? Array.Empty<byte>();
  }

  public byte[] ExpectedBytes { get; }
}

