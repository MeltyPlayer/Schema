using NUnit.Framework;


namespace schema.binary.attributes;

internal partial class StringLengthAttributeTests {
  [Test]
  [TestCase("UInt32", 4, "U32", "ReadUInt32", "WriteUInt32", "(uint) ")]
  [TestCase("Byte", 1, "U8", "ReadByte", "WriteByte", "(byte) ")]
  public void TestImmediateLength(
      string integerTypeName,
      int sizeBytes,
      string typeLabel,
      string readMethod,
      string writeMethod,
      string writeCast) {
    var byteWord = sizeBytes == 1 ? "byte" : "bytes";
    BinarySchemaTestUtil.AssertGenerated(
        $$"""

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ImmediateLengthWrapper : IBinaryConvertible {
          [CharCount(IntegerType.{{integerTypeName}})]
          public string Field { get; set; }
        }
        """,
        $$"""
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x{{sizeBytes:X}} / {{sizeBytes}} {{byteWord}})<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field.Length ({{sizeBytes}} B, {{typeLabel}})<br/>
        ///     - 0x{{sizeBytes:X2}}: Field (variable, ASCII)<br/>
        /// </remarks>
        public partial class ImmediateLengthWrapper;

        """,
        $$"""
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ImmediateLengthWrapper {
          public void Read(IBinaryReader br) {
            {
              var l = br.{{readMethod}}();
              this.Field = br.ReadString(l);
            }
          }
        }

        """,
        $$"""
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ImmediateLengthWrapper {
          public void Write(IBinaryWriter bw) {
            bw.{{writeMethod}}({{writeCast}}this.Field.Length);
            bw.WriteString(this.Field);
          }
        }

        """);
  }
}