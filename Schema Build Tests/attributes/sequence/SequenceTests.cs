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
    [SequenceLength(SchemaIntegerType.BYTE)]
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
    [SequenceLength(SchemaIntegerType.UINT32)]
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
    [WLengthOfSequence(nameof(Values))]
    private ushort length;

    [RSequenceLength(nameof(length))]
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
    [WLengthOfSequence(nameof(Values))]
    private ulong length;

    [RSequenceLength(nameof(length))]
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
    [SequenceLength(3)]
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
}