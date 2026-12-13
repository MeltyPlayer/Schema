using System;
using System.IO;
using System.IO.Compression;

using NUnit.Framework;

using schema.binary.attributes;


namespace schema.binary;

internal partial class StringByteCountAndRuntimeTests {
  [BinarySchema]
  public partial class Utf8StringRecord : IBinaryConvertible {
    [StringByteCount(10, PadChar = ' ')]
    [StringEncoding(TextEncoding.Utf8)]
    public string FixedTitle { get; set; } = "";

    [StringByteCount<byte>]
    [StringEncoding(TextEncoding.Utf8)]
    public string PrefixedTag { get; set; } = "";

    [WStringByteCountOf(nameof(Body))]
    public ushort BodyByteCount { get; private set; }

    [RStringByteCount(nameof(BodyByteCount))]
    [StringEncoding(TextEncoding.ShiftJis)]
    public string Body { get; set; } = "";

    [ElementCount(2)]
    [StringByteCount(8, PadChar = '_')]
    [StringEncoding(TextEncoding.Utf8)]
    public string[] Labels { get; set; } = [];
  }

  [Test]
  public void TestRoundtripAcrossUtf8ShiftJisAndNonSeekableGZip() {
    var input = new Utf8StringRecord {
        FixedTitle = "日本語", // 9 bytes in UTF-8 + 1 space byte = 10 bytes
        PrefixedTag = "αβγ",
        Body = "テスト",
        Labels = ["A", "é"],
    };

    byte[] raw;
    {
      var bw = new SchemaBinaryWriter(Endianness.LittleEndian);
      input.Write(bw);
      using var ms = new MemoryStream();
      bw.CompleteAndCopyTo(ms);
      raw = ms.ToArray();
    }

    // Roundtrip from seekable reader
    var seekableOut = new Utf8StringRecord();
    using (var br = new SchemaBinaryReader(raw, Endianness.LittleEndian)) {
      seekableOut.Read(br);
      Assert.True(br.Eof);
    }

    Assert.AreEqual(input.FixedTitle, seekableOut.FixedTitle);
    Assert.AreEqual(input.PrefixedTag, seekableOut.PrefixedTag);
    Assert.AreEqual(6, seekableOut.BodyByteCount);
    Assert.AreEqual(input.Body, seekableOut.Body);
    CollectionAssert.AreEqual(input.Labels, seekableOut.Labels);

    // Also deserialize directly from non-seekable GZipStream
    using var compressed = new MemoryStream();
    using (var gzWrite = new GZipStream(compressed, CompressionLevel.Fastest, leaveOpen: true)) {
      gzWrite.Write(raw, 0, raw.Length);
    }
    compressed.Position = 0;

    var gzOut = new Utf8StringRecord();
    using var gzRead = new GZipStream(compressed, CompressionMode.Decompress);
    using var streamBr = new SchemaBinaryReader(gzRead, Endianness.LittleEndian);
    gzOut.Read(streamBr);
    Assert.True(streamBr.Eof);
    Assert.AreEqual(input.FixedTitle, gzOut.FixedTitle);
    Assert.AreEqual(input.Body, gzOut.Body);
    CollectionAssert.AreEqual(input.Labels, gzOut.Labels);
  }
}

