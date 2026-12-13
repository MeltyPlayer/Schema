using NUnit.Framework;

using schema.binary.attributes;


namespace schema.binary;

public partial class SchemaStructureParserTests {
  [Test]
  public void TestByte() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper {
                                                        public byte field;
                                                      }
                                                    }
                                                    """);

    Assert.IsEmpty(structure.Diagnostics);

    Assert.AreEqual("foo.bar", structure.Type.NamespaceBlockLabel);
    Assert.AreEqual("ByteWrapper", structure.Type.Name);

    Assert.AreEqual(1, structure.Members.Count);

    var field = structure.Members[0] as ISchemaValueMember;
    Assert.AreEqual("field", field.Name);

    var memberType = field.MemberType;
    var primitiveType = (memberType as IPrimitiveMemberType)!;
    Assert.AreEqual(SchemaPrimitiveType.Byte, primitiveType.PrimitiveType);
    Assert.AreEqual(false, primitiveType.IsReadOnly);
    Assert.AreEqual(false, primitiveType.UseAltFormat);
    Assert.AreEqual(SchemaNumberType.Undefined, primitiveType.AltFormat);
  }

  [Test]
  public void TestSByte() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class SByteWrapper {
                                                        public sbyte field;
                                                      }
                                                    }
                                                    """);

    Assert.IsEmpty(structure.Diagnostics);

    Assert.AreEqual("foo.bar", structure.Type.NamespaceBlockLabel);
    Assert.AreEqual("SByteWrapper", structure.Type.Name);

    Assert.AreEqual(1, structure.Members.Count);

    var field = structure.Members[0] as ISchemaValueMember;
    Assert.AreEqual("field", field.Name);

    var memberType = field.MemberType;
    var primitiveType = (memberType as IPrimitiveMemberType)!;
    Assert.AreEqual(SchemaPrimitiveType.SByte, primitiveType.PrimitiveType);
    Assert.AreEqual(false, primitiveType.IsReadOnly);
    Assert.AreEqual(false, primitiveType.UseAltFormat);
    Assert.AreEqual(SchemaNumberType.Undefined, primitiveType.AltFormat);
  }

  [Test]
  public void TestInt16() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class Int16Wrapper {
                                                        public short field;
                                                      }
                                                    }
                                                    """);

    Assert.IsEmpty(structure.Diagnostics);

    Assert.AreEqual("foo.bar", structure.Type.NamespaceBlockLabel);
    Assert.AreEqual("Int16Wrapper", structure.Type.Name);

    Assert.AreEqual(1, structure.Members.Count);

    var field = structure.Members[0] as ISchemaValueMember;
    Assert.AreEqual("field", field.Name);

    var memberType = field.MemberType;
    var primitiveType = (memberType as IPrimitiveMemberType)!;
    Assert.AreEqual(SchemaPrimitiveType.Int16, primitiveType.PrimitiveType);
    Assert.AreEqual(false, primitiveType.IsReadOnly);
    Assert.AreEqual(false, primitiveType.UseAltFormat);
    Assert.AreEqual(SchemaNumberType.Undefined, primitiveType.AltFormat);
  }

  [Test]
  public void TestEnum() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;
                                                    using schema.binary.attributes;

                                                    namespace foo.bar {
                                                      public enum ValueType {
                                                        A,
                                                        B,
                                                        C
                                                      }
                                                    
                                                      [BinarySchema]
                                                      public partial class EnumWrapper {
                                                        [IntegerFormat(SchemaIntegerType.UInt16)]
                                                        public ValueType field;
                                                      }
                                                    }
                                                    """);

    Assert.IsEmpty(structure.Diagnostics);

    Assert.AreEqual("foo.bar", structure.Type.NamespaceBlockLabel);
    Assert.AreEqual("EnumWrapper", structure.Type.Name);

    Assert.AreEqual(1, structure.Members.Count);

    var field = structure.Members[0] as ISchemaValueMember;
    Assert.AreEqual("field", field.Name);

    var memberType = field.MemberType;
    var primitiveType = (memberType as IPrimitiveMemberType)!;
    Assert.AreEqual(SchemaPrimitiveType.Enum, primitiveType.PrimitiveType);
    Assert.AreEqual(false, primitiveType.IsReadOnly);
    Assert.AreEqual(true, primitiveType.UseAltFormat);
    Assert.AreEqual(SchemaNumberType.UInt16, primitiveType.AltFormat);
  }

  [Test]
  public void TestConstArray() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public class ArrayWrapper {
                                                        public readonly int[] field;
                                                      }
                                                    }
                                                    """);

    Assert.IsEmpty(structure.Diagnostics);

    var field = structure.Members[0] as ISchemaValueMember;
    Assert.AreEqual("field", field.Name);

    var memberType = field.MemberType;
    var arrayType = (memberType as ISequenceMemberType)!;
    Assert.AreEqual(SequenceType.MUTABLE_ARRAY,
                    arrayType.SequenceType);
    Assert.AreEqual(SequenceCountType.ReadOnly,
                    arrayType.LengthSourceType);

    var primitiveType = (arrayType.ElementType as IPrimitiveMemberType)!;
    Assert.AreEqual(SchemaPrimitiveType.Int32, primitiveType.PrimitiveType);
    Assert.AreEqual(false, primitiveType.IsReadOnly);
    Assert.AreEqual(false, primitiveType.UseAltFormat);
    Assert.AreEqual(SchemaNumberType.Undefined, primitiveType.AltFormat);
  }

  [Test]
  public void TestConstCharArray() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public class CharWrapper {
                                                        public readonly char[] field;
                                                      }
                                                    }
                                                    """);

    Assert.IsEmpty(structure.Diagnostics);

    var field = structure.Members[0] as ISchemaValueMember;
    Assert.AreEqual("field", field.Name);

    var memberType = field.MemberType;
    var arrayType = (memberType as ISequenceMemberType)!;
    Assert.AreEqual(SequenceType.MUTABLE_ARRAY,
                    arrayType.SequenceType);
    Assert.AreEqual(SequenceCountType.ReadOnly,
                    arrayType.LengthSourceType);

    var primitiveType = (arrayType.ElementType as IPrimitiveMemberType)!;
    Assert.AreEqual(SchemaPrimitiveType.Char, primitiveType.PrimitiveType);
    Assert.AreEqual(false, primitiveType.IsReadOnly);
    Assert.AreEqual(false, primitiveType.UseAltFormat);
    Assert.AreEqual(SchemaNumberType.Undefined, primitiveType.AltFormat);
  }

  [Test]
  public void TestField() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper {
                                                        public byte field;
                                                      }
                                                    }
                                                    """);

    Assert.IsEmpty(structure.Diagnostics);

    Assert.AreEqual("foo.bar", structure.Type.NamespaceBlockLabel);
    Assert.AreEqual("ByteWrapper", structure.Type.Name);

    Assert.AreEqual(1, structure.Members.Count);

    var field = structure.Members[0] as ISchemaValueMember;
    Assert.AreEqual("field", field.Name);

    var memberType = field.MemberType;
    var primitiveType = (memberType as IPrimitiveMemberType)!;
    Assert.AreEqual(SchemaPrimitiveType.Byte, primitiveType.PrimitiveType);
    Assert.AreEqual(false, primitiveType.IsReadOnly);
    Assert.AreEqual(false, primitiveType.UseAltFormat);
    Assert.AreEqual(SchemaNumberType.Undefined, primitiveType.AltFormat);
  }

  [Test]
  public void TestProperty() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper {
                                                        public byte Field { get; set; }
                                                      }
                                                    }
                                                    """);

    Assert.IsEmpty(structure.Diagnostics);

    Assert.AreEqual("foo.bar", structure.Type.NamespaceBlockLabel);
    Assert.AreEqual("ByteWrapper", structure.Type.Name);

    Assert.AreEqual(1, structure.Members.Count);

    var field = structure.Members[0] as ISchemaValueMember;
    Assert.AreEqual("Field", field.Name);

    var memberType = field.MemberType;
    var primitiveType = (memberType as IPrimitiveMemberType)!;
    Assert.AreEqual(SchemaPrimitiveType.Byte, primitiveType.PrimitiveType);
    Assert.AreEqual(false, primitiveType.IsReadOnly);
    Assert.AreEqual(false, primitiveType.UseAltFormat);
    Assert.AreEqual(SchemaNumberType.Undefined, primitiveType.AltFormat);
  }

  [Test]
  public void TestReadonlyPrimitiveField() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper {
                                                        public readonly byte field;
                                                      }
                                                    }
                                                    """);

    Assert.IsEmpty(structure.Diagnostics);

    Assert.AreEqual("foo.bar", structure.Type.NamespaceBlockLabel);
    Assert.AreEqual("ByteWrapper", structure.Type.Name);

    Assert.AreEqual(1, structure.Members.Count);

    var field = structure.Members[0] as ISchemaValueMember;
    Assert.AreEqual("field", field.Name);

    var memberType = field.MemberType;
    var primitiveType = (memberType as IPrimitiveMemberType)!;
    Assert.AreEqual(SchemaPrimitiveType.Byte, primitiveType.PrimitiveType);
    Assert.AreEqual(true, primitiveType.IsReadOnly);
    Assert.AreEqual(false, primitiveType.UseAltFormat);
    Assert.AreEqual(SchemaNumberType.Undefined, primitiveType.AltFormat);
  }

  [Test]
  public void TestReadonlyPrimitiveProperty() {
    var structure = BinarySchemaTestUtil.ParseFirst("""

                                                    using schema.binary;

                                                    namespace foo.bar {
                                                      [BinarySchema]
                                                      public partial class ByteWrapper {
                                                        public byte Field { get; }
                                                      }
                                                    }
                                                    """);

    Assert.IsEmpty(structure.Diagnostics);

    Assert.AreEqual("foo.bar", structure.Type.NamespaceBlockLabel);
    Assert.AreEqual("ByteWrapper", structure.Type.Name);

    Assert.AreEqual(1, structure.Members.Count);

    var field = structure.Members[0] as ISchemaValueMember;
    Assert.AreEqual("Field", field.Name);

    var memberType = field.MemberType;
    var primitiveType = (memberType as IPrimitiveMemberType)!;
    Assert.AreEqual(SchemaPrimitiveType.Byte, primitiveType.PrimitiveType);
    Assert.AreEqual(true, primitiveType.IsReadOnly);
    Assert.AreEqual(false, primitiveType.UseAltFormat);
    Assert.AreEqual(SchemaNumberType.Undefined, primitiveType.AltFormat);
  }
}