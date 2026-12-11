using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;


namespace build;

public partial class RUntilEofAttributeTests {
  [BinarySchema]
  public partial class ByteSequenceWrapper : IBinaryConvertible {
    [RUntilEof]
    public byte[] Values { get; set; }

    public override bool Equals(object other) {
      if (other is ByteSequenceWrapper otherSequenceWrapper) {
        return this.Values.SequenceEqual(otherSequenceWrapper.Values);
      }

      return false;
    }

    public override string ToString() => string.Join(", ", Values);
  }

  [Test]
  public void TestWriteAndReadBytes() {
    var expectedSw = new ByteSequenceWrapper {
        Values = [1, 2, 3, 4, 5, 9, 8, 7, 6]
    };

    var ms = new MemoryStream();

    var endianness = Endianness.BigEndian;

    var ew = new SchemaBinaryWriter(endianness);
    expectedSw.Write(ew);
    ew.CompleteAndCopyTo(ms);

    ms.Position = 0;
    var er = new SchemaBinaryReader(ms, endianness);
    var actualSw = er.ReadNew<ByteSequenceWrapper>();
    Assert.AreEqual(expectedSw, actualSw);
  }

  [Test]
  public void TestWriteAndReadBytesInSubstream() {
    var bytes = new byte[] { 0, 0, 0, 1, 2, 3, 4, 5, 6, 0, 0, 0, };
    var expectedSw = new ByteSequenceWrapper {
        Values = [1, 2, 3, 4, 5, 6]
    };

    var ms = new MemoryStream(bytes);
    var br = new SchemaBinaryReader(ms);

    ByteSequenceWrapper actualSw = default;
    br.ScopedReadAt(3,
                 expectedSw.Values.Length,
                 () => {
                   Assert.AreEqual(3, br.Position);
                   Assert.AreEqual(9, br.Length);

                   actualSw = br.ReadNew<ByteSequenceWrapper>();

                   Assert.AreEqual(9, br.Position);
                 });

    Assert.AreEqual(expectedSw, actualSw);
  }

  [Test]
  public void TestWriteAndReadBytesInLocalSubstream() {
    var bytes = new byte[] { 0, 0, 0, 1, 2, 3, 4, 5, 6, 0, 0, 0, };
    var expectedSw = new ByteSequenceWrapper {
        Values = [1, 2, 3, 4, 5, 6]
    };

    var ms = new MemoryStream(bytes);
    var br = new SchemaBinaryReader(ms);

    br.Position = 1;
    br.PushPositionScope();
    Assert.AreEqual(0, br.Position);

    ByteSequenceWrapper actualSw = default;
    br.ScopedReadAt(2,
                 expectedSw.Values.Length,
                 () => {
                   Assert.AreEqual(2, br.Position);
                   Assert.AreEqual(8, br.Length);

                   actualSw = br.ReadNew<ByteSequenceWrapper>();

                   Assert.AreEqual(8, br.Position);
                 });

    Assert.AreEqual(expectedSw, actualSw);
  }

  [BinarySchema]
  public partial class IntSequenceWrapper : IBinaryConvertible {
    [RUntilEof]
    public int[] Values { get; set; }

    public override bool Equals(object other) {
      if (other is IntSequenceWrapper otherSequenceWrapper) {
        return this.Values.SequenceEqual(otherSequenceWrapper.Values);
      }

      return false;
    }

    public override string ToString() => string.Join(", ", Values);
  }

  [Test]
  public void TestWriteAndReadInts() {
    var expectedSw = new IntSequenceWrapper {
        Values = [1, 2, 3, 4, 5, 9, 8, 7, 6]
    };

    var ms = new MemoryStream();

    var endianness = Endianness.BigEndian;

    var ew = new SchemaBinaryWriter(endianness);
    expectedSw.Write(ew);
    ew.CompleteAndCopyTo(ms);

    ms.Position = 0;
    var er = new SchemaBinaryReader(ms, endianness);
    var actualSw = er.ReadNew<IntSequenceWrapper>();
    Assert.AreEqual(expectedSw, actualSw);
  }


  [BinarySchema]
  public partial class Vector3f : IBinaryConvertible {
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }

    public override bool Equals(object other) {
      if (other is Vector3f otherVector) {
        return X == otherVector.X &&
               Y == otherVector.Y &&
               Z == otherVector.Z;
      }

      return false;
    }

    public override string ToString() => $"({X}, {Y}, {Z})";
  }

  [BinarySchema]
  public partial class FloatClassSequenceWrapper : IBinaryConvertible {
    [RUntilEof]
    public Vector3f[] Values { get; set; }

    public override bool Equals(object other) {
      if (other is FloatClassSequenceWrapper otherSequenceWrapper) {
        return this.Values.SequenceEqual(otherSequenceWrapper.Values);
      }

      return false;
    }

    public override string ToString()
      => string.Join(", ", Values.Select(value => value.ToString()));
  }

  [Test]
  public void TestWriteAndReadClasses() {
    var expectedSw = new FloatClassSequenceWrapper {
        Values = [
            new() { X = 1, Y = 2, Z = 3 },
            new() { X = 2, Y = 3, Z = 4 },
            new() { X = 3, Y = 4, Z = 5 }
        ],
    };

    var ms = new MemoryStream();

    var endianness = Endianness.BigEndian;

    var ew = new SchemaBinaryWriter(endianness);
    expectedSw.Write(ew);
    ew.CompleteAndCopyTo(ms);

    ms.Position = 0;
    var er = new SchemaBinaryReader(ms, endianness);
    var actualSw = er.ReadNew<FloatClassSequenceWrapper>();
    Assert.AreEqual(expectedSw, actualSw);
  }


  [BinarySchema]
  public partial class Vector3b : IBinaryConvertible {
    public byte X { get; set; }
    public byte Y { get; set; }
    public byte Z { get; set; }

    public override bool Equals(object other) {
      if (other is Vector3b otherVector) {
        return X == otherVector.X &&
               Y == otherVector.Y &&
               Z == otherVector.Z;
      }

      return false;
    }

    public override string ToString() => $"({X}, {Y}, {Z})";
  }

  [BinarySchema]
  public partial class ByteClassSequenceWrapper : IBinaryConvertible {
    [RUntilEof]
    public Vector3b[] Values { get; set; }

    public override bool Equals(object other) {
      if (other is ByteClassSequenceWrapper otherSequenceWrapper) {
        return this.Values.SequenceEqual(otherSequenceWrapper.Values);
      }

      return false;
    }

    public override string ToString()
      => string.Join(", ", Values.Select(value => value.ToString()));
  }

  [Test]
  public void TestWriteAndReadClassesInLocalSubstream() {
    var bytes = new byte[] { 0, 0, 0, 1, 2, 3, 2, 3, 4, 3, 4, 5, 0, 0, 0, };
    var expectedSw = new ByteClassSequenceWrapper {
        Values = [
            new() { X = 1, Y = 2, Z = 3 },
            new() { X = 2, Y = 3, Z = 4 },
            new() { X = 3, Y = 4, Z = 5 }
        ],
    };

    var ms = new MemoryStream(bytes);
    var br = new SchemaBinaryReader(ms);

    br.Position = 1;
    br.PushPositionScope();
    Assert.AreEqual(0, br.Position);

    ByteClassSequenceWrapper actualSw = default;
    br.ScopedReadAt(2,
                 3 * expectedSw.Values.Length,
                 () => {
                   Assert.AreEqual(2, br.Position);
                   Assert.AreEqual(11, br.Length);

                   actualSw = br.ReadNew<ByteClassSequenceWrapper>();

                   Assert.AreEqual(11, br.Position);
                 });

    Assert.AreEqual(expectedSw, actualSw);
  }

  [BinarySchema]
  public partial class Int24ArraySequenceWrapper : IBinaryConvertible {
    [RUntilEof]
    [NumberFormat(SchemaNumberType.Int24)]
    public int[] Values { get; set; }

    public override bool Equals(object? other)
      => other is Int24ArraySequenceWrapper otherWrapper &&
         this.Values.SequenceEqual(otherWrapper.Values);

    public override int GetHashCode() => 0;
  }

  [Test]
  public void TestWriteAndReadInt24Array() {
    var expectedSw = new Int24ArraySequenceWrapper {
        Values = [1, -2, 8388607, -8388608],
    };

    var ms = new MemoryStream();
    var ew = new SchemaBinaryWriter(Endianness.LittleEndian);
    expectedSw.Write(ew);
    ew.CompleteAndCopyTo(ms);

    ms.Position = 0;
    var er = new SchemaBinaryReader(ms, Endianness.LittleEndian);
    var actualSw = er.ReadNew<Int24ArraySequenceWrapper>();
    Assert.AreEqual(expectedSw, actualSw);
  }

  [BinarySchema]
  public partial class UntilEofKnownStructAndStringContainer : IBinaryDeserializable {
    [ScopedSize(SchemaIntegerType.UInt32)]
    public InnerVecs Vecs { get; set; } = new();

    [ScopedSize(SchemaIntegerType.UInt32)]
    public InnerStrings Strings { get; set; } = new();

    [BinarySchema]
    public partial class InnerVecs : IBinaryConvertible {
      [RUntilEof]
      public List<Vector3> Points { get; set; } = [];
    }

    [BinarySchema]
    public partial class InnerStrings : IBinaryDeserializable {
      [RUntilEof]
      public string[] Names { get; set; } = [];
    }
  }

  [Test]
  public void TestUntilEofKnownStructAndStringRead() {
    var vecs = new UntilEofKnownStructAndStringContainer.InnerVecs {
        Points = [new Vector3(1, 2, 3), new Vector3(4, 5, 6)],
    };
    var vecBytes = new MemoryStream();
    var vbw = new SchemaBinaryWriter();
    vecs.Write(vbw);
    vbw.CompleteAndCopyTo(vecBytes);

    var ms = new MemoryStream();
    var bw = new SchemaBinaryWriter();
    bw.WriteUInt32((uint) vecBytes.Length);
    bw.WriteBytes(vecBytes.ToArray());

    var strPayload = new MemoryStream();
    var sbw = new SchemaBinaryWriter();
    sbw.WriteNullTerminatedString("foo");
    sbw.WriteNullTerminatedString("bar");
    sbw.CompleteAndCopyTo(strPayload);

    bw.WriteUInt32((uint) strPayload.Length);
    bw.WriteBytes(strPayload.ToArray());
    bw.CompleteAndCopyTo(ms);
    ms.Position = 0;

    var br = new SchemaBinaryReader(ms);
    var parsed = br.ReadNew<UntilEofKnownStructAndStringContainer>();
    Assert.That(parsed.Vecs.Points, Is.EqualTo(vecs.Points));
    Assert.That(parsed.Strings.Names, Is.EqualTo(new[] { "foo", "bar" }));
  }
}