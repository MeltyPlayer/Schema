using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

public partial class SequenceTests {
  [BinarySchema]
  public partial class SequenceWrapper : IBinaryConvertible {
    [ElementCount(SchemaIntegerType.Byte)]
    public int[] Values { get; set; }

    public override bool Equals(object other) {
      if (other is SequenceWrapper otherSequenceWrapper) {
        return this.Values.SequenceEqual(otherSequenceWrapper.Values);
      }

      return false;
    }
  }

  [Test]
  public void TestWriteAndRead() {
    var expectedSw = new SequenceWrapper {
        Values = [1, 2, 3, 4, 5, 9, 8, 7, 6]
    };

    var ms = new MemoryStream();

    var endianness = Endianness.BigEndian;

    var ew = new SchemaBinaryWriter(endianness);
    expectedSw.Write(ew);
    ew.CompleteAndCopyTo(ms);

    ms.Position = 0;
    var er = new SchemaBinaryReader(ms, endianness);
    var actualSw = er.ReadNew<SequenceWrapper>();
    Assert.AreEqual(expectedSw, actualSw);
  }


  [BinarySchema]
  public partial class Uint32LengthSequenceWrapper : IBinaryConvertible {
    [ElementCount(SchemaIntegerType.UInt32)]
    public int[] Values { get; set; }

    public override bool Equals(object other) {
      if (other is Uint32LengthSequenceWrapper otherSequenceWrapper) {
        return this.Values.SequenceEqual(otherSequenceWrapper.Values);
      }

      return false;
    }
  }

  [Test]
  public void TestWriteAndReadWithUint32Length() {
    var expectedSw = new Uint32LengthSequenceWrapper {
        Values = [1, 2, 3, 4, 5, 9, 8, 7, 6]
    };

    var ms = new MemoryStream();

    var endianness = Endianness.BigEndian;

    var ew = new SchemaBinaryWriter(endianness);
    expectedSw.Write(ew);
    ew.CompleteAndCopyTo(ms);

    ms.Position = 0;
    var er = new SchemaBinaryReader(ms, endianness);
    var actualSw = er.ReadNew<Uint32LengthSequenceWrapper>();
    Assert.AreEqual(expectedSw, actualSw);
  }


  [BinarySchema]
  public partial class Uint16LengthSequenceWrapper : IBinaryConvertible {
    [WElementCountOf(nameof(Values))]
    private ushort length;

    [RElementCount(nameof(length))]
    public int[] Values { get; set; }

    public override bool Equals(object other) {
      if (other is Uint16LengthSequenceWrapper otherSequenceWrapper) {
        return this.Values.SequenceEqual(otherSequenceWrapper.Values);
      }

      return false;
    }
  }

  [Test]
  public void TestWriteAndReadWithUint16Length() {
    var expectedSw = new Uint16LengthSequenceWrapper {
        Values = [1, 2, 3, 4, 5, 9, 8, 7, 6]
    };

    var ms = new MemoryStream();

    var endianness = Endianness.BigEndian;

    var ew = new SchemaBinaryWriter(endianness);
    expectedSw.Write(ew);
    ew.CompleteAndCopyTo(ms);

    ms.Position = 0;
    var er = new SchemaBinaryReader(ms, endianness);
    var actualSw = er.ReadNew<Uint16LengthSequenceWrapper>();
    Assert.AreEqual(expectedSw, actualSw);
  }


  [BinarySchema]
  public partial class Uint64LengthSequenceWrapper : IBinaryConvertible {
    [WElementCountOf(nameof(Values))]
    private ulong length;

    [RElementCount(nameof(length))]
    public int[] Values { get; set; }

    public override bool Equals(object other) {
      if (other is Uint64LengthSequenceWrapper otherSequenceWrapper) {
        return this.Values.SequenceEqual(otherSequenceWrapper.Values);
      }

      return false;
    }
  }

  [Test]
  public void TestWriteAndReadWithUint64Length() {
    var expectedSw = new Uint64LengthSequenceWrapper {
        Values = [1, 2, 3, 4, 5, 9, 8, 7, 6]
    };

    var ms = new MemoryStream();

    var endianness = Endianness.BigEndian;

    var ew = new SchemaBinaryWriter(endianness);
    expectedSw.Write(ew);
    ew.CompleteAndCopyTo(ms);

    ms.Position = 0;
    var er = new SchemaBinaryReader(ms, endianness);
    var actualSw = er.ReadNew<Uint64LengthSequenceWrapper>();
    Assert.AreEqual(expectedSw, actualSw);
  }

  [BinarySchema]
  public partial class ImmutableArrayContainer : IBinaryConvertible {
    [ElementCount(3)]
    public ImmutableArray<int> Ints { get; set; }

    public ImmutableArray<ushort> ReadOnlyShorts { get; } =
      ImmutableArray.Create((ushort) 11, (ushort) 22);
  }

  [Test]
  public async Task TestImmutableArrayRoundTrip() {
    var value = new ImmutableArrayContainer {
        Ints = ImmutableArray.Create(10, 20, 30),
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(value);
  }

  [BinarySchema]
  public partial class JaggedMemoryContainer : IBinaryConvertible {
    public System.Memory<int>[] Rows { get; } = [new int[2], new int[3]];
  }

  [Test]
  public async Task TestJaggedMemoryArrayRoundTrip() {
    var value = new JaggedMemoryContainer();
    value.Rows[0].Span[0] = 1;
    value.Rows[0].Span[1] = 2;
    value.Rows[1].Span[0] = 3;
    value.Rows[1].Span[1] = 4;
    value.Rows[1].Span[2] = 5;
    await BinarySchemaAssert.WritesAndReadsIdentically(value);
  }

  [BinarySchema]
  public partial class MultiDimSlot : IBinaryConvertible {
    public int Value { get; set; }
  }

  [BinarySchema]
  public partial class MultiDimSequenceContainer : IBinaryConvertible {
    public int[,] Grid { get; } = new int[2, 3];
    public MultiDimSlot[,] Slots { get; } = new MultiDimSlot[2, 2];
  }

  [Test]
  public async Task TestMultiDimSequencesRoundTrip() {
    var value = new MultiDimSequenceContainer {
        Grid = { [0, 0] = 1, [0, 1] = 2, [0, 2] = 3, [1, 0] = 4, [1, 1] = 5, [1, 2] = 6 },
        Slots = {
            [0, 0] = new MultiDimSlot { Value = 10 },
            [0, 1] = new MultiDimSlot { Value = 20 },
            [1, 0] = new MultiDimSlot { Value = 30 },
            [1, 1] = new MultiDimSlot { Value = 40 },
        },
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(value);
  }
}