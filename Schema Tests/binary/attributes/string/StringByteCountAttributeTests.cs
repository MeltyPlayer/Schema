using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class StringByteCountAttributeTests {
  [Test]
  public void TestConstImmediateAndMemberStringByteCounts() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class StringByteCountPacket : IBinaryConvertible {
          [StringByteCount(8, PadChar = ' ')]
          [StringEncoding(TextEncoding.Utf8)]
          public string PaddedUtf8 { get; set; } = "";

          [StringByteCount<ushort>]
          [StringEncoding(TextEncoding.Utf8)]
          public string PrefixedUtf8 { get; set; } = "";

          [WStringByteCountOf(nameof(DynamicUtf8))]
          public byte DynamicByteLength { get; private set; }

          [RStringByteCount(nameof(DynamicByteLength))]
          [StringEncoding(TextEncoding.Utf8)]
          public string DynamicUtf8 { get; set; } = "";

          [CharCount(6, PadChar = ' ', TrimPadding = false)]
          public string RawSpaceChars { get; set; } = "";
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x11 / 17 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: PaddedUtf8 (8 B, UTF8, 8 bytes, pad &apos; &apos;)<br/>
        ///     - 0x08: PrefixedUtf8.Length (2 B, U16, byte count)<br/>
        ///     - 0x0A: PrefixedUtf8 (variable, UTF8, byte count)<br/>
        ///     - (indeterminate): DynamicByteLength (1 B, U8, byte count -&gt; DynamicUtf8)<br/>
        ///     - (indeterminate): DynamicUtf8 (variable, UTF8, byte count)<br/>
        ///     - (indeterminate): RawSpaceChars (6 B, ASCII, 6 chars, pad &apos; &apos;)<br/>
        /// </remarks>
        public partial class StringByteCountPacket;

        """,
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public partial class StringByteCountPacket {
          public void Read(IBinaryReader br) {
            this.PaddedUtf8 = br.ReadStringWithExactByteCount(TextEncoding.Utf8, 8, ' ');
            {
              var l = br.ReadUInt16();
              this.PrefixedUtf8 = br.ReadStringWithExactByteCount(TextEncoding.Utf8, l);
            }
            this.DynamicByteLength = br.ReadByte();
            this.DynamicUtf8 = br.ReadStringWithExactByteCount(TextEncoding.Utf8, this.DynamicByteLength);
            this.RawSpaceChars = br.ReadStringWithExactCharCount(6, ' ', false);
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public partial class StringByteCountPacket {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("PaddedUtf8");
              bw.WriteStringWithExactByteCount(TextEncoding.Utf8, this.PaddedUtf8, 8, ' ');
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("PrefixedUtf8");
              bw.WriteUInt16((ushort) TextEncoding.Utf8.GetEncoding(bw.Endianness).GetByteCount(this.PrefixedUtf8));
              bw.WriteString(TextEncoding.Utf8, this.PrefixedUtf8);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("DynamicByteLength");
              bw.WriteByte((byte) TextEncoding.Utf8.GetEncoding(bw.Endianness).GetByteCount(DynamicUtf8));
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("DynamicUtf8");
              bw.WriteString(TextEncoding.Utf8, this.DynamicUtf8);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("RawSpaceChars");
              bw.WriteStringWithExactCharCount(this.RawSpaceChars, 6, ' ');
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
  public void TestStringByteCountValidatorDiagnostics() {
    var src = """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadStringByteCountCases : IBinaryConvertible {
          [StringByteCount(8)]
          [NullTerminated]
          public string ConflictingModes { get; set; } = "";

          [StringByteCount(8)]
          public string ReadOnlyFixed { get; } = "abc";

          [StringByteCount(4)]
          public int NotAString { get; set; }

          [WStringByteCountOf(nameof(NotAString))]
          public int WrongTargetType { get; private set; }

          [WStringByteCountOf(nameof(MissingCounterpartString))]
          public int UnpairedWByteCount { get; private set; }

          [RStringByteCount(nameof(WrongTargetType))]
          public string MissingCounterpartString { get; set; } = "";

          [StringByteCount<bool>]
          public string BadWireType { get; set; } = "";
        }
        """;

    var diagnostics = BinarySchemaTestUtil.GetAllDiagnostics(src);
    BinarySchemaTestUtil.AssertDiagnostics(
        diagnostics,
        RequiredStringAttributeValidator.STRING_CAN_ONLY_HAVE_ONE_REQUIRED_ATTRIBUTE_RULE.DiagnosticDescriptor,
        RequiredStringAttributeValidator.READONLY_STRING_CANNOT_HAVE_EXACT_LENGTH_ATTRIBUTE_RULE.DiagnosticDescriptor,
        StringAttributesCanOnlyBeUsedOnStringsValidator.STRING_BYTE_COUNT_CAN_ONLY_BE_USED_ON_STRINGS_RULE.DiagnosticDescriptor,
        WLengthOfMustPointToTheCorrectTypeValidator.WSTRING_BYTE_COUNT_OF_MUST_POINT_TO_A_STRING_RULE.DiagnosticDescriptor,
        WireTypeValidator.UNSUPPORTED_INTEGER_WIRE_TYPE_RULE.DiagnosticDescriptor,
        RwCounterpartValidator.MISSING_R_COUNTERPART_RULE.DiagnosticDescriptor,
        RwCounterpartValidator.MISSING_R_COUNTERPART_RULE.DiagnosticDescriptor,
        RwCounterpartValidator.MISSING_W_COUNTERPART_RULE.DiagnosticDescriptor);
  }
}

