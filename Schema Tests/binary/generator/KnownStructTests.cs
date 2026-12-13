using System;
using System.Linq;

using NUnit.Framework;


namespace schema.binary.text;

internal class KnownStructTests {
  private static readonly (string, int)[] KNOWN_STRUCT_AND_LENGTH_TEST_CASES = [
      ("Vector2", 2 * 4),
      ("Vector3", 3 * 4),
      ("Vector4", 4 * 4),
      ("Matrix3x2", 3 * 2 * 4),
      ("Matrix4x4", 4 * 4 * 4),
      ("Quaternion", 4 * 4),
      ("Guid", 16)
  ];

  private static readonly string[] KNOWN_STRUCT_TEST_CASES
      = KNOWN_STRUCT_AND_LENGTH_TEST_CASES.Select(e => e.Item1).ToArray();

  [Test]
  [TestCaseSource(nameof(KNOWN_STRUCT_AND_LENGTH_TEST_CASES))]
  public void TestSystemNumericsField((string, int) knownStructNameAndSize) {
    var (knownStructName, knownStructSize) = knownStructNameAndSize;
    BinarySchemaTestUtil.AssertGenerated(
        $$"""
          using System;
          using System.Numerics;
          using schema.binary;

          namespace foo.bar;

          [BinarySchema]
          public partial class Wrapper {
            public {{knownStructName}} Field { get; set; }
            public {{knownStructName}} PrivateField { get; private set; }
          }
          """,
        $$"""
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x{{2 * knownStructSize:X}} ({{2 * knownStructSize}} bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field ({{knownStructSize}} B, {{knownStructName}})<br/>
        ///     - 0x{{knownStructSize:X2}}: PrivateField ({{knownStructSize}} B, {{knownStructName}})<br/>
        /// </remarks>
        public partial class Wrapper {
          public const int SCHEMA_SIZE = 0x{{2 * knownStructSize:X}};
        }

        """,
        $$"""
          using System;
          using schema.binary;

          namespace foo.bar;

          public partial class Wrapper {
            public void Read(IBinaryReader br) {
              this.Field = br.Read{{knownStructName}}();
              this.PrivateField = br.Read{{knownStructName}}();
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
                bw.Write{{knownStructName}}(this.Field);
                bw.MarkEndOfMember();
                bw.MarkStartOfMember("PrivateField");
                bw.Write{{knownStructName}}(this.PrivateField);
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
  [TestCaseSource(nameof(KNOWN_STRUCT_TEST_CASES))]
  public void TestSystemNumericsNullableField(string knownStructName) {
    var sizeBytes = KNOWN_STRUCT_AND_LENGTH_TEST_CASES.Single(x => x.Item1 == knownStructName).Item2;
    BinarySchemaTestUtil.AssertGenerated(
        $$"""
          using System;
          using System.Numerics;
          using schema.binary;
          using schema.binary.attributes;

          namespace foo.bar;

          [BinarySchema]
          public partial class Wrapper {
            [If(IntegerType.Byte)]
            public {{knownStructName}}? Field { get; set; }
          }
          """,
        $$"""
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x1 / 1 byte)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: If (Immediate) (1 B, U8 -&gt; bool)<br/>
        ///     - 0x01: Field ({{sizeBytes}} B, {{knownStructName}}, if Immediate)<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        $$"""
          using System;
          using schema.binary;

          namespace foo.bar;

          public partial class Wrapper {
            public void Read(IBinaryReader br) {
              {
                var b = br.ReadByte() != 0;
                if (b) {
                  this.Field = br.Read{{knownStructName}}();
                }
                else {
                  this.Field = null;
                }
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
                bw.WriteByte((byte) (this.Field != null ? 1 : 0));
                if (this.Field != null) {
                  bw.MarkStartOfMember("Field");
                  bw.Write{{knownStructName}}(this.Field.Value);
                  bw.MarkEndOfMember();
                }
                else {
                  bw.MarkStartOfMember("Field");
                  bw.MarkEndOfMember();
                }
              }
              finally {
                bw.PopContainerScope();
              }
            }
          }

          """);
  }

  [Test]
  [TestCaseSource(nameof(KNOWN_STRUCT_TEST_CASES))]
  public void TestSystemNumericsReadonlyArray(string knownStructName)
    => BinarySchemaTestUtil.AssertGenerated(
        $$"""
          using System;
          using System.Numerics;
          using schema.binary;

          namespace foo.bar;

          [BinarySchema]
          public partial class Wrapper {
            public {{knownStructName}}[] Field { get; }
          }
          """,
        $$"""
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, {{knownStructName}}[])<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        $$"""
          using System;
          using schema.binary;

          namespace foo.bar;

          public partial class Wrapper {
            public void Read(IBinaryReader br) {
              br.Read{{knownStructName}}s(this.Field);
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
                bw.Write{{knownStructName}}s(this.Field);
                bw.MarkEndOfMember();
              }
              finally {
                bw.PopContainerScope();
              }
            }
          }

          """);

  [Test]
  [TestCaseSource(nameof(KNOWN_STRUCT_AND_LENGTH_TEST_CASES))]
  public void TestSystemNumericsUntilEndOfStreamArray(
      (string, int) knownStructNameAndLength) {
    var (knownStructName, knownStructLength) = knownStructNameAndLength;

    var sizeLog2 = Math.Log2(knownStructLength);
    var sizeDivisionText = (sizeLog2 % 1 == 0)
        ? $" >> {sizeLog2}"
        : $" / {knownStructLength}";

    BinarySchemaTestUtil.AssertGenerated(
        $$"""
          using System;
          using System.Numerics;
          using schema.binary;
          using schema.binary.attributes;

          namespace foo.bar;

          [BinarySchema]
          public partial class Wrapper {
            [RUntilEof]
            public {{knownStructName}}[] Field { get; set; }
          }
          """,
          $$"""
          namespace foo.bar;

          /// <remarks>
          ///   Size: variable (min 0x0 / 0 bytes)<br/>
          ///<br/>
          ///   Offsets:<br/>
          ///     - 0x00: Field (variable, {{knownStructName}}[])<br/>
          /// </remarks>
          public partial class Wrapper;

          """,
        $$"""
          using System;
          using System.Collections.Generic;
          using schema.binary;

          namespace foo.bar;

          public partial class Wrapper {
            public void Read(IBinaryReader br) {
              this.Field = br.Read{{knownStructName}}s((br.Length - br.Position){{sizeDivisionText}});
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
                bw.Write{{knownStructName}}s(this.Field);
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
  [TestCaseSource(nameof(KNOWN_STRUCT_AND_LENGTH_TEST_CASES))]
  public void TestSystemNumericsList((string, int) knownStructNameAndSize) {
    var (knownStructName, knownStructSize) = knownStructNameAndSize;
    BinarySchemaTestUtil.AssertGenerated(
        $$"""
          using System;
          using System.Collections.Generic;
          using System.Numerics;
          using schema.binary;
          using schema.binary.attributes;

          namespace foo.bar;

          [BinarySchema]
          public partial class Wrapper {
            [ElementCount(10)]
            public List<{{knownStructName}}> Field { get; set; }
          }
          """,
          $$"""
          namespace foo.bar;

          /// <remarks>
          ///   Size: 0x{{10*knownStructSize:X}} ({{10*knownStructSize}} bytes)<br/>
          ///<br/>
          ///   Offsets:<br/>
          ///     - 0x00: Field ({{10*knownStructSize}} B, {{knownStructName}}[10])<br/>
          /// </remarks>
          public partial class Wrapper {
            public const int SCHEMA_SIZE = 0x{{10*knownStructSize:X}};
          }

          """,
        $$"""
          using System;
          using schema.binary;
          using schema.util.sequences;

          namespace foo.bar;

          public partial class Wrapper {
            public void Read(IBinaryReader br) {
              SequencesUtil.ResizeSequenceInPlace(this.Field, 10);
              br.Read{{knownStructName}}s(this.Field.AsSpan());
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
                bw.Write{{knownStructName}}s(this.Field.AsSpan());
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
  public void TestColumnMajorMatrix4x4And3x2AndSequence() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class MatrixHolder : IBinaryConvertible {
          [ColumnMajor]
          public Matrix4x4 Mat4 { get; set; }

          [ColumnMajor]
          public Matrix3x2 Mat3x2 { get; set; }

          [ElementCount(2)]
          [ColumnMajor]
          public Matrix4x4[] Mats { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0xD8 (216 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Mat4 (64 B, Matrix4x4, column-major)<br/>
        ///     - 0x40: Mat3x2 (24 B, Matrix3x2, column-major)<br/>
        ///     - 0x58: Mats (128 B, Matrix4x4[2], column-major)<br/>
        /// </remarks>
        public partial class MatrixHolder {
          public const int SCHEMA_SIZE = 0xD8;
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class MatrixHolder {
          public void Read(IBinaryReader br) {
            this.Mat4 = System.Numerics.Matrix4x4.Transpose(br.ReadMatrix4x4());
            this.Mat3x2 = br.ReadMatrix3x2Transposed();
            this.Mats = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Mats, 2);
            for (var i = 0; i < this.Mats.Length; ++i) {
              this.Mats[i] = System.Numerics.Matrix4x4.Transpose(br.ReadMatrix4x4());
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class MatrixHolder {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Mat4");
              bw.WriteMatrix4x4(System.Numerics.Matrix4x4.Transpose(this.Mat4));
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Mat3x2");
              bw.WriteMatrix3x2Transposed(this.Mat3x2);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Mats");
              foreach (var e in this.Mats) {
                bw.WriteMatrix4x4(System.Numerics.Matrix4x4.Transpose(e));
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
  public void TestColumnMajorOnNonMatrixProducesDiagnostic() {
    var parsed = BinarySchemaTestUtil.ParseFirst(
        """
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class InvalidColMajor : IBinaryConvertible {
          [ColumnMajor]
          public Vector3 Vec { get; set; }
        }
        """);

    BinarySchemaTestUtil.AssertDiagnostics(
        parsed.Diagnostics,
        validators.FloatAttributesCanOnlyBeUsedOnFloatsValidator
                  .COLUMN_MAJOR_CAN_ONLY_BE_USED_ON_MATRICES_RULE
                  .DiagnosticDescriptor);
  }

  [Test]
  public void TestVectorNumberFormatCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class FormattedVectors {
          [NumberFormat(NumberType.Half)]
          public Vector3 HalfVec { get; set; }

          [NumberFormat(NumberType.UNorm8)]
          public Vector4 ByteColor { get; set; }

          [NumberFormat(NumberType.SNorm16)]
          [RUntilEof]
          public Vector2[] Uvs { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0xA / 10 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: HalfVec (6 B, Vector3 (F16))<br/>
        ///     - 0x06: ByteColor (4 B, Vector4 (UNorm8))<br/>
        ///     - 0x0A: Uvs (variable, Vector2[], SNorm16)<br/>
        /// </remarks>
        public partial class FormattedVectors;

        """,
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;

        namespace foo.bar;

        public partial class FormattedVectors {
          public void Read(IBinaryReader br) {
            this.HalfVec = br.ReadVector3(NumberType.Half);
            this.ByteColor = br.ReadVector4(NumberType.UNorm8);
            this.Uvs = new System.Numerics.Vector2[(br.Length - br.Position) >> 2];
            for (var i = 0; i < this.Uvs.Length; ++i) {
              this.Uvs[i] = br.ReadVector2(NumberType.SNorm16);
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class FormattedVectors {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("HalfVec");
              bw.WriteVector3(this.HalfVec, NumberType.Half);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("ByteColor");
              bw.WriteVector4(this.ByteColor, NumberType.UNorm8);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Uvs");
              foreach (var e in this.Uvs) {
                bw.WriteVector2(e, NumberType.SNorm16);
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
  public void TestVariableWidthNumberFormatOnVectorProducesDiagnostic() {
    var parsed = BinarySchemaTestUtil.ParseFirst(
        """
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class InvalidVectorVarInt : IBinaryConvertible {
          [NumberFormat(NumberType.ULeb128)]
          public Vector3 Vec { get; set; }
        }
        """);

    BinarySchemaTestUtil.AssertDiagnostics(
        parsed.Diagnostics,
        validators.FloatAttributesCanOnlyBeUsedOnFloatsValidator
                  .VECTOR_NUMBER_FORMAT_CANNOT_BE_VARIABLE_WIDTH_RULE
                  .DiagnosticDescriptor);
  }

  [Test]
  public void TestNumberFormatOnMatrixAndGuidProducesDiagnostic() {
    var matrixParsed = BinarySchemaTestUtil.ParseFirst(
        """
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class InvalidMatrixFormat : IBinaryConvertible {
          [NumberFormat(NumberType.Half)]
          public Matrix4x4 Mat { get; set; }
        }
        """);

    BinarySchemaTestUtil.AssertDiagnostics(
        matrixParsed.Diagnostics,
        Rules.UnexpectedAttribute);

    var guidParsed = BinarySchemaTestUtil.ParseFirst(
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class InvalidGuidFormat : IBinaryConvertible {
          [NumberFormat(NumberType.Half)]
          public Guid Id { get; set; }
        }
        """);

    BinarySchemaTestUtil.AssertDiagnostics(
        guidParsed.Diagnostics,
        Rules.UnexpectedAttribute);
  }
}