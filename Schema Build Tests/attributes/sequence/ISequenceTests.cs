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

using IgnoreAttribute = schema.binary.attributes.IgnoreAttribute;


namespace build;

public partial class ISequenceTests {
  [BinarySchema]
  public partial class MutableSequenceWrapper1 : IBinaryConvertible {
    [ElementCount(SchemaIntegerType.UInt32)]
    public MutableSequenceImpl<IntWrapper> Sequence { get; } = new();

    public override bool Equals(object? otherObj) {
      if (otherObj is MutableSequenceWrapper1 other) {
        return this.Sequence.Equals(other.Sequence);
      }

      return false;
    }
  }

  [Test]
  public void TestWriteAndRead1() {
    var expectedSw = new MutableSequenceWrapper1();
    expectedSw.Sequence.AddRange(
        new[] { 1, 2, 3, 4, 5, 9, 8, 7, 6 }
            .Select(value => new IntWrapper { Value = value }));

    var ms = new MemoryStream();

    var endianness = Endianness.BigEndian;
    var ew = new SchemaBinaryWriter(endianness);

    expectedSw.Write(ew);
    ew.CompleteAndCopyTo(ms);
    Assert.AreEqual(4 + 9 * 4, ms.Position);

    ms.Position = 0;
    var er = new SchemaBinaryReader(ms, endianness);
    var actualSw = er.ReadNew<MutableSequenceWrapper1>();

    Assert.AreEqual(expectedSw, actualSw);
  }


  [BinarySchema]
  public partial class MutableSequenceWrapper2 : IBinaryConvertible {
    [WElementCountOf(nameof(Sequence))]
    public int Count {
      get => this.Sequence.Count;
      private set => this.Sequence.Count = value;
    }

    [RElementCount(nameof(Count))]
    public MutableSequenceImpl<IntWrapper> Sequence { get; } = new();

    public override bool Equals(object? otherObj) {
      if (otherObj is MutableSequenceWrapper2 other) {
        return this.Sequence.Equals(other.Sequence);
      }

      return false;
    }
  }

  [Test]
  public void TestWriteAndRead2() {
    var expectedSw = new MutableSequenceWrapper2();
    expectedSw.Sequence.AddRange(
        new[] { 1, 2, 3, 4, 5, 9, 8, 7, 6 }
            .Select(value => new IntWrapper { Value = value }));

    var ms = new MemoryStream();

    var endianness = Endianness.BigEndian;
    var ew = new SchemaBinaryWriter(endianness);

    expectedSw.Write(ew);
    ew.CompleteAndCopyTo(ms);
    Assert.AreEqual(4 + 9 * 4, ms.Position);

    ms.Position = 0;
    var er = new SchemaBinaryReader(ms, endianness);
    var actualSw = er.ReadNew<MutableSequenceWrapper2>();

    Assert.AreEqual(expectedSw, actualSw);
  }


  [BinarySchema]
  public partial class MutableSequenceImpl<T>
      : ISchemaSequence<MutableSequenceImpl<T>, T>
      where T : IBinaryConvertible, new() {
    [RElementCount(nameof(Count))]
    private readonly List<T> impl_ = [];

    public T GetDefault() => new();

    [Ignore]
    public int Count {
      get => this.impl_.Count;
      set => SequencesUtil.ResizeSequenceInPlace(this.impl_, value);
    }

    [Ignore]
    public IReadOnlyList<T> Values => this.impl_;

    [Ignore]
    public T this[int index] {
      get => this.impl_[index];
      set => this.impl_[index] = value;
    }

    public void Clear() => this.impl_.Clear();

    public void ResizeInPlace(int newLength) {
      SequencesUtil.ResizeSequenceInPlace(this.impl_, newLength);
    }

    public void AddRange(IEnumerable<T> values)
      => this.impl_.AddRange(values);

    public MutableSequenceImpl<T> CloneWithNewLength(int newLength) {
      var sequence = new MutableSequenceImpl<T>();
      sequence.AddRange(this.impl_.Resized(newLength));
      return sequence;
    }

    IEnumerator IEnumerable.GetEnumerator() => this.GetEnumerator();
    public IEnumerator<T> GetEnumerator() => this.impl_.GetEnumerator();

    public override bool Equals(object? otherObj) {
      if (otherObj is MutableSequenceImpl<T> other) {
        return this.Values.SequenceEqual(other.Values);
      }

      return false;
    }
  }

  [BinarySchema]
  public partial class IntWrapper : IBinaryConvertible {
    public int Value { get; set; }

    public override bool Equals(object? otherObj) {
      if (otherObj is IntWrapper other) {
        return this.Value == other.Value;
      }

      return false;
    }
  }

  [BinarySchema]
  public partial class ConstLengthSeqImpl
      : IConstLengthSchemaSequence<ConstLengthSeqImpl, byte> {
    [RElementCount(nameof(Count))]
    private byte[] data_ = [];

    [Ignore]
    public int Count => this.data_.Length;

    [Ignore]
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
      : IReadOnlySchemaSequence<ReadOnlySeqImpl, byte> {
    [RElementCount(nameof(Count))]
    private byte[] data_ = [];

    [Ignore]
    public int Count => this.data_.Length;

    [Ignore]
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
    [ElementCount(SchemaIntegerType.Byte)]
    public ConstLengthSeqImpl Sequence { get; set; } = new();

    [ElementCount(SchemaIntegerType.Byte)]
    public ReadOnlySeqImpl ReadOnlySequence { get; set; } = new();
  }

  [Test]
  public async Task TestConstLengthSequenceCloneAndResizeRoundTrip() {
    var seq = new ConstLengthSeqImpl().CloneWithNewLength(3);
    seq[0] = 11;
    seq[1] = 22;
    seq[2] = 33;

    var readOnlySeq = new ReadOnlySeqImpl().CloneWithNewLength(2);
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
        (IReadOnlySchemaSequence<ReadOnlySeqImpl, byte>) readOnlySeq, 4);
    Assert.AreEqual(4, roResized.Count);
  }
}