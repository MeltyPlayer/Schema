using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class WriteLogicAttributeTests {
  [Test]
  public void TestAttribute() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          public byte Field1 { get; set; }

          [ReadLogic]
          public void ReadCustom(IBinaryReader br) {}

          [WriteLogic]
          public void WriteCustom(IBinaryWriter bw) {}

          public byte Field2 { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Field1: 0x0<br/>
        ///     - ReadCustom: 0x1<br/>
        ///     - WriteCustom: (indeterminate)<br/>
        ///     - Field2: (indeterminate)<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            this.Field1 = br.ReadByte();
            this.ReadCustom(br);
            this.Field2 = br.ReadByte();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field1");
              bw.WriteByte(this.Field1);
              bw.MarkEndOfMember();
              this.WriteCustom(bw);
              bw.MarkStartOfMember("Field2");
              bw.WriteByte(this.Field2);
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
  public void TestInvalidSignatureReportsDiagnostic() {
    var structure = BinarySchemaTestUtil.ParseFirst(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [WriteLogic]
          public void BadWrite(int invalid) {}
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        WriteLogicValidator
            .WRITE_LOGIC_MUST_BE_USED_ON_A_METHOD_WITH_CORRECT_ARG
            .DiagnosticDescriptor);
  }
}

