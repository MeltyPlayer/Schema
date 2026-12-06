using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class IChildOfBuildTests {
  [BinarySchema]
  public partial class ChildClass : IBinaryConvertible, IChildOf<ClassParent> {
    public ClassParent Parent { get; set; }

    [RSequenceLengthSource(nameof(Parent.ChildCount))]
    public byte[] Values { get; set; }
  }

  [BinarySchema]
  public partial class ClassParent : IBinaryConvertible {
    public byte ChildCount { get; private set; }

    [IfBoolean(SchemaIntegerType.BYTE)]
    public ChildClass? NullableChild { get; set; }

    public ClassParent SetChildCount(byte value) {
      this.ChildCount = value;
      return this;
    }
  }

  [BinarySchema]
  public partial struct ChildStruct : IBinaryConvertible, IChildOf<StructParent> {
    public StructParent Parent { get; set; }

    [RSequenceLengthSource(nameof(Parent.ItemCount))]
    public byte[] Values { get; set; }
  }

  [BinarySchema]
  public partial class StructParent : IBinaryConvertible {
    public byte ItemCount { get; private set; }

    public ChildStruct SingleChild { get; set; }

    [IfBoolean(SchemaIntegerType.BYTE)]
    public ChildStruct? NullableChild { get; set; }

    [SequenceLengthSource(SchemaIntegerType.BYTE)]
    public ChildStruct[] ChildArray { get; set; }

    public StructParent SetItemCount(byte value) {
      this.ItemCount = value;
      return this;
    }
  }

  [Test]
  public async Task TestNullableClassChildNullAndNonnull() {
    var parentNull = new ClassParent { NullableChild = null }.SetChildCount(2);
    var bwNull = new SchemaBinaryWriter();
    parentNull.Write(bwNull);
    var nullBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bwNull);
    CollectionAssert.AreEqual(new byte[] { 2, 0 }, nullBytes);

    using (var brNull = new SchemaBinaryReader(new MemoryStream(nullBytes))) {
      var readNull = brNull.ReadNew<ClassParent>();
      Assert.AreEqual(2, readNull.ChildCount);
      Assert.IsNull(readNull.NullableChild);
    }

    var parentValue = new ClassParent {
        NullableChild = new ChildClass { Values = [10, 20, 30] },
    }.SetChildCount(3);
    var bwVal = new SchemaBinaryWriter();
    parentValue.Write(bwVal);
    var valBytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bwVal);
    CollectionAssert.AreEqual(new byte[] { 3, 1, 10, 20, 30 }, valBytes);

    using (var brVal = new SchemaBinaryReader(new MemoryStream(valBytes))) {
      var readVal = brVal.ReadNew<ClassParent>();
      Assert.NotNull(readVal.NullableChild);
      Assert.AreSame(readVal, readVal.NullableChild!.Parent);
      CollectionAssert.AreEqual(new byte[] { 10, 20, 30 },
                                readVal.NullableChild.Values);
    }
  }

  [Test]
  public async Task TestStructChildAndArrayRoundTrip() {
    var parent = new StructParent {
        SingleChild = new ChildStruct { Values = [1, 2] },
        NullableChild = new ChildStruct { Values = [3, 4] },
        ChildArray = [
            new ChildStruct { Values = [5, 6] },
            new ChildStruct { Values = [7, 8] },
        ],
    }.SetItemCount(2);

    var bw = new SchemaBinaryWriter();
    parent.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new byte[] { 2, 1, 2, 1, 3, 4, 2, 5, 6, 7, 8 },
                              bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadNew<StructParent>();
    Assert.AreSame(read, read.SingleChild.Parent);
    CollectionAssert.AreEqual(new byte[] { 1, 2 }, read.SingleChild.Values);
    Assert.IsTrue(read.NullableChild.HasValue);
    Assert.AreSame(read, read.NullableChild!.Value.Parent);
    CollectionAssert.AreEqual(new byte[] { 3, 4 },
                              read.NullableChild.Value.Values);
    Assert.AreEqual(2, read.ChildArray.Length);
    Assert.AreSame(read, read.ChildArray[0].Parent);
    Assert.AreSame(read, read.ChildArray[1].Parent);
    CollectionAssert.AreEqual(new byte[] { 7, 8 }, read.ChildArray[1].Values);
  }
}
