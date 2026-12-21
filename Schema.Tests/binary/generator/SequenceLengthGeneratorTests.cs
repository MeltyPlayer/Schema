using NUnit.Framework;


namespace schema.binary.generator;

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
        ///   Size: variable (min 0x18 / 24 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (12 B, I32[3])<br/>
        ///     - 0x0C: NullableField (12 B, I32[3])<br/>
        ///     - 0x18: IfArray (12 B, I32[3], if Toggle)<br/>
        ///     - (indeterminate): IfList (12 B, I32[3], if Toggle)<br/>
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
            this.Field = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Field, 3);
            br.ReadInt32s(this.Field);
            this.NullableField = SequencesUtil.AllocateOrReuseUnmanagedArray(this.NullableField, 3);
            br.ReadInt32s(this.NullableField);
            if (this.Toggle) {
              this.IfArray = SequencesUtil.AllocateOrReuseUnmanagedArray(this.IfArray, 3);
              br.ReadInt32s(this.IfArray);
            }
            else {
              this.IfArray = null;
            }
            if (this.Toggle) {
              this.IfList = new System.Collections.Generic.List<int>();
              SequencesUtil.PrepareListForOverwrite(this.IfList, 3);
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
            bw.WriteInt32s(this.Field);
            if (this.NullableField != null) {
              bw.WriteInt32s(this.NullableField);
            }
            if (this.IfArray != null) {
              bw.WriteInt32s(this.IfArray);
            }
            if (this.IfList != null) {
              bw.WriteInt32s(this.IfList.AsSpan());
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
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (0 B, I32[0])<br/>
        ///     - 0x00: NullableField (0 B, I32[0])<br/>
        ///     - 0x00: IfArray (0 B, I32[0], if Toggle)<br/>
        ///     - (indeterminate): IfList (0 B, I32[0], if Toggle)<br/>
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
            this.Field = Array.Empty<int>();
            this.NullableField = Array.Empty<int>();
            if (this.Toggle) {
              this.IfArray = Array.Empty<int>();
            }
            else {
              this.IfArray = null;
            }
            if (this.Toggle) {
              this.IfList = new System.Collections.Generic.List<int>();
              SequencesUtil.PrepareListForOverwrite(this.IfList, 0);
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
            bw.WriteInt32s(this.Field);
            if (this.NullableField != null) {
              bw.WriteInt32s(this.NullableField);
            }
            if (this.IfArray != null) {
              bw.WriteInt32s(this.IfArray);
            }
            if (this.IfList != null) {
              bw.WriteInt32s(this.IfList.AsSpan());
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

        public class SequenceImpl<T1, T2> : ISchemaSequence<SequenceImpl<(T1 First, T2 Second)>, (T1 First, T2 Second)> { 
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x18 (24 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Field (24 B, (I32 First, I32 Second)[3])<br/>
        /// </remarks>
        public partial class ConstLengthWrapper {
          public const int SCHEMA_SIZE = 0x18;
        }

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
            this.Field.Write(bw);
          }
        }

        """);
  }

  [Test]
  public void TestPreallocatedJaggedMemoryArrayCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class JaggedMemoryContainer : IBinaryConvertible {
          public Memory<int>[] Rows { get; } = [new int[2], new int[3]];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Rows (variable, I32[][])<br/>
        /// </remarks>
        public partial class JaggedMemoryContainer;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class JaggedMemoryContainer {
          public void Read(IBinaryReader br) {
            foreach (var _row in this.Rows) {
              br.ReadInt32s(_row.Span);
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class JaggedMemoryContainer {
          public void Write(IBinaryWriter bw) {
            foreach (var _row in this.Rows) {
              bw.WriteInt32s(_row.Span);
            }
          }
        }

        """);
  }

  [Test]
  public void TestMultiDimJaggedSentinelAndRuntimeWidthCodegen() {
    var gen = BinarySchemaTestUtil.GenerateAll(
        """
        using System;
        using System.Collections.Generic;
        using System.Collections.Immutable;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ComplexSequences : IBinaryConvertible {
          public ushort[,] PrimGrid { get; } = new ushort[2, 3];
          public Cell[,] CellGrid { get; } = new Cell[2, 2];

          [ElementCount(IntegerType.Byte)]
          [InnerElementCount(IntegerType.Byte)]
          public byte[][] JaggedBytes { get; set; } = [];

          [ElementCount(IntegerType.Byte)]
          [InnerUntilSentinel((ushort) 0xFFFF)]
          public List<List<ushort>> SentinelRows { get; } = [];

          [ElementCount(IntegerType.Byte)]
          [InnerElementCount(IntegerType.Byte)]
          [InnerNullTerminated]
          public string[][] NullTermRows { get; set; } = [];

          [ElementCount(2)]
          public ImmutableArray<int> ImmutableInts { get; set; }

          [ElementCount(2)]
          public Memory<int> MemoryInts { get; set; }

          [ElementCount(2)]
          public ReadOnlyMemory<int> ReadOnlyMemoryInts { get; set; }

          [UntilSentinel((byte) 0xFF)]
          public byte[] SentinelBytes { get; set; } = [];

          public byte Mode { get; set; }

          [Ignore]
          public IntegerType Width => this.Mode == 0 ? IntegerType.Byte : IntegerType.UInt32;

          [ElementCount(nameof(Width))]
          public ushort[] DynamicCountItems { get; set; } = [];
        }

        [BinarySchema]
        public partial struct Cell : IBinaryConvertible {
          public byte Value { get; set; }
        }
        """);

    Assert.That(gen.Reader, Does.Contain("GetLength(0)"));
    Assert.That(gen.Reader, Does.Contain("GetLength(1)"));
    Assert.That(gen.Reader, Does.Contain("ReadUInt64("));
    Assert.That(gen.Reader, Does.Contain("MoveToImmutableArray"));
    Assert.That(gen.Writer, Does.Contain("bw.WriteByte(((byte)255));"));
    Assert.That(gen.Writer, Does.Contain("ReadOnlyMemoryInts"));
  }
}