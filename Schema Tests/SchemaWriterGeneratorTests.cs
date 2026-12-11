using NUnit.Framework;


namespace schema.binary.text;

public class SchemaWriterGeneratorTests {
  [SetUp]
  public void Setup() { }

  [Test]
  public void TestByte() {
    this.AssertGenerated_(
        """
        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class ByteWrapper {
          public byte Field { get; }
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
              bw.WriteByte(this.Field);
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
  public void TestSByte() {
    this.AssertGenerated_(
        """

        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class SByteWrapper {
          public sbyte Field { get; }
        }
        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SByteWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteSByte(this.Field);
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
  public void TestInt16() {
    this.AssertGenerated_(
        """

        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class ShortWrapper {
          public short Field { get; }
        }
        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ShortWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteInt16(this.Field);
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
  public void TestConstArray() {
    this.AssertGenerated_(
        """

        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class ArrayWrapper {
          public readonly int[] field;
        }
        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ArrayWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("field");
              bw.WriteInt32s(this.field);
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
  public void TestArrayOtherMemberLength() {
    this.AssertGenerated_(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ArrayWrapper {
          private int length;
        
          [RSequenceLength(nameof(length))]
          public int[] field;
        }
        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ArrayWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("length");
              bw.WriteInt32(this.length);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("field");
              bw.WriteInt32s(this.field);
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
  public void TestNestedClass() {
    this.AssertGenerated_(
        """

        using schema.binary;

        namespace foo.bar;

        static internal partial class Parent {
          protected partial class Middle {
            public enum ValueEnum : int {
              A, B
            }
        
            [BinarySchema]
            private partial class Wrapper {
              public int length;
              [IntegerFormat(SchemaIntegerType.Int32)]
              public ValueEnum value;
            }
          }
        }
        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        static internal partial class Parent {
          protected partial class Middle {
            private partial class Wrapper {
              public void Write(IBinaryWriter bw) {
                bw.PushContainerScope();
                try {
                  bw.MarkStartOfMember("length");
                  bw.WriteInt32(this.length);
                  bw.MarkEndOfMember();
                  bw.MarkStartOfMember("value");
                  bw.WriteInt32((int) this.value);
                  bw.MarkEndOfMember();
                }
                finally {
                  bw.PopContainerScope();
                }
              }
            }
          }
        }

        """);
  }

  [Test]
  public void TestConstCharArray() {
    this.AssertGenerated_(
        """

        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class CharWrapper {
          public char[] Array { get; }
        }
        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class CharWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Array");
              bw.WriteChars(this.Array);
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
  public void TestField() {
    this.AssertGenerated_(
        """

        using schema.binary;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class ShortWrapper {
          public short Field { get; }
        }
        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;
        
        public partial class ShortWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteInt16(this.Field);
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
  public void TestProperty() {
    this.AssertGenerated_(
        """

        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class ByteWrapper {
          public byte field { get; set; }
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
              bw.MarkStartOfMember("field");
              bw.WriteByte(this.field);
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
  public void TestReadonlyPrimitiveField() {
    this.AssertGenerated_(
        """

        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class ByteWrapper {
          public readonly byte field;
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
              bw.MarkStartOfMember("field");
              bw.WriteByte(this.field);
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
  public void TestReadonlyPrimitiveProperty() {
    this.AssertGenerated_(
        """

        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class ByteWrapper {
          public byte Field { get; }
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
              bw.WriteByte(this.Field);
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
  public void TestEverything() {
    this.AssertGenerated_(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo {
          namespace bar {
            [BinarySchema]
            public partial class EverythingWrapper : IBinaryConvertible {
              public readonly string magicText = "foobar";
        
              public byte byteField;
              public sbyte sbyteProperty { get; set; }
              public readonly short constShortField;
              public ushort constUshortProperty { get; }
             
              public ShortEnum nakedShortField;
              public readonly ShortEnum constNakedShortField;
              [IntegerFormat(SchemaIntegerType.Int32)]
              public ShortEnum intField;
              [IntegerFormat(SchemaIntegerType.Int32)]
              public readonly ShortEnum constIntField;
        
              public readonly int[] constLengthIntValues;
              [SequenceLength(SchemaIntegerType.UInt32)]
              public int[] intValues;
        
              public Other other;
              [SequenceLength(SchemaIntegerType.Int32)]
              public Other[] others;
        
              [NumberFormat(SchemaNumberType.UNorm16)]
              public float normalized;
              [NumberFormat(SchemaNumberType.UNorm16)]
              public readonly float constNormalized = 0;
            }
        
            public enum ShortEnum : short {
              A, B, C
            }
        
            [BinarySchema]
            public partial class Other : IBinaryConvertible {
            }
          }
        }
        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class EverythingWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("magicText");
              bw.WriteString(this.magicText);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("byteField");
              bw.WriteByte(this.byteField);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("sbyteProperty");
              bw.WriteSByte(this.sbyteProperty);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("constShortField");
              bw.WriteInt16(this.constShortField);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("constUshortProperty");
              bw.WriteUInt16(this.constUshortProperty);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("nakedShortField");
              bw.WriteInt16((short) this.nakedShortField);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("constNakedShortField");
              bw.WriteInt16((short) this.constNakedShortField);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("intField");
              bw.WriteInt32((int) this.intField);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("constIntField");
              bw.WriteInt32((int) this.constIntField);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("constLengthIntValues");
              bw.WriteInt32s(this.constLengthIntValues);
              bw.MarkEndOfMember();
              bw.WriteUInt32((uint) this.intValues.Length);
              bw.MarkStartOfMember("intValues");
              bw.WriteInt32s(this.intValues);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("other");
              this.other.Write(bw);
              bw.MarkEndOfMember();
              bw.WriteInt32(this.others.Length);
              bw.MarkStartOfMember("others");
              foreach (var e in this.others) {
                e.Write(bw);
              }
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("normalized");
              bw.WriteUn16(this.normalized);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("constNormalized");
              bw.WriteUn16(this.constNormalized);
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  private void AssertGenerated_(string src, string expectedGenerated) {
    var structure = BinarySchemaTestUtil.ParseFirst(src);
    Assert.IsEmpty(structure.Diagnostics);

    var actualGenerated =
        new BinarySchemaWriterGenerator().Generate(structure);
    Assert.AreEqual(expectedGenerated, actualGenerated.ReplaceLineEndings());
  }
}