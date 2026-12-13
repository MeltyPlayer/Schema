using System.Linq;

using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.attributes;

internal class BasePositionScopeAndSizeTests {
  [Test]
  public void TestWSizeOfBasePositionScopeCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [BasePositionScope]
        public partial class SizedChunk : IBinaryConvertible {
          public uint Magic { get; set; }

          [WSizeOfBasePositionScope(BytesPerUnit = 4, IncludedHeaderBytes = -8)]
          public uint BodyWords { get; set; }

          [AlignEnd(4)]
          public byte Payload { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0xC (12 bytes)<br/>
        ///   BasePositionScope<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Magic (4 B, U32)<br/>
        ///     - 0x04: BodyWords (4 B, U32)<br/>
        ///     - 0x08: Payload (1 B, U8)<br/>
        ///     - 0x09: Align(4) (+3 B)<br/>
        /// </remarks>
        public partial class SizedChunk {
          public const int SCHEMA_SIZE = 0xC;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SizedChunk {
          public void Read(IBinaryReader br) {
            br.PushBasePositionScope();
            this.Magic = br.ReadUInt32();
            this.BodyWords = br.ReadUInt32();
            this.Payload = br.ReadByte();
            br.Align(4);
            br.PopBasePositionScope();
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SizedChunk {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
              bw.PushBasePositionScope();
              bw.MarkStartOfMember("Magic");
              bw.WriteUInt32(this.Magic);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("BodyWords");
              bw.WriteSizeOfBasePositionScope(IntegerType.UInt32, bytesPerUnit: 4, includedHeaderBytes: -8);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Payload");
              bw.WriteByte(this.Payload);
              bw.MarkEndOfMember();
              bw.Align(4);
              bw.PopBasePositionScope();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestWSizeOfBasePositionScopeRequiresEnclosingScope() {
    var diagnostics = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class OrphanSizedChunk : IBinarySerializable {
          [WSizeOfBasePositionScope]
          public uint ScopeSize { get; set; }
        }
        """);

    Assert.That(
        diagnostics.Select(d => d.Id),
        Does.Contain(
            WLengthOfAndSizeOfCanOnlyBeUsedOnIntegersValidator
                .MISSING_BASE_POSITION_SCOPE_FOR_WSIZE_RULE.DiagnosticDescriptor.Id));
  }

  [Test]
  public void TestChildWSizeOfBasePositionScopeWithoutParentScopeReportsError() {
    var diagnostics = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ChildHeader : IBinarySerializable {
          [WSizeOfBasePositionScope]
          public uint ScopeSize { get; set; }
        }

        [BinarySchema]
        public partial class UnscopedRoot : IBinarySerializable {
          public ChildHeader Header { get; } = new();
        }
        """);

    Assert.That(
        diagnostics.Select(d => d.Id),
        Does.Contain(
            WLengthOfAndSizeOfCanOnlyBeUsedOnIntegersValidator
                .MISSING_BASE_POSITION_SCOPE_FOR_WSIZE_RULE.DiagnosticDescriptor.Id));
  }

  [Test]
  public void TestChildWSizeOfBasePositionScopeSatisfiedByParentScope() {
    var diagnostics = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ChildHeader : IBinarySerializable {
          [WSizeOfBasePositionScope]
          public uint ScopeSize { get; set; }
        }

        [BinarySchema]
        [BasePositionScope]
        public partial class ScopedRoot : IBinarySerializable {
          public ChildHeader Header { get; } = new();
          public byte Data { get; set; }
        }
        """);

    Assert.IsEmpty(diagnostics);
  }

  [Test]
  public void TestManualPushBasePositionScopeSatisfiesWSizeOfBasePositionScope() {
    var diagnostics = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class ManualScopedRoot : IBinarySerializable {
          [WLogic]
          private void Push(IBinaryWriter bw) => bw.PushBasePositionScope();

          [WSizeOfBasePositionScope]
          public uint ScopeSize { get; set; }

          public byte Data { get; set; }

          [WLogic]
          private void Pop(IBinaryWriter bw) => bw.PopBasePositionScope();
        }
        """);

    Assert.IsEmpty(diagnostics);
  }

  [Test]
  public void TestWSizeOfBasePositionScopeValidationRules() {
    var nonIntDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [BasePositionScope]
        public partial class BadNonInt : IBinarySerializable {
          [WSizeOfBasePositionScope]
          public float Size { get; set; }
        }
        """);
    Assert.That(
        nonIntDiags.Select(d => d.Id),
        Does.Contain(
            WLengthOfAndSizeOfCanOnlyBeUsedOnIntegersValidator
                .WSIZE_OF_BASE_POSITION_SCOPE_CAN_ONLY_BE_USED_ON_INTEGERS_RULE.DiagnosticDescriptor.Id));

    var conflictDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [BasePositionScope]
        public partial class BadConflict : IBinarySerializable {
          [WSizeOfBasePositionScope]
          [WSizeOfStream]
          public uint Size { get; set; }
        }
        """);
    Assert.That(
        conflictDiags.Select(d => d.Id),
        Does.Contain(
            WLengthOfAndSizeOfCanOnlyBeUsedOnIntegersValidator
                .CONFLICTING_WRITE_ATTRIBUTES_RULE.DiagnosticDescriptor.Id));

    var varIntDiags = BinarySchemaTestUtil.GetAllDiagnostics(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [BasePositionScope]
        public partial class BadVarInt : IBinarySerializable {
          [WSizeOfBasePositionScope]
          [IntegerFormat(IntegerType.ZigZag32)]
          public int Size { get; set; }
        }
        """);
    Assert.That(
        varIntDiags.Select(d => d.Id),
        Does.Contain(
            ScalingAndByteLengthValidator
                .VARIABLE_LENGTH_INTEGER_NOT_SUPPORTED_FOR_PATCH_OR_POINTER_RULE.DiagnosticDescriptor.Id));
  }
}

