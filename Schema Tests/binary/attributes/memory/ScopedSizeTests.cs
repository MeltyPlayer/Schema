using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class ScopedSizeTests {
  [Test]
  public void TestImmediateSizeCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Wrapper : IBinaryConvertible {
          public uint Header { get; set; }

          [ScopedSize(IntegerType.UInt32)]
          public Inner Payload { get; } = new();

          public byte Trailer { get; set; }
        }

        [BinarySchema]
        public sealed partial class Inner : IBinaryConvertible {
          [RUntilEof]
          public byte[] Bytes { get; set; } = [];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x9 / 9 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Header (4 B, U32)<br/>
        ///     - 0x04: Payload.Size (4 B, U32)<br/>
        ///     - 0x08: Payload (variable, Inner)<br/>
        ///     - (indeterminate): Trailer (1 B, U8)<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            this.Header = br.ReadUInt32();
            {
              var subSize = br.ReadUInt32();
              var _scopedEnd = br.BeginScopedRead(subSize);
              try {
                this.Payload.Read(br);
              }
              finally {
                br.EndScopedRead();
                br.Position = _scopedEnd;
              }
            }
            this.Trailer = br.ReadByte();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Header");
              bw.WriteUInt32(this.Header);
              bw.MarkEndOfMember();
              {
                var _sizePatch_bw = bw.ReservePatch(IntegerType.UInt32);
                var _scopedStart_bw = bw.GetAbsolutePosition();
                bw.MarkStartOfMember("Payload");
                this.Payload.Write(bw);
                bw.MarkEndOfMember();
                var _subSize_bw = bw.GetAbsolutePosition() - _scopedStart_bw;
                bw.ResolvePatch(_sizePatch_bw, _subSize_bw);
              }
              bw.MarkStartOfMember("Trailer");
              bw.WriteByte(this.Trailer);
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
  public void TestOtherMemberAndConstSizeCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Wrapper : IBinaryConvertible {
          [WSizeOfMember(nameof(Payload))]
          public uint PayloadSize { get; private set; }

          [RScopedSize(nameof(PayloadSize))]
          public Inner Payload { get; } = new();

          [ScopedSize(8)]
          public Inner Fixed { get; } = new();

          public byte Trailer { get; set; }
        }

        [BinarySchema]
        public sealed partial class Inner : IBinaryConvertible {
          [RUntilEof]
          public byte[] Bytes { get; set; } = [];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0xD / 13 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: PayloadSize (4 B, U32, size -&gt; Payload)<br/>
        ///     - 0x04: Payload (variable, Inner)<br/>
        ///     - (indeterminate): Fixed (variable, Inner)<br/>
        ///     - (indeterminate): Trailer (1 B, U8)<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            this.PayloadSize = br.ReadUInt32();
            {
              var _scopedEnd = br.BeginScopedRead(this.PayloadSize);
              try {
                this.Payload.Read(br);
              }
              finally {
                br.EndScopedRead();
                br.Position = _scopedEnd;
              }
            }
            {
              var _scopedEnd = br.BeginScopedRead(8);
              try {
                this.Fixed.Read(br);
              }
              finally {
                br.EndScopedRead();
                br.Position = _scopedEnd;
              }
            }
            this.Trailer = br.ReadByte();
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util.asserts;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("PayloadSize");
              bw.WriteSizeOfMemberRelativeToScope(IntegerType.UInt32, "Payload");
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Payload");
              this.Payload.Write(bw);
              bw.MarkEndOfMember();
              {
                var _scopedStart_bw = bw.GetAbsolutePosition();
                bw.MarkStartOfMember("Fixed");
                this.Fixed.Write(bw);
                bw.MarkEndOfMember();
                var _subSize_bw = bw.GetAbsolutePosition() - _scopedStart_bw;
                Asserts.True(_subSize_bw <= 8);
                if (_subSize_bw < 8) {
                  bw.WriteZeros((uint) (8 - _subSize_bw));
                }
              }
              bw.MarkStartOfMember("Trailer");
              bw.WriteByte(this.Trailer);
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
  public void TestConstSizeDeterminesFollowingOffsets() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class FixedEnvelope : IBinaryConvertible {
          [ScopedSize(8)]
          public VariableInner Inner { get; } = new();

          public ushort Trailer { get; set; }
        }

        [BinarySchema]
        public sealed partial class VariableInner : IBinaryConvertible {
          [RUntilEof]
          public byte[] Bytes { get; set; } = [];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0xA (10 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Inner (variable, VariableInner)<br/>
        ///     - 0x08: Trailer (2 B, U16)<br/>
        /// </remarks>
        public partial class FixedEnvelope {
          public const int SCHEMA_SIZE = 0xA;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class FixedEnvelope {
          public void Read(IBinaryReader br) {
            {
              var _scopedEnd = br.BeginScopedRead(8);
              try {
                this.Inner.Read(br);
              }
              finally {
                br.EndScopedRead();
                br.Position = _scopedEnd;
              }
            }
            this.Trailer = br.ReadUInt16();
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util.asserts;

        namespace foo.bar;

        public partial class FixedEnvelope {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              {
                var _scopedStart_bw = bw.GetAbsolutePosition();
                bw.MarkStartOfMember("Inner");
                this.Inner.Write(bw);
                bw.MarkEndOfMember();
                var _subSize_bw = bw.GetAbsolutePosition() - _scopedStart_bw;
                Asserts.True(_subSize_bw <= 8);
                if (_subSize_bw < 8) {
                  bw.WriteZeros((uint) (8 - _subSize_bw));
                }
              }
              bw.MarkStartOfMember("Trailer");
              bw.WriteUInt16(this.Trailer);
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
  public void TestValidatorDiagnostics() {
    var bothAttrs = BinarySchemaTestUtil.ParseFirst(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BothAttrs : IBinaryDeserializable {
          public uint Size { get; set; }

          [ScopedSize(IntegerType.UInt32)]
          [RScopedSize(nameof(Size))]
          public Inner Payload { get; } = new();
        }

        [BinarySchema]
        public sealed partial class Inner : IBinaryDeserializable {
          public byte X { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        bothAttrs.Diagnostics,
        ScopedSizeValidator
            .CANNOT_HAVE_BOTH_SCOPED_SIZE_ATTRIBUTES_RULE.DiagnosticDescriptor);

    var nonIntSize = BinarySchemaTestUtil.ParseFirst(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class NonIntSize : IBinaryDeserializable {
          public float Size { get; set; }

          [RScopedSize(nameof(Size))]
          public Inner Payload { get; } = new();
        }

        [BinarySchema]
        public sealed partial class Inner : IBinaryDeserializable {
          public byte X { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        nonIntSize.Diagnostics,
        ScopedSizeValidator
            .SCOPED_SIZE_MUST_POINT_TO_INTEGER_RULE
            .DiagnosticDescriptor);
  }
}

