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
            bw.WriteStringWithExactCharCount(this.Magic, 4);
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
            bw.WriteByte(this.Kind);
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

  [Test]
  public void TestComputedIgnoreTagOnSwitchOn() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public interface ICmd : IBinaryConvertible;

        [BinarySchema]
        public sealed partial class Packet : IBinaryConvertible {
          public byte Opcode { get; set; }

          [Ignore]
          public byte OpcodeClass => (byte) (this.Opcode >> 4);

          [SwitchOn(nameof(OpcodeClass))]
          [SwitchCase((byte) 0, typeof(CmdA))]
          [SwitchCase((byte) 1, typeof(CmdB))]
          public ICmd Command { get; set; } = new CmdA();
        }

        [BinarySchema]
        public sealed partial class CmdA : ICmd {
          public byte Value { get; set; }
        }

        [BinarySchema]
        public sealed partial class CmdB : ICmd {
          public ushort Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x1 / 1 byte)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Opcode (1 B, U8)<br/>
        ///     - 0x01: Command (variable, switch on OpcodeClass)<br/>
        /// </remarks>
        public partial class Packet;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Packet {
          public void Read(IBinaryReader br) {
            this.Opcode = br.ReadByte();
            switch (this.OpcodeClass) {
              case (byte) 0: {
                var value = new CmdA();
                value.Read(br);
                this.Command = value;
                break;
              }
              case (byte) 1: {
                var value = new CmdB();
                value.Read(br);
                this.Command = value;
                break;
              }
              default: {
                throw new InvalidOperationException("Unsupported union tag '" + this.OpcodeClass + "' for member 'Command'.");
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
            bw.WriteByte(this.Opcode);
            switch (this.Command) {
              case CmdA value: {
                value.Write(bw);
                break;
              }
              case CmdB value: {
                value.Write(bw);
                break;
              }
            }
          }
        }

        """);

    var readNewIgnoredTag = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial record BadRecord(
            byte Opcode,
            [property: SwitchOn(nameof(OpcodeClass))]
            [property: SwitchCase((byte) 0, typeof(CmdA))]
            CmdA Command) : IBinaryDeserializable {
          [Ignore]
          public byte OpcodeClass => (byte) (this.Opcode >> 4);
        }

        [BinarySchema]
        public sealed partial class CmdA : IBinaryConvertible {
          public byte Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        readNewIgnoredTag.Diagnostics,
        UnionValidator.UNION_IGNORED_TAG_NOT_SUPPORTED_IN_READ_NEW_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestMultiTagSwitchCaseAndSwitchCaseRangeDiagnostics() {
    var emptyTags = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class EmptyTagsPacket : IBinaryDeserializable {
          public byte Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase(typeof(CaseA))]
          public CaseA Value { get; set; } = new();
        }

        [BinarySchema]
        public sealed partial class CaseA : IBinaryConvertible { public byte V { get; set; } }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        emptyTags.Diagnostics,
        UnionValidator.UNION_SWITCH_CASE_EMPTY_TAGS_RULE.DiagnosticDescriptor);

    var reversedRange = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ReversedRangePacket : IBinaryDeserializable {
          public byte Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCaseRange((byte) 10, (byte) 5, typeof(CaseA))]
          public CaseA Value { get; set; } = new();
        }

        [BinarySchema]
        public sealed partial class CaseA : IBinaryConvertible { public byte V { get; set; } }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        reversedRange.Diagnostics,
        UnionValidator.UNION_CASE_RANGE_REVERSED_RULE.DiagnosticDescriptor);

    var overlappingRange = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class OverlappingRangePacket : IBinaryDeserializable {
          public byte Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCaseRange((byte) 1, (byte) 5, typeof(CaseA))]
          [SwitchCase((byte) 3, typeof(CaseA))]
          public CaseA Value { get; set; } = new();
        }

        [BinarySchema]
        public sealed partial class CaseA : IBinaryConvertible { public byte V { get; set; } }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        overlappingRange.Diagnostics,
        UnionValidator.UNION_OVERLAPPING_TAG_RANGE_RULE.DiagnosticDescriptor);

    var stringRange = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class StringRangePacket : IBinaryDeserializable {
          [CharCount(4)]
          public string Tag { get; set; } = "AAAA";

          [SwitchOn(nameof(Tag))]
          [SwitchCaseRange("AAAA", "BBBB", typeof(CaseA))]
          public CaseA Value { get; set; } = new();
        }

        [BinarySchema]
        public sealed partial class CaseA : IBinaryConvertible { public byte V { get; set; } }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        stringRange.Diagnostics,
        UnionValidator.UNION_CASE_RANGE_UNSUPPORTED_TAG_TYPE_RULE.DiagnosticDescriptor);

    var enumRangeCovered = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum Op : byte { A = 0, B = 1, C = 2, D = 3 }

        [BinarySchema]
        public sealed partial class EnumRangePacket : IBinaryConvertible {
          public Op Tag { get; set; }

          [SwitchOn(nameof(Tag))]
          [SwitchCase(Op.A, typeof(CaseA))]
          [SwitchCaseRange(Op.B, Op.D, typeof(CaseB))]
          public object Value { get; set; } = new CaseA();
        }

        [BinarySchema]
        public sealed partial class CaseA : IBinaryConvertible { public byte V { get; set; } }

        [BinarySchema]
        public sealed partial class CaseB : IBinaryConvertible { public ushort V { get; set; } }
        """);
    Assert.IsEmpty(enumRangeCovered.Diagnostics);
  }

  [Test]
  public void TestPeekTagAndSwitchTagDiagnosticsAndCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public interface ICmd : IBinaryConvertible;

        [BinarySchema]
        public sealed partial class PeekStream : IBinaryConvertible {
          [SwitchOnElements(IntegerType.Byte, PeekTag = true, EndTag = (byte) 0xFF)]
          [SwitchCase((byte) 1, typeof(SelfTaggedCmd))]
          [SwitchCaseRange((byte) 0x10, (byte) 0x1F, typeof(SelfTaggedCmd))]
          public List<ICmd> Commands { get; } = [];
        }

        [BinarySchema]
        public sealed partial class SelfTaggedCmd : ICmd {
          public byte Opcode { get; set; }
          public byte Arg { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Commands (variable, ICmd[])<br/>
        /// </remarks>
        public partial class PeekStream;

        """,
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;

        namespace foo.bar;

        public partial class PeekStream {
          public void Read(IBinaryReader br) {
            {
              this.Commands.Clear();
              while (true) {
                var _tagPos = br.Position;
                var _tag = br.ReadByte();
                if (_tag == (byte) 255) {
                  break;
                }
                br.Position = _tagPos;
                ICmd _elem = default!;
                switch (_tag) {
                  case (byte) 1: {
                    var value = new SelfTaggedCmd();
                    value.Read(br);
                    _elem = value;
                    break;
                  }
                  case >= (byte) 16 and <= (byte) 31: {
                    var value = new SelfTaggedCmd();
                    value.Read(br);
                    _elem = value;
                    break;
                  }
                  default: {
                    throw new InvalidOperationException("Unsupported inline switch tag '" + _tag + "' for member 'Commands'.");
                  }
                }
                this.Commands.Add(_elem);
              }
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class PeekStream {
          public void Write(IBinaryWriter bw) {
            {
              foreach (var _elem in this.Commands) {
                switch (_elem) {
                  case SelfTaggedCmd _typed: {
                    _typed.Write(bw);
                    break;
                  }
                  default: {
                    throw new InvalidOperationException("Unsupported inline switch element '" + _elem + "' for member 'Commands'.");
                  }
                }
              }
              bw.WriteByte((byte) 255);
            }
          }
        }

        """);

    var peekSizeConflict = BinarySchemaTestUtil.ParseFirst(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadPeekSize : IBinaryDeserializable {
          [SwitchOnElements(IntegerType.Byte, SizeType = IntegerType.UInt16, PeekTag = true, EndTag = (byte) 0)]
          [SwitchCase((byte) 1, typeof(CmdA))]
          public List<CmdA> Items { get; } = [];
        }

        [BinarySchema]
        public sealed partial class CmdA : IBinaryConvertible { public byte V { get; set; } }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        peekSizeConflict.Diagnostics,
        UnionValidator.INLINE_SWITCH_PEEK_TAG_SIZE_TYPE_CONFLICT_RULE.DiagnosticDescriptor);

    var peekNullConflict = BinarySchemaTestUtil.ParseFirst(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadPeekNull : IBinaryDeserializable {
          [SwitchOnElements(IntegerType.Byte, PeekTag = true, EndTag = (byte) 0)]
          [SwitchCase((byte) 1, null)]
          public List<CmdA?> Items { get; } = [];
        }

        [BinarySchema]
        public sealed partial class CmdA : IBinaryConvertible { public byte V { get; set; } }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        peekNullConflict.Diagnostics,
        UnionValidator.INLINE_SWITCH_PEEK_TAG_NULL_CASE_RULE.DiagnosticDescriptor);

    var readonlySwitchTag = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadSwitchTag : IBinaryDeserializable {
          [SwitchTag]
          public byte Opcode { get; }
          public byte Payload { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        readonlySwitchTag.Diagnostics,
        SwitchTagValidator.SWITCH_TAG_MUST_BE_MUTABLE_RULE.DiagnosticDescriptor);

    var mismatchSwitchTag = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Host : IBinaryDeserializable {
          [CharCount(4)]
          public string Tag { get; set; } = "ABCD";

          [SwitchOn(nameof(Tag))]
          [SwitchCase("ABCD", typeof(IntTagCmd))]
          public IntTagCmd Cmd { get; set; } = new();
        }

        [BinarySchema]
        public sealed partial class IntTagCmd : IBinaryConvertible {
          [SwitchTag]
          public int Tag { get; set; }
          public byte Arg { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        mismatchSwitchTag.Diagnostics,
        UnionValidator.UNION_SWITCH_TAG_TYPE_MISMATCH_RULE.DiagnosticDescriptor);

    var rangeWithoutSwitchTagOnWrite = BinarySchemaTestUtil.ParseFirst(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadWritableRange : IBinaryConvertible {
          [SwitchOnElements(IntegerType.Byte, EndTag = (byte) 0xFF)]
          [SwitchCaseRange((byte) 1, (byte) 5, typeof(CmdA))]
          public List<CmdA> Items { get; } = [];
        }

        [BinarySchema]
        public sealed partial class CmdA : IBinaryConvertible { public byte V { get; set; } }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        rangeWithoutSwitchTagOnWrite.Diagnostics,
        UnionValidator.INLINE_SWITCH_RANGE_WITHOUT_WRITABLE_TAG_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestSwitchOnElementsPeekEndTagAndReverseBytesCodegenAndDiagnostics() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public interface IPreMatlSection : IBinaryConvertible;

        [BinarySchema]
        public sealed partial class BwNodeSection : IBinaryConvertible {
          [SwitchOnElements<string>(
              TagCharCount = 4,
              SizeType = IntegerType.UInt32,
              EndTag = "MATL",
              PeekEndTag = true,
              ReverseBytes = true)]
          [SwitchCase("VSCL", typeof(VsclPayload))]
          public List<IPreMatlSection> PreMatl { get; } = [];

          [Magic("MATL", ReverseBytes = true)]
          public uint MatlSize { get; set; }
        }

        [BinarySchema]
        public sealed partial class VsclPayload : IPreMatlSection {
          public float Scale { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x8 / 8 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: PreMatl (variable, IPreMatlSection[])<br/>
        ///     - (indeterminate): Magic(&quot;MATL&quot;) (4 B, ASCII, reversed)<br/>
        ///     - (indeterminate): MatlSize (4 B, U32)<br/>
        /// </remarks>
        public partial class BwNodeSection;

        """,
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;

        namespace foo.bar;

        public partial class BwNodeSection {
          public void Read(IBinaryReader br) {
            {
              this.PreMatl.Clear();
              while (true) {
                var _tagPos = br.Position;
                var _tagKey = SchemaBinaryTagHelper.ReadPackedAsciiTag32(br, 4, true);
                if (_tagKey == 0x4C54414Du) {
                  br.Position = _tagPos;
                  break;
                }
                IPreMatlSection _elem = default!;
                var _chunkSize = br.ReadUInt32();
                var _scopedEnd = br.BeginScopedRead((long) _chunkSize);
                try {
                  switch (_tagKey) {
                    case 0x4C435356u: {
                      var value = new VsclPayload();
                      value.Read(br);
                      _elem = value;
                      break;
                    }
                    default: {
                      var _tag = SchemaBinaryTagHelper.UnpackAsciiTag32(_tagKey);
                      throw new InvalidOperationException("Unsupported inline switch tag '" + _tag + "' for member 'PreMatl'.");
                    }
                  }
                }
                finally {
                  br.EndScopedRead();
                  br.Position = _scopedEnd;
                }
                this.PreMatl.Add(_elem);
              }
            }
            br.AssertBytes("LTAM"u8);
            this.MatlSize = br.ReadUInt32();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class BwNodeSection {
          public void Write(IBinaryWriter bw) {
            {
              foreach (var _elem in this.PreMatl) {
                switch (_elem) {
                  case VsclPayload _typed: {
                    SchemaBinaryTagHelper.WriteReversedString(bw, "VSCL", 4);
                    var _sizePatch = bw.ReservePatch(IntegerType.UInt32);
                    var _scopedStart = bw.GetAbsolutePosition();
                    _typed.Write(bw);
                    var _subSize = bw.GetAbsolutePosition() - _scopedStart;
                    bw.ResolvePatch(_sizePatch, _subSize);
                    break;
                  }
                  default: {
                    throw new InvalidOperationException("Unsupported inline switch element '" + _elem + "' for member 'PreMatl'.");
                  }
                }
              }
            }
            bw.WriteBytes("LTAM"u8);
            bw.WriteUInt32(this.MatlSize);
          }
        }

        """);

    var diags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadPeekEndAndReverse : IBinaryConvertible {
          [RUntilEof]
          [SwitchOnElements<string>(TagCharCount = 4, PeekEndTag = true)]
          [SwitchCase("VSCL", typeof(Item))]
          public List<Item> MissingEndTag { get; } = [];

          [SwitchOnElements<string>(TagCharCount = 4, SizeType = IntegerType.UInt32, EndTag = "MATL", EndTagIncludesSize = true, PeekEndTag = true)]
          [SwitchCase("VSCL", typeof(Item))]
          public List<Item> PeekEndWithSize { get; } = [];

          [RUntilEof]
          [SwitchOnElements(IntegerType.UInt32, ReverseBytes = true)]
          [SwitchCase(1u, typeof(Item))]
          public List<Item> ReverseInt { get; } = [];
        }

        [BinarySchema]
        public sealed partial class Item : IBinaryConvertible { public byte V { get; set; } }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        diags,
        UnionValidator.INLINE_SWITCH_PEEK_END_TAG_REQUIRES_END_TAG_RULE.DiagnosticDescriptor,
        UnionValidator.INLINE_SWITCH_PEEK_END_TAG_INCLUDES_SIZE_CONFLICT_RULE.DiagnosticDescriptor,
        UnionValidator.INLINE_SWITCH_REVERSE_BYTES_REQUIRES_FIXED_STRING_TAG_RULE.DiagnosticDescriptor);
  }
}
