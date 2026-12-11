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

          [ScopedSize(SchemaIntegerType.UINT32)]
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
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Header: 0x0<br/>
        ///     - Payload.Size: 0x4<br/>
        ///     - Payload: 0x8<br/>
        ///     - Trailer: (indeterminate)<br/>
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
              br.ScopedRead(subSize, () => {
                this.Payload.Read(br);
              });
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
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Header");
              bw.WriteUInt32(this.Header);
              bw.MarkEndOfMember();
              {
                var _sizePatch_bw = bw.ReservePatch(SchemaIntegerType.UINT32);
                var _subSize_bw = bw.ScopedWrite(() => {
                  bw.MarkStartOfMember("Payload");
                  this.Payload.Write(bw);
                  bw.MarkEndOfMember();
                });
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
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - PayloadSize: 0x0<br/>
        ///     - Payload: 0x4<br/>
        ///     - Fixed: (indeterminate)<br/>
        ///     - Trailer: (indeterminate)<br/>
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
            br.ScopedRead(this.PayloadSize, () => {
              this.Payload.Read(br);
            });
            br.ScopedRead(8, () => {
              this.Fixed.Read(br);
            });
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
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("PayloadSize");
              bw.WriteSizeOfMemberRelativeToScope(SchemaIntegerType.UINT32, "Payload");
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Payload");
              this.Payload.Write(bw);
              bw.MarkEndOfMember();
              {
                var _subSize_bw = bw.ScopedWrite(() => {
                  bw.MarkStartOfMember("Fixed");
                  this.Fixed.Write(bw);
                  bw.MarkEndOfMember();
                });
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
        ///   Size: 0xA<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Inner: 0x0<br/>
        ///     - Trailer: 0x8<br/>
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
            br.ScopedRead(8, () => {
              this.Inner.Read(br);
            });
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
            bw.PushContainerScope();
            try {
              {
                var _subSize_bw = bw.ScopedWrite(() => {
                  bw.MarkStartOfMember("Inner");
                  this.Inner.Write(bw);
                  bw.MarkEndOfMember();
                });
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

          [ScopedSize(SchemaIntegerType.UINT32)]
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

