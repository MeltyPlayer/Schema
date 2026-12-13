using NUnit.Framework;


namespace schema.binary.attributes;

internal class RUntilEofAttributeTests {
  [Test]
  public void TestByteArrayUntilEndOfStream() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [RUntilEof]
          public byte[] Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, U8[])<br/>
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
            this.Field = br.ReadBytes(br.Length - br.Position);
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
              bw.MarkStartOfMember("Field");
              bw.WriteBytes(this.Field);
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
  public void TestByteListUntilEndOfStream() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System.Collections.Generic;

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [RUntilEof]
          public List<byte> Field { get; } = new();
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, U8[])<br/>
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
            {
              this.Field.Clear();
              while (!br.Eof) {
                this.Field.Add(br.ReadByte());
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
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteBytes(this.Field.AsSpan());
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
  public void TestInt24ArrayUntilEndOfStream() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [RUntilEof]
          [NumberFormat(NumberType.Int24)]
          public int[] Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, I24 -&gt; int[])<br/>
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
            this.Field = new int[(br.Length - br.Position) / 3];
            for (var i = 0; i < this.Field.Length; ++i) {
              this.Field[i] = br.ReadInt24();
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
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              for (var i = 0; i < this.Field.Length; ++i) {
                bw.WriteInt24(this.Field[i]);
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
  public void TestInt32ArrayUntilEndOfStream() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [RUntilEof]
          public int[] Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, I32[])<br/>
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
            this.Field = br.ReadInt32s((br.Length - br.Position) >> 2);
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
              bw.MarkStartOfMember("Field");
              bw.WriteInt32s(this.Field);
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
  public void TestIntListUntilEndOfStream() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System.Collections.Generic;

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [RUntilEof]
          public List<int> Field { get; } = new();
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, I32[])<br/>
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
            {
              this.Field.Clear();
              while (!br.Eof) {
                this.Field.Add(br.ReadInt32());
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
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteInt32s(this.Field.AsSpan());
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
  public void TestClassArrayUntilEndOfStream() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public class A : IBinaryConvertible {
          public byte field;
        }

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [RUntilEof]
          public A[] Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, A[])<br/>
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
            {
              var temp = new List<A>();
              while (!br.Eof) {
                var e = new A();
                e.Read(br);
                temp.Add(e);
              }
              this.Field = temp.ToArray();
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
              foreach (var e in this.Field) {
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
  public void TestClassListUntilEndOfStream() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System.Collections.Generic;

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public class A : IBinaryConvertible {
          public byte field;
        }

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [RUntilEof]
          public List<A> Field { get; } = new();
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, A[])<br/>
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
            {
              this.Field.Clear();
              while (!br.Eof) {
                var e = new A();
                e.Read(br);
                this.Field.Add(e);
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
              bw.MarkStartOfMember("Field");
              foreach (var e in this.Field) {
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
  public void TestStructArrayUntilEndOfStream() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        public struct A : IBinaryConvertible {
          public byte field;
        }
      
        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [RUntilEof]
          public A[] Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, A[])<br/>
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
            {
              var temp = new List<A>();
              while (!br.Eof) {
                var e = new A();
                e.Read(br);
                temp.Add(e);
              }
              this.Field = temp.ToArray();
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
              foreach (var e in this.Field) {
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
  public void TestStructListUntilEndOfStream() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System.Collections.Generic;

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public struct A : IBinaryConvertible {
          public byte field;
        }

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [RUntilEof]
          public List<A> Field { get; } = new();
         }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, A[])<br/>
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
            {
              this.Field.Clear();
              while (!br.Eof) {
                var e = new A();
                e.Read(br);
                this.Field.Add(e);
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
              bw.MarkStartOfMember("Field");
              foreach (var e in this.Field) {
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
  public void TestFixedSizeBinarySchemaStructArrayUntilEndOfStream() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Wrapper : IBinaryConvertible {
          [RUntilEof]
          public FixedStruct[] Field { get; set; }
        }

        [BinarySchema]
        public partial struct FixedStruct : IBinaryConvertible {
          public ushort Field { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (variable, FixedStruct[])<br/>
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
            this.Field = new FixedStruct[(br.Length - br.Position) >> 1];
            for (var i = 0; i < this.Field.Length; ++i) {
              var e = new FixedStruct();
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
              foreach (var e in this.Field) {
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