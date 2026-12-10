using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class SectionAttributeTests {
  [Test]
  public void TestExplicitEmitSectionOrderCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitSectionAtEnd("Data")]
        [WEmitSectionAtEnd("Strings")]
        public sealed partial class SectionedHeader : IBinaryConvertible {
          [WPointerTo(nameof(Label))]
          public uint LabelPtr { get; private set; }

          [WPointerTo(nameof(Payload))]
          public uint PayloadPtr { get; private set; }

          [RAtPosition(nameof(LabelPtr))]
          [NullTerminatedString]
          [WAddToSection("Strings")]
          public string Label { get; set; } = "";

          [RAtPosition(nameof(PayloadPtr))]
          [WAddToSection("Data")]
          public uint Payload { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x8<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - LabelPtr: 0x0<br/>
        ///     - PayloadPtr: 0x4<br/>
        /// </remarks>
        public partial class SectionedHeader {
          public const int SCHEMA_SIZE = 0x8;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SectionedHeader {
          public void Read(IBinaryReader br) {
            this.LabelPtr = br.ReadUInt32();
            this.PayloadPtr = br.ReadUInt32();
            {
              var tempLocation = br.Position;
              br.Position = this.LabelPtr;
              this.Label = br.ReadStringNT();
              br.Position = tempLocation;
            }
            {
              var tempLocation = br.Position;
              br.Position = this.PayloadPtr;
              this.Payload = br.ReadUInt32();
              br.Position = tempLocation;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SectionedHeader {
          public void Write(IBinaryWriter bw) {
            bw.PushSectionScope("Data");
            bw.PushSectionScope("Strings");
            bw.WriteUInt32Delayed(bw.GetPointerToMemberRelativeToScope("Label").ContinueWith(task => (uint) task.Result));
            bw.WriteUInt32Delayed(bw.GetPointerToMemberRelativeToScope("Payload").ContinueWith(task => (uint) task.Result));
            bw.AddToSection("Strings", _bw => {
              _bw.MarkStartOfMember("Label");
              _bw.WriteStringNT(this.Label);
              _bw.MarkEndOfMember();
            });
            bw.AddToSection("Data", _bw => {
              _bw.MarkStartOfMember("Payload");
              _bw.WriteUInt32(this.Payload);
              _bw.MarkEndOfMember();
            });
            bw.PopAndEmitSectionScope("Data");
            bw.PopAndEmitSectionScope("Strings");
          }
        }

        """);
  }

  [Test]
  public void TestNullableSectionMemberSkipsQueueingWhenNull() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitSectionAtEnd("Strings")]
        public sealed partial class OptionalSectionContainer : IBinaryConvertible {
          [WPointerToOrNull(nameof(Name), 0)]
          public uint NamePtr { get; private set; }

          [RAtPositionOrNull(nameof(NamePtr), 0)]
          [NullTerminatedString]
          [WAddToSection("Strings")]
          public string? Name { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - NamePtr: 0x0<br/>
        /// </remarks>
        public partial class OptionalSectionContainer {
          public const int SCHEMA_SIZE = 0x4;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class OptionalSectionContainer {
          public void Read(IBinaryReader br) {
            this.NamePtr = br.ReadUInt32();
            if (this.NamePtr != 0) {
              var tempLocation = br.Position;
              br.Position = this.NamePtr;
              this.Name = br.ReadStringNT();
              br.Position = tempLocation;
            }
            else {
              this.Name = null;
            }
          }
        }

        """,
        """
        using System;
        using System.Threading.Tasks;
        using schema.binary;

        namespace foo.bar;

        public partial class OptionalSectionContainer {
          public void Write(IBinaryWriter bw) {
            bw.PushSectionScope("Strings");
            bw.WriteUInt32Delayed((this.Name == null ? Task.FromResult(0L) : bw.GetPointerToMemberRelativeToScope("Name")).ContinueWith(task => (uint) task.Result));
            if (this.Name != null) {
              bw.AddToSection("Strings", _bw => {
                _bw.MarkStartOfMember("Name");
                _bw.WriteStringNT(this.Name);
                _bw.MarkEndOfMember();
              });
            }
            bw.PopAndEmitSectionScope("Strings");
          }
        }

        """);
  }

  [Test]
  public void TestValidatorDiagnostics() {
    var unusedEmitSection = BinarySchemaTestUtil.ParseFirst(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitSectionAtEnd("Missing")]
        public sealed partial class UnusedEmit : IBinaryConvertible {
          public int Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        unusedEmitSection.Diagnostics,
        SectionValidator.EMIT_SECTION_NOT_USED_RULE.DiagnosticDescriptor);

    var duplicateEmit = BinarySchemaTestUtil.ParseFirst(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitSectionAtEnd("Strings")]
        [WEmitSectionAtEnd("Strings")]
        public sealed partial class DupEmit : IBinaryConvertible {
          [WAddToSection("Strings")]
          [NullTerminatedString]
          public string Name { get; set; } = "";
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        duplicateEmit.Diagnostics,
        SectionValidator.DUPLICATE_EMIT_SECTION_RULE.DiagnosticDescriptor);

    var invalidMemberSection = BinarySchemaTestUtil.ParseFirst(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class InvalidMember : IBinaryConvertible {
          [WAddToSection("")]
          public int Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        invalidMemberSection.Diagnostics,
        SectionValidator.SECTION_NAME_MUST_NOT_BE_EMPTY_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestCrossContainerGraphValidation() {
    // Valid: Child in array + UnionCase + constructed generic wrapper -> Root emits "Strings"
    var validCrossContainer = BinarySchemaTestUtil.ParseAll(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitSectionAtEnd("Strings")]
        public sealed partial class Archive : IBinaryConvertible {
          [SequenceLengthSource(SchemaIntegerType.UINT32)]
          public Entry[] Entries { get; set; } = [];

          public GenericBox<UnionChild> Boxed { get; set; } = new();
        }

        [BinarySchema]
        public sealed partial class Entry : IBinaryConvertible {
          [WPointerTo(nameof(Name))]
          public uint NamePtr { get; private set; }

          [RAtPosition(nameof(NamePtr))]
          [NullTerminatedString]
          [WAddToSection("Strings")]
          public string Name { get; set; } = "";
        }

        [BinarySchema]
        public partial class GenericBox<T> : IBinaryConvertible
            where T : IBinaryConvertible {
          public T Value { get; set; } = default!;
        }

        public interface IUnionChild : IBinaryConvertible;

        [BinarySchema]
        public sealed partial class UnionChild : IUnionChild {
          [NullTerminatedString]
          [WAddToSection("Strings")]
          public string Tag { get; set; } = "";
        }
        """);
    foreach (var container in validCrossContainer) {
      Assert.IsEmpty(container.Diagnostics);
    }

    // Standalone type (0 parents) missing WEmitSectionAtEnd reports on itself
    var standalone = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Orphan : IBinaryConvertible {
          [NullTerminatedString]
          [WAddToSection("Strings")]
          public string Name { get; set; } = "";
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        standalone.Diagnostics,
        SectionValidator.MISSING_EMIT_SECTION_RULE.DiagnosticDescriptor);

    // Multi-parent: GoodParent emits "Strings", BadParent omits it -> error attached to BadParent (not Child)
    var multiParent = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Child : IBinaryConvertible {
          [NullTerminatedString]
          [WAddToSection("Strings")]
          public string Name { get; set; } = "";
        }

        [BinarySchema]
        [WEmitSectionAtEnd("Strings")]
        public sealed partial class GoodParent : IBinaryConvertible {
          public Child Item { get; set; } = new();
        }

        [BinarySchema]
        public sealed partial class BadParent : IBinaryConvertible {
          public Child Item { get; set; } = new();
        }
        """);
    var byName = new System.Collections.Generic.Dictionary<string, IBinarySchemaContainer>();
    foreach (var c in multiParent) {
      byName[c.Type.Name] = c;
    }
    Assert.IsEmpty(byName["Child"].Diagnostics);
    Assert.IsEmpty(byName["GoodParent"].Diagnostics);
    BinarySchemaTestUtil.AssertDiagnostics(
        byName["BadParent"].Diagnostics,
        SectionValidator.MISSING_EMIT_SECTION_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestLocalSpaceAndManualSerializableAndShadowingValidation() {
    // [LocalPositions] on Child blocks escaping to Parent: Parent gets unused, Child gets missing
    var attrLocalBoundary = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitSectionAtEnd("Strings")]
        public sealed partial class Parent : IBinaryConvertible {
          public LocalChild Child { get; set; } = new();
        }

        [BinarySchema]
        [LocalPositions]
        public sealed partial class LocalChild : IBinaryConvertible {
          [NullTerminatedString]
          [WAddToSection("Strings")]
          public string Name { get; set; } = "";
        }
        """);
    var attrMap = new System.Collections.Generic.Dictionary<string, IBinarySchemaContainer>();
    foreach (var c in attrLocalBoundary) {
      attrMap[c.Type.Name] = c;
    }
    BinarySchemaTestUtil.AssertDiagnostics(
        attrMap["Parent"].Diagnostics,
        SectionValidator.EMIT_SECTION_NOT_USED_RULE.DiagnosticDescriptor);
    BinarySchemaTestUtil.AssertDiagnostics(
        attrMap["LocalChild"].Diagnostics,
        SectionValidator.MISSING_EMIT_SECTION_RULE.DiagnosticDescriptor);

    // Manual IBinarySerializable with PushLocalSpace() acts as leaf boundary too!
    var manualLocalBoundary = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitSectionAtEnd("Strings")]
        public sealed partial class Root : IBinarySerializable {
          public ManualLocalWrapper Wrapper { get; set; } = new();
        }

        public sealed class ManualLocalWrapper : IBinarySerializable {
          public SectionChild Child { get; set; } = new();

          public void Write(IBinaryWriter bw) {
            bw.PushLocalSpace();
            this.Child.Write(bw);
            bw.PopLocalSpace();
          }
        }

        [BinarySchema]
        public sealed partial class SectionChild : IBinaryConvertible {
          [NullTerminatedString]
          [WAddToSection("Strings")]
          public string Name { get; set; } = "";
        }
        """);
    var manualMap = new System.Collections.Generic.Dictionary<string, IBinarySchemaContainer>();
    foreach (var c in manualLocalBoundary) {
      manualMap[c.Type.Name] = c;
    }
    // Root has EMIT_SECTION_NOT_USED_RULE + orphan diagnostic attached to first container (Root) for ManualLocalWrapper
    BinarySchemaTestUtil.AssertDiagnostics(
        manualMap["Root"].Diagnostics,
        SectionValidator.EMIT_SECTION_NOT_USED_RULE.DiagnosticDescriptor,
        SectionValidator.MISSING_EMIT_SECTION_RULE.DiagnosticDescriptor);
    Assert.IsEmpty(manualMap["SectionChild"].Diagnostics);

    // Downward tracking through manual IBinarySerializable without PushLocalSpace works cleanly
    var manualPassthrough = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitSectionAtEnd("Strings")]
        public sealed partial class Root : IBinarySerializable {
          public ManualWrapper Wrapper { get; set; } = new();
        }

        public sealed class ManualWrapper : IBinarySerializable {
          public SectionChild Child { get; set; } = new();
          public void Write(IBinaryWriter bw) => this.Child.Write(bw);
        }

        [BinarySchema]
        public sealed partial class SectionChild : IBinaryConvertible {
          [NullTerminatedString]
          [WAddToSection("Strings")]
          public string Name { get; set; } = "";
        }
        """);
    foreach (var c in manualPassthrough) {
      Assert.IsEmpty(c.Diagnostics);
    }

    // Shadowing: Middle emits "Strings" for Child, so Parent's WEmitSectionAtEnd("Strings") is unused
    var shadowed = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitSectionAtEnd("Strings")]
        public sealed partial class Parent : IBinaryConvertible {
          public Middle Mid { get; set; } = new();
        }

        [BinarySchema]
        [WEmitSectionAtEnd("Strings")]
        public sealed partial class Middle : IBinaryConvertible {
          public Child Leaf { get; set; } = new();
        }

        [BinarySchema]
        public sealed partial class Child : IBinaryConvertible {
          [NullTerminatedString]
          [WAddToSection("Strings")]
          public string Name { get; set; } = "";
        }
        """);
    var shadowMap = new System.Collections.Generic.Dictionary<string, IBinarySchemaContainer>();
    foreach (var c in shadowed) {
      shadowMap[c.Type.Name] = c;
    }
    BinarySchemaTestUtil.AssertDiagnostics(
        shadowMap["Parent"].Diagnostics,
        SectionValidator.EMIT_SECTION_NOT_USED_RULE.DiagnosticDescriptor);
    Assert.IsEmpty(shadowMap["Middle"].Diagnostics);
    Assert.IsEmpty(shadowMap["Child"].Diagnostics);

    // Non-emitting cycle triggers MISSING_EMIT_SECTION_RULE cleanly
    var cycle = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class NodeA : IBinaryConvertible {
          public NodeB? Next { get; set; }
        }

        [BinarySchema]
        public sealed partial class NodeB : IBinaryConvertible {
          public NodeA? Back { get; set; }

          [NullTerminatedString]
          [WAddToSection("Strings")]
          public string Tag { get; set; } = "";
        }
        """);
    Assert.IsTrue(
        System.Linq.Enumerable.Any(
            cycle,
            c => System.Linq.Enumerable.Any(
                c.Diagnostics,
                d => d.Descriptor.Equals(
                    SectionValidator.MISSING_EMIT_SECTION_RULE.DiagnosticDescriptor))));
  }
}

