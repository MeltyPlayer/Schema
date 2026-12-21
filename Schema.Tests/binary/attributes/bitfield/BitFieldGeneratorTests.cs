using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class BitFieldGeneratorTests {
  [Test]
  public void TestLsbFirstAndSignExtensionCodegen() {
    BinarySchemaTestUtil.AssertBitFieldGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.UInt16)]
        public partial struct PacketFlags : IBinaryConvertible {
          [Bits(1)]
          public partial bool Active { get; set; }

          [Bits(5)]
          public partial sbyte Delta { get; set; }

          [PadBits(2)]
          [Bits(8)]
          public partial byte Tag { get; set; }
        }
        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        #if NET8_0_OR_GREATER
        public partial struct PacketFlags : IBinaryConvertible<global::foo.bar.PacketFlags>, ISchemaSpanFastMutableReadable, ISchemaSpanFastReadable<global::foo.bar.PacketFlags>, ISchemaSpanFastWritable;
        #endif
        /// <remarks>
        ///   Backing: U16 (0x2 / 2 bytes, LsbFirst)<br/>
        ///<br/>
        ///   Bits:<br/>
        ///     - bit 0: Active (1 bit, bool, mask 0x0001)<br/>
        ///     - bits 1..5: Delta (5 bits, sbyte, mask 0x003E)<br/>
        ///     - bits 6..7: [PadBits] (2 bits)<br/>
        ///     - bits 8..15: Tag (8 bits, byte, mask 0xFF00)<br/>
        /// </remarks>
        public partial struct PacketFlags {
          public const int SCHEMA_SIZE = 0x2;
          
          public ushort RawValue { get; set; }
          
          /// <remarks>bit 0 (mask 0x0001)</remarks>
          public partial bool Active {
            get => ((this.RawValue & 1u) != 0);
            set => this.RawValue = value ? (ushort) (this.RawValue | 0x1u) : unchecked((ushort) (this.RawValue & ~0x1u));
          }
          
          /// <remarks>bits 1..5 (5 bits, mask 0x003E)</remarks>
          public partial sbyte Delta {
            get => unchecked((sbyte) (((int) ((this.RawValue >> 1) & 0x1Fu) << 27) >> 27));
            set => this.RawValue = unchecked((ushort) ((this.RawValue & ~0x3Eu) | ((((uint) value) & 0x1Fu) << 1)));
          }
          
          /// <remarks>bits 8..15 (8 bits, mask 0xFF00)</remarks>
          public partial byte Tag {
            get => unchecked((byte) ((this.RawValue >> 8) & 0xFFu));
            set => this.RawValue = unchecked((ushort) ((this.RawValue & ~0xFF00u) | ((((uint) value) & 0xFFu) << 8)));
          }
          
          public void Read(IBinaryReader br) {
            this.RawValue = br.ReadUInt16();
          }
          
          public void Write(IBinaryWriter bw) {
            bw.WriteUInt16(this.RawValue);
          }
          
          #if NET8_0_OR_GREATER
          public static global::foo.bar.PacketFlags ReadNew(IBinaryReader br) {
            if (br is ISchemaSpanReaderSource { CanUseSpanFastPath: true } _srs && _srs.TryGetRemainingContiguousSpan(out var _span)) {
              var _sr = new SchemaSpanReader(_span, _srs.Endianness, _srs.IsOppositeEndiannessOfSystem, _srs.Position);
              if (TryReadFast(ref _sr, out var _fastVal)) {
                _srs.AdvanceContiguousSpan(_sr.Position);
                return _fastVal;
              }
            }
            var _result = new global::foo.bar.PacketFlags();
            _result.Read(br);
            return _result;
          }
          
          public bool TryReadFast(ref SchemaSpanReader sr) {
            if (!sr.TryConsumeSpan(2, out var _s)) {
              return false;
            }
            this.RawValue = SchemaSpanReader.ReadUInt16(_s, 0, sr.IsOppositeEndiannessOfSystem);
            return true;
          }
          
          public static bool TryReadFast(ref SchemaSpanReader sr, out global::foo.bar.PacketFlags value) {
            if (!sr.TryConsumeSpan(2, out var _s)) {
              value = default;
              return false;
            }
            value = new global::foo.bar.PacketFlags { RawValue = SchemaSpanReader.ReadUInt16(_s, 0, sr.IsOppositeEndiannessOfSystem) };
            return true;
          }
          
          public int? FastStaticByteSize => 2;
          
          public void WriteFast(ref SchemaSpanWriter sw) {
            var _s = sw.AllocateSpan(2);
            SchemaSpanWriter.WriteUInt16(_s, 0, this.RawValue, sw.IsOppositeEndiannessOfSystem);
          }
          #endif
        }

        """);
  }

  [Test]
  public void TestMsbFirstCodegen() {
    BinarySchemaTestUtil.AssertBitFieldGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.Byte, BitOrder.MsbFirst)]
        public partial struct NibbleByte : IBinaryConvertible {
          [Bits(4)]
          public partial byte High { get; set; }

          [Bits(4)]
          public partial byte Low { get; set; }
        }
        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        #if NET8_0_OR_GREATER
        public partial struct NibbleByte : IBinaryConvertible<global::foo.bar.NibbleByte>, ISchemaSpanFastMutableReadable, ISchemaSpanFastReadable<global::foo.bar.NibbleByte>, ISchemaSpanFastWritable;
        #endif
        /// <remarks>
        ///   Backing: U8 (0x1 / 1 byte, MsbFirst)<br/>
        ///<br/>
        ///   Bits:<br/>
        ///     - bits 4..7: High (4 bits, byte, mask 0xF0)<br/>
        ///     - bits 0..3: Low (4 bits, byte, mask 0x0F)<br/>
        /// </remarks>
        public partial struct NibbleByte {
          public const int SCHEMA_SIZE = 0x1;
          
          public byte RawValue { get; set; }
          
          /// <remarks>bits 4..7 (4 bits, mask 0xF0)</remarks>
          public partial byte High {
            get => unchecked((byte) ((this.RawValue >> 4) & 0xFu));
            set => this.RawValue = unchecked((byte) ((this.RawValue & ~0xF0u) | ((((uint) value) & 0xFu) << 4)));
          }
          
          /// <remarks>bits 0..3 (4 bits, mask 0x0F)</remarks>
          public partial byte Low {
            get => unchecked((byte) (this.RawValue & 0xFu));
            set => this.RawValue = unchecked((byte) ((this.RawValue & ~0xFu) | (((uint) value) & 0xFu)));
          }
          
          public void Read(IBinaryReader br) {
            this.RawValue = br.ReadByte();
          }
          
          public void Write(IBinaryWriter bw) {
            bw.WriteByte(this.RawValue);
          }
          
          #if NET8_0_OR_GREATER
          public static global::foo.bar.NibbleByte ReadNew(IBinaryReader br) {
            if (br is ISchemaSpanReaderSource { CanUseSpanFastPath: true } _srs && _srs.TryGetRemainingContiguousSpan(out var _span)) {
              var _sr = new SchemaSpanReader(_span, _srs.Endianness, _srs.IsOppositeEndiannessOfSystem, _srs.Position);
              if (TryReadFast(ref _sr, out var _fastVal)) {
                _srs.AdvanceContiguousSpan(_sr.Position);
                return _fastVal;
              }
            }
            var _result = new global::foo.bar.NibbleByte();
            _result.Read(br);
            return _result;
          }
          
          public bool TryReadFast(ref SchemaSpanReader sr) {
            if (!sr.TryConsumeSpan(1, out var _s)) {
              return false;
            }
            this.RawValue = SchemaSpanReader.ReadByte(_s, 0);
            return true;
          }
          
          public static bool TryReadFast(ref SchemaSpanReader sr, out global::foo.bar.NibbleByte value) {
            if (!sr.TryConsumeSpan(1, out var _s)) {
              value = default;
              return false;
            }
            value = new global::foo.bar.NibbleByte { RawValue = SchemaSpanReader.ReadByte(_s, 0) };
            return true;
          }
          
          public int? FastStaticByteSize => 1;
          
          public void WriteFast(ref SchemaSpanWriter sw) {
            var _s = sw.AllocateSpan(1);
            SchemaSpanWriter.WriteByte(_s, 0, this.RawValue);
          }
          #endif
        }

        """);
  }

  [Test]
  public void TestBitFieldDiagnostics() {
    var unused = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.Byte)]
        public partial struct IncompleteBits {
          [Bits(3)]
          public partial byte Low { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        unused.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_UNUSED_BITS_RULE.DiagnosticDescriptor);

    var overlap = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.Byte, AllowUnusedBits = true)]
        public partial struct OverlapBits {
          [Bits(0, 4)]
          public partial byte A { get; set; }

          [Bits(3, 3)]
          public partial byte B { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        overlap.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_BITS_OVERLAP_RULE.DiagnosticDescriptor);

    var badSignedBacking = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.Int32)]
        public partial struct SignedBacking {
          [Bits(32)]
          public partial uint V { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badSignedBacking.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_BACKING_TYPE_INVALID_RULE.DiagnosticDescriptor);

    var bool2Bits = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.Byte, AllowUnusedBits = true)]
        public partial struct BadBool {
          [Bits(2)]
          public partial bool Flag { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        bool2Bits.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_BOOL_MUST_BE_ONE_BIT_RULE.DiagnosticDescriptor);

    var signed1Bit = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.Byte, AllowUnusedBits = true)]
        public partial struct BadSigned {
          [Bits(1)]
          public partial sbyte SignOnly { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        signed1Bit.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_SIGNED_MUST_BE_AT_LEAST_TWO_BITS_RULE.DiagnosticDescriptor);

    var bitsOutsideBitField = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class NotABitField {
          [Bits(4)]
          public byte X { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        bitsOutsideBitField.Diagnostics,
        BitFieldValidator.BITS_ATTRIBUTE_REQUIRES_BITFIELD_RULE.DiagnosticDescriptor);

    var reservedRaw = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.Byte, AllowUnusedBits = true)]
        public partial struct BadReserved {
          [Bits(1)]
          public partial bool RawValue { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        reservedRaw.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_RESERVED_MEMBER_NAME_RULE.DiagnosticDescriptor);

    var readonlyStruct = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.Byte)]
        public readonly partial struct BadReadonly {
          [Bits(8)]
          public partial byte Value { get; init; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        readonlyStruct.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_CANNOT_BE_READONLY_RULE.DiagnosticDescriptor);

    var combinedAttrs = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [BitFieldSchema(IntegerType.Byte)]
        public partial struct BadCombined : IBinaryConvertible {
          [Bits(8)]
          public partial byte Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        combinedAttrs.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray(),
        BitFieldValidator.BITFIELD_CANNOT_COMBINE_WITH_BINARY_SCHEMA_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestDefaultIntEnumAccessorModifiersEndianTryFinallyAndSignExtend() {
    BinarySchemaTestUtil.AssertBitFieldGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum Mode2 { A = 0, B = 1, C = 2, D = 3 }
        public enum Flag1 { Off = 0, On = 1 }

        [BitFieldSchema(IntegerType.UInt32)]
        [Endianness(Endianness.BigEndian)]
        public partial struct AccessorBitField : IBinaryConvertible {
          [Bits(1)]
          public partial Flag1 SingleBitEnum { get; private set; }

          [Bits(2)]
          public partial Mode2 TwoBitEnum { readonly get; init; }

          [Bits(3, SignExtend = true)]
          public partial Mode2 ExplicitSignedEnum { get; internal set; }

          [Bits(26)]
          public partial int Remaining { get; set; }
        }
        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        #if NET8_0_OR_GREATER
        public partial struct AccessorBitField : IBinaryConvertible<global::foo.bar.AccessorBitField>, ISchemaSpanFastMutableReadable, ISchemaSpanFastReadable<global::foo.bar.AccessorBitField>, ISchemaSpanFastWritable;
        #endif
        /// <remarks>
        ///   Backing: U32 (0x4 / 4 bytes, LsbFirst, BigEndian)<br/>
        ///<br/>
        ///   Bits:<br/>
        ///     - bit 0: SingleBitEnum (1 bit, Flag1, mask 0x00000001)<br/>
        ///     - bits 1..2: TwoBitEnum (2 bits, Mode2, mask 0x00000006)<br/>
        ///     - bits 3..5: ExplicitSignedEnum (3 bits, Mode2, mask 0x00000038)<br/>
        ///     - bits 6..31: Remaining (26 bits, int, mask 0xFFFFFFC0)<br/>
        /// </remarks>
        public partial struct AccessorBitField {
          public const int SCHEMA_SIZE = 0x4;
          
          public uint RawValue { get; set; }
          
          /// <remarks>bit 0 (mask 0x00000001)</remarks>
          public partial Flag1 SingleBitEnum {
            get => unchecked((Flag1) (this.RawValue & 0x1u));
            private set => this.RawValue = unchecked((uint) ((this.RawValue & ~0x1u) | (((uint) (int) value) & 0x1u)));
          }
          
          /// <remarks>bits 1..2 (2 bits, mask 0x00000006)</remarks>
          public partial Mode2 TwoBitEnum {
            readonly get => unchecked((Mode2) ((this.RawValue >> 1) & 0x3u));
            init => this.RawValue = unchecked((uint) ((this.RawValue & ~0x6u) | ((((uint) (int) value) & 0x3u) << 1)));
          }
          
          /// <remarks>bits 3..5 (3 bits, mask 0x00000038)</remarks>
          public partial Mode2 ExplicitSignedEnum {
            get => unchecked((Mode2) (int) (((int) ((this.RawValue >> 3) & 0x7u) << 29) >> 29));
            internal set => this.RawValue = unchecked((uint) ((this.RawValue & ~0x38u) | ((((uint) (int) value) & 0x7u) << 3)));
          }
          
          /// <remarks>bits 6..31 (26 bits, mask 0xFFFFFFC0)</remarks>
          public partial int Remaining {
            get => (((int) ((this.RawValue >> 6) & 0x3FFFFFFu) << 6) >> 6);
            set => this.RawValue = unchecked((uint) ((this.RawValue & ~0xFFFFFFC0u) | ((((uint) value) & 0x3FFFFFFu) << 6)));
          }
          
          public void Read(IBinaryReader br) {
            var _raw = br.ReadUInt32();
            if (br.Endianness != Endianness.BigEndian) {
              #if NET8_0_OR_GREATER
              _raw = System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(_raw);
              #else
              _raw = (_raw >> 24) | ((_raw >> 8) & 0xFF00u) | ((_raw & 0xFF00u) << 8) | (_raw << 24);
              #endif
            }
            this.RawValue = _raw;
          }
          
          public void Write(IBinaryWriter bw) {
            var _raw = this.RawValue;
            if (bw.Endianness != Endianness.BigEndian) {
              #if NET8_0_OR_GREATER
              _raw = System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(_raw);
              #else
              _raw = (_raw >> 24) | ((_raw >> 8) & 0xFF00u) | ((_raw & 0xFF00u) << 8) | (_raw << 24);
              #endif
            }
            bw.WriteUInt32(_raw);
          }
          
          #if NET8_0_OR_GREATER
          public static global::foo.bar.AccessorBitField ReadNew(IBinaryReader br) {
            if (br is ISchemaSpanReaderSource { CanUseSpanFastPath: true } _srs && _srs.TryGetRemainingContiguousSpan(out var _span)) {
              var _sr = new SchemaSpanReader(_span, _srs.Endianness, _srs.IsOppositeEndiannessOfSystem, _srs.Position);
              if (TryReadFast(ref _sr, out var _fastVal)) {
                _srs.AdvanceContiguousSpan(_sr.Position);
                return _fastVal;
              }
            }
            var _result = new global::foo.bar.AccessorBitField();
            _result.Read(br);
            return _result;
          }
          
          public bool TryReadFast(ref SchemaSpanReader sr) {
            if (!sr.TryConsumeSpan(4, out var _s)) {
              return false;
            }
            this.RawValue = SchemaSpanReader.ReadUInt32(_s, 0, BitConverter.IsLittleEndian);
            return true;
          }
          
          public static bool TryReadFast(ref SchemaSpanReader sr, out global::foo.bar.AccessorBitField value) {
            if (!sr.TryConsumeSpan(4, out var _s)) {
              value = default;
              return false;
            }
            value = new global::foo.bar.AccessorBitField { RawValue = SchemaSpanReader.ReadUInt32(_s, 0, BitConverter.IsLittleEndian) };
            return true;
          }
          
          public int? FastStaticByteSize => 4;
          
          public void WriteFast(ref SchemaSpanWriter sw) {
            var _s = sw.AllocateSpan(4);
            SchemaSpanWriter.WriteUInt32(_s, 0, this.RawValue, BitConverter.IsLittleEndian);
          }
          #endif
        }

        """);
  }

  [Test]
  public void TestFloatNormalizedAndFixedPointChannelsCodegen() {
    BinarySchemaTestUtil.AssertBitFieldGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.UInt32)]
        public partial struct FloatPackedWord : IBinaryConvertible {
          [Bits(8)]
          public partial float UnormChannel { get; set; }

          [Bits(8, SignExtend = true)]
          public partial float SnormChannel { get; set; }

          [Bits(16)]
          [FixedPoint(1, 7, 8)]
          public partial float FixedChannel { get; set; }
        }
        """,
        """
        using System;
        using schema.binary;
        using schema.util;

        namespace foo.bar;

        #if NET8_0_OR_GREATER
        public partial struct FloatPackedWord : IBinaryConvertible<global::foo.bar.FloatPackedWord>, ISchemaSpanFastMutableReadable, ISchemaSpanFastReadable<global::foo.bar.FloatPackedWord>, ISchemaSpanFastWritable;
        #endif
        /// <remarks>
        ///   Backing: U32 (0x4 / 4 bytes, LsbFirst)<br/>
        ///<br/>
        ///   Bits:<br/>
        ///     - bits 0..7: UnormChannel (8 bits, float, mask 0x000000FF)<br/>
        ///     - bits 8..15: SnormChannel (8 bits, float, mask 0x0000FF00)<br/>
        ///     - bits 16..31: FixedChannel (16 bits, float, mask 0xFFFF0000)<br/>
        /// </remarks>
        public partial struct FloatPackedWord {
          public const int SCHEMA_SIZE = 0x4;
          
          public uint RawValue { get; set; }
          
          /// <remarks>bits 0..7 (8 bits, mask 0x000000FF)</remarks>
          public partial float UnormChannel {
            get => BitLogic.ConvertUNormToSingle((this.RawValue & 0xFFu), 8);
            set => this.RawValue = unchecked((uint) ((this.RawValue & ~0xFFu) | (BitLogic.ConvertSingleToUNorm(value, 8) & 0xFFu)));
          }
          
          /// <remarks>bits 8..15 (8 bits, mask 0x0000FF00)</remarks>
          public partial float SnormChannel {
            get => BitLogic.ConvertSNormToSingle(((this.RawValue >> 8) & 0xFFu), 8);
            set => this.RawValue = unchecked((uint) ((this.RawValue & ~0xFF00u) | ((BitLogic.ConvertSingleToSNorm(value, 8) & 0xFFu) << 8)));
          }
          
          /// <remarks>bits 16..31 (16 bits, mask 0xFFFF0000)</remarks>
          public partial float FixedChannel {
            get => BitLogic.ConvertFixedPointToSingle(((this.RawValue >> 16) & 0xFFFFu), 1, 7, 8);
            set => this.RawValue = unchecked((uint) ((this.RawValue & ~0xFFFF0000u) | ((BitLogic.ConvertSingleToFixedPoint(value, 1, 7, 8) & 0xFFFFu) << 16)));
          }
          
          public void Read(IBinaryReader br) {
            this.RawValue = br.ReadUInt32();
          }
          
          public void Write(IBinaryWriter bw) {
            bw.WriteUInt32(this.RawValue);
          }
          
          #if NET8_0_OR_GREATER
          public static global::foo.bar.FloatPackedWord ReadNew(IBinaryReader br) {
            if (br is ISchemaSpanReaderSource { CanUseSpanFastPath: true } _srs && _srs.TryGetRemainingContiguousSpan(out var _span)) {
              var _sr = new SchemaSpanReader(_span, _srs.Endianness, _srs.IsOppositeEndiannessOfSystem, _srs.Position);
              if (TryReadFast(ref _sr, out var _fastVal)) {
                _srs.AdvanceContiguousSpan(_sr.Position);
                return _fastVal;
              }
            }
            var _result = new global::foo.bar.FloatPackedWord();
            _result.Read(br);
            return _result;
          }
          
          public bool TryReadFast(ref SchemaSpanReader sr) {
            if (!sr.TryConsumeSpan(4, out var _s)) {
              return false;
            }
            this.RawValue = SchemaSpanReader.ReadUInt32(_s, 0, sr.IsOppositeEndiannessOfSystem);
            return true;
          }
          
          public static bool TryReadFast(ref SchemaSpanReader sr, out global::foo.bar.FloatPackedWord value) {
            if (!sr.TryConsumeSpan(4, out var _s)) {
              value = default;
              return false;
            }
            value = new global::foo.bar.FloatPackedWord { RawValue = SchemaSpanReader.ReadUInt32(_s, 0, sr.IsOppositeEndiannessOfSystem) };
            return true;
          }
          
          public int? FastStaticByteSize => 4;
          
          public void WriteFast(ref SchemaSpanWriter sw) {
            var _s = sw.AllocateSpan(4);
            SchemaSpanWriter.WriteUInt32(_s, 0, this.RawValue, sw.IsOppositeEndiannessOfSystem);
          }
          #endif
        }

        """);
  }

  [Test]
  public void TestFloatChannelDiagnostics() {
    var mismatchDiags = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.UInt16, AllowUnusedBits = true)]
        public partial struct BadFixedPointWidth {
          [Bits(12)]
          [FixedPoint(1, 3, 7)]
          public partial float Value { get; set; }
        }
        """).DiagnosticModels;
    Assert.That(
        mismatchDiags.Select(d => d.Descriptor.Id),
        Does.Contain(
            BitFieldValidator.BITFIELD_FIXED_POINT_BIT_COUNT_MISMATCH_RULE
                             .DiagnosticDescriptor.Id));

    var nonFloatFixedDiags = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.UInt16)]
        public partial struct BadFixedPointOnInt {
          [Bits(16)]
          [FixedPoint(1, 7, 8)]
          public partial int Value { get; set; }
        }
        """).DiagnosticModels;
    Assert.That(
        nonFloatFixedDiags.Select(d => d.Descriptor.Id),
        Does.Contain(
            BitFieldValidator.BITFIELD_FIXED_POINT_REQUIRES_FLOAT_RULE
                             .DiagnosticDescriptor.Id));

    var oneBitSnormDiags = BinarySchemaTestUtil.ParseFirstBitField(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.Byte, AllowUnusedBits = true)]
        public partial struct BadOneBitSnorm {
          [Bits(1, SignExtend = true)]
          public partial float Value { get; set; }
        }
        """).DiagnosticModels;
    Assert.That(
        oneBitSnormDiags.Select(d => d.Descriptor.Id),
        Does.Contain(
            BitFieldValidator.BITFIELD_SNORM_MUST_BE_AT_LEAST_TWO_BITS_RULE
                             .DiagnosticDescriptor.Id));
  }

  [Test]
  public void TestExtendedBitFieldTypesOrdersAndCompilation() {
    const string src = """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bf;

        public enum SignedMode : sbyte {
          Neg = -2,
          Zero = 0,
          Pos = 1,
        }

        public enum FlagsMode : ushort {
          None = 0,
          Read = 1,
          Write = 2,
        }

        [BitFieldSchema(IntegerType.UInt64, BitOrder = BitOrder.MsbFirst)]
        [Endianness(Endianness.BigEndian)]
        public partial struct MsbUInt64Word : IBinaryConvertible {
          [Bits(1)]
          public partial bool Enabled { get; set; }

          [Bits(12)]
          public partial long SignedDelta { get; set; }

          [Bits(4)]
          public partial SignedMode Mode { get; set; }

          [Bits(15)]
          public partial ulong Counter { get; set; }

          [Bits(16)]
          [FixedPoint(1, 7, 8)]
          public partial double FixedVal { get; set; }

          [Bits(8, SignExtend = true)]
          public partial double SnormDouble { get; set; }

          [Bits(8)]
          public partial Half UnormHalf { get; set; }
        }

        [BitFieldSchema(IntegerType.UInt16, AllowUnusedBits = true)]
        public partial struct HalfAndDoubleUInt16Word : IBinaryConvertible {
          [Bits(8)]
          [FixedPoint(1, 3, 4)]
          public partial Half FixedHalf { get; set; }

          [Bits(4)]
          public partial FlagsMode Flags { get; set; }

          [Bits(3, SignExtend = true)]
          public partial float SnormFloat { get; set; }
        }

        [BitFieldSchema(IntegerType.Byte, AllowUnusedBits = true)]
        public partial struct ByteSignedWord : IBinaryConvertible {
          [Bits(3)]
          public partial sbyte Offset { get; set; }

          [Bits(3)]
          public partial short SmallShort { get; set; }

          [Ignore]
          public int Computed => Offset + SmallShort;
        }
        """;

    var syntaxTree = CSharpSyntaxTree.ParseText(src);
    var compilation = BinarySchemaTestUtil.Compilation
                                          .WithOptions(new Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary))
                                          .AddSyntaxTrees(syntaxTree);
    var driver = CSharpGeneratorDriver.Create(
        new BinarySchemaGenerator().AsSourceGenerator(),
        new schema.binary.bitfield.BitFieldGenerator().AsSourceGenerator());
    driver.RunGeneratorsAndUpdateCompilation(
        compilation,
        out var outputCompilation,
        out var genDiagnostics);

    Assert.IsEmpty(genDiagnostics);
    var compileErrors = outputCompilation.GetDiagnostics()
        .Where(d => d.Severity == DiagnosticSeverity.Error)
        .ToArray();
    Assert.IsEmpty(compileErrors);
  }

  [Test]
  public void TestExtendedBitFieldValidationDiagnostics() {
    static string[] GetBitFieldDiagIds(string src) {
      var parsed = BinarySchemaTestUtil.ParseFirstBitField(src);
      return parsed.DiagnosticModels.Select(d => d.Descriptor.Id).ToArray();
    }

    Assert.That(
        GetBitFieldDiagIds(
            """
            using schema.binary;
            using schema.binary.attributes;
            namespace foo.bar;
            [BitFieldSchema(IntegerType.Byte)]
            public partial class NotAStruct { }
            """),
        Does.Contain(BitFieldValidator.BITFIELD_REQUIRES_PARTIAL_STRUCT_RULE.DiagnosticDescriptor.Id));

    Assert.That(
        GetBitFieldDiagIds(
            """
            using schema.binary;
            using schema.binary.attributes;
            namespace foo.bar;
            [BitFieldSchema(IntegerType.Byte)]
            public readonly partial struct ReadonlyBf {
              [Bits(8)] public partial byte A { get; set; }
            }
            """),
        Does.Contain(BitFieldValidator.BITFIELD_CANNOT_BE_READONLY_RULE.DiagnosticDescriptor.Id));

    Assert.That(
        GetBitFieldDiagIds(
            """
            using schema.binary;
            using schema.binary.attributes;
            namespace foo.bar;
            [BitFieldSchema(IntegerType.Int32)]
            public partial struct BadBackingBf {
              [Bits(8)] public partial byte A { get; set; }
            }
            """),
        Does.Contain(BitFieldValidator.BITFIELD_BACKING_TYPE_INVALID_RULE.DiagnosticDescriptor.Id));

    Assert.That(
        GetBitFieldDiagIds(
            """
            using schema.binary;
            using schema.binary.attributes;
            namespace foo.bar;
            [BitFieldSchema(IntegerType.Byte)]
            [BinarySchema]
            public partial struct DualSchemaBf {
              [Bits(8)] public partial byte A { get; set; }
            }
            """),
        Does.Contain(BitFieldValidator.BITFIELD_CANNOT_COMBINE_WITH_BINARY_SCHEMA_RULE.DiagnosticDescriptor.Id));

    Assert.That(
        GetBitFieldDiagIds(
            """
            using schema.binary;
            using schema.binary.attributes;
            namespace foo.bar;
            [BitFieldSchema(IntegerType.Byte)]
            public partial struct OverlappingAndPadBf {
              [Bits(0, 4)] public partial byte A { get; set; }
              [PadBits(2)]
              [Bits(2, 4)] public partial byte B { get; set; }
              public partial byte MissingBits { get; set; }
              [Bits(1)] public partial byte NonPartial => 0;
              [Bits(1)] public static partial byte StaticBad { get; set; }
              [Bits(1)] public partial byte RawValue { get; set; }
            }
            """),
        Does.Contain(BitFieldValidator.BITFIELD_BITS_OVERLAP_RULE.DiagnosticDescriptor.Id));

    Assert.That(
        GetBitFieldDiagIds(
            """
            using schema.binary;
            using schema.binary.attributes;
            namespace foo.bar;
            [BitFieldSchema(IntegerType.Byte)]
            public partial struct PadExplicitOffsetBf {
              [PadBits(2)]
              [Bits(2, 4)] public partial byte A { get; set; }
            }
            """),
        Does.Contain(BitFieldValidator.BITFIELD_PAD_BITS_CANNOT_COMBINE_WITH_EXPLICIT_OFFSET_RULE.DiagnosticDescriptor.Id));

    Assert.That(
        GetBitFieldDiagIds(
            """
            using schema.binary;
            using schema.binary.attributes;
            namespace foo.bar;
            [BitFieldSchema(IntegerType.UInt16)]
            public partial struct UnusedAndTypeRuleBf {
              [Bits(2)] public partial bool BadBool { get; set; }
              [Bits(1)] public partial int BadSigned { get; set; }
              [Bits(1)] public partial string? BadString { get; set; }
              [Bits(30)] public partial byte OutOfRange { get; set; }
            }
            """),
        Is.SupersetOf(new[] {
            BitFieldValidator.BITFIELD_BOOL_MUST_BE_ONE_BIT_RULE.DiagnosticDescriptor.Id,
            BitFieldValidator.BITFIELD_SIGNED_MUST_BE_AT_LEAST_TWO_BITS_RULE.DiagnosticDescriptor.Id,
            BitFieldValidator.BITFIELD_UNSUPPORTED_MEMBER_TYPE_RULE.DiagnosticDescriptor.Id,
            BitFieldValidator.BITFIELD_COUNT_OUT_OF_RANGE_RULE.DiagnosticDescriptor.Id,
        }));

    Assert.That(
        GetBitFieldDiagIds(
            """
            using schema.binary;
            using schema.binary.attributes;
            namespace foo.bar;
            [BitFieldSchema(IntegerType.UInt16)]
            public partial struct IncompleteBf {
              [Bits(8)] public partial byte A { get; set; }
            }
            """),
        Does.Contain(BitFieldValidator.BITFIELD_UNUSED_BITS_RULE.DiagnosticDescriptor.Id));

    Assert.That(
        GetBitFieldDiagIds(
            """
            using schema.binary;
            using schema.binary.attributes;
            namespace foo.bar;
            [BitFieldSchema(IntegerType.Byte)]
            [LittleEndian]
            [BigEndian]
            public partial struct ConflictingEndianAndOverflowBf {
              [Bits(4, 4)] public partial byte ExplicitHi { get; set; }
              [PadBits(2)]
              [Bits(4)] public partial byte PadOverlap { get; set; }
              [Bits(7, 4)] public partial byte ExplicitOutOfRange { get; set; }
              [PadBits(5)]
              [Bits(4)] public partial byte SeqOutOfRange { get; set; }
            }
            """),
        Is.Not.Empty);

    var orphanDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;
        namespace foo.bar;
        [BinarySchema]
        public partial class NotABitField {
          [Bits(4)]
          public byte Field { get; set; }
        }
        """);
    Assert.That(
        orphanDiags.Select(d => d.Id),
        Does.Contain(BitFieldValidator.BITS_ATTRIBUTE_REQUIRES_BITFIELD_RULE.DiagnosticDescriptor.Id));
  }
}
