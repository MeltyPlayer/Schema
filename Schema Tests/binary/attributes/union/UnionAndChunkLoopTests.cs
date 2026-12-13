using System.Linq;

using NUnit.Framework;

using schema.binary.validators;

namespace schema.binary.attributes;

internal class UnionAndChunkLoopTests {
  [Test]
  public void TestInlineSwitchTagDiagnostics() {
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
          [InlineSwitchTag(IntegerType.Byte)]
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
          [InlineSwitchTag(IntegerType.Byte)]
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
}

