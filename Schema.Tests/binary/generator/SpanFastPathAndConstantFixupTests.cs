using NUnit.Framework;

namespace schema.binary.generator;

internal class SpanFastPathAndConstantFixupTests {
  private static string GenerateAllSources_(string source)
    => BinarySchemaTestUtil.CompileAndGenerate(source);

  [Test]
  public void TestSpanFastPathGeneratedForContiguousScalarAndMagicContainer() {
    var generated = GenerateAllSources_(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Magic("TEST")]
        public partial class Packet : IBinaryConvertible {
          public uint A { get; set; }
          public uint B { get; set; }
          public ushort C { get; set; }
          public byte D { get; set; }
        }
        """);

    StringAssert.Contains("#if NET8_0_OR_GREATER", generated);
    StringAssert.Contains("ISchemaSpanFastMutableReadable", generated);
    StringAssert.Contains("ISchemaSpanFastWritable", generated);
    StringAssert.Contains("FastStaticByteSize => 15;", generated);
    StringAssert.Contains("sr.TryAssertBytes(\"TEST\"u8)", generated);
    StringAssert.Contains("sr.TryConsumeSpan(11, out var _rs0)", generated);
    StringAssert.Contains("sw.AllocateSpan(11)", generated);
    StringAssert.Contains("SchemaSpanReader.ReadUInt32", generated);
    StringAssert.Contains("sw.WriteBytes(\"TEST\"u8)", generated);
  }

  [Test]
  public void TestSpanFastPathExcludedForUnsupportedFeatures() {
    var generated = GenerateAllSources_(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class PositionedPacket : IBinaryConvertible {
          [WPointerTo(nameof(Value))]
          public uint Offset { get; set; }

          public byte HeaderByte { get; set; }

          [RAtPointer(nameof(Offset))]
          public byte Value { get; set; }
        }
        """);

    StringAssert.DoesNotContain("ISchemaSpanFastMutableReadable", generated);
  }

  [Test]
  public void TestBulkStructClassifierPackedVsPadded() {
    var (_, packedReader, packedWriter) = BinarySchemaTestUtil.GenerateAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Container : IBinaryConvertible {
          [ElementCount(IntegerType.Int32)]
          public PackedStruct[] Items { get; set; }
        }

        [BinarySchema]
        public partial struct PackedStruct : IBinaryConvertible {
          public uint A { get; set; }
          public ushort B { get; set; }
          public ushort C { get; set; }
        }
        """);
    StringAssert.Contains("ReadUnmanagedStructs(this.Items.AsSpan(), 1)", packedReader);
    StringAssert.Contains("WriteUnmanagedStructs(this.Items.AsSpan(), 1)", packedWriter);

    var (_, paddedReader, paddedWriter) = BinarySchemaTestUtil.GenerateAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Container : IBinaryConvertible {
          [ElementCount(IntegerType.Int32)]
          public PaddedStruct[] Items { get; set; }
        }

        [BinarySchema]
        public partial struct PaddedStruct : IBinaryConvertible {
          public uint A { get; set; }
          public byte B { get; set; }
        }
        """);
    StringAssert.DoesNotContain("ReadUnmanagedStructs", paddedReader);
    StringAssert.DoesNotContain("WriteUnmanagedStructs", paddedWriter);
  }

  [Test]
  public void TestConstantFoldedSelfRelativeAndBaseOffsetPointersOmitScope() {
    var (_, _, writer) = BinarySchemaTestUtil.GenerateAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ConstPtrPacket : IBinaryConvertible {
          [RPosition]
          public long StartPos { get; set; }

          [WPointerTo(nameof(Data), SelfRelative = true)]
          public uint SelfRel { get; set; }

          [WPointerTo(nameof(Data), Base = nameof(StartPos))]
          public uint BaseRel { get; set; }

          public uint Data { get; set; }
        }
        """);
    StringAssert.DoesNotContain("PushTrackedContainerScope", writer);
    StringAssert.DoesNotContain("MarkStartOfMember", writer);
    StringAssert.Contains("bw.WriteUInt32(8u);", writer);
  }

  [Test]
  public void TestExpandedSpanFastPathsAlignPositionEndiannessInheritanceAndReadNew() {
    var generated = GenerateAllSources_(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum ShortMode : ushort { None = 0, Fast = 1 }

        [BinarySchema]
        public abstract partial class BaseAlignedPacket : IBinaryConvertible {
          [RPosition]
          public long StartPos { get; protected set; }

          public byte AlignVal { get; set; }

          [AlignStart(nameof(AlignVal))]
          [Endianness(Endianness.BigEndian)]
          public uint BigField { get; set; }
        }

        [BinarySchema]
        [AlignEnd(4)]
        public partial class DerivedAlignedPacket : BaseAlignedPacket {
          [ElementCount(IntegerType.Byte)]
          [IntegerFormat(IntegerType.Byte)]
          public bool[] Flags { get; set; } = [];

          [ElementCount(IntegerType.Byte)]
          [IntegerFormat(IntegerType.UInt16)]
          public ShortMode[] Modes { get; set; } = [];
        }

        [BinarySchema]
        public partial class ConcreteBasePacket : IBinaryConvertible {
          public ushort A { get; set; }
        }

        [BinarySchema]
        public partial class ConcreteDerivedPacket : ConcreteBasePacket {
          public uint B { get; set; }
        }

        [BinarySchema]
        public partial record ReadNewPacket(
            [property: RPosition] long Offset,
            uint Value) : IBinaryConvertible<ReadNewPacket>;
        """);

    StringAssert.Contains("public bool TryReadFast(ref SchemaSpanReader sr)", generated);
    StringAssert.Contains("public new bool TryReadFast(ref SchemaSpanReader sr)", generated);
    StringAssert.Contains("public new int? FastStaticByteSize => 6;", generated);
    StringAssert.Contains("public new void WriteFast(ref SchemaSpanWriter sw)", generated);
    StringAssert.Contains("sr.TryAlign", generated);
    StringAssert.Contains("sw.Align", generated);
    StringAssert.Contains("sr.StreamPosition", generated);
    StringAssert.Contains("sr.TryReadBools", generated);
    StringAssert.Contains("sw.WriteBools", generated);
    StringAssert.Contains("sr.TryReadPrimitives(this.Modes.AsSpan()", generated);
    StringAssert.Contains("sw.WritePrimitives(this.Modes.AsSpan()", generated);
    StringAssert.Contains("ISchemaSpanReaderSource", generated);
  }

  [Test]
  public void TestJaggedArraysExcludeSpanFastPathAndStructListsUseSpanRef() {
    var jaggedGenerated = GenerateAllSources_(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class JaggedPacket : IBinaryConvertible {
          [ElementCount(IntegerType.Byte)]
          [InnerElementCount(IntegerType.Byte)]
          public byte[][] Rows { get; set; } = [];
        }
        """);
    StringAssert.DoesNotContain("TryReadFast", jaggedGenerated);

    var structSeqs = GenerateAllSources_(
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial struct PaddedItem : IBinaryConvertible {
          public ushort A { get; set; }
          public byte B { get; set; }
        }

        [BinarySchema]
        public partial class StructSeqPacket : IBinaryConvertible {
          [ElementCount(IntegerType.Byte)]
          public List<PaddedItem> Items { get; } = [];

          [ElementCount(IntegerType.Byte)]
          public ReadOnlyMemory<PaddedItem> RoItems { get; set; }
        }
        """);
    StringAssert.Contains("ref var _e = ref this.Items.AsSpan()[i];", structSeqs);
    StringAssert.DoesNotContain("ref var _e = ref this.Items[i];", structSeqs);
    StringAssert.Contains("this.RoItems = _arr_cnt", structSeqs);
  }

  [Test]
  public void TestNestedIneligibleTypesAndBitFieldUInt24Codegen() {
    var generated = GenerateAllSources_(
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BitFieldSchema(IntegerType.UInt24)]
        [Endianness(Endianness.BigEndian)]
        public partial struct Bf24Be : IBinaryConvertible {
          [Bits(24)]
          public partial uint Raw { get; set; }
        }

        [BinarySchema]
        public partial class ChildWithGuidList : IBinaryConvertible {
          [ElementCount(IntegerType.Byte)]
          public List<Guid> Ids { get; } = [];
        }

        [BinarySchema]
        [WEmitDeferredAtEnd("deferred")]
        public partial class DeferredChild : IBinaryConvertible {
          [WPointerTo(nameof(Data), BaseDeferred = "deferred")]
          public uint Ptr { get; private set; }

          [WDeferTo("deferred")]
          [RAtPointer(nameof(Ptr))]
          public uint Data { get; set; }
        }

        [BinarySchema]
        public partial class ParentHoldingGuidListChild : IBinaryConvertible {
          public ChildWithGuidList Nested { get; } = new();
        }

        [BinarySchema]
        public partial class ParentHoldingDeferredChild : IBinaryConvertible {
          public DeferredChild Nested { get; } = new();
        }
        """);

    StringAssert.Contains("((_raw & 0xFFu) << 16)", generated);
    StringAssert.DoesNotContain("class ParentHoldingGuidListChild : ISchemaSpanFast", generated);
    StringAssert.DoesNotContain("class ParentHoldingDeferredChild : ISchemaSpanFast", generated);
  }

  [Test]
  public void TestConstantFixupAccountsForInlineAtPositionSteps() {
    var generated = GenerateAllSources_(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [BasePositionScope]
        public partial class InlineAtPointerStreamSizePacket : IBinaryConvertible {
          [WSizeOfBasePositionScope]
          public uint ScopeSize { get; private set; }

          [WPointerTo(nameof(TargetVal))]
          public uint Ptr { get; private set; }

          [RAtPointer(nameof(Ptr))]
          public uint TargetVal { get; set; }

          [WPointerTo(nameof(Tail))]
          public uint TailPtr { get; private set; }

          public ushort Tail { get; set; }
        }
        """);

    // Inline AtPositionBinarySteps interrupts fixed segment math, so ScopeSize and TailPtr must not emit wrong constant offsets.
    StringAssert.Contains("bw.WriteSizeOfBasePositionScope(IntegerType.UInt32);", generated);
    StringAssert.Contains("bw.WritePointerToMemberRelativeToScope(IntegerType.UInt32, \"Tail\");", generated);
  }

  [Test]
  public void TestMutableReadOnlyRPositionAndNestedRSequenceByteCountSpanEligibility() {
    var generated = GenerateAllSources_(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class MutableWithReadOnlyPos : IBinaryConvertible {
          public ushort Magic { get; set; }

          [RPosition]
          public long AfterMagicPos { get; } = 2;

          public uint Value { get; set; }
        }

        [BinarySchema]
        public partial class ChildByteCountSeq : IBinaryConvertible {
          [WSequenceByteCountOf(nameof(Values))]
          public int ByteLen { get; private set; }

          [RSequenceByteCount(nameof(ByteLen))]
          public int[] Values { get; set; } = [];
        }

        [BinarySchema]
        public partial class ParentWithByteCountChild : IBinaryConvertible {
          public ChildByteCountSeq Nested { get; } = new();
        }
        """);

    StringAssert.Contains("if (sr.StreamPosition != this.AfterMagicPos)", generated);
    StringAssert.Contains("class ParentWithByteCountChild : ISchemaSpanFast", generated);
  }

  [Test]
  public void TestSlice3DisqualifiesConstantFixupAndAllowsReadOnlySpanWithMarkLabel() {
    var generated = GenerateAllSources_(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class WithOriginMemberAndLabel : IBinaryConvertible {
          [schema.binary.attributes.Ignore]
          public long OriginVal => 0x10;

          [WPointerTo(nameof(Tail), PointerOriginMember = nameof(OriginVal))]
          public uint TailPtr { get; private set; }

          [WMarkLabel("lbl")]
          [RAtPointer(nameof(TailPtr), PointerOriginMember = nameof(OriginVal))]
          public uint Tail { get; set; }

          [WPointerToLabelOrNull("lbl", NullValue = -1)]
          public int LabelPtr { get; private set; }
        }
        """);

    // Constant fixup must NOT fold when PointerOriginMember is present!
    StringAssert.Contains("bw.WritePointerToMemberRelativeToScope(IntegerType.UInt32, \"Tail\", pointerOrigin: unchecked((long) (this.OriginVal)));", generated);
    // [WMarkLabel] + [WPointerToLabel] must NOT disqualify read-side Span fast-path? Wait: [RAtPointer] disqualifies Span read, let's check simple read-only type with [WMarkLabel] still gets Span read if write uses WMarkLabel? No, IBinaryConvertible with [WMarkLabel] can still generate ISchemaSpanReadable!
    var readSpanWithLabel = GenerateAllSources_(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ConvertibleWithLabelReadFast : IBinaryConvertible {
          [WPointerToLabel("target")]
          public uint Ptr { get; private set; }

          [WMarkLabel("target")]
          public uint Target { get; set; }
        }
        """);
    StringAssert.Contains("ISchemaSpanFastMutableReadable", readSpanWithLabel);
    Assert.That(readSpanWithLabel, Does.Not.Contain("ISchemaSpanFastWritable"));
  }
}

