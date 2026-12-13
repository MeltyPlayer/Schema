using NUnit.Framework;


namespace schema.binary.text;

internal class FixedPointTests {
  [Test]
  public void TestMutableFixedPoint_1_19_12()
    => BinarySchemaTestUtil.AssertGenerated(
        """
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper {
          [FixedPoint(1, 19, 12)]
          public float SingleField { get; set; }
        
          [FixedPoint(1, 19, 12)]
          public double DoubleField { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x8 (8 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: SingleField (4 B, Q1.19.12)<br/>
        ///     - 0x04: DoubleField (4 B, Q1.19.12)<br/>
        /// </remarks>
        public partial class Wrapper {
          public const int SCHEMA_SIZE = 0x8;
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            this.SingleField = BitLogic.ConvertFixedPointToSingle(br.ReadUInt32(), 1, 19, 12);
            this.DoubleField = BitLogic.ConvertFixedPointToDouble(br.ReadUInt32(), 1, 19, 12);
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("SingleField");
              bw.WriteUInt32(BitLogic.ConvertSingleToFixedPoint(this.SingleField, 1, 19, 12));
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("DoubleField");
              bw.WriteUInt32(BitLogic.ConvertDoubleToFixedPoint(this.DoubleField, 1, 19, 12));
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);

  [Test]
  public void TestReadonlyFixedPoint_1_19_12()
    => BinarySchemaTestUtil.AssertGenerated(
        """
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper {
          [FixedPoint(1, 19, 12)]
          public float SingleField { get; }
        
          [FixedPoint(1, 19, 12)]
          public double DoubleField { get; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x8 (8 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: SingleField (4 B, Q1.19.12)<br/>
        ///     - 0x04: DoubleField (4 B, Q1.19.12)<br/>
        /// </remarks>
        public partial class Wrapper {
          public const int SCHEMA_SIZE = 0x8;
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            br.AssertUInt32(BitLogic.ConvertSingleToFixedPoint(this.SingleField, 1, 19, 12));
            br.AssertUInt32(BitLogic.ConvertDoubleToFixedPoint(this.DoubleField, 1, 19, 12));
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("SingleField");
              bw.WriteUInt32(BitLogic.ConvertSingleToFixedPoint(this.SingleField, 1, 19, 12));
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("DoubleField");
              bw.WriteUInt32(BitLogic.ConvertDoubleToFixedPoint(this.DoubleField, 1, 19, 12));
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);

  [Test]
  public void TestNullableAndSmallReadonlyFixedPoint()
    => BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper {
          [FixedPoint(1, 3, 4)]
          public float ReadonlyByteField { get; }

          [FixedPoint(1, 7, 8)]
          [If(IntegerType.Byte)]
          public float? NullableFloat { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x2 / 2 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: ReadonlyByteField (1 B, Q1.3.4)<br/>
        ///     - 0x01: If (Immediate) (1 B, U8 -&gt; bool)<br/>
        ///     - 0x02: NullableFloat (2 B, Q1.7.8, if Immediate)<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            br.AssertByte((byte) BitLogic.ConvertSingleToFixedPoint(this.ReadonlyByteField, 1, 3, 4));
            {
              var b = br.ReadByte() != 0;
              if (b) {
                this.NullableFloat = BitLogic.ConvertFixedPointToSingle(br.ReadUInt16(), 1, 7, 8);
              }
              else {
                this.NullableFloat = null;
              }
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("ReadonlyByteField");
              bw.WriteByte((byte) BitLogic.ConvertSingleToFixedPoint(this.ReadonlyByteField, 1, 3, 4));
              bw.MarkEndOfMember();
              bw.WriteByte((byte) (this.NullableFloat != null ? 1 : 0));
              if (this.NullableFloat != null) {
                bw.MarkStartOfMember("NullableFloat");
                bw.WriteUInt16((ushort) BitLogic.ConvertSingleToFixedPoint(this.NullableFloat.Value, 1, 7, 8));
                bw.MarkEndOfMember();
              }
              else {
                bw.MarkStartOfMember("NullableFloat");
                bw.MarkEndOfMember();
              }
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);

  [Test]
  public void TestUnsupportedFixedPointBitWidthReportsDiagnostic() {
    var structure = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class InvalidFixedPoint : IBinaryConvertible {
          [FixedPoint(1, 40, 24)]
          public double TooWide { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        Rules.NotSupported);
  }
}