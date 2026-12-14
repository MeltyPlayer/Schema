using NUnit.Framework;


namespace schema.binary.attributes;

internal class IIndexedGeneratorTests {
  [Test]
  public void TestSkipsIndexAutomatically() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class IndexedImpl : IBinaryConvertible, IIndexed {
          public int Index { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x0 (0 bytes)<br/>
        ///<br/>
        ///   Offsets: (none)<br/>
        /// </remarks>
        public partial class IndexedImpl {
          public const int SCHEMA_SIZE = 0x0;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class IndexedImpl {
          public void Read(IBinaryReader br) {
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class IndexedImpl {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestReadsIndexedClassInArray() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [ElementCount(10)]
          public Value[] Field { get; set; }
        }

        public partial class Value : IBinaryConvertible, IIndexed;
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, Value, indexed[10])<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            this.Field = SequencesUtil.AllocateOrReuseArray(this.Field, 10);
            for (var i = 0; i < this.Field.Length; ++i) {
              var e = this.Field[i] ??= new Value();
              e.Index = i;
              e.Read(br);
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
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              for (var i = 0; i < this.Field.Length; ++i) {
                var e = this.Field[i];
                e.Index = i;
                e.Write(bw);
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
  public void TestReadsIndexedClassInList() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;
        using System.Collections.Generic;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [ElementCount(10)]
          public List<IValue> Field { get; set; }
        }
      
        public partial class IValue : IBinaryConvertible, IIndexed;
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, IValue, indexed[10])<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;
        
        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            SequencesUtil.ResizeSequenceInPlace(this.Field, 10);
            for (var i = 0; i < this.Field.Count; ++i) {
              var e = this.Field[i];
              e.Index = i;
              e.Read(br);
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
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              for (var i = 0; i < this.Field.Count; ++i) {
                var e = this.Field[i];
                e.Index = i;
                e.Write(bw);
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
  public void TestReadsIndexedStructInArray() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [ElementCount(10)]
          public IValue[] Field { get; set; }
        }

        public partial struct IValue : IBinaryConvertible, IIndexed;
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, IValue, indexed[10])<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            this.Field = SequencesUtil.AllocateOrReuseArray(this.Field, 10);
            for (var i = 0; i < this.Field.Length; ++i) {
              var e = this.Field[i];
              e.Index = i;
              e.Read(br);
              this.Field[i] = e;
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
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              for (var i = 0; i < this.Field.Length; ++i) {
                var e = this.Field[i];
                e.Index = i;
                e.Write(bw);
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
  public void TestReadsIndexedStructInList() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;
        using System.Collections.Generic;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [ElementCount(10)]
          public List<IValue> Field { get; set; }
        }

        public partial struct IValue : IBinaryConvertible, IIndexed;
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, IValue, indexed[10])<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            SequencesUtil.ResizeSequenceInPlace(this.Field, 10);
            for (var i = 0; i < this.Field.Count; ++i) {
              var e = this.Field[i];
              e.Index = i;
              e.Read(br);
              this.Field[i] = e;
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
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              for (var i = 0; i < this.Field.Count; ++i) {
                var e = this.Field[i];
                e.Index = i;
                e.Write(bw);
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
  public void TestReadsIndexedUntilEndOfStream() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [RUntilEof]
          public FixedElem[] FixedArray { get; set; }

          [RUntilEof]
          public List<VarElem> VarList { get; } = new();
        }

        [BinarySchema]
        public partial class FixedElem : IBinaryConvertible, IIndexed {
          public int Index { get; set; }
          public byte Value { get; set; }
        }

        public partial class VarElem : IBinaryConvertible, IIndexed {
          public int Index { get; set; }
          [CharCount(IntegerType.Byte)]
          public string Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: FixedArray (variable, FixedElem, indexed[])<br/>
        ///     - (indeterminate): VarList (variable, VarElem, indexed[])<br/>
        /// </remarks>
        public partial class Wrapper;

        """,
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;

        namespace foo.bar;

        public partial class Wrapper {
          public void Read(IBinaryReader br) {
            this.FixedArray = new FixedElem[br.Length - br.Position];
            for (var i = 0; i < this.FixedArray.Length; ++i) {
              var e = new FixedElem();
              e.Index = i;
              e.Read(br);
              this.FixedArray[i] = e;
            }
            {
              this.VarList.Clear();
              var i = 0;
              while (!br.Eof) {
                var e = new VarElem();
                e.Index = i++;
                e.Read(br);
                this.VarList.Add(e);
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
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("FixedArray");
              for (var i = 0; i < this.FixedArray.Length; ++i) {
                var e = this.FixedArray[i];
                e.Index = i;
                e.Write(bw);
              }
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("VarList");
              for (var i = 0; i < this.VarList.Count; ++i) {
                var e = this.VarList[i];
                e.Index = i;
                e.Write(bw);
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