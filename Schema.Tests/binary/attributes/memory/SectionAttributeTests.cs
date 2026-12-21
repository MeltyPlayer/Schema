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
        [WEmitDeferredAtEnd("Data")]
        [WEmitDeferredAtEnd("Strings")]
        public sealed partial class SectionedHeader : IBinaryConvertible {
          [WPointerTo(nameof(Label))]
          public uint LabelPtr { get; private set; }

          [WPointerTo(nameof(Payload))]
          public uint PayloadPtr { get; private set; }

          [RAtPointer(nameof(LabelPtr))]
          [NullTerminated]
          [WDeferTo("Strings")]
          public string Label { get; set; } = "";

          [RAtPointer(nameof(PayloadPtr))]
          [WDeferTo("Data")]
          public uint Payload { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x8 / 8 bytes)<br/>
        ///   Emits queues: &quot;Data&quot;, &quot;Strings&quot;<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: LabelPtr (4 B, U32, pointer -&gt; Label)<br/>
        ///     - 0x04: PayloadPtr (4 B, U32, pointer -&gt; Payload)<br/>
        ///<br/>
        ///   Out-of-line:<br/>
        ///     - Label: @LabelPtr (variable, ASCII, null-terminated, deferred -&gt; &quot;Strings&quot;)<br/>
        ///     - Payload: @PayloadPtr (4 B, U32, deferred -&gt; &quot;Data&quot;)<br/>
        /// </remarks>
        public partial class SectionedHeader;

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
              this.Label = br.ReadNullTerminatedString();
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
            bw.PushTrackedContainerScope();
            try {
              bw.PushDeferredScope("Data");
              bw.PushDeferredScope("Strings");
              bw.MarkStartOfMember("LabelPtr");
              bw.WritePointerToMemberRelativeToScope(IntegerType.UInt32, "Label");
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("PayloadPtr");
              bw.WritePointerToMemberRelativeToScope(IntegerType.UInt32, "Payload");
              bw.MarkEndOfMember();
              bw.DeferTo("Strings", this, static (_bw, _self) => {
                _bw.MarkStartOfMember("Label");
                _bw.WriteNullTerminatedString(_self.Label);
                _bw.MarkEndOfMember();
              });
              bw.DeferTo("Data", this, static (_bw, _self) => {
                _bw.MarkStartOfMember("Payload");
                _bw.WriteUInt32(_self.Payload);
                _bw.MarkEndOfMember();
              });
              bw.PopAndEmitDeferredScope("Data");
              bw.PopAndEmitDeferredScope("Strings");
            }
            finally {
              bw.PopContainerScope();
            }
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
        [WEmitDeferredAtEnd("Strings")]
        public sealed partial class OptionalSectionContainer : IBinaryConvertible {
          [WPointerToOrNull(nameof(Name), 0)]
          public uint NamePtr { get; private set; }

          [RAtPointerOrNull(nameof(NamePtr), 0)]
          [NullTerminated]
          [WDeferTo("Strings")]
          public string? Name { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///   Emits queues: &quot;Strings&quot;<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: NamePtr (4 B, U32, pointer -&gt; Name)<br/>
        ///<br/>
        ///   Out-of-line:<br/>
        ///     - Name: @NamePtr (variable, ASCII, null-terminated, deferred -&gt; &quot;Strings&quot;)<br/>
        /// </remarks>
        public partial class OptionalSectionContainer;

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
              this.Name = br.ReadNullTerminatedString();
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
        using schema.binary;

        namespace foo.bar;

        public partial class OptionalSectionContainer {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.PushDeferredScope("Strings");
              bw.MarkStartOfMember("NamePtr");
              if (this.Name == null) {
                bw.WriteUInt32((uint) (0L));
              }
              else {
                bw.WritePointerToMemberRelativeToScope(IntegerType.UInt32, "Name");
              }
              bw.MarkEndOfMember();
              if (this.Name != null) {
                bw.DeferTo("Strings", this, static (_bw, _self) => {
                  _bw.MarkStartOfMember("Name");
                  _bw.WriteNullTerminatedString(_self.Name);
                  _bw.MarkEndOfMember();
                });
              }
              bw.PopAndEmitDeferredScope("Strings");
            }
            finally {
              bw.PopContainerScope();
            }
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
        [WEmitDeferredAtEnd("Missing")]
        public sealed partial class UnusedEmit : IBinaryConvertible {
          public int Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        unusedEmitSection.Diagnostics,
        DeferredValidator.EMIT_DEFERRED_NOT_USED_RULE.DiagnosticDescriptor);

    var duplicateEmit = BinarySchemaTestUtil.ParseFirst(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitDeferredAtEnd("Strings")]
        [WEmitDeferredAtEnd("Strings")]
        public sealed partial class DupEmit : IBinaryConvertible {
          [WDeferTo("Strings")]
          [NullTerminated]
          public string Name { get; set; } = "";
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        duplicateEmit.Diagnostics,
        DeferredValidator.DUPLICATE_EMIT_DEFERRED_RULE.DiagnosticDescriptor);

    var invalidMemberSection = BinarySchemaTestUtil.ParseFirst(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class InvalidMember : IBinaryConvertible {
          [WDeferTo("")]
          public int Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        invalidMemberSection.Diagnostics,
        DeferredValidator.DEFERRED_NAME_MUST_NOT_BE_EMPTY_RULE.DiagnosticDescriptor);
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
        [WEmitDeferredAtEnd("Strings")]
        public sealed partial class Archive : IBinaryConvertible {
          [ElementCount(IntegerType.UInt32)]
          public Entry[] Entries { get; set; } = [];

          public GenericBox<UnionChild> Boxed { get; set; } = new();
        }

        [BinarySchema]
        public sealed partial class Entry : IBinaryConvertible {
          [WPointerTo(nameof(Name))]
          public uint NamePtr { get; private set; }

          [RAtPointer(nameof(NamePtr))]
          [NullTerminated]
          [WDeferTo("Strings")]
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
          [NullTerminated]
          [WDeferTo("Strings")]
          public string Tag { get; set; } = "";
        }
        """);
    foreach (var container in validCrossContainer) {
      Assert.IsEmpty(container.Diagnostics);
    }

    // Standalone type (0 parents) missing WEmitQueueAtEnd reports on itself
    var standalone = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Orphan : IBinaryConvertible {
          [NullTerminated]
          [WDeferTo("Strings")]
          public string Name { get; set; } = "";
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        standalone.Diagnostics,
        DeferredValidator.MISSING_EMIT_DEFERRED_RULE.DiagnosticDescriptor);

    // Multi-parent: GoodParent emits "Strings", BadParent omits it -> error attached to BadParent (not Child)
    var multiParent = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Child : IBinaryConvertible {
          [NullTerminated]
          [WDeferTo("Strings")]
          public string Name { get; set; } = "";
        }

        [BinarySchema]
        [WEmitDeferredAtEnd("Strings")]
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
        DeferredValidator.MISSING_EMIT_DEFERRED_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestLocalSpaceAndManualSerializableAndShadowingValidation() {
    // [BasePositionScope] on Child blocks escaping to Parent: Parent gets unused, Child gets missing
    var attrLocalBoundary = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitDeferredAtEnd("Strings")]
        public sealed partial class Parent : IBinaryConvertible {
          public LocalChild Child { get; set; } = new();
        }

        [BinarySchema]
        [BasePositionScope]
        public sealed partial class LocalChild : IBinaryConvertible {
          [NullTerminated]
          [WDeferTo("Strings")]
          public string Name { get; set; } = "";
        }
        """);
    var attrMap = new System.Collections.Generic.Dictionary<string, IBinarySchemaContainer>();
    foreach (var c in attrLocalBoundary) {
      attrMap[c.Type.Name] = c;
    }
    BinarySchemaTestUtil.AssertDiagnostics(
        attrMap["Parent"].Diagnostics,
        DeferredValidator.EMIT_DEFERRED_NOT_USED_RULE.DiagnosticDescriptor);
    BinarySchemaTestUtil.AssertDiagnostics(
        attrMap["LocalChild"].Diagnostics,
        DeferredValidator.MISSING_EMIT_DEFERRED_RULE.DiagnosticDescriptor);

    // Manual IBinarySerializable with PushBasePositionScope() acts as leaf boundary too!
    var manualLocalBoundary = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitDeferredAtEnd("Strings")]
        public sealed partial class Root : IBinarySerializable {
          public ManualLocalWrapper Wrapper { get; set; } = new();
        }

        public sealed class ManualLocalWrapper : IBinarySerializable {
          public SectionChild Child { get; set; } = new();

          public void Write(IBinaryWriter bw) {
            bw.PushBasePositionScope();
            this.Child.Write(bw);
            bw.PopBasePositionScope();
          }
        }

        [BinarySchema]
        public sealed partial class SectionChild : IBinaryConvertible {
          [NullTerminated]
          [WDeferTo("Strings")]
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
        DeferredValidator.EMIT_DEFERRED_NOT_USED_RULE.DiagnosticDescriptor,
        DeferredValidator.MISSING_EMIT_DEFERRED_RULE.DiagnosticDescriptor);
    Assert.IsEmpty(manualMap["SectionChild"].Diagnostics);

    // Downward tracking through manual IBinarySerializable without PushBasePosition works cleanly
    var manualPassthrough = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitDeferredAtEnd("Strings")]
        public sealed partial class Root : IBinarySerializable {
          public ManualWrapper Wrapper { get; set; } = new();
        }

        public sealed class ManualWrapper : IBinarySerializable {
          public SectionChild Child { get; set; } = new();
          public void Write(IBinaryWriter bw) => this.Child.Write(bw);
        }

        [BinarySchema]
        public sealed partial class SectionChild : IBinaryConvertible {
          [NullTerminated]
          [WDeferTo("Strings")]
          public string Name { get; set; } = "";
        }
        """);
    foreach (var c in manualPassthrough) {
      Assert.IsEmpty(c.Diagnostics);
    }

    // Shadowing: Middle emits "Strings" for Child, so Parent's WEmitQueueAtEnd("Strings") is unused
    var shadowed = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitDeferredAtEnd("Strings")]
        public sealed partial class Parent : IBinaryConvertible {
          public Middle Mid { get; set; } = new();
        }

        [BinarySchema]
        [WEmitDeferredAtEnd("Strings")]
        public sealed partial class Middle : IBinaryConvertible {
          public Child Leaf { get; set; } = new();
        }

        [BinarySchema]
        public sealed partial class Child : IBinaryConvertible {
          [NullTerminated]
          [WDeferTo("Strings")]
          public string Name { get; set; } = "";
        }
        """);
    var shadowMap = new System.Collections.Generic.Dictionary<string, IBinarySchemaContainer>();
    foreach (var c in shadowed) {
      shadowMap[c.Type.Name] = c;
    }
    BinarySchemaTestUtil.AssertDiagnostics(
        shadowMap["Parent"].Diagnostics,
        DeferredValidator.EMIT_DEFERRED_NOT_USED_RULE.DiagnosticDescriptor);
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

          [NullTerminated]
          [WDeferTo("Strings")]
          public string Tag { get; set; } = "";
        }
        """);
    Assert.IsTrue(
        System.Linq.Enumerable.Any(
            cycle,
            c => System.Linq.Enumerable.Any(
                c.Diagnostics,
                d => d.Descriptor.Equals(
                    DeferredValidator.MISSING_EMIT_DEFERRED_RULE.DiagnosticDescriptor))));
  }

  [Test]
  public void TestRecursiveTreeUnderQueueEmitterAndReadOnlyContainerHaveNoErrors() {
    var treeParsed = BinarySchemaTestUtil.ParseAll(
        """
        #nullable enable

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitDeferredAtEnd("Strings")]
        public sealed partial class TreeRoot : IBinaryConvertible {
          public TreeNode? RootNode { get; set; }
        }

        [BinarySchema]
        public sealed partial class TreeNode : IBinaryConvertible {
          [WPointerTo(nameof(Label))]
          public uint LabelPtr { get; private set; }

          [RAtPointer(nameof(LabelPtr))]
          [NullTerminated]
          [WDeferTo("Strings")]
          public string Label { get; set; } = "";

          [WElementCountOf(nameof(Children))]
          private byte childCount_;

          [RElementCount(nameof(childCount_))]
          public TreeNode[] Children { get; set; } = [];
        }
        """);
    foreach (var c in treeParsed) {
      Assert.IsEmpty(c.Diagnostics);
    }

    var readOnlyContainer = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitDeferredAtEnd("UnusedForReadOnly")]
        public sealed partial class ReadOnlyNode : IBinaryDeserializable {
          public byte Tag { get; set; }
        }
        """);
    foreach (var c in readOnlyContainer) {
      Assert.IsEmpty(c.Diagnostics);
    }
  }

  [Test]
  public void TestWEmitDeferredAtDiagnosticsAndValidOrdering() {
    var deferAfterEmit = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class DeferAfterFlush : IBinarySerializable {
          [WEmitDeferredAt("Body")]
          public uint Marker { get; set; }

          [WDeferTo("Body")]
          public uint Payload { get; set; }
        }
        """);
    Assert.IsTrue(System.Linq.Enumerable.Any(
        deferAfterEmit.Diagnostics,
        d => d.Id == DeferredValidator.DEFERRED_AFTER_EMIT_RULE.DiagnosticDescriptor.Id));

    var unusedEmitAt = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class UnusedEmitAt : IBinarySerializable {
          [WEmitDeferredAt("Body")]
          public uint Footer { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        unusedEmitAt.Diagnostics,
        DeferredValidator.EMIT_DEFERRED_NOT_USED_RULE.DiagnosticDescriptor);

    var validEmitAt = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ValidMidFlush : IBinaryConvertible {
          [WPointerTo(nameof(Payload))]
          public uint PayloadOffset { get; private set; }

          [RAtPointer(nameof(PayloadOffset))]
          [WDeferTo("Body")]
          public uint Payload { get; set; }

          [WEmitDeferredAt("Body")]
          public uint Footer { get; set; }
        }
        """);
    Assert.IsEmpty(validEmitAt.Diagnostics);
  }

  [Test]
  public void TestEnumQueueKeysIsolationAliasAndValidation() {
    var validEnumQueues = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum QueueKind : byte {
          Data = 1,
          Strings = 2,
          DataAlias = 1,
        }

        [BinarySchema]
        [WEmitDeferredAtEnd(QueueKind.Data)]
        [WEmitDeferredAtEnd(QueueKind.Strings)]
        public sealed partial class Root : IBinarySerializable {
          [WPointerTo(nameof(DataPtr), BaseDeferred = QueueKind.DataAlias)]
          public uint BaseRelativePtr { get; private set; }

          [WDeferTo(QueueKind.DataAlias)]
          public uint DataPtr { get; set; }

          [WPointerTo(nameof(Text))]
          public uint TextOffset { get; private set; }

          [NullTerminated]
          [WDeferTo(QueueKind.Strings)]
          public string Text { get; set; } = "";
        }
        """);
    foreach (var c in validEnumQueues) {
      Assert.IsEmpty(c.Diagnostics);
    }

    var isolatedEnums = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum EnumA { Pool = 1 }
        public enum EnumB { Pool = 1 }

        [BinarySchema]
        [WEmitDeferredAtEnd(EnumA.Pool)]
        public sealed partial class Root : IBinaryConvertible {
          [WPointerTo(nameof(Payload))]
          public uint Offset { get; private set; }

          [RAtPointer(nameof(Offset))]
          [WDeferTo(EnumB.Pool)]
          public uint Payload { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        isolatedEnums[0].Diagnostics,
        DeferredValidator.MISSING_EMIT_DEFERRED_RULE.DiagnosticDescriptor,
        DeferredValidator.EMIT_DEFERRED_NOT_USED_RULE.DiagnosticDescriptor);

    var invalidKeys = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitDeferredAtEnd(typeof(int))]
        public sealed partial class InvalidKeys : IBinaryConvertible {
          [WPointerTo(nameof(Payload), BaseDeferred = 123)]
          public uint Ptr { get; private set; }

          [RAtPointer(nameof(Ptr))]
          [WDeferTo(456)]
          public uint Payload { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        invalidKeys.Diagnostics,
        DeferredValidator.DEFERRED_NAME_MUST_NOT_BE_EMPTY_RULE.DiagnosticDescriptor,
        DeferredValidator.DEFERRED_NAME_MUST_NOT_BE_EMPTY_RULE.DiagnosticDescriptor,
        DeferredValidator.DEFERRED_NAME_MUST_NOT_BE_EMPTY_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestMarkLabelAndKeyedPointerDiagnosticsAndCodegen() {
    // 1. Valid keyed labels, deferred pointers (before & after emit), conditional nullable label, and Align
    var valid = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum SecId { Strs = 1 }
        public enum LblId { Start = 1, Opt = 2 }

        [BinarySchema]
        public sealed partial class KeyedHost : IBinarySerializable {
          [WPointerToDeferred(SecId.Strs)]
          public uint PostEmitStrPtr { get; private set; }

          [WPointerToDeferredOrNull(SecId.Strs, NullWhenEmpty = true, NullValue = 0)]
          public uint OptStrPtr { get; private set; }

          [WPointerToLabel(LblId.Start)]
          public uint StartPtr { get; private set; }

          [WPointerToLabelOrNull(LblId.Opt, NullValue = -1, NullWhen = nameof(ForceNull))]
          public int OptPtr { get; private set; }

          [schema.binary.attributes.Ignore]
          public bool ForceNull { get; set; }

          [AlignStart(4)]
          [WMarkLabel(LblId.Start)]
          [WDeferTo(SecId.Strs)]
          [NullTerminated]
          public string Text { get; set; } = "";

          [WEmitDeferredAt(SecId.Strs, Align = 16)]
          public byte Marker { get; set; }

          [WPointerToDeferred(SecId.Strs)]
          public uint FooterStrPtr { get; private set; }

          [WPointerTo(nameof(Marker), BaseLabel = LblId.Start)]
          public uint MarkerFromStart { get; private set; }

          [IntegerFormat(IntegerType.Byte)]
          private bool hasOpt_ { get; set; }

          [RIf(nameof(hasOpt_))]
          [WMarkLabel(LblId.Opt)]
          public byte? OptPayload { get; set; }
        }
        """);
    Assert.IsEmpty(valid[0].Diagnostics);
    var writerCode = new schema.binary.codegen.BinarySchemaWriterGenerator().Generate(valid[0]);
    StringAssert.Contains("bw.PopAndEmitDeferredScope(((global::foo.bar.SecId)unchecked((int)1)), 16);", writerCode);
    StringAssert.Contains("bw.MarkLabel(((global::foo.bar.LblId)unchecked((int)1)));", writerCode);
    StringAssert.Contains("bw.WritePointerToDeferredOrNull(IntegerType.UInt32, SchemaKey.From(((global::foo.bar.SecId)unchecked((int)1))), nullWhenEmpty: true);", writerCode);
    StringAssert.Contains("bw.WritePointerToLabelOrNull(IntegerType.Int32, SchemaKey.From(((global::foo.bar.LblId)unchecked((int)2))), nullValue: -1);", writerCode);

    // 2. Duplicate, empty, and invalid-target [WMarkLabel] diagnostics
    var badLabels = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadLabels : IBinarySerializable {
          [WMarkLabel("")]
          public byte Empty { get; set; }

          [WMarkLabel("dup")]
          public byte A { get; set; }

          [WMarkLabel("dup")]
          public byte B { get; set; }

          [schema.binary.attributes.Ignore]
          [WMarkLabel("ignored")]
          public byte Ignored { get; set; }

          [RLogic]
          [WMarkLabel("readOnly")]
          private void OnRead(IBinaryReader br) { }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badLabels.Diagnostics,
        LabelValidator.LABEL_NAME_MUST_NOT_BE_EMPTY_RULE.DiagnosticDescriptor,
        LabelValidator.DUPLICATE_MARK_LABEL_RULE.DiagnosticDescriptor,
        LabelValidator.MARK_LABEL_INVALID_MEMBER_RULE.DiagnosticDescriptor,
        LabelValidator.MARK_LABEL_INVALID_MEMBER_RULE.DiagnosticDescriptor);

    // 3. Missing label and non-nullable pointer/BaseLabel targeting conditional [WMarkLabel]
    var crossGraph = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ChildOpt : IBinarySerializable {
          [WMarkLabel("inChild")]
          public byte Val { get; set; }
        }

        [BinarySchema]
        public sealed partial class LabelGraphErrors : IBinarySerializable {
          [WPointerToLabel("missing")]
          public uint MissingPtr { get; private set; }

          [WPointerToLabel("cond")]
          public uint CondPtr { get; private set; }

          [WPointerTo(nameof(Tail), BaseLabel = "inChild")]
          public uint BadBaseLabel { get; private set; }

          public uint? CondVal { get; set; }

          [WMarkLabel("cond")]
          public uint? MarkedCondVal { get; set; }

          public ChildOpt? OptChild { get; set; }

          public byte Tail { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        crossGraph[1].Diagnostics,
        LabelValidator.MISSING_MARK_LABEL_RULE.DiagnosticDescriptor,
        LabelValidator.POINTER_TO_CONDITIONAL_LABEL_RULE.DiagnosticDescriptor,
        LabelValidator.POINTER_TO_CONDITIONAL_LABEL_RULE.DiagnosticDescriptor);

    // 4. [WPointerToDeferred] targeting un-emitted deferred block still triggers MISSING_EMIT_DEFERRED_RULE
    var unemittedDef = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class MissingDefPtr : IBinarySerializable {
          [WPointerToDeferred("NeverEmitted")]
          public uint Ptr { get; private set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        unemittedDef.Diagnostics,
        DeferredValidator.MISSING_EMIT_DEFERRED_RULE.DiagnosticDescriptor);
  }
}

