using NUnit.Framework;

using schema.binary.attributes;


namespace schema.binary.text;

internal class StringGeneratorTests {
  [Test]
  [TestCase(TextEncoding.Utf8)]
  [TestCase(TextEncoding.Utf16)]
  [TestCase(TextEncoding.Utf32)]
  [TestCase(TextEncoding.ShiftJis)]
  public void TestStringEncoding(TextEncoding encodingType) {
    var encLabel = encodingType switch {
        TextEncoding.Utf8     => "UTF8",
        TextEncoding.Utf16    => "UTF16",
        TextEncoding.Utf32    => "UTF32",
        TextEncoding.ShiftJis => "ShiftJIS",
        _                     => encodingType.ToString(),
    };
    var expectedOffsets = $$"""
          namespace foo.bar;

          /// <remarks>
          ///   Size: variable (min 0x0 / 0 bytes)<br/>
          ///<br/>
          ///   Offsets:<br/>
          ///     - 0x00: Field (variable, {{encLabel}}, 10 chars)<br/>
          /// </remarks>
          public partial class Wrapper;

          """;
    BinarySchemaTestUtil.AssertGenerated(
        $$"""

          using schema.binary;
          using schema.binary.attributes;

          namespace foo.bar;

          [BinarySchema]
          public partial class Wrapper {
            [CharCount(10)]
            [StringEncoding(TextEncoding.{{encodingType}})]
            public string Field { get; set; }
          }
          """,
        expectedOffsets,
        $$"""
          using System;
          using schema.binary;
          using schema.binary.attributes;

          namespace foo.bar;

          public partial class Wrapper {
            public void Read(IBinaryReader br) {
              this.Field = br.ReadString(TextEncoding.{{encodingType}}, 10);
            }
          }

          """,
        $$"""
          using System;
          using schema.binary;
          using schema.binary.attributes;

          namespace foo.bar;

          public partial class Wrapper {
            public void Write(IBinaryWriter bw) {
              bw.PushContainerScope();
              try {
                bw.MarkStartOfMember("Field");
                bw.WriteStringWithExactCharCount(TextEncoding.{{encodingType}}, this.Field, 10);
                bw.MarkEndOfMember();
              }
              finally {
                bw.PopContainerScope();
              }
            }
          }

          """);
  }

  [Test]
  public void TestInlineNullTerminatedStringArray() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [ElementCount(IntegerType.UInt32)]
          [NullTerminated]
          public string[] Items { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Items.Length (4 B, U32)<br/>
        ///     - 0x04: Items (variable, ASCII, null-terminated[])<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            {
              var c = br.ReadUInt32();
              this.Items = SequencesUtil.AllocateOrReuseArray(this.Items, (int) c);
            }
            for (var i = 0; i < this.Items.Length; ++i) {
              this.Items[i] = br.ReadNullTerminatedString();
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.WriteUInt32((uint) this.Items.Length);
              bw.MarkStartOfMember("Items");
              foreach (var e in this.Items) {
                bw.WriteNullTerminatedString(e);
              }
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestInlineFixedCharCountStringListHasStaticSize() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [ElementCount(2)]
          [CharCount(8)]
          public List<string> Names { get; } = new();
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x10 (16 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Names (16 B, ASCII, 8 chars[2])<br/>
        /// </remarks>
        public partial class Wrapper {
          public const int SCHEMA_SIZE = 0x10;
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            SequencesUtil.ResizeSequenceInPlace(this.Names, 2);
            for (var i = 0; i < this.Names.Count; ++i) {
              this.Names[i] = br.ReadString(8);
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Names");
              foreach (var e in this.Names) {
                bw.WriteStringWithExactCharCount(e, 8);
              }
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestInlineStringSequenceConflictingAttributesDiagnostic() {
    var parsed = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [ElementCount(2)]
          [NullTerminated]
          [CharCount(4)]
          public string[] Items { get; set; }
        }
        """);

    BinarySchemaTestUtil.AssertDiagnostics(
        parsed.Diagnostics,
        validators.RequiredStringAttributeValidator
                  .STRING_CAN_ONLY_HAVE_ONE_REQUIRED_ATTRIBUTE_RULE
                  .DiagnosticDescriptor);
  }

  [Test]
  public void TestReadonlyStructAndMagicStringEncodingAndReadonlyFixedCharCountArray() {
    var parsed = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public readonly partial struct EncodedHeader : IBinaryConvertible {
          [StringEncoding(TextEncoding.Utf8)]
          public readonly string Magic = "HDR1";

          [CharCount(4)]
          public readonly string[] Tags = ["TAG1", "TAG2"];
        }
        """);
    Assert.IsEmpty(parsed.Diagnostics);
    var readerCode = new BinarySchemaReaderGenerator().Generate(parsed);
    var writerCode = new BinarySchemaWriterGenerator().Generate(parsed);
    StringAssert.Contains("public readonly partial struct EncodedHeader", readerCode);
    StringAssert.Contains("br.AssertString(TextEncoding.Utf8, this.Magic);", readerCode);
    StringAssert.DoesNotContain("AssertNullTerminatedString", readerCode);
    StringAssert.Contains("public readonly partial struct EncodedHeader", writerCode);
  }
}