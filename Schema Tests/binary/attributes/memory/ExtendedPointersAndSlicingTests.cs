using System.Linq;

using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class ExtendedPointersAndSlicingTests {
  [Test]
  public void TestExtendedPointerAttributesDiagnostics() {
    var fromEndWithBase = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadModes : IBinaryDeserializable {
          public uint BaseOff { get; set; }
          public uint Ptr { get; set; }

          [RAtPointer(nameof(Ptr), Base = nameof(BaseOff), FromEnd = true)]
          public uint Value { get; set; }
        }
        """);
    Assert.That(
        fromEndWithBase.Select(d => d.Id),
        Does.Contain(PointerBaseAndSharedValidator.CANNOT_COMBINE_POINTER_BASE_MODES_RULE.DiagnosticDescriptor.Id));

    var scopedToNextCombinedWithEndModes = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadSliceEnd : IBinaryDeserializable {
          public uint EndOff { get; set; }
          public uint Total { get; set; }

          [ElementCount(1)]
          public uint[] Offsets { get; set; } = [];

          [RElementCount(nameof(Offsets))]
          [RScopedToNextOffset(nameof(Offsets), EndOffset = nameof(EndOff), TotalSize = nameof(Total))]
          public uint[] Bad { get; set; } = [];
        }
        """);
    Assert.That(
        scopedToNextCombinedWithEndModes.Select(d => d.Id),
        Does.Contain(ScopedToNextOffsetValidator.SCOPED_TO_NEXT_OFFSET_CANNOT_COMBINE_END_MODES_RULE.DiagnosticDescriptor.Id));

    var badOffsetsMemberType = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadOffsetsElem : IBinaryDeserializable {
          public byte Count { get; set; }

          [ElementCount(nameof(Count))]
          public float[] Offsets { get; set; } = [];

          [RElementCount(nameof(Count))]
          [RScopedToNextOffset(nameof(Offsets))]
          public byte[][] Slices { get; set; } = [];
        }
        """);
    Assert.That(
        badOffsetsMemberType.Select(d => d.Id),
        Does.Contain(ScopedToNextOffsetValidator.SCOPED_TO_NEXT_OFFSET_INVALID_OFFSETS_MEMBER_RULE.DiagnosticDescriptor.Id));
  }

  [Test]
  public void TestNullTerminatedPointersToElementsCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class NullTerminatedStringTable : IBinaryConvertible {
          [PointersToElements(IntegerType.UInt32)]
          [UntilSentinel(0)]
          [NullTerminated]
          public string[] Names { get; set; } = [];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Names (variable, ASCII, null-terminated[], pointers: U32)<br/>
        /// </remarks>
        public partial class NullTerminatedStringTable;

        """,
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;

        namespace foo.bar;

        public partial class NullTerminatedStringTable {
          public void Read(IBinaryReader br) {
            {
              var temp = new List<string>();
              while (true) {
                var ptr = br.ReadUInt32();
                if (ptr == ((uint)0U)) {
                  break;
                }
                string _ptrElem = default!;
                var _prevPos = br.Position;
                br.Position = ptr;
                _ptrElem = br.ReadNullTerminatedString();
                br.Position = _prevPos;
                temp.Add(_ptrElem);
              }
              this.Names = temp.ToArray();
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class NullTerminatedStringTable {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Names");
              {
                var _ptrsCount_Names = this.Names.Length;
                var _ptrs_Names = _ptrsCount_Names == 0 ? Array.Empty<WriterLabel>() : System.Buffers.ArrayPool<WriterLabel>.Shared.Rent(_ptrsCount_Names);
                try {
                  for (var i = 0; i < _ptrsCount_Names; ++i) {
                    var _label = bw.CreateLabel();
                    _ptrs_Names[i] = _label;
                    bw.WritePointerToLabel(IntegerType.UInt32, _label);
                  }
                  bw.WriteUInt32(((uint)0U));
                  for (var i = 0; i < _ptrsCount_Names; ++i) {
                    var e = this.Names[i];
                    var _label = _ptrs_Names[i];
                    bw.MarkLabel(_label);
                    bw.WriteNullTerminatedString(e);
                  }
                }
                finally {
                  if (_ptrsCount_Names > 0) {
                    System.Buffers.ArrayPool<WriterLabel>.Shared.Return(_ptrs_Names);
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
  public void TestRScopedToNextOffsetAndPointerTransformsCodegen() {
    var sliceGen = BinarySchemaTestUtil.GenerateAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class Archive : IBinaryDeserializable {
          public byte Count { get; private set; }
          public uint TotalSize { get; private set; }

          [RElementCount(nameof(Count))]
          public uint[] Offsets { get; set; } = [];

          [RElementCount(nameof(Count))]
          [RScopedToNextOffset(nameof(Offsets), TotalSize = nameof(TotalSize), BytesPerUnit = 4, IncludedHeaderBytes = 4)]
          public SliceEntry[] Containers { get; set; } = [];
        }

        [BinarySchema]
        public partial class SliceEntry : IBinaryDeserializable {
          [RUntilEof]
          public byte[] Raw { get; set; } = [];
        }
        """);

    Assert.That(sliceGen.Reader, Does.Contain("ScopedReadAt(_elemStart, _elemLen"));
    Assert.That(sliceGen.Reader, Does.Contain("<< 2"));

    var ptrGen = BinarySchemaTestUtil.GenerateAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitDeferredAtEnd("Data")]
        public partial class BiasedPacket : IBinaryConvertible {
          [WPointerTo(nameof(Target), BytesPerUnit = 4, OffsetBias = 4, SubtractBase = 8)]
          public uint Ptr { get; private set; }

          [RAtPointer(nameof(Ptr), BytesPerUnit = 4, OffsetBias = 4, SubtractBase = 8)]
          [WDeferTo("Data")]
          public uint Target { get; set; }
        }
        """);

    Assert.That(ptrGen.Writer, Does.Contain("WritePointerToMemberRelativeToScope"));

    var maskedFromEndGen = BinarySchemaTestUtil.GenerateAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class MaskedFromEndPacket : IBinaryDeserializable {
          public uint MaskedPtr { get; set; }

          [RAtPointer(nameof(MaskedPtr), AddressMask = 0x7FFFFFFF, FromEnd = true)]
          public uint TailVal { get; set; }
        }
        """);

    Assert.That(maskedFromEndGen.Reader, Does.Contain("0x7FFFFFFFUL"));
    Assert.That(maskedFromEndGen.Reader, Does.Contain("br.Length - "));
  }
}

