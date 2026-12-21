using System.Linq;

using NUnit.Framework;

using schema.binary.codegen;
using schema.binary.validators;

namespace schema.binary.attributes;

internal sealed class RNextOffsetAttributeTests {
  [Test]
  public void TestStandaloneCodegenAndDisqualifications() {
    var containers = BinarySchemaTestUtil.ParseAll(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ChainNode : IBinaryDeserializable {
          public uint NextOffset { get; set; }
          public ushort Value { get; set; }
        }

        [BinarySchema]
        public sealed partial class ChainRoot : IBinaryDeserializable {
          [RNextOffset(nameof(ChainNode.NextOffset))]
          public List<ChainNode> Nodes { get; } = [];

          [ElementCount(2u)]
          [RNextOffset(nameof(ChainNode.NextOffset))]
          public ChainNode[] BoundedNodes { get; set; } = [];
        }
        """);
    Assert.That(containers.SelectMany(c => c.Diagnostics), Is.Empty);

    var container = containers.Single(c => c.Type.Name == "ChainRoot");

    var boundedMember = container.Members
        .OfType<ISchemaValueMember>()
        .Single(m => m.Name == "BoundedNodes");
    Assert.That(SizeUtil.TryGetSizeOfType(boundedMember.MemberType, out _), Is.False);

    var readerCode = new BinarySchemaReaderGenerator().Generate(container);
    Assert.That(readerCode, Contains.Substring("_visitedPositions"));
    Assert.That(readerCode, Contains.Substring("_afterNode0Pos"));
    Assert.That(readerCode, Contains.Substring("InvalidDataException"));
    Assert.That(readerCode, Contains.Substring("var _nextPtr = e.NextOffset;"));
    Assert.That(readerCode, Contains.Substring("temp.ToArray()"));

    var fullFile = new BinarySchemaFileGenerator().Generate(container);
    Assert.That(fullFile, Contains.Substring("next-offset"));
    Assert.That(fullFile, Does.Not.Contain("Read(ReadOnlySpan"));
  }

  [Test]
  public void TestAllNextOffsetValidationDiagnostics() {
    var notSequence = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Node : IBinaryDeserializable {
          public uint Next { get; set; }
        }

        [BinarySchema]
        public sealed partial class BadNotSeq : IBinaryDeserializable {
          [RNextOffset(nameof(Node.Next))]
          public int NotSeq { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        notSequence,
        NextOffsetValidator.NEXT_OFFSET_REQUIRES_SEQUENCE_RULE.DiagnosticDescriptor);

    var fixedLengthArray = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Node : IBinaryDeserializable {
          public uint Next { get; set; }
        }

        [BinarySchema]
        public sealed partial class BadFixed : IBinaryDeserializable {
          [RNextOffset(nameof(Node.Next))]
          public Node[] Nodes { get; } = new Node[2];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        fixedLengthArray,
        NextOffsetValidator.NEXT_OFFSET_UNSUPPORTED_SEQUENCE_RULE.DiagnosticDescriptor);

    var onConvertible = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Node : IBinaryConvertible {
          public uint Next { get; set; }
        }

        [BinarySchema]
        public sealed partial class BadConvertible : IBinaryConvertible {
          [RNextOffset(nameof(Node.Next))]
          public List<Node> Nodes { get; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        onConvertible,
        NextOffsetValidator.NEXT_OFFSET_NOT_ALLOWED_ON_CONVERTIBLE_RULE.DiagnosticDescriptor);

    var incompatibleUntilEof = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Node : IBinaryDeserializable {
          public uint Next { get; set; }
        }

        [BinarySchema]
        public sealed partial class BadCombo : IBinaryDeserializable {
          [RUntilEof]
          [RNextOffset(nameof(Node.Next))]
          public List<Node> Nodes { get; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        incompatibleUntilEof,
        NextOffsetValidator.NEXT_OFFSET_INCOMPATIBLE_ATTRIBUTES_RULE.DiagnosticDescriptor);

    var incompatibleSoa = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Node : IBinaryDeserializable {
          public uint Next { get; set; }
          public uint Value { get; set; }
        }

        [BinarySchema]
        public sealed partial class BadSoaCombo : IBinaryDeserializable {
          [StructOfArrays]
          [RNextOffset(nameof(Node.Next))]
          public List<Node> Nodes { get; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        incompatibleSoa,
        StructOfArraysValidator.SOA_INCOMPATIBLE_SEQUENCE_MODIFIER_RULE.DiagnosticDescriptor,
        NextOffsetValidator.NEXT_OFFSET_INCOMPATIBLE_ATTRIBUTES_RULE.DiagnosticDescriptor);

    var primitiveElement = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadElem : IBinaryDeserializable {
          [RNextOffset("Next")]
          public List<uint> Values { get; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        primitiveElement,
        NextOffsetValidator.NEXT_OFFSET_INVALID_ELEMENT_TYPE_RULE.DiagnosticDescriptor);

    var missingMember = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Node : IBinaryDeserializable {
          public uint Next { get; set; }
        }

        [BinarySchema]
        public sealed partial class BadMember : IBinaryDeserializable {
          [RNextOffset("DoesNotExist")]
          public List<Node> Nodes { get; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        missingMember,
        NextOffsetValidator.NEXT_OFFSET_MEMBER_NOT_FOUND_RULE.DiagnosticDescriptor);

    var inaccessibleMember = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Node : IBinaryDeserializable {
          private uint next_;
        }

        [BinarySchema]
        public sealed partial class BadPrivate : IBinaryDeserializable {
          [RNextOffset("next_")]
          public List<Node> Nodes { get; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        inaccessibleMember,
        NextOffsetValidator.NEXT_OFFSET_MEMBER_INACCESSIBLE_RULE.DiagnosticDescriptor);

    var nullableIntMember = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Node : IBinaryDeserializable {
          [Ignore]
          public uint? Next { get; set; }
        }

        [BinarySchema]
        public sealed partial class BadNullableInt : IBinaryDeserializable {
          [RNextOffset(nameof(Node.Next))]
          public List<Node> Nodes { get; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        nullableIntMember,
        NextOffsetValidator.NEXT_OFFSET_MEMBER_MUST_BE_INTEGER_RULE.DiagnosticDescriptor);

    var combinedBaseModes = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Node : IBinaryDeserializable {
          public uint Next { get; set; }
        }

        [BinarySchema]
        public sealed partial class BadBaseModes : IBinaryDeserializable {
          public uint BaseOffset { get; set; }

          [RNextOffset(nameof(Node.Next), Base = nameof(BaseOffset), SelfRelative = true)]
          public List<Node> Nodes { get; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        combinedBaseModes,
        NextOffsetValidator.NEXT_OFFSET_CANNOT_COMBINE_BASE_MODES_RULE.DiagnosticDescriptor);

    var invalidBaseMember = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Node : IBinaryDeserializable {
          public uint Next { get; set; }
        }

        [BinarySchema]
        public sealed partial class BadBaseMember : IBinaryDeserializable {
          public float NotInt { get; set; }

          [RNextOffset(nameof(Node.Next), Base = nameof(NotInt))]
          public List<Node> Nodes { get; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        invalidBaseMember,
        NextOffsetValidator.NEXT_OFFSET_INVALID_BASE_MEMBER_RULE.DiagnosticDescriptor);

    var parentBaseInReadNew = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ParentHost : IBinaryDeserializable {
          public uint DataBase { get; set; }
          public ReadNewChild Child { get; } = new();
        }

        [BinarySchema]
        public sealed partial class Node : IBinaryDeserializable {
          public uint Next { get; set; }
        }

        [BinarySchema]
        public sealed partial class ReadNewChild : IBinaryDeserializable, IChildOf<ParentHost> {
          [RNextOffset(nameof(Node.Next), Base = nameof(Parent.DataBase))]
          public Node[] Nodes { get; init; } = [];

          [Ignore]
          public ParentHost Parent { get; set; } = null!;
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        parentBaseInReadNew,
        NextOffsetValidator.NEXT_OFFSET_CANNOT_USE_PARENT_BASE_IN_READ_NEW_RULE.DiagnosticDescriptor);

    var zeroBytesPerUnit = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Node : IBinaryDeserializable {
          public uint Next { get; set; }
        }

        [BinarySchema]
        public sealed partial class BadScale : IBinaryDeserializable {
          [RNextOffset(nameof(Node.Next), BytesPerUnit = 0)]
          public List<Node> Nodes { get; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        zeroBytesPerUnit,
        ScalingAndByteLengthValidator.BYTES_PER_UNIT_MUST_BE_POSITIVE_RULE.DiagnosticDescriptor);
  }
}
