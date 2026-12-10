using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build.attributes.sequence;

public partial class RSequenceLengthAttributeTests {
  [BinarySchema]
  public partial class ReadonlyListClass : IBinaryConvertible {
    [WLengthOfSequence(nameof(Values))]
    private uint count_;

    [RSequenceLength(nameof(count_))]
    public readonly List<int> Values = [];
  }

  [BinarySchema]
  public partial class ConstAndNamedAttrWrapper : IBinaryConvertible {
    private const string COUNT_NAME = nameof(Count);

    [WLengthOfSequence(nameof(Items))]
    public byte Count { get; private set; }

    [RSequenceLength(COUNT_NAME)]
    public byte[] Items { get; set; } = [];

    [WLengthOfSequence(nameof(OtherItems))]
    public byte OtherCount { get; private set; }

    [RSequenceLength(otherMemberName: nameof(ConstAndNamedAttrWrapper.OtherCount))]
    public byte[] OtherItems { get; set; } = [];

    public ConstAndNamedAttrWrapper SetCounts(byte count, byte otherCount) {
      this.Count = count;
      this.OtherCount = otherCount;
      return this;
    }
  }

  [Test]
  public async Task TestConstStringAttributeArgumentRoundTrip() {
    var wrapper = new ConstAndNamedAttrWrapper {
        Items = [0xAA, 0xBB],
        OtherItems = [0xCC],
    }.SetCounts(2, 1);
    var bw = new SchemaBinaryWriter();
    wrapper.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new byte[] { 2, 0xAA, 0xBB, 1, 0xCC }, bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadNew<ConstAndNamedAttrWrapper>();
    Assert.AreEqual(2, read.Count);
    Assert.AreEqual(1, read.OtherCount);
    CollectionAssert.AreEqual(new byte[] { 0xAA, 0xBB }, read.Items);
    CollectionAssert.AreEqual(new byte[] { 0xCC }, read.OtherItems);
  }
}