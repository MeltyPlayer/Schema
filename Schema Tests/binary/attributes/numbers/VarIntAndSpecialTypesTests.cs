using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class VarIntAndSpecialTypesTests {
  [Test]
  public void TestULeb128SLeb128VlqCodegenHasIndeterminateSize() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Packet : IBinaryConvertible {
          [IntegerFormat(IntegerType.ULeb128)]
          public ulong UnsignedLeb { get; set; }

          [IntegerFormat(IntegerType.SLeb128)]
          public long SignedLeb { get; set; }

          [IntegerFormat(IntegerType.Vlq)]
          public uint MidiVarLen { get; set; }

          [ElementCount(IntegerType.ULeb128)]
          public byte[] Payload { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: UnsignedLeb (variable, ULeb128 -&gt; ulong)<br/>
        ///     - (indeterminate): SignedLeb (variable, SLeb128 -&gt; long)<br/>
        ///     - (indeterminate): MidiVarLen (variable, Vlq -&gt; uint)<br/>
        ///     - (indeterminate): Payload.Length (variable, ULeb128)<br/>
        ///     - (indeterminate): Payload (variable, U8[])<br/>
        /// </remarks>
        public partial class Packet;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class Packet {
          public void Read(IBinaryReader br) {
            this.UnsignedLeb = br.ReadULeb128();
            this.SignedLeb = br.ReadSLeb128();
            this.MidiVarLen = (uint) br.ReadVlq();
            {
              var c = br.ReadULeb128();
              this.Payload = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Payload, (int) c);
            }
            br.ReadBytes(this.Payload);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Packet {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("UnsignedLeb");
              bw.WriteULeb128(this.UnsignedLeb);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("SignedLeb");
              bw.WriteSLeb128(this.SignedLeb);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("MidiVarLen");
              bw.WriteVlq((ulong) this.MidiVarLen);
              bw.MarkEndOfMember();
              bw.WriteULeb128((ulong) this.Payload.Length);
              bw.MarkStartOfMember("Payload");
              bw.WriteBytes(this.Payload);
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
  public void TestVarIntRejectedOnPointerAndScopedSize() {
    var parsed = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadVarIntUse : IBinaryConvertible {
          [WPointerTo(nameof(Data))]
          [IntegerFormat(IntegerType.ULeb128)]
          public ulong Ptr { get; private set; }

          [ScopedSize(IntegerType.SLeb128)]
          [ElementCount(4)]
          public byte[] Data { get; set; } = [];
        }
        """);

    BinarySchemaTestUtil.AssertDiagnostics(
        parsed.Diagnostics,
        ScalingAndByteLengthValidator
            .VARIABLE_LENGTH_INTEGER_NOT_SUPPORTED_FOR_PATCH_OR_POINTER_RULE
            .DiagnosticDescriptor,
        ScalingAndByteLengthValidator
            .VARIABLE_LENGTH_INTEGER_NOT_SUPPORTED_FOR_PATCH_OR_POINTER_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestHalfDecimalInt128UInt128And64BitFixedPointCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class WideTypes : IBinaryConvertible {
          public Half H { get; set; }
          public decimal Dec { get; set; }
          public Int128 S128 { get; set; }
          public UInt128 U128 { get; set; }

          [FixedPoint(1, 31, 32)]
          public double Fixed64 { get; set; }

          [ElementCount(2)]
          [FixedPoint(1, 7, 8)]
          public float[] FixedArray { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x3E (62 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: H (2 B, SystemHalf)<br/>
        ///     - 0x02: Dec (16 B, Decimal)<br/>
        ///     - 0x12: S128 (16 B, I128)<br/>
        ///     - 0x22: U128 (16 B, U128)<br/>
        ///     - 0x32: Fixed64 (8 B, Q1.31.32)<br/>
        ///     - 0x3A: FixedArray (4 B, Q1.7.8[2])<br/>
        /// </remarks>
        public partial class WideTypes {
          public const int SCHEMA_SIZE = 0x3E;
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class WideTypes {
          public void Read(IBinaryReader br) {
            this.H = br.ReadSystemHalf();
            this.Dec = br.ReadDecimal();
            this.S128 = br.ReadInt128();
            this.U128 = br.ReadUInt128();
            this.Fixed64 = BitLogic.ConvertFixedPointToDouble(br.ReadUInt64(), 1, 31, 32);
            this.FixedArray = SequencesUtil.AllocateOrReuseUnmanagedArray(this.FixedArray, 2);
            for (var i = 0; i < this.FixedArray.Length; ++i) {
              this.FixedArray[i] = BitLogic.ConvertFixedPointToSingle(br.ReadUInt16(), 1, 7, 8);
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util;

        namespace foo.bar;

        public partial class WideTypes {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("H");
              bw.WriteSystemHalf(this.H);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Dec");
              bw.WriteDecimal(this.Dec);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("S128");
              bw.WriteInt128(this.S128);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("U128");
              bw.WriteUInt128(this.U128);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Fixed64");
              bw.WriteUInt64(BitLogic.ConvertDoubleToFixedPoint64(this.Fixed64, 1, 31, 32));
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("FixedArray");
              for (var i = 0; i < this.FixedArray.Length; ++i) {
                bw.WriteUInt16((ushort) BitLogic.ConvertSingleToFixedPoint(this.FixedArray[i], 1, 7, 8));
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
}

