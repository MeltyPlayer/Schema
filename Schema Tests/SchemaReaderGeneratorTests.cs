using NUnit.Framework;


namespace schema.binary.text;

public class SchemaReaderGeneratorTests {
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
          public void Read(IBinaryReader br) {
            br.ReadInt32s(this.field);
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
        
          [RElementCount(nameof(length))]
          public int[] field;
        }
        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class ArrayWrapper {
          public void Read(IBinaryReader br) {
            this.length = br.ReadInt32();
            this.field = SequencesUtil.AllocateOrReuseUnmanagedArray(this.field, this.length);
            br.ReadInt32s(this.field);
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
              public void Read(IBinaryReader br) {
                this.length = br.ReadInt32();
                this.value = (Parent.Middle.ValueEnum) br.ReadInt32();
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
          public void Read(IBinaryReader br) {
            br.ReadChars(this.Array);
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
          public void Read(IBinaryReader br) {
            br.AssertInt16(this.Field);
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
          public void Read(IBinaryReader br) {
            this.field = br.ReadByte();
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
          public void Read(IBinaryReader br) {
            br.AssertByte(this.field);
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
          public void Read(IBinaryReader br) {
            br.AssertByte(this.Field);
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
              [ElementCount(SchemaIntegerType.UInt32)]
              public int[] intValues;
        
              public Other other;
              [ElementCount(SchemaIntegerType.Int32)]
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
        using schema.util.sequences;

        namespace foo.bar;
        
        public partial class EverythingWrapper {
          public void Read(IBinaryReader br) {
        """ +
        """
        
            br.AssertString(this.magicText);
        """ +
        """
        
            this.byteField = br.ReadByte();
            this.sbyteProperty = br.ReadSByte();
            br.AssertInt16(this.constShortField);
            br.AssertUInt16(this.constUshortProperty);
        """ +
        """
        
            this.nakedShortField = (ShortEnum) br.ReadInt16();
            br.AssertInt16((short) this.constNakedShortField);
            this.intField = (ShortEnum) br.ReadInt32();
            br.AssertInt32((int) this.constIntField);
        """ +
        """
        
            br.ReadInt32s(this.constLengthIntValues);
            {
              var c = br.ReadUInt32();
              this.intValues = SequencesUtil.AllocateOrReuseUnmanagedArray(this.intValues, (int) c);
            }
            br.ReadInt32s(this.intValues);
        """ +
        """
        
            this.other.Read(br);
            {
              var c = br.ReadInt32();
              this.others = SequencesUtil.AllocateOrReuseArray(this.others, c);
            }
            for (var i = 0; i < this.others.Length; ++i) {
              var e = this.others[i] ??= new Other();
              e.Read(br);
            }
            this.normalized = br.ReadUNorm16();
            br.AssertUNorm16(this.constNormalized);
          }
        }

        """);
  }

  private void AssertGenerated_(string src, string expectedGenerated) {
    var structure = BinarySchemaTestUtil.ParseFirst(src);
    Assert.IsEmpty(structure.Diagnostics);

    var actualGenerated =
        new BinarySchemaReaderGenerator().Generate(structure);
    Assert.AreEqual(expectedGenerated, actualGenerated.ReplaceLineEndings());
  }
}