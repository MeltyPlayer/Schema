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
          [WLengthOfSequence(nameof(Sequence)]
          public int Length { get; private set; }
        
          [RSequenceLength(nameof(Length))]
          public byte[] Sequence { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Length: 0x0<br/>
        ///     - Sequence: 0x4<br/>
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
            this.Sequence = SequencesUtil.CloneAndResizeSequence(this.Sequence, this.Length);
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
          [WLengthOfSequence(nameof(Sequence)]
          public int Length { get; private set; }

          [RSequenceLength(nameof(Length))]
          public byte[]? Sequence { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Length: 0x0<br/>
        ///     - Sequence: 0x4<br/>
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
            this.Sequence = SequencesUtil.CloneAndResizeSequence(this.Sequence, this.Length);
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
          [WLengthOfSequence(nameof(Sequence)]
          public ushort Length { get; private set; }
      
          [RSequenceLength(nameof(Length))]
          public byte[] Sequence { get; set; }
        }
        
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Length: 0x0<br/>
        ///     - Sequence: 0x2<br/>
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
            this.Sequence = SequencesUtil.CloneAndResizeSequence(this.Sequence, this.Length);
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
          [WLengthOfSequence(nameof(Sequence)]
          public ushort Length { get; private set; }

          [RSequenceLength(nameof(Length))]
          public byte[]? Sequence { get; set; }
        }

        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Length: 0x0<br/>
        ///     - Sequence: 0x2<br/>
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
            this.Sequence = SequencesUtil.CloneAndResizeSequence(this.Sequence, this.Length);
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
          [WLengthOfSequence(nameof(Sequence1)]
          [WLengthOfSequence(nameof(Sequence2)]
          public int Length { get; private set; }
        
          [RSequenceLength(nameof(Length))]
          public byte[] Sequence1 { get; set; }
        
          [RSequenceLength(nameof(Length))]
          public List<byte> Sequence2 { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Length: 0x0<br/>
        ///     - Sequence1: 0x4<br/>
        ///     - Sequence2: (indeterminate)<br/>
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
            this.Sequence1 = SequencesUtil.CloneAndResizeSequence(this.Sequence1, this.Length);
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
          [WLengthOfSequence(nameof(Sequence1))]
          [WLengthOfSequence(nameof(Sequence2))]
          public int Length { get; private set; }

          [RSequenceLength(nameof(Length))]
          public byte[]? Sequence1 { get; set; }

          [RSequenceLength(nameof(Length))]
          public List<byte> Sequence2 { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Length: 0x0<br/>
        ///     - Sequence1: 0x4<br/>
        ///     - Sequence2: (indeterminate)<br/>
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
            this.Sequence1 = SequencesUtil.CloneAndResizeSequence(this.Sequence1, this.Length);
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
}