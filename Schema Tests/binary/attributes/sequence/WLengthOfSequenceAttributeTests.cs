using NUnit.Framework;


namespace schema.binary.attributes;

internal class WLengthOfSequenceAttributeTests {
  [Test]
  public void TestAttribute() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class SequenceWrapper : IBinaryConvertible {
          [WElementCountOf(nameof(Sequence)]
          public int Length { get; private set; }
        
          [RElementCount(nameof(Length))]
          public byte[] Sequence { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Length (4 B, I32, count -&gt; Sequence)<br/>
        ///     - 0x04: Sequence (variable, U8[])<br/>
        /// </remarks>
        public partial class SequenceWrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class SequenceWrapper {
          public void Read(IBinaryReader br) {
            this.Length = br.ReadInt32();
            this.Sequence = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Sequence, this.Length);
            br.ReadBytes(this.Sequence);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SequenceWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Length");
              bw.WriteInt32(Sequence.Length);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Sequence");
              bw.WriteBytes(this.Sequence);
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
  public void TestAttributeTowardNullable() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class SequenceWrapper : IBinaryConvertible {
          [WElementCountOf(nameof(Sequence)]
          public int Length { get; private set; }

          [RElementCount(nameof(Length))]
          public byte[]? Sequence { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Length (4 B, I32, count -&gt; Sequence)<br/>
        ///     - 0x04: Sequence (variable, U8[])<br/>
        /// </remarks>
        public partial class SequenceWrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class SequenceWrapper {
          public void Read(IBinaryReader br) {
            this.Length = br.ReadInt32();
            this.Sequence = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Sequence, this.Length);
            br.ReadBytes(this.Sequence);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SequenceWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Length");
              bw.WriteInt32(Sequence?.Length ?? 0);
              bw.MarkEndOfMember();
              if (this.Sequence != null) {
                bw.MarkStartOfMember("Sequence");
                bw.WriteBytes(this.Sequence);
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
  public void TestAttributeWithSmallerThanInt() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class SequenceWrapper : IBinaryConvertible {
          [WElementCountOf(nameof(Sequence)]
          public ushort Length { get; private set; }
      
          [RElementCount(nameof(Length))]
          public byte[] Sequence { get; set; }
        }
        
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x2 / 2 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Length (2 B, U16, count -&gt; Sequence)<br/>
        ///     - 0x02: Sequence (variable, U8[])<br/>
        /// </remarks>
        public partial class SequenceWrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;
        
        public partial class SequenceWrapper {
          public void Read(IBinaryReader br) {
            this.Length = br.ReadUInt16();
            this.Sequence = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Sequence, this.Length);
            br.ReadBytes(this.Sequence);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SequenceWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Length");
              bw.WriteUInt16((ushort) Sequence.Length);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Sequence");
              bw.WriteBytes(this.Sequence);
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
  public void TestAttributeWithSmallerThanIntTowardNullable() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class SequenceWrapper : IBinaryConvertible {
          [WElementCountOf(nameof(Sequence)]
          public ushort Length { get; private set; }

          [RElementCount(nameof(Length))]
          public byte[]? Sequence { get; set; }
        }

        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x2 / 2 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Length (2 B, U16, count -&gt; Sequence)<br/>
        ///     - 0x02: Sequence (variable, U8[])<br/>
        /// </remarks>
        public partial class SequenceWrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class SequenceWrapper {
          public void Read(IBinaryReader br) {
            this.Length = br.ReadUInt16();
            this.Sequence = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Sequence, this.Length);
            br.ReadBytes(this.Sequence);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SequenceWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Length");
              bw.WriteUInt16((ushort) (Sequence?.Length ?? 0));
              bw.MarkEndOfMember();
              if (this.Sequence != null) {
                bw.MarkStartOfMember("Sequence");
                bw.WriteBytes(this.Sequence);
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
  public void TestMultiple() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class SequenceWrapper : IBinaryConvertible {
          [WElementCountOf(nameof(Sequence1)]
          [WElementCountOf(nameof(Sequence2)]
          public int Length { get; private set; }
        
          [RElementCount(nameof(Length))]
          public byte[] Sequence1 { get; set; }
        
          [RElementCount(nameof(Length))]
          public List<byte> Sequence2 { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Length (4 B, I32, count -&gt; Sequence1, Sequence2)<br/>
        ///     - 0x04: Sequence1 (variable, U8[])<br/>
        ///     - (indeterminate): Sequence2 (variable, U8[])<br/>
        /// </remarks>
        public partial class SequenceWrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class SequenceWrapper {
          public void Read(IBinaryReader br) {
            this.Length = br.ReadInt32();
            this.Sequence1 = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Sequence1, this.Length);
            br.ReadBytes(this.Sequence1);
            SequencesUtil.ResizeSequenceInPlace(this.Sequence2, this.Length);
            br.ReadBytes(this.Sequence2.AsSpan());
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util.asserts;

        namespace foo.bar;

        public partial class SequenceWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Length");
              Asserts.AllEqual(Sequence1.Length, Sequence2.Count);
              bw.WriteInt32(Sequence1.Length);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Sequence1");
              bw.WriteBytes(this.Sequence1);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Sequence2");
              bw.WriteBytes(this.Sequence2.AsSpan());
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
  public void TestMultipleNullable() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class SequenceWrapper : IBinaryConvertible {
          [WElementCountOf(nameof(Sequence1))]
          [WElementCountOf(nameof(Sequence2))]
          public int Length { get; private set; }

          [RElementCount(nameof(Length))]
          public byte[]? Sequence1 { get; set; }

          [RElementCount(nameof(Length))]
          public List<byte> Sequence2 { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Length (4 B, I32, count -&gt; Sequence1, Sequence2)<br/>
        ///     - 0x04: Sequence1 (variable, U8[])<br/>
        ///     - (indeterminate): Sequence2 (variable, U8[])<br/>
        /// </remarks>
        public partial class SequenceWrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class SequenceWrapper {
          public void Read(IBinaryReader br) {
            this.Length = br.ReadInt32();
            this.Sequence1 = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Sequence1, this.Length);
            br.ReadBytes(this.Sequence1);
            SequencesUtil.ResizeSequenceInPlace(this.Sequence2, this.Length);
            br.ReadBytes(this.Sequence2.AsSpan());
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util.asserts;

        namespace foo.bar;

        public partial class SequenceWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Length");
              Asserts.AllEqual(Sequence1?.Length ?? 0, Sequence2.Count);
              bw.WriteInt32(Sequence1?.Length ?? 0);
              bw.MarkEndOfMember();
              if (this.Sequence1 != null) {
                bw.MarkStartOfMember("Sequence1");
                bw.WriteBytes(this.Sequence1);
                bw.MarkEndOfMember();
              }
              bw.MarkStartOfMember("Sequence2");
              bw.WriteBytes(this.Sequence2.AsSpan());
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
  public void TestChainedMemberTarget() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Outer : IBinaryConvertible {
          [WElementCountOf(nameof(Inner.Items))]
          public int Count { get; private set; }

          public Inner Inner { get; } = new();
        }

        [BinarySchema]
        public partial class Inner : IBinaryConvertible, IChildOf<Outer> {
          public Outer Parent { get; set; }

          [RElementCount(nameof(Parent.Count))]
          public byte[] Items { get; set; } = [];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Count (4 B, I32, count -&gt; Inner.Items)<br/>
        ///     - 0x04: Inner (variable, Inner, child)<br/>
        /// </remarks>
        public partial class Outer;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Outer {
          public void Read(IBinaryReader br) {
            this.Count = br.ReadInt32();
            this.Inner.Parent = this;
            this.Inner.Read(br);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class Outer {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Count");
              bw.WriteInt32(Inner.Items.Length);
              bw.MarkEndOfMember();
              this.Inner.Parent = this;
              bw.MarkStartOfMember("Inner");
              this.Inner.Write(bw);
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