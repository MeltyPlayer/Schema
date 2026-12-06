using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;
using schema.util.enumerables;
using schema.util.sequences;


namespace build;

internal partial class Slice3RegressionTests {
  [BinarySchema]
  public partial class InitPropertyWrapper : IBinaryConvertible {
    public uint Magic { get; init; } = 0x11223344;
    public byte Payload { get; set; }
  }

  public class BaseContainer {
    public virtual byte Header { get; protected set; }
    public byte BaseCount { get; } = 3;
  }

  [BinarySchema]
  public partial class DerivedContainer : BaseContainer, IBinaryConvertible {
    public override byte Header { get; protected set; }

    [RSequenceLengthSource(nameof(BaseCount))]
    public byte[] Values { get; set; }
  }

  public class HandWrittenInner : IBinaryConvertible {
    private int unusedPrivate_;

    public void Read(IBinaryReader br) {
      this.unusedPrivate_ = br.ReadByte();
    }

    public void Write(IBinaryWriter bw) {
      bw.WriteByte((byte) this.unusedPrivate_);
    }
  }

  [BinarySchema]
  public partial class NonSchemaChildWrapper : IBinaryConvertible {
    public HandWrittenInner Inner { get; } = new();
  }

  [BinarySchema]
  public partial class ConstLengthSeqImpl
      : IConstLengthSequence<ConstLengthSeqImpl, byte> {
    [RSequenceLengthSource(nameof(Count))]
    private byte[] data_ = [];

    [Skip]
    public int Count => this.data_.Length;

    [Skip]
    public byte this[int index] {
      get => this.data_[index];
      set => this.data_[index] = value;
    }

    public byte GetDefault() => 0;

    public ConstLengthSeqImpl CloneWithNewLength(int newLength)
      => new() { data_ = this.data_.Resized(newLength).ToArray() };

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
    public IEnumerator<byte> GetEnumerator()
      => ((IEnumerable<byte>) this.data_).GetEnumerator();
  }

  [BinarySchema]
  public partial class ReadOnlySeqImpl
      : IReadOnlySequence<ReadOnlySeqImpl, byte> {
    [RSequenceLengthSource(nameof(Count))]
    private byte[] data_ = [];

    [Skip]
    public int Count => this.data_.Length;

    [Skip]
    public byte this[int index] => this.data_[index];

    public byte GetDefault() => 0;

    public ReadOnlySeqImpl CloneWithNewLength(int newLength)
      => new() { data_ = this.data_.Resized(newLength).ToArray() };

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
    public IEnumerator<byte> GetEnumerator()
      => ((IEnumerable<byte>) this.data_).GetEnumerator();
  }

  [BinarySchema]
  public partial class ConstLengthSeqWrapper : IBinaryConvertible {
    [SequenceLengthSource(SchemaIntegerType.BYTE)]
    public ConstLengthSeqImpl Sequence { get; set; } = new();

    [SequenceLengthSource(SchemaIntegerType.BYTE)]
    public ReadOnlySeqImpl ReadOnlySequence { get; set; } = new();
  }

  [BinarySchema]
  public partial class ConstAndNamedAttrWrapper : IBinaryConvertible {
    private const string COUNT_NAME = nameof(Count);

    public byte Count { get; private set; }

    [RSequenceLengthSource(COUNT_NAME)]
    public byte[] Items { get; set; } = [];

    public byte OtherCount { get; private set; }

    [RSequenceLengthSource(otherMemberName: nameof(ConstAndNamedAttrWrapper.OtherCount))]
    public byte[] OtherItems { get; set; } = [];

    public ConstAndNamedAttrWrapper SetCounts(byte count, byte otherCount) {
      this.Count = count;
      this.OtherCount = otherCount;
      return this;
    }
  }

  [Test]
  public async Task TestInitOnlyPropertyRoundTrip() {
    var wrapper = new InitPropertyWrapper { Payload = 0x5A };
    var bw = new SchemaBinaryWriter();
    wrapper.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadNew<InitPropertyWrapper>();
    Assert.AreEqual(0x11223344u, read.Magic);
    Assert.AreEqual(0x5A, read.Payload);
  }

  [Test]
  public async Task TestDerivedOverriddenAndInheritedMembersRoundTrip() {
    var obj = new DerivedContainer {
        Values = [10, 20, 30],
    };
    typeof(BaseContainer).GetProperty(nameof(BaseContainer.Header))!
                         .SetValue(obj, (byte) 7);

    var bw = new SchemaBinaryWriter();
    obj.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new byte[] { 7, 3, 10, 20, 30 }, bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadNew<DerivedContainer>();
    Assert.AreEqual(7, read.Header);
    Assert.AreEqual(3, read.BaseCount);
    CollectionAssert.AreEqual(new byte[] { 10, 20, 30 }, read.Values);
  }

  [Test]
  public void TestNonBinarySchemaChildDoesNotGenerateSchemaSize() {
    Assert.IsNull(typeof(NonSchemaChildWrapper).GetField("SCHEMA_SIZE"));
  }

  [Test]
  public async Task TestConstLengthSequenceCloneAndResizeRoundTrip() {
    var seq = new ConstLengthSeqImpl().CloneWithNewLength(3);
    seq[0] = 11;
    seq[1] = 22;
    seq[2] = 33;

    var readOnlySeq = new ReadOnlySeqImpl().CloneWithNewLength(2);
    // Test CloneAndResizeSequence for IReadOnlySequence via generated wrapper + helper
    var wrapper = new ConstLengthSeqWrapper {
        Sequence = seq,
        ReadOnlySequence = readOnlySeq,
    };
    var bw = new SchemaBinaryWriter();
    wrapper.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);
    CollectionAssert.AreEqual(new byte[] { 3, 11, 22, 33, 2, 0, 0 }, bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var read = br.ReadNew<ConstLengthSeqWrapper>();
    Assert.AreEqual(3, read.Sequence.Count);
    CollectionAssert.AreEqual(new byte[] { 11, 22, 33 }, read.Sequence);
    Assert.AreEqual(2, read.ReadOnlySequence.Count);
    CollectionAssert.AreEqual(new byte[] { 0, 0 }, read.ReadOnlySequence);

    var roResized = SequencesUtil.CloneAndResizeSequence(
        (IReadOnlySequence<ReadOnlySeqImpl, byte>) readOnlySeq, 4);
    Assert.AreEqual(4, roResized.Count);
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

