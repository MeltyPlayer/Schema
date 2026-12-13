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
          [IntegerFormat(SchemaIntegerType.ULeb128)]
          public ulong UnsignedLeb { get; set; }

          [IntegerFormat(SchemaIntegerType.SLeb128)]
          public long SignedLeb { get; set; }

          [IntegerFormat(SchemaIntegerType.Vlq)]
          public uint MidiVarLen { get; set; }

          [ElementCount(SchemaIntegerType.ULeb128)]
          public byte[] Payload { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - UnsignedLeb: 0x0<br/>
        ///     - SignedLeb: (indeterminate)<br/>
        ///     - MidiVarLen: (indeterminate)<br/>
        ///     - Payload.Length: (indeterminate)<br/>
        ///     - Payload: (indeterminate)<br/>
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
          [IntegerFormat(SchemaIntegerType.ULeb128)]
          public ulong Ptr { get; private set; }

          [ScopedSize(SchemaIntegerType.SLeb128)]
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
        ///   Size: 0x3E<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - H: 0x0<br/>
        ///     - Dec: 0x2<br/>
        ///     - S128: 0x12<br/>
        ///     - U128: 0x22<br/>
        ///     - Fixed64: 0x32<br/>
        ///     - FixedArray: 0x3A<br/>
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

