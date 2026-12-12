using NUnit.Framework;


namespace schema.binary.text;

internal class SequenceLengthGeneratorTests {
  [Test]
  public void TestConstLength() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class ConstLengthWrapper : IBinaryConvertible {
          [ElementCount(3)]
          public int[] Field { get; set; }
      
          [ElementCount(3)]
          public int[]? NullableField { get; set; }
      
          [Ignore]
          private bool Toggle { get; set; }
      
          [RIf(nameof(Toggle))]
          [ElementCount(3)]
          public int[]? IfArray { get; set; }
      
          [RIf(nameof(Toggle))]
          [ElementCount(3)]
          public List<int>? IfList { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Field: 0x0<br/>
        ///     - NullableField: 0xC<br/>
        ///     - IfArray: 0x18<br/>
        ///     - IfList: (indeterminate)<br/>
        /// </remarks>
        public partial class ConstLengthWrapper;

        """,
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;
        
        public partial class ConstLengthWrapper {
          public void Read(IBinaryReader br) {
            this.Field = SequencesUtil.CloneAndResizeSequence(this.Field, 3);
            br.ReadInt32s(this.Field);
            this.NullableField = SequencesUtil.CloneAndResizeSequence(this.NullableField, 3);
            br.ReadInt32s(this.NullableField);
            if (this.Toggle) {
              this.IfArray = SequencesUtil.CloneAndResizeSequence(this.IfArray, 3);
              br.ReadInt32s(this.IfArray);
            }
            else {
              this.IfArray = null;
            }
            if (this.Toggle) {
              this.IfList = new System.Collections.Generic.List<int>();
              SequencesUtil.ResizeSequenceInPlace(this.IfList, 3);
              br.ReadInt32s(this.IfList.AsSpan());
            }
            else {
              this.IfList = null;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ConstLengthWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteInt32s(this.Field);
              bw.MarkEndOfMember();
              if (this.NullableField != null) {
                bw.MarkStartOfMember("NullableField");
                bw.WriteInt32s(this.NullableField);
                bw.MarkEndOfMember();
              }
              if (this.IfArray != null) {
                bw.MarkStartOfMember("IfArray");
                bw.WriteInt32s(this.IfArray);
                bw.MarkEndOfMember();
              }
              else {
                bw.MarkStartOfMember("IfArray");
                bw.MarkEndOfMember();
              }
              if (this.IfList != null) {
                bw.MarkStartOfMember("IfList");
                bw.WriteInt32s(this.IfList.AsSpan());
                bw.MarkEndOfMember();
              }
              else {
                bw.MarkStartOfMember("IfList");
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
  public void TestConstLength0() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ConstLengthWrapper : IBinaryConvertible {
          [ElementCount((uint) 0)]
          public int[] Field { get; set; }
        
          [ElementCount((uint) 0)]
          public int[]? NullableField { get; set; }
        
          [Ignore]
          private bool Toggle { get; set; }
        
          [RIf(nameof(Toggle))]
          [ElementCount((uint) 0)]
          public int[]? IfArray { get; set; }
        
          [RIf(nameof(Toggle))]
          [ElementCount((uint) 0)]
          public List<int>? IfList { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Field: 0x0<br/>
        ///     - NullableField: 0x0<br/>
        ///     - IfArray: 0x0<br/>
        ///     - IfList: (indeterminate)<br/>
        /// </remarks>
        public partial class ConstLengthWrapper;

        """,
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class ConstLengthWrapper {
          public void Read(IBinaryReader br) {
            this.Field = SequencesUtil.CloneAndResizeSequence(this.Field, 0);
            this.NullableField = SequencesUtil.CloneAndResizeSequence(this.NullableField, 0);
            if (this.Toggle) {
              this.IfArray = SequencesUtil.CloneAndResizeSequence(this.IfArray, 0);
            }
            else {
              this.IfArray = null;
            }
            if (this.Toggle) {
              this.IfList = new System.Collections.Generic.List<int>();
              SequencesUtil.ResizeSequenceInPlace(this.IfList, 0);
            }
            else {
              this.IfList = null;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ConstLengthWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              bw.WriteInt32s(this.Field);
              bw.MarkEndOfMember();
              if (this.NullableField != null) {
                bw.MarkStartOfMember("NullableField");
                bw.WriteInt32s(this.NullableField);
                bw.MarkEndOfMember();
              }
              if (this.IfArray != null) {
                bw.MarkStartOfMember("IfArray");
                bw.WriteInt32s(this.IfArray);
                bw.MarkEndOfMember();
              }
              else {
                bw.MarkStartOfMember("IfArray");
                bw.MarkEndOfMember();
              }
              if (this.IfList != null) {
                bw.MarkStartOfMember("IfList");
                bw.WriteInt32s(this.IfList.AsSpan());
                bw.MarkEndOfMember();
              }
              else {
                bw.MarkStartOfMember("IfList");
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
  public void TestISequence() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;
        using schema.util.sequences;

        namespace foo.bar;

        [BinarySchema]
        public partial class ConstLengthWrapper : IBinaryConvertible {
          [ElementCount(3)]
          public SequenceImpl<int, int> Field { get; } = new();
        }

        public class SequenceImpl<T1, T2> : IElements<SequenceImpl<(T1 First, T2 Second)>, (T1 First, T2 Second)> { 
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: (indeterminate)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - Field: 0x0<br/>
        /// </remarks>
        public partial class ConstLengthWrapper;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class ConstLengthWrapper {
          public void Read(IBinaryReader br) {
            SequencesUtil.ResizeSequenceInPlace(this.Field, 3);
            this.Field.Read(br);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class ConstLengthWrapper {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Field");
              this.Field.Write(bw);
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