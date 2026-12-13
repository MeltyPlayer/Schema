using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class PointersToElementsTests {
  [Test]
  public void TestInlinePointersToElementsCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BListChunk : IBinaryConvertible {
          [ElementCount(IntegerType.UInt32)]
          [PointersToElements(IntegerType.UInt32)]
          public Item[] Items { get; set; } = [];
        }

        [BinarySchema]
        public sealed partial class Item : IBinaryConvertible, IChildOf<BListChunk>, IIndexed {
          public BListChunk Parent { get; set; } = null!;
          [Ignore] public int Index { get; set; }
          public ushort Value { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Items.Length (4 B, U32)<br/>
        ///     - 0x04: Items (variable, Item, child[], pointers: U32)<br/>
        /// </remarks>
        public partial class BListChunk;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class BListChunk {
          public void Read(IBinaryReader br) {
            {
              var c = br.ReadUInt32();
              this.Items = SequencesUtil.AllocateOrReuseArray(this.Items, (int) c);
            }
            for (var i = 0; i < this.Items.Length; ++i) {
              var ptr = br.ReadUInt32();
              var _prevPos = br.Position;
              br.Position = ptr;
              var e = new Item();
              e.Parent = this;
              e.Index = i;
              e.Read(br);
              this.Items[i] = e;
              br.Position = _prevPos;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class BListChunk {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.WriteUInt32((uint) this.Items.Length);
              bw.MarkStartOfMember("Items");
              {
                var _ptrsCount_Items = this.Items.Length;
                var _ptrs_Items = _ptrsCount_Items == 0 ? Array.Empty<WriterLabel>() : System.Buffers.ArrayPool<WriterLabel>.Shared.Rent(_ptrsCount_Items);
                try {
                  for (var i = 0; i < _ptrsCount_Items; ++i) {
                    var _label = bw.CreateLabel();
                    _ptrs_Items[i] = _label;
                    bw.WritePointerToLabel(IntegerType.UInt32, _label);
                  }
                  for (var i = 0; i < _ptrsCount_Items; ++i) {
                    var e = this.Items[i];
                    var _label = _ptrs_Items[i];
                    bw.MarkLabel(_label);
                    e.Parent = this;
                    e.Index = i;
                    e.Write(bw);
                  }
                }
                finally {
                  if (_ptrsCount_Items > 0) {
                    System.Buffers.ArrayPool<WriterLabel>.Shared.Return(_ptrs_Items);
                  }
                }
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
  public void TestNullableSectionedStringPointerTableCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        #nullable enable

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitDeferredAtEnd("Strings")]
        public sealed partial class StringTable : IBinaryConvertible {
          [ElementCount(IntegerType.Byte)]
          [PointersToElementsOrNull(IntegerType.UInt32)]
          [NullTerminated]
          [WDeferTo("Strings")]
          public string?[] Names { get; set; } = [];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x1 / 1 byte)<br/>
        ///   Emits queues: &quot;Strings&quot;<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Names.Length (1 B, U8)<br/>
        ///     - 0x01: Names (variable, ASCII, null-terminated[], pointers: U32, deferred -&gt; &quot;Strings&quot;)<br/>
        /// </remarks>
        public partial class StringTable;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class StringTable {
          public void Read(IBinaryReader br) {
            {
              var c = br.ReadByte();
              this.Names = SequencesUtil.AllocateOrReuseArray(this.Names, c);
            }
            for (var i = 0; i < this.Names.Length; ++i) {
              var ptr = br.ReadUInt32();
              if (ptr == 0) {
                this.Names[i] = null;
                continue;
              }
              var _prevPos = br.Position;
              br.Position = ptr;
              this.Names[i] = br.ReadNullTerminatedString();
              br.Position = _prevPos;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class StringTable {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.PushQueueScope("Strings");
              bw.WriteByte((byte) this.Names.Length);
              bw.MarkStartOfMember("Names");
              {
                var _ptrsCount_Names = this.Names.Length;
                var _ptrs_Names = _ptrsCount_Names == 0 ? Array.Empty<WriterLabel>() : System.Buffers.ArrayPool<WriterLabel>.Shared.Rent(_ptrsCount_Names);
                try {
                  for (var i = 0; i < _ptrsCount_Names; ++i) {
                    if (this.Names[i] == null) {
                      bw.WriteUInt32((uint) (0L));
                    }
                    else {
                      var _label = bw.CreateLabel();
                      _ptrs_Names[i] = _label;
                      bw.WritePointerToLabel(IntegerType.UInt32, _label);
                    }
                  }
                  for (var i = 0; i < _ptrsCount_Names; ++i) {
                    var e = this.Names[i];
                    if (e == null) {
                      continue;
                    }
                    var _label = _ptrs_Names[i];
                    bw.DeferToQueue("Strings", _bw => {
                      _bw.MarkLabel(_label);
                      _bw.WriteNullTerminatedString(e);
                    });
                  }
                }
                finally {
                  if (_ptrsCount_Names > 0) {
                    System.Buffers.ArrayPool<WriterLabel>.Shared.Return(_ptrs_Names);
                  }
                }
              }
              bw.MarkEndOfMember();
              bw.PopAndEmitQueueScope("Strings");
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestConstLengthPointerTableHasStaticSize() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        #nullable enable

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class FixedSlotTable : IBinaryConvertible {
          [ElementCount(3)]
          [PointersToElementsOrNull(IntegerType.UInt32)]
          public Entry?[] Slots { get; set; } = [];
        }

        [BinarySchema]
        public sealed partial class Entry : IBinaryConvertible {
          public byte Id { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0xC / 12 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Slots (variable, Entry[], pointers: U32)<br/>
        /// </remarks>
        public partial class FixedSlotTable;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class FixedSlotTable {
          public void Read(IBinaryReader br) {
            this.Slots = SequencesUtil.AllocateOrReuseArray(this.Slots, 3);
            for (var i = 0; i < this.Slots.Length; ++i) {
              var ptr = br.ReadUInt32();
              if (ptr == 0) {
                this.Slots[i] = null;
                continue;
              }
              var _prevPos = br.Position;
              br.Position = ptr;
              var e = new Entry();
              e.Read(br);
              this.Slots[i] = e;
              br.Position = _prevPos;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class FixedSlotTable {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Slots");
              {
                var _ptrsCount_Slots = this.Slots.Length;
                var _ptrs_Slots = _ptrsCount_Slots == 0 ? Array.Empty<WriterLabel>() : System.Buffers.ArrayPool<WriterLabel>.Shared.Rent(_ptrsCount_Slots);
                try {
                  for (var i = 0; i < _ptrsCount_Slots; ++i) {
                    if (this.Slots[i] == null) {
                      bw.WriteUInt32((uint) (0L));
                    }
                    else {
                      var _label = bw.CreateLabel();
                      _ptrs_Slots[i] = _label;
                      bw.WritePointerToLabel(IntegerType.UInt32, _label);
                    }
                  }
                  for (var i = 0; i < _ptrsCount_Slots; ++i) {
                    var e = this.Slots[i];
                    if (e == null) {
                      continue;
                    }
                    var _label = _ptrs_Slots[i];
                    bw.MarkLabel(_label);
                    e.Write(bw);
                  }
                }
                finally {
                  if (_ptrsCount_Slots > 0) {
                    System.Buffers.ArrayPool<WriterLabel>.Shared.Return(_ptrs_Slots);
                  }
                }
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
  public void TestValidatorDiagnostics() {
    var nonNullableNullValue = BinarySchemaTestUtil.ParseFirst(
        """
        #nullable enable

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class NonNullableNullPtr : IBinaryConvertible {
          [ElementCount(IntegerType.UInt32)]
          [PointersToElementsOrNull(IntegerType.UInt32)]
          public Item[] Items { get; set; } = [];
        }

        [BinarySchema]
        public sealed partial class Item : IBinaryConvertible {
          public byte X { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        nonNullableNullPtrOrCheck(nonNullableNullValue),
        PointersToElementsValidator
            .POINTERS_TO_ELEMENTS_NULL_VALUE_REQUIRES_NULLABLE_ELEMENT_RULE
            .DiagnosticDescriptor);

    var bothAttrs = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BothAttrs : IBinaryDeserializable {
          [ElementCount(IntegerType.UInt32)]
          [PointersToElements(IntegerType.UInt32)]
          [RPointersToElements(IntegerType.UInt32)]
          public int[] Values { get; set; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        bothAttrs.Diagnostics,
        PointersToElementsValidator
            .CANNOT_HAVE_BOTH_POINTERS_TO_ELEMENTS_ATTRIBUTES_RULE
            .DiagnosticDescriptor);

    var untilEof = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class UntilEof : IBinaryDeserializable {
          [RUntilEof]
          [RPointersToElements(IntegerType.UInt32)]
          public int[] Values { get; set; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        untilEof.Diagnostics,
        PointersToElementsValidator
            .POINTERS_TO_ELEMENTS_CANNOT_BE_UNTIL_END_OF_STREAM_RULE
            .DiagnosticDescriptor);

    var readOnlyOrNull = BinarySchemaTestUtil.ParseFirst(
        """
        #nullable enable

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ReadOnlyNullableTable : IBinaryDeserializable {
          [ElementCount(IntegerType.Byte)]
          [RPointersToElementsOrNull(IntegerType.UInt32, -1)]
          [NullTerminated]
          public string?[] Names { get; set; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(readOnlyOrNull.Diagnostics);

    static System.Collections.Generic.IReadOnlyList<Microsoft.CodeAnalysis.Diagnostic> nonNullableNullPtrOrCheck(
        IBinarySchemaContainer c) => c.Diagnostics;
  }

  [Test]
  public void TestStringPointersWithOtherMemberLength() {
    BinarySchemaTestUtil.AssertReaderGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class FixedLenStringPtrTable : IBinaryDeserializable {
          public ulong ElemCharLen { get; private set; }

          [ElementCount(IntegerType.Byte)]
          [RPointersToElements(IntegerType.UInt32)]
          [RCharCount(nameof(ElemCharLen))]
          public string[] Names { get; set; } = [];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x9 / 9 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: ElemCharLen (8 B, U64)<br/>
        ///     - 0x08: Names.Length (1 B, U8)<br/>
        ///     - 0x09: Names (variable, ASCII[], pointers: U32)<br/>
        /// </remarks>
        public partial class FixedLenStringPtrTable;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class FixedLenStringPtrTable {
          public void Read(IBinaryReader br) {
            this.ElemCharLen = br.ReadUInt64();
            {
              var c = br.ReadByte();
              this.Names = SequencesUtil.AllocateOrReuseArray(this.Names, c);
            }
            for (var i = 0; i < this.Names.Length; ++i) {
              var ptr = br.ReadUInt32();
              var _prevPos = br.Position;
              br.Position = ptr;
              this.Names[i] = br.ReadString((long) this.ElemCharLen);
              br.Position = _prevPos;
            }
          }
        }

        """);
  }

  [Test]
  public void TestDeferredAndInlineNonNullConstPointerTableStaticSizesAndNestedDiagnostic() {
    var parsedAll = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitDeferredAtEnd("data")]
        public sealed partial class OuterFile : IBinaryConvertible {
          public DeferredSlotTable Table { get; } = new();
        }

        [BinarySchema]
        public sealed partial class DeferredSlotTable : IBinaryConvertible {
          [ElementCount(3)]
          [PointersToElements(IntegerType.UInt32)]
          [WDeferTo("data")]
          public Entry[] Slots { get; set; } = [];
        }

        [BinarySchema]
        public sealed partial class InlineNonNullSlotTable : IBinaryConvertible {
          [ElementCount(3)]
          [PointersToElements(IntegerType.UInt32)]
          public Entry[] Slots { get; set; } = [];
        }

        [BinarySchema]
        public sealed partial class Entry : IBinaryConvertible {
          public byte Id { get; set; }
        }
        """);
    foreach (var item in parsedAll) {
      Assert.IsEmpty(item.Diagnostics);
    }

    var offsetsGen = new schema.binary.text.BinarySchemaOffsetsGenerator();
    StringAssert.Contains("SCHEMA_SIZE = 0xC;", offsetsGen.Generate(parsedAll[1]));
    StringAssert.Contains("SCHEMA_SIZE = 0xF;", offsetsGen.Generate(parsedAll[2]));
    StringAssert.Contains("SCHEMA_SIZE = 0x1;", offsetsGen.Generate(parsedAll[3]));

    var jagged = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class JaggedPtrs : IBinaryDeserializable {
          [ElementCount(2)]
          [RPointersToElements(IntegerType.UInt32)]
          public byte[][] Rows { get; set; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        jagged.Diagnostics,
        Rules.UnsupportedArrayType,
        validators.PointersToElementsValidator
                  .POINTERS_TO_ELEMENTS_NESTED_SEQUENCE_NOT_SUPPORTED_RULE
                  .DiagnosticDescriptor);
  }

  [Test]
  public void TestPointersToColumnMajorMatrixArrayCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class MatrixTable : IBinaryConvertible {
          [ElementCount(IntegerType.Byte)]
          [PointersToElements(IntegerType.UInt32)]
          [ColumnMajor]
          public Matrix4x4[] Matrices { get; set; } = [];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x1 / 1 byte)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Matrices.Length (1 B, U8)<br/>
        ///     - 0x01: Matrices (variable, Matrix4x4[], pointers: U32, column-major)<br/>
        /// </remarks>
        public partial class MatrixTable;

        """,
        """
        using System;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class MatrixTable {
          public void Read(IBinaryReader br) {
            {
              var c = br.ReadByte();
              this.Matrices = SequencesUtil.AllocateOrReuseArray(this.Matrices, c);
            }
            for (var i = 0; i < this.Matrices.Length; ++i) {
              var ptr = br.ReadUInt32();
              var _prevPos = br.Position;
              br.Position = ptr;
              this.Matrices[i] = System.Numerics.Matrix4x4.Transpose(br.ReadMatrix4x4());
              br.Position = _prevPos;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class MatrixTable {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.WriteByte((byte) this.Matrices.Length);
              bw.MarkStartOfMember("Matrices");
              {
                var _ptrsCount_Matrices = this.Matrices.Length;
                var _ptrs_Matrices = _ptrsCount_Matrices == 0 ? Array.Empty<WriterLabel>() : System.Buffers.ArrayPool<WriterLabel>.Shared.Rent(_ptrsCount_Matrices);
                try {
                  for (var i = 0; i < _ptrsCount_Matrices; ++i) {
                    var _label = bw.CreateLabel();
                    _ptrs_Matrices[i] = _label;
                    bw.WritePointerToLabel(IntegerType.UInt32, _label);
                  }
                  for (var i = 0; i < _ptrsCount_Matrices; ++i) {
                    var e = this.Matrices[i];
                    var _label = _ptrs_Matrices[i];
                    bw.MarkLabel(_label);
                    bw.WriteMatrix4x4(System.Numerics.Matrix4x4.Transpose(e));
                  }
                }
                finally {
                  if (_ptrsCount_Matrices > 0) {
                    System.Buffers.ArrayPool<WriterLabel>.Shared.Return(_ptrs_Matrices);
                  }
                }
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
  public void TestPointersToPreallocatedMemoryCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class IntMemoryTable : IBinaryConvertible {
          [PointersToElements(IntegerType.UInt32)]
          public Memory<int> Values { get; } = new int[2];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Values (variable, I32[], pointers: U32)<br/>
        /// </remarks>
        public partial class IntMemoryTable;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class IntMemoryTable {
          public void Read(IBinaryReader br) {
            for (var i = 0; i < this.Values.Length; ++i) {
              var ptr = br.ReadUInt32();
              int _ptrElem = default!;
              var _prevPos = br.Position;
              br.Position = ptr;
              _ptrElem = br.ReadInt32();
              br.Position = _prevPos;
              this.Values.Span[i] = _ptrElem;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class IntMemoryTable {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Values");
              {
                var _ptrsCount_Values = this.Values.Length;
                var _ptrs_Values = _ptrsCount_Values == 0 ? Array.Empty<WriterLabel>() : System.Buffers.ArrayPool<WriterLabel>.Shared.Rent(_ptrsCount_Values);
                try {
                  for (var i = 0; i < _ptrsCount_Values; ++i) {
                    var _label = bw.CreateLabel();
                    _ptrs_Values[i] = _label;
                    bw.WritePointerToLabel(IntegerType.UInt32, _label);
                  }
                  for (var i = 0; i < _ptrsCount_Values; ++i) {
                    var e = this.Values.Span[i];
                    var _label = _ptrs_Values[i];
                    bw.MarkLabel(_label);
                    bw.WriteInt32(e);
                  }
                }
                finally {
                  if (_ptrsCount_Values > 0) {
                    System.Buffers.ArrayPool<WriterLabel>.Shared.Return(_ptrs_Values);
                  }
                }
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
  public void TestPointersToElementsOrNullScaledAndBiasedCodegen() {
    var gen = BinarySchemaTestUtil.GenerateAll(
        """
        using System.Collections.Generic;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class NullableAndScaledPointers : IBinaryConvertible {
          [PointersToElementsOrNull(IntegerType.UInt32, -1)]
          [UntilSentinel(0)]
          [NullTerminated]
          public string?[] NullableStrings { get; set; } = [];

          [PointersToElementsOrNull(IntegerType.UInt32, -1, BytesPerUnit = 4, OffsetBias = 4)]
          [ElementCount(IntegerType.Byte)]
          public List<PtrItem?> ScaledItems { get; } = [];
        }

        [BinarySchema]
        public sealed partial class PtrItem : IBinaryConvertible {
          public ushort Value { get; set; }
        }
        """);

    Assert.That(gen.Reader, Does.Contain("if (ptr =="));
    Assert.That(gen.Reader, Does.Contain("NullTerminatedString"));
    Assert.That(gen.Writer, Does.Contain("WritePointerToLabel"));
    Assert.That(gen.Writer, Does.Contain("WriteUInt32"));
  }
}

