using System;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class DynamicNumberAndSequenceFormatTests {
  [Test]
  public void TestDynamicNumberFormatAttributeProperties() {
    var dynamicAttr = new NumberFormatAttribute("MyFormat");
    Assert.AreEqual(NumberType.Undefined, dynamicAttr.NumberType);
    Assert.AreEqual("MyFormat", dynamicAttr.FormatMemberName);

    var staticAttr = new NumberFormatAttribute(NumberType.Half);
    Assert.AreEqual(NumberType.Half, staticAttr.NumberType);
    Assert.IsNull(staticAttr.FormatMemberName);
  }

  [Test]
  public void TestDynamicNumberFormatScalarsAndVectorsCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class DynNumbers : IBinaryConvertible {
          public NumberType Fmt { get; set; }

          [NumberFormat(nameof(Fmt))]
          public float F32 { get; set; }

          [NumberFormat(nameof(Fmt))]
          public double F64 { get; set; }

          [NumberFormat(nameof(Fmt))]
          public Vector3 Vec { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x4 / 4 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Fmt (4 B, I32 -&gt; NumberType)<br/>
        ///     - 0x04: F32 (variable, Fmt -&gt; float)<br/>
        ///     - (indeterminate): F64 (variable, Fmt -&gt; double)<br/>
        ///     - (indeterminate): Vec (variable, Vector3 (Fmt))<br/>
        /// </remarks>
        public partial class DynNumbers;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class DynNumbers {
          public void Read(IBinaryReader br) {
            this.Fmt = (schema.binary.NumberType) br.ReadInt32();
            this.F32 = br.ReadSingle(this.Fmt);
            this.F64 = br.ReadDouble(this.Fmt);
            this.Vec = br.ReadVector3(this.Fmt);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class DynNumbers {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("Fmt");
              bw.WriteInt32((int) this.Fmt);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("F32");
              bw.WriteSingle(this.F32, this.Fmt);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("F64");
              bw.WriteDouble(this.F64, this.Fmt);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Vec");
              bw.WriteVector3(this.Vec, this.Fmt);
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
  public void TestDynamicNumberAndIntegerFormatSequencesCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using System.Numerics;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class DynSequences : IBinaryConvertible {
          public NumberType NumFmt { get; set; }
          public IntegerType IntWidth { get; set; }

          [WElementCountOf(nameof(Floats))]
          [WElementCountOf(nameof(Uvs))]
          [WElementCountOf(nameof(Indices))]
          private uint count_;

          [RElementCount(nameof(count_))]
          [NumberFormat(nameof(NumFmt))]
          public float[] Floats { get; set; } = [];

          [RElementCount(nameof(count_))]
          [NumberFormat(nameof(NumFmt))]
          public Vector2[] Uvs { get; set; } = [];

          [RElementCount(nameof(count_))]
          [IntegerFormat(nameof(IntWidth))]
          public uint[] Indices { get; set; } = [];

          [RUntilEof]
          [IntegerFormat(nameof(IntWidth))]
          public int[] EofDeltas { get; set; } = [];
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0xC / 12 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: NumFmt (4 B, I32 -&gt; NumberType)<br/>
        ///     - 0x04: IntWidth (4 B, I32 -&gt; IntegerType)<br/>
        ///     - 0x08: count_ (4 B, U32, count -&gt; Floats, Uvs, Indices)<br/>
        ///     - 0x0C: Floats (variable, NumFmt -&gt; float[])<br/>
        ///     - (indeterminate): Uvs (variable, Vector2[], NumFmt)<br/>
        ///     - (indeterminate): Indices (variable, IntWidth -&gt; uint[])<br/>
        ///     - (indeterminate): EofDeltas (variable, IntWidth -&gt; int[])<br/>
        /// </remarks>
        public partial class DynSequences;

        """,
        """
        using System;
        using System.Collections.Generic;
        using schema.binary;
        using schema.util.sequences;

        namespace foo.bar;

        public partial class DynSequences {
          public void Read(IBinaryReader br) {
            this.NumFmt = (schema.binary.NumberType) br.ReadInt32();
            this.IntWidth = (schema.binary.IntegerType) br.ReadInt32();
            this.count_ = br.ReadUInt32();
            this.Floats = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Floats, (int) this.count_);
            br.ReadSingles(this.Floats, this.NumFmt);
            this.Uvs = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Uvs, (int) this.count_);
            br.ReadVector2s(this.Uvs, this.NumFmt);
            this.Indices = SequencesUtil.AllocateOrReuseUnmanagedArray(this.Indices, (int) this.count_);
            br.ReadUInt32s(this.Indices, this.IntWidth);
            this.EofDeltas = br.ReadInt32sUntilEof(this.IntWidth);
          }
        }

        """,
        """
        using System;
        using schema.binary;
        using schema.util.asserts;

        namespace foo.bar;

        public partial class DynSequences {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.MarkStartOfMember("NumFmt");
              bw.WriteInt32((int) this.NumFmt);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("IntWidth");
              bw.WriteInt32((int) this.IntWidth);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("count_");
              Asserts.AllEqual(Floats.Length, Uvs.Length, Indices.Length);
              bw.WriteUInt32((uint) Floats.Length);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Floats");
              bw.WriteSingles(this.Floats, this.NumFmt);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Uvs");
              bw.WriteVector2s(this.Uvs, this.NumFmt);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Indices");
              bw.WriteUInt32s(this.Indices, this.IntWidth);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("EofDeltas");
              bw.WriteInt32s(this.EofDeltas, this.IntWidth);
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
  public void TestDynamicNumberFormatDiagnostics() {
    var badFormatMember = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadDynNumMember : IBinaryDeserializable {
          public byte NotANumberType { get; set; }

          [NumberFormat(nameof(NotANumberType))]
          public float Value { get; set; }
        }
        """);
    Assert.That(
        badFormatMember.Select(d => d.Id),
        Does.Contain(FloatAttributesCanOnlyBeUsedOnFloatsValidator
                         .INVALID_DYNAMIC_NUMBER_FORMAT_MEMBER_RULE
                         .DiagnosticDescriptor.Id));

    var badSeqFormatMember = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class BadDynSeqNumMember : IBinaryDeserializable {
          public IntegerType WrongType { get; set; }

          [NumberFormat(nameof(WrongType))]
          [RUntilEof]
          public float[] Values { get; set; } = [];
        }
        """);
    Assert.That(
        badSeqFormatMember.Select(d => d.Id),
        Does.Contain(FloatAttributesCanOnlyBeUsedOnFloatsValidator
                         .INVALID_DYNAMIC_NUMBER_FORMAT_MEMBER_RULE
                         .DiagnosticDescriptor.Id));

    var afterFormatMember = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class OrderBad : IBinaryDeserializable {
          [NumberFormat(nameof(FmtLater))]
          public float Value { get; set; }

          public NumberType FmtLater { get; set; }
        }
        """);
    Assert.That(
        afterFormatMember.Select(d => d.Id),
        Does.Contain(Rules.DependentMustComeAfterSource.Id));

    var withFixedPoint = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ConflictFixedPoint : IBinaryDeserializable {
          public NumberType Fmt { get; set; }

          [NumberFormat(nameof(Fmt))]
          [FixedPoint(1, 7, 8)]
          public float Value { get; set; }
        }
        """);
    Assert.That(
        withFixedPoint.Select(d => d.Id),
        Does.Contain(FloatAttributesCanOnlyBeUsedOnFloatsValidator
                         .DYNAMIC_NUMBER_FORMAT_CANNOT_USE_FIXED_POINT_RULE
                         .DiagnosticDescriptor.Id));

    var onBoolOrEnum = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public enum MyFlag { A, B }

        [BinarySchema]
        public partial class BadDynTarget : IBinaryDeserializable {
          public NumberType Fmt { get; set; }

          [NumberFormat(nameof(Fmt))]
          [IntegerFormat(IntegerType.Byte)]
          public bool Flag { get; set; }

          [NumberFormat(nameof(Fmt))]
          public MyFlag EnumVal { get; set; }
        }
        """);
    Assert.That(
        onBoolOrEnum.Select(d => d.Id),
        Does.Contain(Rules.UnexpectedAttribute.Id));
  }

  [Test]
  public async Task TestScalarReadWriteAssertAndUntilEofRuntimeHelpers() {
    var formats = new[] {
        NumberType.SByte,
        NumberType.Byte,
        NumberType.Int16,
        NumberType.UInt16,
        NumberType.Int24,
        NumberType.UInt24,
        NumberType.Int32,
        NumberType.UInt32,
        NumberType.Int64,
        NumberType.UInt64,
        NumberType.ULeb128,
        NumberType.SLeb128,
        NumberType.Vlq,
        NumberType.ZigZag32,
        NumberType.ZigZag64,
        NumberType.Half,
        NumberType.Single,
        NumberType.Double,
        NumberType.SNorm8,
        NumberType.UNorm8,
        NumberType.SNorm16,
        NumberType.UNorm16,
    };

    foreach (var fmt in formats) {
      var expected = fmt switch {
          NumberType.SNorm8 or NumberType.SNorm16 => -0.5f,
          NumberType.UNorm8 or NumberType.UNorm16 => 0.5f,
          NumberType.Byte or NumberType.UInt16 or NumberType.UInt24
              or NumberType.UInt32 or NumberType.UInt64
              or NumberType.ULeb128 or NumberType.Vlq => 7f,
          NumberType.SByte or NumberType.Int16 or NumberType.Int24
              or NumberType.Int32 or NumberType.Int64
              or NumberType.SLeb128 or NumberType.ZigZag32
              or NumberType.ZigZag64 => -7f,
          _ => 12.5f,
      };

      using var ms = new MemoryStream();
      var bw = new SchemaBinaryWriter();
      bw.WriteSingle(expected, fmt);
      bw.WriteDouble(expected, fmt);
      await bw.CompleteAndCopyToAsync(ms);

      ms.Position = 0;
      using var br = new SchemaBinaryReader(ms);
      br.AssertSingle(expected, fmt);
      br.AssertDouble(expected, fmt);
      Assert.IsTrue(br.Eof);
    }

    // UntilEof for fixed-width and variable-width number and vector formats
    {
      using var ms = new MemoryStream();
      var bw = new SchemaBinaryWriter();
      float[] srcFloats = [0f, 0.25f, 0.5f, 1f];
      bw.WriteSingles(srcFloats, NumberType.UNorm16);
      await bw.CompleteAndCopyToAsync(ms);

      ms.Position = 0;
      using var br = new SchemaBinaryReader(ms);
      var readFloats = br.ReadSinglesUntilEof(NumberType.UNorm16);
      Assert.AreEqual(srcFloats.Length, readFloats.Length);
      for (var i = 0; i < srcFloats.Length; ++i) {
        Assert.AreEqual(srcFloats[i], readFloats[i], 0.001f);
      }
      Assert.AreEqual(0, br.ReadSinglesUntilEof(NumberType.UNorm16).Length);
    }

    {
      using var ms = new MemoryStream();
      var bw = new SchemaBinaryWriter();
      double[] srcDoubles = [100, 20000000000L, -30000000000L];
      bw.WriteDoubles(srcDoubles, NumberType.ZigZag64);
      await bw.CompleteAndCopyToAsync(ms);

      ms.Position = 0;
      using var br = new SchemaBinaryReader(ms);
      Assert.AreEqual(srcDoubles, br.ReadDoublesUntilEof(NumberType.ZigZag64));
    }

    {
      using var ms = new MemoryStream();
      var bw = new SchemaBinaryWriter();
      Vector3[] srcVecs = [new Vector3(1, 2, 3), new Vector3(-4, 5, 6)];
      bw.WriteVector3s(srcVecs, NumberType.Half);
      await bw.CompleteAndCopyToAsync(ms);

      ms.Position = 0;
      using var br = new SchemaBinaryReader(ms);
      Assert.AreEqual(srcVecs, br.ReadVector3sUntilEof(NumberType.Half));
    }

    {
      using var ms = new MemoryStream();
      var bw = new SchemaBinaryWriter();
      Vector2[] srcUvs = [new Vector2(1, 2), new Vector2(300, 400)];
      bw.WriteVector2s(srcUvs, NumberType.ULeb128);
      await bw.CompleteAndCopyToAsync(ms);

      ms.Position = 0;
      using var br = new SchemaBinaryReader(ms);
      Assert.AreEqual(srcUvs, br.ReadVector2sUntilEof(NumberType.ULeb128));
    }

    {
      using var ms = new MemoryStream();
      var bw = new SchemaBinaryWriter();
      bw.WriteVector4s([new Vector4(0.5f, -0.5f, 1f, 0f)], NumberType.SNorm16);
      await bw.CompleteAndCopyToAsync(ms);

      ms.Position = 0;
      using var br = new SchemaBinaryReader(ms);
      var read = br.ReadVector4sUntilEof(NumberType.SNorm16);
      Assert.AreEqual(1, read.Length);
      Assert.AreEqual(0.5f, read[0].X, 0.001f);
      Assert.AreEqual(-0.5f, read[0].Y, 0.001f);
    }

    {
      using var ms = new MemoryStream();
      var bw = new SchemaBinaryWriter();
      bw.WriteQuaternions([new Quaternion(1f, 2f, 3f, 4f)], NumberType.Half);
      await bw.CompleteAndCopyToAsync(ms);

      ms.Position = 0;
      using var br = new SchemaBinaryReader(ms);
      Assert.AreEqual(
          new[] { new Quaternion(1f, 2f, 3f, 4f) },
          br.ReadQuaternionsUntilEof(NumberType.Half));
    }

    // UntilEof integer helpers for fixed-width and variable-width
    {
      using var ms = new MemoryStream();
      var bw = new SchemaBinaryWriter();
      uint[] srcUints = [1, 300, 70000];
      bw.WriteUInt32s(srcUints, IntegerType.ULeb128);
      await bw.CompleteAndCopyToAsync(ms);

      ms.Position = 0;
      using var br = new SchemaBinaryReader(ms);
      Assert.AreEqual(srcUints, br.ReadUInt32sUntilEof(IntegerType.ULeb128));
    }

    {
      using var ms = new MemoryStream();
      var bw = new SchemaBinaryWriter();
      int[] srcInts = [-500, 0, 500];
      bw.WriteInt32s(srcInts, IntegerType.Int16);
      await bw.CompleteAndCopyToAsync(ms);

      ms.Position = 0;
      using var br = new SchemaBinaryReader(ms);
      Assert.AreEqual(srcInts, br.ReadInt32sUntilEof(IntegerType.Int16));
    }

    {
      byte[] srcBytes = [1, 2, 3];
      sbyte[] srcSBytes = [-1, 2, -3];
      short[] srcInt16 = [-10, 20];
      ushort[] srcUInt16 = [10, 200];
      long[] srcInt64 = [-1000, 1000];
      ulong[] srcUInt64 = [1000, 2000];

      using (var ms = new MemoryStream()) {
        var bw = new SchemaBinaryWriter();
        bw.WriteBytes(srcBytes, IntegerType.Byte);
        await bw.CompleteAndCopyToAsync(ms);
        ms.Position = 0;
        using var br = new SchemaBinaryReader(ms);
        Assert.AreEqual(srcBytes, br.ReadBytesUntilEof(IntegerType.Byte));
      }

      using (var ms = new MemoryStream()) {
        var bw = new SchemaBinaryWriter();
        bw.WriteSBytes(srcSBytes, IntegerType.SLeb128);
        await bw.CompleteAndCopyToAsync(ms);
        ms.Position = 0;
        using var br = new SchemaBinaryReader(ms);
        Assert.AreEqual(srcSBytes, br.ReadSBytesUntilEof(IntegerType.SLeb128));
      }

      using (var ms = new MemoryStream()) {
        var bw = new SchemaBinaryWriter();
        bw.WriteInt16s(srcInt16, IntegerType.ZigZag32);
        await bw.CompleteAndCopyToAsync(ms);
        ms.Position = 0;
        using var br = new SchemaBinaryReader(ms);
        Assert.AreEqual(srcInt16, br.ReadInt16sUntilEof(IntegerType.ZigZag32));
      }

      using (var ms = new MemoryStream()) {
        var bw = new SchemaBinaryWriter();
        bw.WriteUInt16s(srcUInt16, IntegerType.UInt16);
        await bw.CompleteAndCopyToAsync(ms);
        ms.Position = 0;
        using var br = new SchemaBinaryReader(ms);
        Assert.AreEqual(srcUInt16, br.ReadUInt16sUntilEof(IntegerType.UInt16));
      }

      using (var ms = new MemoryStream()) {
        var bw = new SchemaBinaryWriter();
        bw.WriteInt64s(srcInt64, IntegerType.ZigZag64);
        await bw.CompleteAndCopyToAsync(ms);
        ms.Position = 0;
        using var br = new SchemaBinaryReader(ms);
        Assert.AreEqual(srcInt64, br.ReadInt64sUntilEof(IntegerType.ZigZag64));
      }

      using (var ms = new MemoryStream()) {
        var bw = new SchemaBinaryWriter();
        bw.WriteUInt64s(srcUInt64, IntegerType.Vlq);
        await bw.CompleteAndCopyToAsync(ms);
        ms.Position = 0;
        using var br = new SchemaBinaryReader(ms);
        Assert.AreEqual(srcUInt64, br.ReadUInt64sUntilEof(IntegerType.Vlq));
      }
    }
  }
}

