using NUnit.Framework;


namespace schema.binary.attributes;

internal class RSequenceLengthAttributeTests {
  [Test]
  public void TestReadonlyPrimitiveList() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class ReadonlyListClass : IBinaryConvertible {
          [WElementCountOf(nameof(Values))]
          private uint count_;
      
          [RElementCount(nameof(count_))]
          public readonly List<int> Values = new();
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: count_ (4 B, U32, count -&gt; Values)<br/>
        ///     - 0x04: Values (variable, I32[])<br/>
        /// </remarks>
        public partial class ReadonlyListClass;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;
        
        public partial class ReadonlyListClass {
          public void Read(IBinaryReader br) {
            this.count_ = br.ReadUInt32();
            SequencesUtil.ResizeSequenceInPlace(this.Values, (int) this.count_);
            br.ReadInt32s(this.Values.AsSpan());
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ReadonlyListClass {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("count_");
              bw.WriteUInt32((uint) Values.Count);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Values");
              bw.WriteInt32s(this.Values.AsSpan());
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
  public void TestReadonlyClassList() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public class A : IBinaryConvertible {}

        [BinarySchema]
        public partial class ReadonlyListClass : IBinaryConvertible {
          [WElementCountOf(nameof(Values))]
          private uint count_;
        
          [RElementCount(nameof(count_))]
          public readonly List<A> Values = new();
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: count_ (4 B, U32, count -&gt; Values)<br/>
        ///     - 0x04: Values (variable, A[])<br/>
        /// </remarks>
        public partial class ReadonlyListClass;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class ReadonlyListClass {
          public void Read(IBinaryReader br) {
            this.count_ = br.ReadUInt32();
            SequencesUtil.ResizeSequenceInPlace(this.Values, (int) this.count_);
            foreach (var e in this.Values) {
              e.Read(br);
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ReadonlyListClass {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("count_");
              bw.WriteUInt32((uint) Values.Count);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Values");
              foreach (var e in this.Values) {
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
  public void TestReadonlyStructList() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public struct A : IBinaryConvertible {}

        [BinarySchema]
        public partial class ReadonlyListClass : IBinaryConvertible {
          [WElementCountOf(nameof(Values))]
          private uint count_;
        
          [RElementCount(nameof(count_))]
          public readonly List<A> Values = new();
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: count_ (4 B, U32, count -&gt; Values)<br/>
        ///     - 0x04: Values (variable, A[])<br/>
        /// </remarks>
        public partial class ReadonlyListClass;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class ReadonlyListClass {
          public void Read(IBinaryReader br) {
            this.count_ = br.ReadUInt32();
            SequencesUtil.ResizeSequenceInPlace(this.Values, (int) this.count_);
            for (var i = 0; i < this.Values.Count; ++i) {
              var e = this.Values[i];
              e.Read(br);
              this.Values[i] = e;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ReadonlyListClass {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("count_");
              bw.WriteUInt32((uint) Values.Count);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Values");
              foreach (var e in this.Values) {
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