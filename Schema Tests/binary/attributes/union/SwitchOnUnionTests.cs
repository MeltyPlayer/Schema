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
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Magic (4 B, ASCII, 4 chars)<br/>
        ///     - 0x04: Section (variable, switch on Magic)<br/>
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
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Magic");
              bw.WriteStringWithExactCharCount(this.Magic, 4);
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
  public void TestUnionCaseAcceptsKnownStructAndRejectsUnsupported() {
    var okStructure = BinarySchemaTestUtil.ParseFirst(
        """
        using System;
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          public byte Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase((byte) 1, typeof(Vector3))]
          [SwitchCase((byte) 2, typeof(Guid))]
          public object Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(okStructure.Diagnostics);

    var badStructure = BinarySchemaTestUtil.ParseFirst(
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadWrapper : IBinaryConvertible {
          public byte Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase((byte) 1, typeof(TimeSpan))]
          public object Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badStructure.Diagnostics,
        UnionValidator.UNION_CASE_TARGET_TYPE_INVALID_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestSwitchDefaultCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public interface IChunk : IBinaryConvertible;

        [BinarySchema]
        public partial class Packet : IBinaryConvertible {
          public byte Kind { get; set; }

          [SwitchOn(nameof(Kind))]
          [SwitchCase(1, typeof(KnownChunk))]
          [SwitchDefault(typeof(UnknownChunk))]
          public IChunk Body { get; set; }
        }

        [BinarySchema]
        public sealed partial class KnownChunk : IChunk {
          public uint Val { get; set; }
        }

        [BinarySchema]
        public sealed partial class UnknownChunk : IChunk {
          public byte Raw { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x1 / 1 byte)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Kind (1 B, U8)<br/>
        ///     - 0x01: Body (variable, switch on Kind)<br/>
        /// </remarks>
        public partial class Packet;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Packet {
          public void Read(IBinaryReader br) {
            this.Kind = br.ReadByte();
            switch (this.Kind) {
              case (byte) 1: {
                var value = new KnownChunk();
                value.Read(br);
                this.Body = value;
                break;
              }
              default: {
                var value = new UnknownChunk();
                value.Read(br);
                this.Body = value;
                break;
              }
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Packet {
          public void Write(IBinaryWriter bw) {
            this.Kind = this.Body switch {
              UnknownChunk when this.Kind is not ((byte) 1) => this.Kind,
              KnownChunk => (byte) 1,
              _ => throw new InvalidOperationException("Unsupported union value '" + this.Body + "' for member 'Body'."),
            };
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Kind");
              bw.WriteByte(this.Kind);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Body");
              switch (this.Body) {
                case KnownChunk value: {
                  value.Write(bw);
                  break;
                }
                case UnknownChunk value: {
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
  public void TestSwitchCaseTagTypeValidationDiagnostics() {
    var outOfRange = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ByteTagOutOfRange : IBinaryDeserializable {
          public byte Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase(256, typeof(Item))]
          [SwitchCase(-1, typeof(Item))]
          public Item Entry { get; set; }
        }

        [BinarySchema]
        public sealed partial class Item : IBinaryConvertible {
          public byte V { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        outOfRange.Diagnostics,
        UnionValidator.UNION_CASE_TAG_OUT_OF_RANGE_RULE.DiagnosticDescriptor);

    var intForEnum = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum MyKind { A = 1, B = 2 }

        [BinarySchema]
        public sealed partial class EnumTagMismatch : IBinaryDeserializable {
          public MyKind Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase(1, typeof(Item))]
          public Item Entry { get; set; }
        }

        [BinarySchema]
        public sealed partial class Item : IBinaryConvertible {
          public byte V { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        intForEnum.Diagnostics,
        UnionValidator.UNION_CASE_TAG_TYPE_MISMATCH_RULE.DiagnosticDescriptor);

    var stringForInt = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class StringTagForInt : IBinaryDeserializable {
          public int Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase("BAD", typeof(Item))]
          public Item Entry { get; set; }
        }

        [BinarySchema]
        public sealed partial class Item : IBinaryConvertible {
          public byte V { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        stringForInt.Diagnostics,
        UnionValidator.UNION_CASE_TAG_TYPE_MISMATCH_RULE.DiagnosticDescriptor);

    var sbyteTag = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class SByteTag : IBinaryDeserializable {
          public sbyte Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase((sbyte) -1, typeof(Item))]
          public Item Entry { get; set; }
        }

        [BinarySchema]
        public sealed partial class Item : IBinaryConvertible {
          public byte V { get; set; }
        }
        """);
    Assert.IsEmpty(sbyteTag.Diagnostics);

    var unboundGenericTarget = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class UnboundUnion : IBinaryDeserializable {
          public byte Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase((byte) 1, typeof(GenericItem<>))]
          public object Entry { get; set; }
        }

        [BinarySchema]
        public sealed partial class GenericItem<T> : IBinaryConvertible {
          public byte V { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        unboundGenericTarget.Diagnostics,
        UnionValidator.UNION_CASE_TARGET_TYPE_INVALID_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestEnumAndBoolExhaustivenessValidation() {
    var missingEnumCase = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum Kind : byte { Zero = 0, One = 1, Two = 2, TwoAlias = 2 }

        [BinarySchema]
        public sealed partial class IncompleteEnumUnion : IBinaryDeserializable {
          public Kind Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase(Kind.Zero, typeof(ItemA))]
          [SwitchCase(Kind.Two, typeof(ItemB))]
          public object Entry { get; set; }
        }

        [BinarySchema]
        public sealed partial class ItemA : IBinaryConvertible { public byte V { get; set; } }

        [BinarySchema]
        public sealed partial class ItemB : IBinaryConvertible { public ushort V { get; set; } }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        missingEnumCase.Diagnostics,
        UnionValidator.UNION_MISSING_CASE_RULE.DiagnosticDescriptor);
    Assert.That(missingEnumCase.Diagnostics[0].GetMessage(), Does.Contain("One"));
    Assert.That(missingEnumCase.Diagnostics[0].GetMessage(), Does.Not.Contain("TwoAlias"));

    var coveredWithAlias = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum Kind : byte { Zero = 0, One = 1, OneAlias = 1 }

        [BinarySchema]
        public sealed partial class CompleteEnumUnion : IBinaryDeserializable {
          public Kind Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase(Kind.Zero, typeof(ItemA))]
          [SwitchCase(Kind.One, typeof(ItemB))]
          public object Entry { get; set; }
        }

        [BinarySchema]
        public sealed partial class ItemA : IBinaryConvertible { public byte V { get; set; } }

        [BinarySchema]
        public sealed partial class ItemB : IBinaryConvertible { public ushort V { get; set; } }
        """);
    Assert.IsEmpty(coveredWithAlias.Diagnostics);

    var coveredWithDefault = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum Kind : byte { Zero = 0, One = 1, Two = 2 }

        [BinarySchema]
        public sealed partial class DefaultedEnumUnion : IBinaryDeserializable {
          public Kind Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase(Kind.Zero, typeof(ItemA))]
          [SwitchDefault(typeof(ItemB))]
          public object Entry { get; set; }
        }

        [BinarySchema]
        public sealed partial class ItemA : IBinaryConvertible { public byte V { get; set; } }

        [BinarySchema]
        public sealed partial class ItemB : IBinaryConvertible { public ushort V { get; set; } }
        """);
    Assert.IsEmpty(coveredWithDefault.Diagnostics);

    var flagsEnumAllowed = BinarySchemaTestUtil.ParseFirst(
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [Flags]
        public enum KindFlags : byte { A = 1, B = 2 }

        [BinarySchema]
        public sealed partial class FlagsEnumUnion : IBinaryDeserializable {
          public KindFlags Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase(KindFlags.A, typeof(ItemA))]
          public object Entry { get; set; }
        }

        [BinarySchema]
        public sealed partial class ItemA : IBinaryConvertible { public byte V { get; set; } }
        """);
    Assert.IsEmpty(flagsEnumAllowed.Diagnostics);

    var missingBoolAndNullableCases = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class IncompleteBoolUnion : IBinaryDeserializable {
          [IntegerFormat(IntegerType.Byte)]
          public bool Flag { get; set; }

          [SwitchOn(nameof(Flag))]
          [SwitchCase(true, typeof(ItemA))]
          public object? Entry { get; set; }
        }

        [BinarySchema]
        public sealed partial class ItemA : IBinaryConvertible { public byte V { get; set; } }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        missingBoolAndNullableCases.Diagnostics,
        UnionValidator.UNION_MISSING_CASE_RULE.DiagnosticDescriptor);
    Assert.That(missingBoolAndNullableCases.Diagnostics[0].GetMessage(), Does.Contain("false"));

    var completeBool = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class CompleteBoolUnion : IBinaryDeserializable {
          [IntegerFormat(IntegerType.Byte)]
          public bool Flag { get; set; }

          [SwitchOn(nameof(Flag))]
          [SwitchCase(false, null)]
          [SwitchCase(true, typeof(ItemA))]
          public object? Entry { get; set; }
        }

        [BinarySchema]
        public sealed partial class ItemA : IBinaryConvertible { public byte V { get; set; } }
        """);
    Assert.IsEmpty(completeBool.Diagnostics);
  }
}
