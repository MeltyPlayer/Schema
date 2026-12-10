using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class SectionAttributeTests {
  [Test]
  public void TestExplicitEmitSectionOrderAndAlignCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitSectionAtEnd("Data", 16)]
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
          [WAddToSection("Data", 4)]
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
        using System.Collections.Generic;
        using schema.binary;

        namespace foo.bar;

        public partial class SectionedHeader {
          public void Write(IBinaryWriter bw) {
            var _section_Data = new List<Action>();
            var _section_Strings = new List<Action>();
            bw.WriteUInt32Delayed(bw.GetPointerToMemberRelativeToScope("Label").ContinueWith(task => (uint) task.Result));
            bw.WriteUInt32Delayed(bw.GetPointerToMemberRelativeToScope("Payload").ContinueWith(task => (uint) task.Result));
            _section_Strings.Add(() => {
              bw.MarkStartOfMember("Label");
              bw.WriteStringNT(this.Label);
              bw.MarkEndOfMember();
            });
            _section_Data.Add(() => {
              bw.Align(4);
              bw.MarkStartOfMember("Payload");
              bw.WriteUInt32(this.Payload);
              bw.MarkEndOfMember();
            });
            if (_section_Data.Count > 0) {
              bw.Align(16);
              foreach (var write in _section_Data) {
                write();
              }
            }
            foreach (var write in _section_Strings) {
              write();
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
        using System.Collections.Generic;
        using System.Threading.Tasks;
        using schema.binary;

        namespace foo.bar;

        public partial class OptionalSectionContainer {
          public void Write(IBinaryWriter bw) {
            var _section_Strings = new List<Action>();
            bw.WriteUInt32Delayed((this.Name == null ? Task.FromResult(0L) : bw.GetPointerToMemberRelativeToScope("Name")).ContinueWith(task => (uint) task.Result));
            if (this.Name != null) {
              _section_Strings.Add(() => {
                bw.MarkStartOfMember("Name");
                bw.WriteStringNT(this.Name);
                bw.MarkEndOfMember();
              });
            }
            foreach (var write in _section_Strings) {
              write();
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
        [WEmitSectionAtEnd("Strings", 4)]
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
          [WAddToSection("", 0)]
          public int Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        invalidMemberSection.Diagnostics,
        SectionValidator.SECTION_NAME_MUST_NOT_BE_EMPTY_RULE.DiagnosticDescriptor,
        SectionValidator.SECTION_ALIGN_MUST_BE_POSITIVE_RULE.DiagnosticDescriptor);
  }
}

