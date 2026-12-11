using System.IO;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;


namespace build;

public partial class StringLengthTests {
  [BinarySchema]
  public partial class StringWrapper : IBinaryConvertible {
    [StringLength(SchemaIntegerType.Byte)]
    public string TextWithByteLength { get; set; }

    [StringLength(4)]
    public string TextWithConstLength { get; set; }

    public override bool Equals(object other) {
      if (other is StringWrapper otherStringWrapper) {
        return this.TextWithByteLength.Equals(
                   otherStringWrapper.TextWithByteLength) &&
               this.TextWithConstLength.Equals(
                   otherStringWrapper.TextWithConstLength);
      }

      return false;
    }

    public override string ToString()
      => $"{this.TextWithByteLength}, {this.TextWithConstLength}";
  }

  [Test]
  public void TestWriteAndRead() {
    var expectedSw = new StringWrapper {
        TextWithByteLength = "foobar", TextWithConstLength = "foob",
    };

    var ms = new MemoryStream();

    var endianness = Endianness.BigEndian;
    var ew = new SchemaBinaryWriter(endianness);

    expectedSw.Write(ew);
    ew.CompleteAndCopyTo(ms);

    ms.Position = 0;
    var er = new SchemaBinaryReader(ms, endianness);
    var actualSw = er.ReadNew<StringWrapper>();

    Assert.AreEqual(expectedSw, actualSw);
  }
}