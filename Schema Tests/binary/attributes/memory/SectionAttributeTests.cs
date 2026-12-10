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
}

