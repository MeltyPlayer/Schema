using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class SubreadSizeSourceTests {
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

          [SubreadSizeSource(SchemaIntegerType.UINT32)]
          public Inner Payload { get; } = new();

          public byte Trailer { get; set; }
        }

        [BinarySchema]
        public sealed partial class Inner : IBinaryConvertible {
          [RSequenceUntilEndOfStream]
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
              br.Subread(subSize, () => {
                this.Payload.Read(br);
              });
            }
            this.Trailer = br.ReadByte();
          }
        }

        """,
        """
        using System;
        using System.Threading.Tasks;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.WriteUInt32(this.Header);
            {
              var sizeSource_bw = new TaskCompletionSource<long>();
              bw.WriteUInt32Delayed(sizeSource_bw.Task.ContinueWith(t => (uint) t.Result));
              var subSize_bw = bw.Subwrite(() => {
                this.Payload.Write(bw);
              });
              subSize_bw.ContinueWith(t => sizeSource_bw.SetResult(t.Result), TaskContinuationOptions.ExecuteSynchronously);
            }
            bw.WriteByte(this.Trailer);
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

          [RSubreadSizeSource(nameof(PayloadSize))]
          public Inner Payload { get; } = new();

          [SubreadSizeSource(8)]
          public Inner Fixed { get; } = new();

          public byte Trailer { get; set; }
        }

        [BinarySchema]
        public sealed partial class Inner : IBinaryConvertible {
          [RSequenceUntilEndOfStream]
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
            br.Subread(this.PayloadSize, () => {
              this.Payload.Read(br);
            });
            br.Subread(8, () => {
              this.Fixed.Read(br);
            });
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
            bw.WriteUInt32Delayed(bw.GetSizeOfMemberRelativeToScope("Payload").ContinueWith(task => (uint) task.Result));
            bw.MarkStartOfMember("Payload");
            this.Payload.Write(bw);
            bw.MarkEndOfMember();
            this.Fixed.Write(bw);
            bw.WriteByte(this.Trailer);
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
          [SubreadSizeSource(8)]
          public VariableInner Inner { get; } = new();

          public ushort Trailer { get; set; }
        }

        [BinarySchema]
        public sealed partial class VariableInner : IBinaryConvertible {
          [RSequenceUntilEndOfStream]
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
            br.Subread(8, () => {
              this.Inner.Read(br);
            });
            this.Trailer = br.ReadUInt16();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class FixedEnvelope {
          public void Write(IBinaryWriter bw) {
            this.Inner.Write(bw);
            bw.WriteUInt16(this.Trailer);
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

          [SubreadSizeSource(SchemaIntegerType.UINT32)]
          [RSubreadSizeSource(nameof(Size))]
          public Inner Payload { get; } = new();
        }

        [BinarySchema]
        public sealed partial class Inner : IBinaryDeserializable {
          public byte X { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        bothAttrs.Diagnostics,
        SubreadSizeSourceValidator
            .CANNOT_HAVE_BOTH_SUBREAD_SIZE_ATTRIBUTES_RULE.DiagnosticDescriptor);

    var nonIntSize = BinarySchemaTestUtil.ParseFirst(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class NonIntSize : IBinaryDeserializable {
          public float Size { get; set; }

          [RSubreadSizeSource(nameof(Size))]
          public Inner Payload { get; } = new();
        }

        [BinarySchema]
        public sealed partial class Inner : IBinaryDeserializable {
          public byte X { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        nonIntSize.Diagnostics,
        SubreadSizeSourceValidator
            .SUBREAD_SIZE_SOURCE_MUST_POINT_TO_INTEGER_RULE
            .DiagnosticDescriptor);
  }
}

