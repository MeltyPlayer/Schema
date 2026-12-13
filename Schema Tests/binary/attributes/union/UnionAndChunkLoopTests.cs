using System.Linq;

using NUnit.Framework;

using schema.binary.validators;

namespace schema.binary.attributes;

internal class UnionAndChunkLoopTests {
  [Test]
  public void TestSwitchOnElementsDiagnostics() {
    var combinedWithSwitchOn = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadInlineCombined : IBinaryDeserializable {
          public byte Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchOnElements(IntegerType.Byte)]
          [SwitchCase((byte) 1, typeof(int))]
          [RUntilEof]
          public List<object> Items { get; } = [];
        }
        """);
    Assert.That(
        combinedWithSwitchOn.Select(d => d.Id),
        Does.Contain(UnionValidator.INLINE_SWITCH_CANNOT_COMBINE_WITH_SWITCH_ON_RULE.DiagnosticDescriptor.Id));

    var nonSequenceInline = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadNonSeqInline : IBinaryDeserializable {
          [SwitchOnElements(IntegerType.Byte)]
          [SwitchCase((byte) 1, typeof(int))]
          public int Value { get; set; }
        }
        """);
    Assert.That(
        nonSequenceInline.Select(d => d.Id),
        Does.Contain(UnionValidator.INLINE_SWITCH_REQUIRES_SEQUENCE_RULE.DiagnosticDescriptor.Id));
  }

  [Test]
  public void TestChunkLoopDiagnostics() {
    var missingLoop = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class MissingChunkLoop : IBinaryDeserializable {
          [Chunk("HEAD")]
          public int? Header { get; set; }
        }
        """);
    Assert.That(
        missingLoop.Select(d => d.Id),
        Does.Contain(ChunkLoopValidator.CHUNK_REQUIRES_CHUNK_LOOP_RULE.DiagnosticDescriptor.Id));

    var nonContiguous = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [ChunkLoop]
        public partial class NonContiguousChunks : IBinaryConvertible {
          [Chunk("HEAD")]
          public int? Header { get; set; }

          public uint TrailingHeaderField { get; set; }
        }
        """);
    Assert.That(
        nonContiguous.Select(d => d.Id),
        Does.Contain(ChunkLoopValidator.CHUNK_LOOP_NON_CONTIGUOUS_MEMBERS_RULE.DiagnosticDescriptor.Id));

    var duplicateTag = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [ChunkLoop]
        public partial class DuplicateChunkTag : IBinaryConvertible {
          [Chunk("HEAD")]
          public int? A { get; set; }

          [Chunk("HEAD")]
          public int? B { get; set; }
        }
        """);
    Assert.That(
        duplicateTag.Select(d => d.Id),
        Does.Contain(ChunkLoopValidator.CHUNK_LOOP_DUPLICATE_TAG_RULE.DiagnosticDescriptor.Id));
  }

  [Test]
  public void TestRuntimeWidthAndIfNotEofDiagnostics() {
    var nonNullableEof = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadEofMember : IBinaryDeserializable {
          [RIfNotEof]
          public int Value { get; set; }
        }
        """);
    Assert.That(
        nonNullableEof.Select(d => d.Id),
        Does.Contain(IfNeedsNullableValidator.IF_NEEDS_NULLABLE_TYPE.DiagnosticDescriptor.Id));

    var badIntWidth = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadIntWidth : IBinaryDeserializable {
          public byte NotAnIntegerType { get; set; }

          [IntegerFormat(nameof(NotAnIntegerType))]
          public uint Value { get; set; }
        }
        """);
    Assert.That(
        badIntWidth.Select(d => d.Id),
        Does.Contain(RequiredIntegerFormatAttributeValidator.INVALID_DYNAMIC_WIDTH_MEMBER_RULE.DiagnosticDescriptor.Id));

    var badSeqWidth = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadSeqWidth : IBinaryDeserializable {
          public byte NotAnIntegerType { get; set; }

          [ElementCount(nameof(NotAnIntegerType))]
          public byte[] Bytes { get; set; } = [];
        }
        """);
    Assert.That(
        badSeqWidth.Select(d => d.Id),
        Does.Contain(RequiredSequenceAttributeValidator.INVALID_DYNAMIC_SEQUENCE_WIDTH_RULE.DiagnosticDescriptor.Id));
  }

  [Test]
  public void TestSwitchOnElementsAndChunkLoopCodegen() {
    var enumAndSized = BinarySchemaTestUtil.GenerateAll(
        """
        using System;
        using System.Collections.Generic;
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum PayloadKind : byte { NONE = 0, INT32 = 1, VEC3 = 2, PAIR = 3 }

        [BinarySchema]
        public partial class InlineStreams : IBinaryConvertible {
          [SwitchOnElements(typeof(PayloadKind), EndTag = PayloadKind.NONE)]
          [SwitchCase(PayloadKind.INT32, typeof(int))]
          [SwitchCase(PayloadKind.VEC3, typeof(Vector3))]
          [SwitchCase(PayloadKind.PAIR, typeof(Pair))]
          public List<object> TaggedList { get; } = [];

          [SwitchOnElements(IntegerType.Byte)]
          [SwitchCase((byte) 1, typeof(int))]
          [SwitchCase((byte) 2, typeof(Pair))]
          [ElementCount(IntegerType.Byte)]
          public object[] FixedArray { get; set; } = [];

          [SwitchOnElements(IntegerType.Byte)]
          [SwitchCase((byte) 1, typeof(int))]
          [ElementCount(2)]
          public Memory<object> MemoryItems { get; set; }

          [SwitchOnElements(
              typeof(string),
              TagCharCount = 4,
              SizeType = IntegerType.UInt32,
              EndTag = "IEND",
              EndTagIncludesSize = true)]
          [SwitchCase("PAIR", typeof(Pair))]
          [SwitchCase("NUM ", typeof(int))]
          [SwitchDefault(null)]
          public List<object> SizedChunks { get; set; } = [];
        }

        [BinarySchema]
        public partial class Pair : IBinaryConvertible { public short A { get; set; } }
        """);

    Assert.That(enumAndSized.Reader, Does.Contain("switch (_tag)"));
    Assert.That(enumAndSized.Reader, Does.Contain("BeginScopedRead"));
    Assert.That(enumAndSized.Reader, Does.Contain("_endScopedEnd"));
    Assert.That(enumAndSized.Writer, Does.Contain("ResolvePatch"));
    Assert.That(enumAndSized.Writer, Does.Contain("WriteStringWithExactCharCount(\"IEND\", 4)"));

    var chunkLoops = BinarySchemaTestUtil.GenerateAll(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [ChunkLoop(IntegerType.Byte, SizeType = IntegerType.UInt16, PaddingAlign = 2, EndTag = (byte) 0)]
        public partial class ByteChunkDoc : IBinaryConvertible {
          [Chunk((byte) 1)]
          public byte? Flags { get; set; }

          [Chunk((byte) 2)]
          public List<Entry> Entries { get; } = [];

          [Chunk((byte) 3)]
          [NullTerminated]
          public string? Label { get; set; }
        }

        [BinarySchema]
        public partial class Entry : IBinaryConvertible { public uint Id { get; set; } }
        """);

    Assert.That(chunkLoops.Reader, Does.Contain("var _chunkTag = br.ReadByte();"));
    Assert.That(chunkLoops.Reader, Does.Contain("Align(2)"));
    Assert.That(chunkLoops.Writer, Does.Contain("ReservePatch(IntegerType.UInt16)"));
    Assert.That(chunkLoops.Writer, Does.Contain("bw.WriteByte((byte) 0)"));

    var stringChunkLoops = BinarySchemaTestUtil.GenerateAll(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [ChunkLoop(PaddingAlign = 4, EndTag = "END ", EndTagIncludesSize = true)]
        public partial class StringChunkDoc : IBinaryConvertible {
          [Chunk("HEAD")]
          public Entry? Header { get; set; }
        }

        [BinarySchema]
        public partial class Entry : IBinaryConvertible { public uint Id { get; set; } }
        """);

    Assert.That(stringChunkLoops.Reader, Does.Contain("br.ReadString(4)"));
    Assert.That(stringChunkLoops.Writer, Does.Contain("WriteStringWithExactCharCount(\"HEAD\", 4)"));
  }

  [Test]
  public void TestSwitchOnElementsEnumExhaustiveness() {
    var missingEnumMember = BinarySchemaTestUtil.ParseFirst(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum ItemKind : byte { NONE = 0, A = 1, B = 2 }

        [BinarySchema]
        public partial class IncompleteInlineEnum : IBinaryConvertible {
          [SwitchOnElements(typeof(ItemKind), EndTag = ItemKind.NONE)]
          [SwitchCase(ItemKind.A, typeof(int))]
          public List<object> Items { get; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        missingEnumMember.Diagnostics,
        UnionValidator.UNION_MISSING_CASE_RULE.DiagnosticDescriptor);
    Assert.That(missingEnumMember.Diagnostics[0].GetMessage(), Does.Contain("B"));

    var coveredByCasesAndEndTag = BinarySchemaTestUtil.ParseFirst(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum ItemKind : byte { NONE = 0, A = 1, B = 2 }

        [BinarySchema]
        public partial class CompleteInlineEnum : IBinaryConvertible {
          [SwitchOnElements(typeof(ItemKind), EndTag = ItemKind.NONE)]
          [SwitchCase(ItemKind.A, typeof(int))]
          [SwitchCase(ItemKind.B, typeof(short))]
          public List<object> Items { get; } = [];
        }
        """);
    Assert.IsEmpty(coveredByCasesAndEndTag.Diagnostics);
  }
}

