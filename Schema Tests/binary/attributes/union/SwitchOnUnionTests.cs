using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class SwitchOnUnionTests {
  [Test]
  public void TestStringTaggedUnionCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public interface ISection : IBinaryConvertible;

        [BinarySchema]
        public sealed partial class Wrapper : IBinaryConvertible {
          [CharCount(4)]
          public string Magic { get; private set; } = "";

          [SwitchOn(nameof(Magic))]
          [SwitchCase("IMGE", typeof(ImageSection))]
          [SwitchCase("SOND", typeof(SoundSection))]
          public ISection Section { get; set; } = new ImageSection();
        }

        [BinarySchema]
        public sealed partial class ImageSection : ISection {
          public ushort Width { get; set; }
        }

        [BinarySchema]
        public sealed partial class SoundSection : ISection {
          public uint SampleRate { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Magic: 0x0<br/>
        ///     - Section: 0x4<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            this.Magic = br.ReadString(4);
            switch (this.Magic) {
              case "IMGE": {
                var value = new ImageSection();
                value.Read(br);
                this.Section = value;
                break;
              }
              case "SOND": {
                var value = new SoundSection();
                value.Read(br);
                this.Section = value;
                break;
              }
              default: {
                throw new InvalidOperationException("Unsupported union tag '" + this.Magic + "' for member 'Section'.");
              }
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            this.Magic = this.Section switch {
              ImageSection => "IMGE",
              SoundSection => "SOND",
              _ => throw new InvalidOperationException("Unsupported union value '" + this.Section + "' for member 'Section'."),
            };
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Magic");
              bw.WriteStringWithExactLength(this.Magic, 4);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Section");
              switch (this.Section) {
                case ImageSection value: {
                  value.Write(bw);
                  break;
                }
                case SoundSection value: {
                  value.Write(bw);
                  break;
                }
              }
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestUnionValidationErrors() {
    var missingCases = BinarySchemaTestUtil.ParseFirst(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public interface ISection;

        [BinarySchema]
        public sealed partial class MissingCases : IBinaryDeserializable {
          public byte Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          public ISection Section { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        missingCases.Diagnostics,
        UnionValidator.SWITCH_ON_REQUIRES_UNION_CASE_RULE.DiagnosticDescriptor);

    var missingSwitch = BinarySchemaTestUtil.ParseFirst(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public interface ISection : IBinaryDeserializable;

        [BinarySchema]
        public sealed partial class MissingSwitch : IBinaryDeserializable {
          [SwitchCase(1, typeof(ImplSection))]
          public ISection Section { get; set; }
        }

        [BinarySchema]
        public sealed partial class ImplSection : IBinaryDeserializable, ISection {
          public byte X { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        missingSwitch.Diagnostics,
        UnionValidator.UNION_CASE_REQUIRES_SWITCH_ON_RULE.DiagnosticDescriptor);

    var readOnlyTag = BinarySchemaTestUtil.ParseFirst(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public interface ISection : IBinaryConvertible;

        [BinarySchema]
        public sealed partial class ReadOnlyTag : IBinaryConvertible {
          public byte Tag { get; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase(1, typeof(ImplSection))]
          public ISection Section { get; set; }
        }

        [BinarySchema]
        public sealed partial class ImplSection : ISection {
          public byte X { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        readOnlyTag.Diagnostics,
        UnionValidator
            .UNION_TAG_MUST_BE_WRITABLE_FOR_WRITE_RULE.DiagnosticDescriptor);

    var nullCaseOnNonNullable = BinarySchemaTestUtil.ParseFirst(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public interface ISection : IBinaryDeserializable;

        [BinarySchema]
        public sealed partial class NonNullableNullCase : IBinaryDeserializable {
          public byte Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase(0, null)]
          public ISection Section { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        nullCaseOnNonNullable.Diagnostics,
        UnionValidator
            .UNION_NULL_CASE_REQUIRES_NULLABLE_MEMBER_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestUnionCaseRejectsKnownStruct() {
    var structure = BinarySchemaTestUtil.ParseFirst(
        """
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          public byte Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase((byte) 1, typeof(Vector3))]
          public object Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        UnionValidator.UNION_CASE_TARGET_TYPE_INVALID_RULE.DiagnosticDescriptor);
  }
}
