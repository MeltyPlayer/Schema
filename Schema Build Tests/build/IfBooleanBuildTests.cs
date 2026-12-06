using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

internal partial class IfBooleanBuildTests {
  [BinarySchema]
  public partial class AlignedContainer : IBinaryConvertible {
    public int Value { get; set; }
  }

  [BinarySchema]
  public partial class AlignWithIfBooleanWrapper : IBinaryConvertible {
    [IfBoolean(SchemaIntegerType.BYTE)]
    [AlignStart(4)]
    public AlignedContainer? AlignedImmediate { get; set; }

    [IntegerFormat(SchemaIntegerType.BYTE)]
    public bool Flag { get; private set; }

    public AlignWithIfBooleanWrapper SetFlag(bool value) {
      this.Flag = value;
      return this;
    }

    [RIfBoolean(nameof(Flag))]
    [AlignStart(4)]
    public AlignedContainer? AlignedOther { get; set; }
  }

  [Test]
  public async Task TestNullSkipsAlignStart() {
    var wrapper = new AlignWithIfBooleanWrapper {
        AlignedImmediate = null,
        AlignedOther = null,
    }.SetFlag(false);

    var bw = new SchemaBinaryWriter();
    wrapper.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    CollectionAssert.AreEqual(new byte[] { 0, 0 }, bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadNew<AlignWithIfBooleanWrapper>();
    Assert.IsNull(read.AlignedImmediate);
    Assert.IsFalse(read.Flag);
    Assert.IsNull(read.AlignedOther);
  }

  [Test]
  public async Task TestTrueValuesAlignAndRoundTrip() {
    var wrapper = new AlignWithIfBooleanWrapper {
        AlignedImmediate = new AlignedContainer { Value = 0x11223344 },
        AlignedOther = new AlignedContainer { Value = 0x55667788 },
    }.SetFlag(true);

    var bw = new SchemaBinaryWriter();
    wrapper.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    CollectionAssert.AreEqual(
        new byte[] {
            1, 0, 0, 0,
            0x44, 0x33, 0x22, 0x11,
            1, 0, 0, 0,
            0x88, 0x77, 0x66, 0x55,
        },
        bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadNew<AlignWithIfBooleanWrapper>();
    Assert.AreEqual(0x11223344, read.AlignedImmediate?.Value);
    Assert.IsTrue(read.Flag);
    Assert.AreEqual(0x55667788, read.AlignedOther?.Value);
  }
}
