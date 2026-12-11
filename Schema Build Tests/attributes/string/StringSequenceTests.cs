using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;


namespace build;

public partial class StringSequenceTests {
  [BinarySchema]
  public partial class InlineStringSequences : IBinaryConvertible {
    [ElementCount(SchemaIntegerType.Byte)]
    [NullTerminated]
    public string[] NullTermArray { get; set; } = [];

    [ElementCount(2)]
    [CharCount(4)]
    public List<string> FixedList { get; } = [];

    [ElementCount(2)]
    [CharCount(SchemaIntegerType.Byte)]
    [StringEncoding(StringEncodingType.Utf8)]
    public ImmutableArray<string> Utf8Immutable { get; set; } = [];

    [UntilSentinel("")]
    [NullTerminated]
    public string[] SentinelStrings { get; set; } = [];
  }

  [BinarySchema]
  public partial class UntilEofFixedStrings : IBinaryDeserializable {
    [RUntilEof]
    [CharCount(4)]
    public string[] Codes { get; set; } = [];
  }

  [BinarySchema]
  public partial class UntilEofNullTermList : IBinaryDeserializable {
    [RUntilEof]
    [NullTerminated]
    public List<string> Names { get; } = [];
  }

  [BinarySchema]
  public partial class FixedReadonlyTerminatedStrings : IBinaryConvertible {
    [TerminatedBy('|')]
    public readonly string[] FixedLabels = ["alpha", "beta"];
  }

  [BinarySchema]
  public partial class FixedCharCountOnlyContainer : IBinaryConvertible {
    [ElementCount(3)]
    [CharCount(4)]
    public string[] Tags { get; set; } = [];
  }

  [Test]
  public async Task TestInlineStringSequencesRoundTrip() {
    Assert.AreEqual(12, FixedCharCountOnlyContainer.SCHEMA_SIZE);

    var expected = new InlineStringSequences {
        NullTermArray = ["hello", "world"],
        Utf8Immutable = ImmutableArray.Create("café", "βeta"),
        SentinelStrings = ["first", "second"],
    };
    expected.FixedList.Add("ABCD");
    expected.FixedList.Add("1234");

    var bw = new SchemaBinaryWriter();
    expected.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    var actual = br.ReadNew<InlineStringSequences>();

    CollectionAssert.AreEqual(expected.NullTermArray, actual.NullTermArray);
    CollectionAssert.AreEqual(expected.FixedList, actual.FixedList);
    CollectionAssert.AreEqual(expected.Utf8Immutable, actual.Utf8Immutable);
    CollectionAssert.AreEqual(expected.SentinelStrings, actual.SentinelStrings);
    Assert.AreEqual(bytes.Length, br.Position);
  }

  [Test]
  public void TestUntilEofStringSequences() {
    var fixedBytes = System.Text.Encoding.ASCII.GetBytes("MAGCHDR0DATA");
    using (var br = new SchemaBinaryReader(new MemoryStream(fixedBytes))) {
      var parsed = br.ReadNew<UntilEofFixedStrings>();
      CollectionAssert.AreEqual(new[] { "MAGC", "HDR0", "DATA" }, parsed.Codes);
    }

    var nullTermBytes =
        System.Text.Encoding.ASCII.GetBytes("one\0two\0three\0");
    using (var br = new SchemaBinaryReader(new MemoryStream(nullTermBytes))) {
      var parsed = br.ReadNew<UntilEofNullTermList>();
      CollectionAssert.AreEqual(new[] { "one", "two", "three" }, parsed.Names);
    }
  }

  [Test]
  public async Task TestFixedReadonlyTerminatedStringsRoundTrip() {
    var src = new FixedReadonlyTerminatedStrings();
    var bw = new SchemaBinaryWriter();
    src.Write(bw);
    var bytes = await BinarySchemaAssert.GetEndianBinaryWriterBytes(bw);

    CollectionAssert.AreEqual(
        System.Text.Encoding.ASCII.GetBytes("alpha|beta|"),
        bytes);

    using var br = new SchemaBinaryReader(new MemoryStream(bytes));
    br.ReadNew<FixedReadonlyTerminatedStrings>();
  }
}

