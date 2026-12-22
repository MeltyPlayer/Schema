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
          [ChunkCase("HEAD")]
          public int? Header { get; set; }
        }
        """);
    Assert.That(
        missingLoop.Select(d => d.Id),
        Does.Contain(ChunksValidator.CHUNK_CASE_REQUIRES_CHUNKS_RULE.DiagnosticDescriptor.Id));

    var nonContiguous = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Chunks]
        public partial class NonContiguousChunks : IBinaryConvertible {
          [ChunkCase("HEAD")]
          public partial int? Header { get; }

          public uint TrailingHeaderField { get; set; }
        }
        """);
    Assert.That(
        nonContiguous.Select(d => d.Id),
        Does.Contain(ChunksValidator.CHUNKS_NON_CONTIGUOUS_MEMBERS_RULE.DiagnosticDescriptor.Id));

    var duplicateTag = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Chunks]
        public partial class DuplicateChunkTag : IBinaryConvertible {
          [ChunkCase("HEAD")]
          public partial int? A { get; }

          [ChunkCase("HEAD")]
          public partial int? B { get; }
        }
        """);
    Assert.That(
        duplicateTag.Select(d => d.Id),
        Does.Contain(ChunksValidator.CHUNKS_DUPLICATE_TAG_RULE.DiagnosticDescriptor.Id));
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
        [Chunks(IntegerType.Byte, SizeType = IntegerType.UInt16, Align = 2, EndTag = (byte) 0)]
        public partial class ByteChunkDoc : IBinaryConvertible {
          [ChunkCase((byte) 1)]
          public partial byte? Flags { get; }

          [ChunkCase((byte) 2)]
          public partial IReadOnlyList<Entry> Entries { get; }

          [ChunkCase((byte) 3)]
          [NullTerminated]
          public partial string? Label { get; }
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
        [Chunks(Align = 4, EndTag = "END ", EndTagIncludesSize = true)]
        public partial class StringChunkDoc : IBinaryConvertible {
          [ChunkCase("HEAD")]
          public partial Entry? Header { get; }
        }

        [BinarySchema]
        public partial class Entry : IBinaryConvertible { public uint Id { get; set; } }
        """);

    Assert.That(stringChunkLoops.Reader, Does.Contain("SchemaBinaryTagHelper.ReadPackedAsciiTag32(br, 4)"));
    Assert.That(stringChunkLoops.Writer, Does.Contain("WriteStringWithExactCharCount(_chunkEntry.Tag, 4)"));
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

  [Test]
  public void TestOrderedChunksValidationAndInference() {
    var orphanInterface = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class OrphanIChunks : IChunks<string, object>, IBinaryDeserializable {
          public Type ChunkTagType => typeof(string);
          public Type ChunkValueType => typeof(object);
          public IReadOnlyList<ChunkMemberDescriptor> ChunkDescriptors => [];
          public IReadOnlyList<ChunkEntry<string, object>> Chunks => [];
          IReadOnlyList<ChunkEntry<object, object>> IChunks.Chunks => [];
          public void AddChunk(string tag, object value) { }
          void IChunks.AddChunk(object tag, object value) { }
          public void AddChunks(IEnumerable<ChunkEntry<string, object>> chunks) { }
          void IChunks.AddChunks(IEnumerable<ChunkEntry<object, object>> chunks) { }
          public void RemoveChunkAt(int index) { }
          public void MoveChunk(int oldIndex, int newIndex) { }
          public void ClearChunks() { }
        }
        """);
    Assert.That(
        orphanInterface.Select(d => d.Id),
        Does.Contain(ChunksValidator.ICHUNKS_REQUIRES_CHUNKS_ATTRIBUTE_RULE.DiagnosticDescriptor.Id));

    var orderedViolations = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Chunks<byte>(EndTag = (byte) 1, ValueType = typeof(int))]
        public partial class BadOrderedChunks : IBinaryConvertible {
          [ChunkCase((byte) 1)]
          public int NonNullableValue { get; set; }

          [ChunkCase((byte) 2)]
          public List<int> MutableList { get; } = [];

          [ChunkCase((byte) 3)]
          public partial string? Chunks { get; }
        }
        """);
    var orderedIds = orderedViolations.Select(d => d.Id).ToArray();
    Assert.That(orderedIds, Does.Contain(ChunksValidator.CHUNKS_END_TAG_COLLIDES_WITH_CASE_RULE.DiagnosticDescriptor.Id));
    Assert.That(orderedIds, Does.Contain(ChunksValidator.CHUNK_MEMBER_MUST_BE_PARTIAL_READONLY_RULE.DiagnosticDescriptor.Id));
    Assert.That(orderedIds, Does.Contain(ChunksValidator.CHUNK_SINGLETON_MUST_BE_NULLABLE_RULE.DiagnosticDescriptor.Id));
    Assert.That(orderedIds, Does.Contain(ChunksValidator.CHUNK_REPEATABLE_MUST_BE_IREADONLYLIST_RULE.DiagnosticDescriptor.Id));
    Assert.That(orderedIds, Does.Contain(ChunksValidator.CHUNK_NAME_COLLIDES_WITH_CHUNKS_PROPERTY_RULE.DiagnosticDescriptor.Id));
    Assert.That(orderedIds, Does.Contain(ChunksValidator.CHUNK_VALUE_INCOMPATIBLE_WITH_VALUE_BASE_RULE.DiagnosticDescriptor.Id));

    var ifaceMismatch = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        internal interface IHidden { }

        [BinarySchema]
        [Chunks<byte>(ValueType = typeof(IHidden))]
        public partial class BadInterfaceAndVisibility : IChunks<uint, object>, IBinaryConvertible {
          [ChunkCase((byte) 1)]
          public partial int? Scalar { get; }
        }
        """);
    var mismatchIds = ifaceMismatch.Select(d => d.Id).ToArray();
    Assert.That(mismatchIds, Does.Contain(ChunksValidator.CHUNKS_INTERFACE_TAG_MISMATCH_RULE.DiagnosticDescriptor.Id));
    Assert.That(mismatchIds, Does.Contain(ChunksValidator.CHUNKS_INVALID_VALUE_TYPE_RULE.DiagnosticDescriptor.Id));

    // Inferred TValueBase respects visibility bounds and resolves ties to object.
    var visibilityFallback = BinarySchemaTestUtil.ParseFirst(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Chunks]
        public partial class PublicHostWithInternalLeaf : IBinaryConvertible {
          [ChunkCase("INTL")]
          internal partial InternalLeaf? Leaf { get; }
        }

        [BinarySchema]
        internal partial class InternalLeaf : IBinaryConvertible { public int X { get; set; } }
        """);
    Assert.IsEmpty(visibilityFallback.Diagnostics);
    Assert.AreEqual("object", visibilityFallback.Chunks!.ValueBaseQualifiedName);

    var tieFallback = BinarySchemaTestUtil.ParseFirst(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Chunks<byte>]
        public partial class PrimitiveTieHost : IBinaryConvertible {
          [ChunkCase((byte) 1)]
          public partial int? IntVal { get; }

          [ChunkCase((byte) 2)]
          public partial float? FloatVal { get; }
        }
        """);
    Assert.IsEmpty(tieFallback.Diagnostics);
    Assert.AreEqual("object", tieFallback.Chunks!.ValueBaseQualifiedName);
  }

  [Test]
  public void TestChunkDefaultValidationDiagnostics() {
    var multipleDefaults = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Chunks]
        public partial class MultiDefaultHost : IBinaryConvertible {
          [ChunkDefault]
          public partial IReadOnlyList<byte[]> A { get; }

          [ChunkDefault]
          public partial byte[]? B { get; }
        }
        """);
    Assert.That(
        multipleDefaults.Select(d => d.Id),
        Does.Contain(ChunksValidator.CHUNKS_MULTIPLE_DEFAULTS_RULE.DiagnosticDescriptor.Id));

    var combinedAndUnsized = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Chunks(typeof(string), SizeType = IntegerType.Undefined, TagCharCount = 4)]
        public partial class BadDefaultAndEntry : IBinaryConvertible {
          [ChunkCase("HEAD")]
          [ChunkDefault]
          public partial ChunkEntry<string, byte[]>? Combined { get; }

          [ChunkCase("RAW ")]
          public partial byte[]? RawWithoutSize { get; }

          [ChunkDefault]
          public partial IReadOnlyList<ChunkEntry<uint, byte[]>> WrongEntryTag { get; }
        }
        """);
    var ids = combinedAndUnsized.Select(d => d.Id).ToArray();
    Assert.That(ids, Does.Contain(ChunksValidator.CHUNK_CANNOT_COMBINE_CASE_AND_DEFAULT_RULE.DiagnosticDescriptor.Id));
    Assert.That(ids, Does.Contain(ChunksValidator.CHUNK_DEFAULT_REQUIRES_SIZE_TYPE_RULE.DiagnosticDescriptor.Id));
    Assert.That(ids, Does.Contain(ChunksValidator.CHUNK_BYTE_ARRAY_REQUIRES_SIZE_TYPE_RULE.DiagnosticDescriptor.Id));
    Assert.That(ids, Does.Contain(ChunksValidator.CHUNK_ENTRY_ONLY_VALID_ON_DEFAULT_RULE.DiagnosticDescriptor.Id));

    var reverseInvalid = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [Chunks(IntegerType.UInt32, SizeType = IntegerType.UInt32, ReverseBytes = true)]
        public partial class BadReverseChunks : IBinaryConvertible {
          [ChunkCase(1u)]
          public Pair? Head { get; set; }
        }

        [BinarySchema]
        public partial class Pair : IBinaryConvertible { public int A { get; set; } }
        """);
    Assert.That(
        reverseInvalid.Select(d => d.Id),
        Does.Contain(ChunksValidator.CHUNKS_REVERSE_BYTES_REQUIRES_FIXED_STRING_TAG_RULE.DiagnosticDescriptor.Id));
  }
}

