using NUnit.Framework;


namespace schema.binary.text;

internal class BooleanGeneratorTests {
  [Test]
  [TestCase("byte", "Byte", 1, true)]
  [TestCase("short", "Int16", 2, true)]
  [TestCase("int", "Int32", 4, false)]
  public void TestEachType(string primitiveType,
                           string primitiveLabel,
                           int bytesPerBool,
                           bool expectCast) {
    var schemaIntegerType = $"IntegerType.{primitiveLabel}";
    var castText = expectCast ? $"({primitiveType}) " : "";

    var wireLabel = primitiveLabel switch {
        "Byte"  => "U8",
        "Int16" => "I16",
        "Int32" => "I32",
        _       => primitiveLabel,
    };

    BinarySchemaTestUtil.AssertGenerated(
        $$"""

          using schema.binary;
          using schema.binary.attributes;

          namespace foo.bar;

          [BinarySchema]
          public partial class Wrapper {
            [IntegerFormat({{schemaIntegerType}})]
            public bool Field { get; set; }
          
            [IntegerFormat({{schemaIntegerType}})]
            public bool ReadonlyField { get; }
          }
          """,
        $$"""
          namespace foo.bar;

          /// <remarks>
          ///   Size: 0x{{2 * bytesPerBool:X}} ({{2 * bytesPerBool}} bytes)<br/>
          ///<br/>
          ///   Offsets:<br/>
          ///     - 0x00: Field ({{bytesPerBool}} B, {{wireLabel}} -&gt; bool)<br/>
          ///     - 0x{{bytesPerBool:X2}}: ReadonlyField ({{bytesPerBool}} B, {{wireLabel}} -&gt; bool)<br/>
          /// </remarks>
          public partial class Wrapper {
            public const int SCHEMA_SIZE = 0x{{2*bytesPerBool:X}};
          }

          """,
        $$"""
          using System;
          using schema.binary;

          namespace foo.bar;

          public partial class Wrapper {
            public void Read(IBinaryReader br) {
              this.Field = br.Read{{primitiveLabel}}() != 0;
              br.Assert{{primitiveLabel}}({{castText}}{{(expectCast ? "(" : "")}}this.ReadonlyField ? 1 : 0{{(expectCast ? ")" : "")}});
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
                bw.Write{{primitiveLabel}}({{castText}}{{(expectCast ? "(" : "")}}this.Field ? 1 : 0{{(expectCast ? ")" : "")}});
                bw.MarkEndOfMember();
                bw.MarkStartOfMember("ReadonlyField");
                bw.Write{{primitiveLabel}}({{castText}}{{(expectCast ? "(" : "")}}this.ReadonlyField ? 1 : 0{{(expectCast ? ")" : "")}});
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
  public void TestByteArray() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ByteWrapper {
          [ElementCount(4)]
          [IntegerFormat(IntegerType.Byte)]
          public bool[] Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x4 (4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (4 B, U8 -&gt; bool[4])<br/>
        /// </remarks>
        public partial class ByteWrapper {
          public const int SCHEMA_SIZE = 0x4;
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class ByteWrapper {
          public void Read(IBinaryReader br) {
            this.Field = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Field, 4);
            for (var i = 0; i < this.Field.Length; ++i) {
              this.Field[i] = br.ReadByte() != 0;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ByteWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              for (var i = 0; i < this.Field.Length; ++i) {
                bw.WriteByte((byte) (this.Field[i] ? 1 : 0));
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
}