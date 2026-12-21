using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Numerics;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary;
using schema.binary.attributes;
using schema.binary.testing;

namespace build;

public partial class RuntimeWidthsAndJaggedBuildTests {
  [BinarySchema]
  public partial class RuntimeWidthPacket : IBinaryConvertible {
    public byte Mode { get; set; }

    [schema.binary.attributes.Ignore]
    public IntegerType IntWidth
      => this.Mode == 0 ? IntegerType.Byte : IntegerType.UInt32;

    [IntegerFormat(nameof(IntWidth))]
    public uint Value { get; set; }

    [IntegerFormat(nameof(IntWidth))]
    public int SignedDelta { get; set; }

    [ElementCount(nameof(IntWidth))]
    public ushort[] Items { get; set; } = [];
  }

  [BinarySchema]
  public partial class OptionalTrailingPacket : IBinaryConvertible {
    public uint HeaderId { get; set; }

    [RIfNotEof]
    public int? TrailingValue { get; set; }
  }

  [BinarySchema]
  public partial class JaggedSequencesPacket : IBinaryConvertible {
    [ElementCount(IntegerType.Byte)]
    [InnerElementCount(IntegerType.Byte)]
    public byte[][] ByteRows { get; set; } = [];

    [ElementCount(IntegerType.Byte)]
    [InnerUntilSentinel((ushort) 0xFFFF)]
    public List<List<ushort>> SentinelRows { get; } = [];

    [ElementCount(IntegerType.Byte)]
    [InnerElementCount(IntegerType.Byte)]
    [InnerNullTerminated]
    public string[][] StringGrid { get; set; } = [];

    [ElementCount(IntegerType.Byte)]
    [InnerElementCount(IntegerType.Byte)]
    [InnerCharCount(4)]
    public string[][] FixedFourCcGrid { get; set; } = [];

    [ElementCount(IntegerType.Byte)]
    [InnerElementCount(IntegerType.Byte)]
    [InnerTerminatedBy(':')]
    [StringEncoding(TextEncoding.Utf8)]
    public string[][] ColonDelimitedGrid { get; set; } = [];
  }

  [BinarySchema]
  public partial class InnerRElementCountGridPacket : IBinaryConvertible {
    public InnerRElementCountGridPacket() { }

    public InnerRElementCountGridPacket(byte cols, ushort[][] grid) {
      this.Cols = cols;
      this.Grid = grid;
    }

    public byte Cols { get; private set; }

    [ElementCount(IntegerType.Byte)]
    [InnerRElementCount(nameof(Cols))]
    public ushort[][] Grid { get; set; } = [];
  }

  [BinarySchema]
  public partial class InnerRUntilEofPacket : IBinaryConvertible {
    [ElementCount(IntegerType.Byte)]
    [InnerRUntilEof]
    public int[][] Slices { get; set; } = [];
  }

  [Test]
  public async Task TestRuntimeWidthIntegerAndSequenceRoundTrip() {
    var narrow = new RuntimeWidthPacket {
        Mode = 0,
        Value = 200,
        SignedDelta = -12,
        Items = [10, 20, 30],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(narrow);

    var wide = new RuntimeWidthPacket {
        Mode = 1,
        Value = 0x12345678,
        SignedDelta = -500000,
        Items = [1000, 2000],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(wide);
  }

  [Test]
  public async Task TestRIfNotEofTrailingRoundTrip() {
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new OptionalTrailingPacket { HeaderId = 1, TrailingValue = 999 });
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new OptionalTrailingPacket { HeaderId = 2, TrailingValue = null });
  }

  [Test]
  public async Task TestDynamicJaggedSequencesRoundTrip() {
    var src = new JaggedSequencesPacket {
        ByteRows = [
            [1, 2, 3],
            [],
            [4, 5],
        ],
        StringGrid = [
            ["alpha", "beta"],
            ["gamma"],
        ],
        FixedFourCcGrid = [["RIFF", "WAVE"], ["DATA"]],
        ColonDelimitedGrid = [["a1", "hé"], ["zz"]],
    };
    src.SentinelRows.Add([10, 20]);
    src.SentinelRows.Add([30]);

    await BinarySchemaAssert.WritesAndReadsIdentically(src);

    var rectGrid = new InnerRElementCountGridPacket(
        3,
        [
            [10, 20, 30],
            [40, 50, 60],
        ]);
    await BinarySchemaAssert.WritesAndReadsIdentically(rectGrid);

    var innerEof = new InnerRUntilEofPacket {
        Slices = [
            [-1, 20, 300, -4000],
        ],
    };
    await BinarySchemaAssert.WritesAndReadsIdentically(innerEof);
  }

  public enum DynTestEnum { A = 1, B = 2 }

  [BinarySchema]
  public partial class DynamicNumberAndSequencePacket : IBinaryConvertible {
    public NumberType ScalarFmt { get; set; }
    public NumberType VectorFmt { get; set; }
    public IntegerType IndexWidth { get; set; }

    [NumberFormat(nameof(ScalarFmt))]
    public float ScalarFloat { get; set; }

    [NumberFormat(nameof(ScalarFmt))]
    public double ScalarDouble { get; set; }

    [NumberFormat(nameof(ScalarFmt))]
    public int ScalarInt { get; set; }

    [NumberFormat(nameof(ScalarFmt))]
    public readonly float ConstCheck = 4f;

    [NumberFormat(nameof(VectorFmt))]
    public Vector2 Vec2 { get; set; }

    [NumberFormat(nameof(VectorFmt))]
    public Vector3 Vec3 { get; set; }

    [NumberFormat(nameof(VectorFmt))]
    public Quaternion Quat { get; set; }

    [WElementCountOf(nameof(FloatArray))]
    [WElementCountOf(nameof(VecList))]
    [WElementCountOf(nameof(VecImmutable))]
    [WElementCountOf(nameof(Indices))]
    [WElementCountOf(nameof(Flags))]
    [WElementCountOf(nameof(Enums))]
    public byte Count { get; private set; }

    [RElementCount(nameof(Count))]
    [NumberFormat(nameof(ScalarFmt))]
    public float[] FloatArray { get; set; } = [];

    [RElementCount(nameof(Count))]
    [NumberFormat(nameof(VectorFmt))]
    public List<Vector2> VecList { get; } = [];

    [RElementCount(nameof(Count))]
    [NumberFormat(nameof(VectorFmt))]
    public ImmutableArray<Vector3> VecImmutable { get; set; } = [];

    [RElementCount(nameof(Count))]
    [IntegerFormat(nameof(IndexWidth))]
    public uint[] Indices { get; set; } = [];

    [RElementCount(nameof(Count))]
    [IntegerFormat(nameof(IndexWidth))]
    public bool[] Flags { get; set; } = [];

    [RElementCount(nameof(Count))]
    [IntegerFormat(nameof(IndexWidth))]
    public DynTestEnum[] Enums { get; set; } = [];
  }

  [BinarySchema]
  public sealed partial class ReadOnlyDynamicSeqPacket
      : IBinaryConvertible<ReadOnlyDynamicSeqPacket> {
    public NumberType Fmt { get; init; }
    public IntegerType Width { get; init; }

    [WElementCountOf(nameof(Weights))]
    [WElementCountOf(nameof(Indices))]
    public byte Count { get; private set; }

    [RElementCount(nameof(Count))]
    [NumberFormat(nameof(Fmt))]
    public float[] Weights { get; init; } = [];

    [RElementCount(nameof(Count))]
    [IntegerFormat(nameof(Width))]
    public uint[] Indices { get; init; } = [];
  }

  [BinarySchema]
  public partial class DynamicEofNumbersPacket : IBinaryConvertible {
    public NumberType Fmt { get; set; }

    [RUntilEof]
    [NumberFormat(nameof(Fmt))]
    public float[] Values { get; set; } = [];
  }

  [BinarySchema]
  public partial class DynamicEofVectorsPacket : IBinaryConvertible {
    public NumberType Fmt { get; set; }

    [RUntilEof]
    [NumberFormat(nameof(Fmt))]
    public Vector3[] Positions { get; set; } = [];
  }

  [BinarySchema]
  public partial class DynamicEofIntegersPacket : IBinaryConvertible {
    public IntegerType Width { get; set; }

    [RUntilEof]
    [IntegerFormat(nameof(Width))]
    public uint[] Indices { get; set; } = [];
  }

  [BinarySchema]
  [WEmitDeferredAtEnd("deferred")]
  public partial class DeferredDynamicFormatPacket : IBinaryConvertible {
    public NumberType NumFmt { get; set; }
    public IntegerType IntWidth { get; set; }

    [WElementCountOf(nameof(Values))]
    [WElementCountOf(nameof(Indices))]
    private byte count_;

    [WPointerTo(nameof(Values), BaseDeferred = "deferred")]
    private uint valuesOffset_;

    [WPointerTo(nameof(Indices), BaseDeferred = "deferred")]
    private uint indicesOffset_;

    [WDeferTo("deferred")]
    [RAtPointer(nameof(valuesOffset_))]
    [RElementCount(nameof(count_))]
    [NumberFormat(nameof(NumFmt))]
    public float[] Values { get; set; } = [];

    [WDeferTo("deferred")]
    [RAtPointer(nameof(indicesOffset_))]
    [AlignStart(2)]
    [RElementCount(nameof(count_))]
    [IntegerFormat(nameof(IntWidth))]
    public uint[] Indices { get; set; } = [];

    public byte Footer { get; set; }
  }

  public enum SignedShortEnum : short {
    NEG_TWO = -2,
    POS_THREE = 3,
  }

  public enum UnsignedUlongEnum : ulong {
    SMALL = 5,
    HIGH_BIT = 0x8000_0000_0000_0001UL,
  }

  [BinarySchema]
  public partial class DynamicEnumFormatPacket : IBinaryConvertible {
    public IntegerType SignedWidth { get; set; }
    public IntegerType UnsignedWidth { get; set; }

    [IntegerFormat(nameof(SignedWidth))]
    public SignedShortEnum SignedVal { get; set; }

    [IntegerFormat(nameof(UnsignedWidth))]
    public UnsignedUlongEnum UnsignedVal { get; set; }
  }

  [Test]
  public async Task TestSignedAndUnsignedEnumDynamicIntegerFormatRoundTrip() {
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new DynamicEnumFormatPacket {
            SignedWidth = IntegerType.Int16,
            UnsignedWidth = IntegerType.UInt32,
            SignedVal = SignedShortEnum.NEG_TWO,
            UnsignedVal = UnsignedUlongEnum.SMALL,
        });
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new DynamicEnumFormatPacket {
            SignedWidth = IntegerType.Int24,
            UnsignedWidth = IntegerType.UInt64,
            SignedVal = SignedShortEnum.NEG_TWO,
            UnsignedVal = UnsignedUlongEnum.HIGH_BIT,
        });
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new DynamicEnumFormatPacket {
            SignedWidth = IntegerType.SLeb128,
            UnsignedWidth = IntegerType.ULeb128,
            SignedVal = SignedShortEnum.NEG_TWO,
            UnsignedVal = UnsignedUlongEnum.HIGH_BIT,
        });
  }

  [Test]
  public async Task TestDynamicNumberFormatAndDynamicSequencesRoundTrip() {
    var halfPacket = new DynamicNumberAndSequencePacket {
        ScalarFmt = NumberType.Half,
        VectorFmt = NumberType.Half,
        IndexWidth = IntegerType.Byte,
        ScalarFloat = 1.5f,
        ScalarDouble = -2.25,
        ScalarInt = 7,
        Vec2 = new Vector2(1f, 2f),
        Vec3 = new Vector3(3f, 4f, 5f),
        Quat = new Quaternion(0.5f, -0.5f, 1f, 0f),
        FloatArray = [1.5f, -2.5f],
        VecImmutable = [new Vector3(1, 2, 3), new Vector3(4, 5, 6)],
        Indices = [10, 200],
        Flags = [true, false],
        Enums = [DynTestEnum.A, DynTestEnum.B],
    };
    halfPacket.VecList.Add(new Vector2(1, 2));
    halfPacket.VecList.Add(new Vector2(3, 4));
    await BinarySchemaAssert.WritesAndReadsIdentically(halfPacket);

    var varIntPacket = new DynamicNumberAndSequencePacket {
        ScalarFmt = NumberType.Int32,
        VectorFmt = NumberType.ZigZag32,
        IndexWidth = IntegerType.ULeb128,
        ScalarFloat = -12f,
        ScalarDouble = 999,
        ScalarInt = -42,
        Vec2 = new Vector2(-10, 20),
        Vec3 = new Vector3(-1, 2, -3),
        Quat = new Quaternion(1, -2, 3, -4),
        FloatArray = [100f, -200f],
        VecImmutable = [new Vector3(-10, 20, -30), new Vector3(40, -50, 60)],
        Indices = [5, 70000],
        Flags = [false, true],
        Enums = [DynTestEnum.B, DynTestEnum.A],
    };
    varIntPacket.VecList.Add(new Vector2(-5, 6));
    varIntPacket.VecList.Add(new Vector2(7, -8));
    await BinarySchemaAssert.WritesAndReadsIdentically(varIntPacket);

    // Test ReadNew via [GenerateReadOnly]
    var roSrc = new ReadOnlyDynamicSeqPacket {
        Fmt = NumberType.Half,
        Width = IntegerType.UInt16,
        Weights = [0.5f, 1.5f, 2.5f],
        Indices = [100, 1000, 65000],
    };
    using (var ms = new System.IO.MemoryStream()) {
      var bw = new SchemaBinaryWriter();
      roSrc.Write(bw);
      await bw.CompleteAndCopyToAsync(ms);
      ms.Position = 0;
      using var br = new SchemaBinaryReader(ms);
      var readOnly = ReadOnlyDynamicSeqPacket.ReadNew(br);
      Assert.AreEqual(roSrc.Weights, readOnly.Weights);
      Assert.AreEqual(roSrc.Indices, readOnly.Indices);
    }

    // Dynamic RUntilEof: fixed-width & variable-width
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new DynamicEofNumbersPacket {
            Fmt = NumberType.Half,
            Values = [1f, 2.5f, -3.5f],
        });
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new DynamicEofNumbersPacket {
            Fmt = NumberType.SLeb128,
            Values = [-10f, 300f, -5000f],
        });
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new DynamicEofVectorsPacket {
            Fmt = NumberType.Half,
            Positions = [new Vector3(1, 2, 3), new Vector3(-4, 5, -6)],
        });
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new DynamicEofVectorsPacket {
            Fmt = NumberType.ZigZag32,
            Positions = [new Vector3(-1, 200, -3000)],
        });
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new DynamicEofIntegersPacket {
            Width = IntegerType.UInt24,
            Indices = [1, 500, 1000000],
        });
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new DynamicEofIntegersPacket {
            Width = IntegerType.ULeb128,
            Indices = [0, 127, 128, 1000000],
        });
    await BinarySchemaAssert.WritesAndReadsIdentically(
        new DeferredDynamicFormatPacket {
            NumFmt = NumberType.Half,
            IntWidth = IntegerType.UInt16,
            Values = [1.5f, -2.5f],
            Indices = [100, 60000],
            Footer = 0xAB,
        },
        assertExactLength: false);
  }
}
