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

    [RSequenceLength(nameof(Parent.ChildCount))]
    public byte[] Values { get; set; }
  }

  [BinarySchema]
  public partial class ClassParent : IBinaryConvertible {
    public byte ChildCount { get; private set; }

    [If(SchemaIntegerType.BYTE)]
    public ChildClass? NullableChild { get; set; }

    public ClassParent SetChildCount(byte value) {
      this.ChildCount = value;
      return this;
    }
  }

  [BinarySchema]
  public partial struct ChildStruct : IBinaryConvertible, IChildOf<StructParent> {
    public StructParent Parent { get; set; }

    [RSequenceLength(nameof(Parent.ItemCount))]
    public byte[] Values { get; set; }
  }

  [BinarySchema]
  public partial class StructParent : IBinaryConvertible {
    public byte ItemCount { get; private set; }

    public ChildStruct SingleChild { get; set; }

    [If(SchemaIntegerType.BYTE)]
    public ChildStruct? NullableChild { get; set; }

    [SequenceLength(SchemaIntegerType.BYTE)]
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

  public interface ISharedBaseHeader : IBinary {
    byte SharedCount { get; }
  }

  public interface ISharedParentHeader : ISharedBaseHeader;

  public interface IPolyUnionChild : IBinaryConvertible;

  [BinarySchema]
  public sealed partial class ReusableInterfaceChild
      : IBinaryConvertible, IChildOf<ISharedParentHeader> {
    public ISharedParentHeader Parent { get; set; } = null!;

    [RSequenceLength(nameof(Parent) + "." + nameof(ISharedParentHeader.SharedCount))]
    public byte[] Items { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class ReusableUnionChild
      : IPolyUnionChild, IChildOf<ISharedParentHeader> {
    public ISharedParentHeader Parent { get; set; } = null!;

    [RSequenceLength(nameof(Parent) + "." + nameof(ISharedParentHeader.SharedCount))]
    public ushort[] Shorts { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class InterfaceParentA : IBinaryConvertible, ISharedParentHeader {
    public byte SharedCount { get; private set; }
    public ReusableInterfaceChild Child { get; } = new();

    public InterfaceParentA SetCount(byte value) {
      this.SharedCount = value;
      return this;
    }
  }

  [BinarySchema]
  public sealed partial class InterfaceParentB : IBinaryConvertible, ISharedParentHeader {
    public byte SharedCount { get; private set; }
    public byte Tag { get; private set; }

    [SwitchOn(nameof(Tag))]
    [UnionCase((byte) 1, typeof(ReusableUnionChild))]
    public IPolyUnionChild Payload { get; set; } = null!;

    public InterfaceParentB SetCount(byte value) {
      this.SharedCount = value;
      return this;
    }
  }

  [Test]
  public async Task TestSharedInterfaceChildReusedAcrossMultipleParentsAndUnions() {
    var a = new InterfaceParentA {
        Child = { Items = [11, 22, 33] },
    }.SetCount(3);
    var bwA = new SchemaBinaryWriter();
    a.Write(bwA);
    var bytesA = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bwA);
    CollectionAssert.AreEqual(new byte[] { 3, 11, 22, 33 }, bytesA);

    using (var brA = new SchemaBinaryReader(new MemoryStream(bytesA))) {
      var readA = brA.ReadNew<InterfaceParentA>();
      Assert.AreSame(readA, readA.Child.Parent);
      CollectionAssert.AreEqual(new byte[] { 11, 22, 33 }, readA.Child.Items);
    }

    var b = new InterfaceParentB {
        Payload = new ReusableUnionChild { Shorts = [0x1122, 0x3344] },
    }.SetCount(2);
    var bwB = new SchemaBinaryWriter();
    b.Write(bwB);
    var bytesB = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bwB);
    CollectionAssert.AreEqual(
        new byte[] { 2, 1, 0x22, 0x11, 0x44, 0x33 },
        bytesB);

    using (var brB = new SchemaBinaryReader(new MemoryStream(bytesB))) {
      var readB = brB.ReadNew<InterfaceParentB>();
      var unionChild = (ReusableUnionChild) readB.Payload;
      Assert.AreSame(readB, unionChild.Parent);
      CollectionAssert.AreEqual(new ushort[] { 0x1122, 0x3344 }, unionChild.Shorts);
    }
  }
}
