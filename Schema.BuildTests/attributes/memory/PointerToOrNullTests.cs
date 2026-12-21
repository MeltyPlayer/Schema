using System;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class PointerToOrNullTests {
  [BinarySchema]
  public partial class ClassItem : IBinaryConvertible {
    public int Value { get; set; }
  }

  [BinarySchema]
  public partial struct StructItem : IBinaryConvertible {
    public int Value { get; set; }
  }

  [BinarySchema]
  public partial class ClassParent : IBinaryConvertible {
    public ClassChild Child { get; } = new();

    [RAtPointerOrNull(nameof(Child.FieldPointer), 123)]
    public ClassItem? Field { get; set; }
  }

  [BinarySchema]
  public partial class ClassChild : IChildOf<ClassParent>, IBinaryConvertible {
    public ClassParent Parent { get; set; } = null!;

    [WPointerToOrNull(nameof(Parent.Field), 123)]
    public byte FieldPointer { get; set; }
  }

  [BinarySchema]
  public partial class PrimitiveParent : IBinaryConvertible {
    public PrimitiveChild Child { get; } = new();

    [RAtPointerOrNull(nameof(Child.FieldPointer), 123)]
    public int? Field { get; set; }
  }

  [BinarySchema]
  public partial class PrimitiveChild : IChildOf<PrimitiveParent>, IBinaryConvertible {
    public PrimitiveParent Parent { get; set; } = null!;

    [WPointerToOrNull(nameof(Parent.Field), 123)]
    public byte FieldPointer { get; set; }
  }

  [BinarySchema]
  public partial class StructParent : IBinaryConvertible {
    public StructChild Child { get; } = new();

    [RAtPointerOrNull(nameof(Child.FieldPointer), 123)]
    public StructItem? Field { get; set; }
  }

  [BinarySchema]
  public partial class StructChild : IChildOf<StructParent>, IBinaryConvertible {
    public StructParent Parent { get; set; } = null!;

    [WPointerToOrNull(nameof(Parent.Field), 123)]
    public byte FieldPointer { get; set; }
  }

  private static async Task AssertPointerToOrNullBehavior_<TParent>(
      Func<TParent> createWithValue,
      Func<TParent, int?> getValue)
      where TParent : IBinaryConvertible, new() {
    // Read non-null
    using (var br = new SchemaBinaryReader(new MemoryStream([1, 12, 0, 0, 0]))) {
      var read = br.ReadNew<TParent>();
      Assert.AreEqual(12, getValue(read));
    }

    // Read null
    using (var br = new SchemaBinaryReader(new MemoryStream([123]))) {
      var read = br.ReadNew<TParent>();
      Assert.IsNull(getValue(read));
    }

    // Write non-null
    {
      var parent = createWithValue();
      var bw = new SchemaBinaryWriter();
      parent.Write(bw);
      var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
      CollectionAssert.AreEqual(new byte[] { 1, 12, 0, 0, 0 }, bytes);
    }

    // Write null
    {
      var parent = new TParent();
      var bw = new SchemaBinaryWriter();
      parent.Write(bw);
      var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
      CollectionAssert.AreEqual(new byte[] { 123 }, bytes);
    }
  }

  [Test]
  public Task TestPointerToOrNullClass()
    => AssertPointerToOrNullBehavior_<ClassParent>(
        () => new() { Field = new ClassItem { Value = 12 } },
        p => p.Field?.Value);

  [Test]
  public Task TestPointerToOrNullPrimitive()
    => AssertPointerToOrNullBehavior_<PrimitiveParent>(
        () => new() { Field = 12 },
        p => p.Field);

  [Test]
  public Task TestPointerToOrNullStruct()
    => AssertPointerToOrNullBehavior_<StructParent>(
        () => new() { Field = new StructItem { Value = 12 } },
        p => p.Field?.Value);
}

