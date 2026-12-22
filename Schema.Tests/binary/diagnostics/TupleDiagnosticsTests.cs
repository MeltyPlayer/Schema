using System.Linq;

using NUnit.Framework;

using schema.binary.steps;
using schema.binary.validators;

using schema.binary.codegen;

namespace schema.binary.diagnostics;

internal class TupleDiagnosticsTests {
  [Test]
  public void TestValidTupleParsingSizeAndRemarks() {
    var structure = BinarySchemaTestUtil.ParseAll("""
                                                  using System.Numerics;
                                                  using schema.binary;
                                                  using schema.binary.attributes;

                                                  namespace foo.bar;

                                                  [BinarySchema]
                                                  public partial struct SubPair : IBinaryConvertible {
                                                    public ushort A { get; set; }
                                                    public ushort B { get; set; }
                                                  }

                                                  [BinarySchema]
                                                  public partial class Container : IBinaryConvertible {
                                                    public (int Count, uint Offset) Pair { get; set; }

                                                    [StructOfArrays]
                                                    [ElementCount(25)]
                                                    public (int Count, uint Offset)[] SoaPairs { get; set; } = [];

                                                    public ((byte Tag, byte Flags) Head, Vector3 Pos, SubPair Sub) Rich { get; set; }
                                                  }
                                                  """)[1];
    BinarySchemaTestUtil.AssertDiagnostics(structure.Diagnostics);

    var offsetsGen = new BinarySchemaOffsetsGenerator();
    var remarks = offsetsGen.Generate(structure);
    StringAssert.Contains("- 0x00: Pair (8 B, (I32 Count, U32 Offset))", remarks);
    StringAssert.Contains("- 0x08: SoaPairs (200 B, (I32 Count, U32 Offset)[25], SoA)", remarks);
    StringAssert.Contains("- 0xD0: Rich (18 B, ((U8 Tag, U8 Flags) Head, Vector3 Pos, SubPair Sub))", remarks);

    var steps = structure.ToBinarySteps();
    steps.TryToGetMemberOffsetsAndContainerSize(out _, out var size);
    Assert.AreEqual(8 + 25 * 8 + (2 + 12 + 4), size);
  }

  [Test]
  public void TestDisallowsBoolInsideTuple() {
    var structure = BinarySchemaTestUtil.ParseFirst("""
                                                    using schema.binary;

                                                    namespace foo.bar;

                                                    [BinarySchema]
                                                    public partial class Bad : IBinaryConvertible {
                                                      public (bool Flag, int Value) Pair { get; set; }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        TupleValidator.TUPLE_ELEMENT_BOOL_NOT_SUPPORTED_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestDisallowsStringAndSequenceInsideTuple() {
    var structure = BinarySchemaTestUtil.ParseFirst("""
                                                    using schema.binary;

                                                    namespace foo.bar;

                                                    [BinarySchema]
                                                    public partial class Bad : IBinaryConvertible {
                                                      public (string Name, int[] Items) Pair { get; set; }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        TupleValidator.TUPLE_ELEMENT_REQUIRES_ATTRIBUTES_RULE.DiagnosticDescriptor,
        TupleValidator.TUPLE_ELEMENT_REQUIRES_ATTRIBUTES_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestDisallowsNullableInnerElementInTuple() {
    var structure = BinarySchemaTestUtil.ParseAll("""
                                                  #nullable enable
                                                  using schema.binary;

                                                  namespace foo.bar;

                                                  [BinarySchema]
                                                  public partial class Child : IBinaryConvertible {
                                                    public int X { get; set; }
                                                  }

                                                  [BinarySchema]
                                                  public partial class Bad : IBinaryConvertible {
                                                    public (int? Count, Child? Sub) Pair { get; set; }
                                                  }
                                                  """).Last();
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        TupleValidator.TUPLE_ELEMENT_CANNOT_BE_NULLABLE_RULE.DiagnosticDescriptor,
        TupleValidator.TUPLE_ELEMENT_CANNOT_BE_NULLABLE_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestDisallowsUnsupportedStructInsideTuple() {
    var structure = BinarySchemaTestUtil.ParseFirst("""
                                                    using schema.binary;

                                                    namespace foo.bar;

                                                    public struct PlainStruct {
                                                      public int A;
                                                    }

                                                    [BinarySchema]
                                                    public partial class Bad : IBinaryConvertible {
                                                      public (PlainStruct S, int B) Pair { get; set; }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        TupleValidator.TUPLE_UNSUPPORTED_ELEMENT_TYPE_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestDisallowsChildOrContextWiredContainerInsideTuple() {
    var structure = BinarySchemaTestUtil.ParseAll("""
                                                  using schema.binary;
                                                  using schema.binary.attributes;

                                                  namespace foo.bar;

                                                  [BinarySchema]
                                                  public partial class ChildElem : IBinaryConvertible, IChildOf<Bad> {
                                                    public Bad Parent { get; set; }
                                                    public int X { get; set; }
                                                  }

                                                  [BinarySchema]
                                                  public partial class ContextElem : IBinaryConvertible {
                                                    [InjectFromContext]
                                                    public int Ctx { get; set; }
                                                    public int X { get; set; }
                                                  }

                                                  [BinarySchema]
                                                  public partial class Bad : IBinaryConvertible {
                                                    [ProvideToContext]
                                                    public int ProvidedCtx => 1;

                                                    public (ChildElem C, ContextElem D) Pair { get; set; }
                                                  }
                                                  """).Last();
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        TupleValidator.TUPLE_ELEMENT_CONTAINER_REQUIRES_UNSUPPORTED_WIRING_RULE.DiagnosticDescriptor,
        TupleValidator.TUPLE_ELEMENT_CONTAINER_REQUIRES_UNSUPPORTED_WIRING_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestDisallowsLowerConvertibilityContainerInsideTuple() {
    var structure = BinarySchemaTestUtil.ParseAll("""
                                                  using schema.binary;

                                                  namespace foo.bar;

                                                  [BinarySchema]
                                                  public partial class WriteOnlyElem : IBinarySerializable {
                                                    public int X { get; set; }
                                                  }

                                                  [BinarySchema]
                                                  public partial class Bad : IBinaryConvertible {
                                                    public (WriteOnlyElem W, int B) Pair { get; set; }
                                                  }
                                                  """).Last();
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        Rules.ContainerMemberBinaryConvertabilityNeedsToSatisfyParent);
  }

  [Test]
  public void TestDisallowsReadOnlyTupleContainingClass() {
    var structure = BinarySchemaTestUtil.ParseAll("""
                                                  using schema.binary;

                                                  namespace foo.bar;

                                                  [BinarySchema]
                                                  public partial class ElemClass : IBinaryConvertible {
                                                    public int X { get; set; }
                                                  }

                                                  [BinarySchema]
                                                  public partial class Bad : IBinaryConvertible {
                                                    public (ElemClass Elem, int Id) Pair { get; } = (new(), 1);
                                                  }
                                                  """).Last();
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        TupleValidator.READ_ONLY_TUPLE_CONTAINING_CLASS_NOT_SUPPORTED_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestDisallowsAttributePathTraversingIntoTupleAndNumberFormatOnTuple() {
    var structure = BinarySchemaTestUtil.ParseFirst("""
                                                    using schema.binary;
                                                    using schema.binary.attributes;

                                                    namespace foo.bar;

                                                    [BinarySchema]
                                                    public partial class Bad : IBinaryDeserializable {
                                                      [NumberFormat(NumberType.Half)]
                                                      public (int Count, uint Offset) Pair { get; set; }

                                                      [RElementCount(nameof(Pair.Count))]
                                                      public int[] Items { get; set; }
                                                    }
                                                    """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        Rules.UnexpectedAttribute,
        TupleValidator.TUPLE_FIELD_CANNOT_BE_REFERENCED_BY_ATTRIBUTE_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestSoaTupleValidation() {
    var structure = BinarySchemaTestUtil.ParseAll("""
                                                  using System;
                                                  using schema.binary;
                                                  using schema.binary.attributes;

                                                  namespace foo.bar;

                                                  [BinarySchema]
                                                  public partial class VarElem : IBinaryConvertible {
                                                    public int Len { get; set; }
                                                    [RElementCount(nameof(Len))]
                                                    public byte[] Bytes { get; set; } = [];
                                                  }

                                                  [BinarySchema]
                                                  public partial class BadSoa : IBinaryConvertible {
                                                    [StructOfArrays]
                                                    [ElementCount(4)]
                                                    public (Guid Id, uint Tag)[] GuidPairs { get; set; } = [];

                                                    [StructOfArrays]
                                                    [RUntilEof]
                                                    public (VarElem V, uint Tag)[] VarPairs { get; set; } = [];
                                                  }
                                                  """).Last();
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        StructOfArraysValidator.SOA_ELEMENT_UNSUPPORTED_RULE.DiagnosticDescriptor,
        StructOfArraysValidator.SOA_VARIABLE_LENGTH_REQUIRES_KNOWN_STRIDE_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestDisallowsDiConstructorContainerInsideTuple() {
    var structure = BinarySchemaTestUtil.ParseAll("""
                                                  using schema.binary;
                                                  using schema.binary.attributes;

                                                  namespace foo.bar;

                                                  [BinarySchema]
                                                  public partial class DiChild : IBinaryConvertible {
                                                    public DiChild([InjectFromContext] int scale) {
                                                      Scale = scale;
                                                    }
                                                    [Ignore]
                                                    public int Scale { get; }
                                                    public int Value { get; set; }
                                                  }

                                                  [BinarySchema]
                                                  public partial class BadHost : IBinaryConvertible {
                                                    [ProvideToContext]
                                                    public int Scale { get; set; }
                                                    public (DiChild Item, uint Tag) Pair { get; set; }
                                                  }
                                                  """).Last();
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        TupleValidator.TUPLE_ELEMENT_CONTAINER_REQUIRES_UNSUPPORTED_WIRING_RULE.DiagnosticDescriptor);
  }
}
