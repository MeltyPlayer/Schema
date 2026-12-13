using NUnit.Framework;

namespace schema.binary.text;

internal class PrimitiveGeneratorTests {
  [Test]
  [TestCase("byte", "Byte", 1)]
  [TestCase("sbyte", "SByte", 1)]
  [TestCase("short", "Int16", 2)]
  public void TestBasicPrimitive(string primitiveType, string primitiveLabel, int size) {
    var wireLabel = primitiveLabel switch {
        "Byte"  => "U8",
        "SByte" => "I8",
        "Int16" => "I16",
        _       => primitiveLabel,
    };
    BinarySchemaTestUtil.AssertGenerated(
        $$"""
          using schema.binary;

          namespace foo.bar;
           
          [BinarySchema]
          public partial class Wrapper {
            public {{primitiveType}} Field { get; set; }
            public {{primitiveType}} ReadonlyField { get; }
          }
          """,
          $$"""
          namespace foo.bar;

          /// <remarks>
          ///   Size: 0x{{2*size:X}} ({{2*size}} bytes)<br/>
          ///<br/>
          ///   Offsets:<br/>
          ///     - 0x00: Field ({{size}} B, {{wireLabel}})<br/>
          ///     - 0x{{size:X2}}: ReadonlyField ({{size}} B, {{wireLabel}})<br/>
          /// </remarks>
          public partial class Wrapper {
            public const int SCHEMA_SIZE = 0x{{2*size:X}};
          }

          """,
        $$"""
          using System;
          using schema.binary;

          namespace foo.bar;

          public partial class Wrapper {
            public void Read(IBinaryReader br) {
              this.Field = br.Read{{primitiveLabel}}();
              br.Assert{{primitiveLabel}}(this.ReadonlyField);
            }
          }

          """,
        $$"""
          using System;
          using schema.binary;

          namespace foo.bar;

          public partial class Wrapper {
            public void Write(IBinaryWriter bw) {
              bw.PushContainerScope();
              try {
                bw.MarkStartOfMember("Field");
                bw.Write{{primitiveLabel}}(this.Field);
                bw.MarkEndOfMember();
                bw.MarkStartOfMember("ReadonlyField");
                bw.Write{{primitiveLabel}}(this.ReadonlyField);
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
  [TestCase("int", "Int24", 3, false)]
  [TestCase("float", "Half", 2, false)]
  public void TestSpecialPrimitive(string primitiveType,
                                   string primitiveLabel,
                                   int size,
                                   bool expectCast) {
    var schemaNumberTypeText = $"NumberType.{primitiveLabel}";
    var castText = expectCast ? $"({primitiveType}) " : "";
    var wireLabel = primitiveLabel switch {
        "Int24" => "I24 -&gt; int",
        "Half"  => "F16 -&gt; float",
        _       => primitiveLabel,
    };

    BinarySchemaTestUtil.AssertGenerated(
        $$"""
          using schema.binary;
          using schema.binary.attributes;
          
          namespace foo.bar;
           
          [BinarySchema]
          public partial class Wrapper {
            [NumberFormat({{schemaNumberTypeText}})]
            public {{primitiveType}} Field { get; set; }

            [NumberFormat({{schemaNumberTypeText}})]
            public {{primitiveType}} ReadonlyField { get; }
            
            [NumberFormat({{schemaNumberTypeText}})]
            public readonly {{primitiveType}}[] ArrayField = new {{primitiveType}}[5];
          }
          """,
          $$"""
          namespace foo.bar;

          /// <remarks>
          ///   Size: variable (min 0x{{2 * size:X}} / {{2 * size}} bytes)<br/>
          ///<br/>
          ///   Offsets:<br/>
          ///     - 0x00: Field ({{size}} B, {{wireLabel}})<br/>
          ///     - 0x{{size:X2}}: ReadonlyField ({{size}} B, {{wireLabel}})<br/>
          ///     - 0x{{2*size:X2}}: ArrayField (variable, {{wireLabel}}[])<br/>
          /// </remarks>
          public partial class Wrapper;

          """,
        $$"""
          using System;
          using schema.binary;

          namespace foo.bar;

          public partial class Wrapper {
            public void Read(IBinaryReader br) {
              this.Field = {{castText}}br.Read{{primitiveLabel}}();
              br.Assert{{primitiveLabel}}({{castText}}this.ReadonlyField);
              for (var i = 0; i < this.ArrayField.Length; ++i) {
                this.ArrayField[i] = {{castText}}br.Read{{primitiveLabel}}();
              }
            }
          }

          """,
        $$"""
          using System;
          using schema.binary;

          namespace foo.bar;

          public partial class Wrapper {
            public void Write(IBinaryWriter bw) {
              bw.PushContainerScope();
              try {
                bw.MarkStartOfMember("Field");
                bw.Write{{primitiveLabel}}({{castText}}this.Field);
                bw.MarkEndOfMember();
                bw.MarkStartOfMember("ReadonlyField");
                bw.Write{{primitiveLabel}}({{castText}}this.ReadonlyField);
                bw.MarkEndOfMember();
                bw.MarkStartOfMember("ArrayField");
                for (var i = 0; i < this.ArrayField.Length; ++i) {
                  bw.Write{{primitiveLabel}}({{castText}}this.ArrayField[i]);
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
  public void TestInt24AndUInt24Capabilities() {
    Assert.That(IntegerType.Int24.CanAcceptAnInt32(), Is.False);
    Assert.That(IntegerType.UInt24.CanAcceptAnInt32(), Is.False);
    Assert.That(IntegerType.Int24.CanBeStoredInAnInt32(), Is.True);
    Assert.That(IntegerType.UInt24.CanBeStoredInAnInt32(), Is.True);
  }

  [Test]
  public void TestHalfUnderlyingPrimitiveTypeAndGetTypeName() {
    Assert.That(
        SchemaPrimitiveType.Half.GetUnderlyingPrimitiveType(),
        Is.EqualTo(SchemaPrimitiveType.Single));

    Assert.That(
        SchemaGeneratorUtil.GetTypeName(NumberType.Int24),
        Is.EqualTo("int"));
    Assert.That(
        SchemaGeneratorUtil.GetTypeName(NumberType.UInt24),
        Is.EqualTo("uint"));
    Assert.That(
        SchemaGeneratorUtil.GetTypeName(NumberType.SNorm8),
        Is.EqualTo("float"));
    Assert.That(
        SchemaGeneratorUtil.GetTypeName(NumberType.UNorm8),
        Is.EqualTo("float"));
    Assert.That(
        SchemaGeneratorUtil.GetTypeName(NumberType.SNorm16),
        Is.EqualTo("float"));
    Assert.That(
        SchemaGeneratorUtil.GetTypeName(NumberType.UNorm16),
        Is.EqualTo("float"));
  }
}