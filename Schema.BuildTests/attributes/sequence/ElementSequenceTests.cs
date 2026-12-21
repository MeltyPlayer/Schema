using System.Collections.Generic;
using System.IO;
using System.Linq;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;


namespace build;

public partial class ElementSequenceTests {
  [BinarySchema]
  public partial class SchemaClass : IBinaryConvertible {
    public int Value { get; set; }

    public override bool Equals(object? other)
      => other is SchemaClass otherClass && this.Value.Equals(otherClass.Value);

    public override int GetHashCode() => this.Value.GetHashCode();
  }

  [BinarySchema]
  public partial struct SchemaStruct : IBinaryConvertible {
    public int Value { get; set; }

    public override bool Equals(object? other)
      => other is SchemaStruct otherStruct && this.Value.Equals(otherStruct.Value);

    public override int GetHashCode() => this.Value.GetHashCode();
  }

  [BinarySchema]
  public partial class ClassArraySequenceWrapper : IBinaryConvertible {
    [ElementCount(IntegerType.Byte)]
    public SchemaClass[] Values { get; set; } = [];

    public override bool Equals(object? other)
      => other is ClassArraySequenceWrapper o && this.Values.SequenceEqual(o.Values);

    public override int GetHashCode() => this.Values.Length;
  }

  [BinarySchema]
  public partial class ClassListSequenceWrapper : IBinaryConvertible {
    [ElementCount(IntegerType.Byte)]
    public List<SchemaClass> Values { get; set; } = [];

    public override bool Equals(object? other)
      => other is ClassListSequenceWrapper o && this.Values.SequenceEqual(o.Values);

    public override int GetHashCode() => this.Values.Count;
  }

  [BinarySchema]
  public partial class StructArraySequenceWrapper : IBinaryConvertible {
    [ElementCount(IntegerType.Byte)]
    public SchemaStruct[] Values { get; set; } = [];

    public override bool Equals(object? other)
      => other is StructArraySequenceWrapper o && this.Values.SequenceEqual(o.Values);

    public override int GetHashCode() => this.Values.Length;
  }

  [BinarySchema]
  public partial class StructListSequenceWrapper : IBinaryConvertible {
    [ElementCount(IntegerType.Byte)]
    public List<SchemaStruct> Values { get; set; } = [];

    public override bool Equals(object? other)
      => other is StructListSequenceWrapper o && this.Values.SequenceEqual(o.Values);

    public override int GetHashCode() => this.Values.Count;
  }

  private static void AssertSequenceRoundTrip_<TWrapper, TItem>(
      TWrapper expected,
      IReadOnlyList<TItem> expectedItems)
      where TWrapper : IBinaryConvertible, new()
      where TItem : IBinaryDeserializable, new() {
    var ms = new MemoryStream();
    var endianness = Endianness.BigEndian;

    var ew = new SchemaBinaryWriter(endianness);
    expected.Write(ew);
    ew.CompleteAndCopyTo(ms);

    var er = new SchemaBinaryReader(ms, endianness);
    er.Position = 0;
    var actual = er.ReadNew<TWrapper>();
    Assert.AreEqual(expected, actual);

    er.Position = 1;
    var readItems = er.ReadNews<TItem>(expectedItems.Count);
    Assert.IsTrue(expectedItems.SequenceEqual(readItems));
  }

  [Test]
  public void TestClassArrayAndListSequences() {
    SchemaClass[] items = [new() { Value = 1 }, new() { Value = 2 }, new() { Value = 3 }];
    AssertSequenceRoundTrip_<ClassArraySequenceWrapper, SchemaClass>(
        new() { Values = items },
        items);

    var listWrapper = new ClassListSequenceWrapper { Values = [.. items] };
    AssertSequenceRoundTrip_<ClassListSequenceWrapper, SchemaClass>(
        listWrapper,
        listWrapper.Values);
  }

  [Test]
  public void TestStructArrayAndListSequences() {
    SchemaStruct[] items = [new() { Value = 1 }, new() { Value = 2 }, new() { Value = 3 }];
    AssertSequenceRoundTrip_<StructArraySequenceWrapper, SchemaStruct>(
        new() { Values = items },
        items);

    var listWrapper = new StructListSequenceWrapper { Values = [.. items] };
    AssertSequenceRoundTrip_<StructListSequenceWrapper, SchemaStruct>(
        listWrapper,
        listWrapper.Values);
  }
}

