using NUnit.Framework;

using schema.binary.validators;

namespace schema.binary.attributes;

internal class PointerBaseAndSharedTests {
  [Test]
  public void TestRPositionBaseCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BasePacket : IBinaryConvertible {
          [WPointerTo(nameof(Payload), Base = nameof(DataBase))]
          public uint PayloadOffset { get; private set; }

          [RPosition]
          public long DataBase { get; private set; }

          public byte Prefix { get; set; }

          [RAtPointer(nameof(PayloadOffset), Base = nameof(DataBase))]
          public byte Payload { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x5 (5 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: PayloadOffset (4 B, U32, pointer -&gt; Payload)<br/>
        ///     - 0x04: DataBase (0 B, [RPosition])<br/>
        ///     - 0x04: Prefix (1 B, U8)<br/>
        ///<br/>
        ///   Out-of-line:<br/>
        ///     - Payload: @PayloadOffset (1 B, U8, base DataBase)<br/>
        /// </remarks>
        public partial class BasePacket {
          public const int SCHEMA_SIZE = 0x5;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class BasePacket {
          public void Read(IBinaryReader br) {
            this.PayloadOffset = br.ReadUInt32();
            this.DataBase = br.Position;
            this.Prefix = br.ReadByte();
            {
              var tempLocation = br.Position;
              br.Position = (this.DataBase + this.PayloadOffset);
              this.Payload = br.ReadByte();
              br.Position = tempLocation;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class BasePacket {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("PayloadOffset");
              bw.WritePointerToMemberRelativeToMember(IntegerType.UInt32, "Payload", 0, "DataBase", 0);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("DataBase");
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Prefix");
              bw.WriteByte(this.Prefix);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Payload");
              bw.WriteByte(this.Payload);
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
  public void TestSelfRelativeCodegen() {
    BinarySchemaTestUtil.AssertGenerated(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class SelfRelPacket : IBinaryConvertible {
          [WPointerTo(nameof(Payload), SelfRelative = true)]
          public int Offset { get; private set; }

          public byte Padding { get; set; }

          [RAtPointer(nameof(Offset), SelfRelative = true)]
          public byte Payload { get; set; }
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x5 (5 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Offset (4 B, I32, pointer -&gt; Payload)<br/>
        ///     - 0x04: Padding (1 B, U8)<br/>
        ///<br/>
        ///   Out-of-line:<br/>
        ///     - Payload: @Offset (1 B, U8, self-relative)<br/>
        /// </remarks>
        public partial class SelfRelPacket {
          public const int SCHEMA_SIZE = 0x5;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SelfRelPacket {
          public void Read(IBinaryReader br) {
            long _pos_Offset = 0;
            _pos_Offset = br.Position;
            this.Offset = br.ReadInt32();
            this.Padding = br.ReadByte();
            {
              var tempLocation = br.Position;
              br.Position = (_pos_Offset + this.Offset);
              this.Payload = br.ReadByte();
              br.Position = tempLocation;
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class SelfRelPacket {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Offset");
              bw.WritePointerToMemberRelativeToSelf(IntegerType.Int32, "Payload");
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Padding");
              bw.WriteByte(this.Padding);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Payload");
              bw.WriteByte(this.Payload);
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
  public void TestSharedContainerCodegen() {
    BinarySchemaTestUtil.AssertGeneratedForAll(
        """
        #nullable enable

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class SharedItem : IBinaryConvertible {
          public byte Value { get; set; }
        }

        [BinarySchema]
        [WEmitDeferredAtEnd("Pool")]
        public sealed partial class SharedOwner : IBinaryConvertible {
          [WPointerTo(nameof(Node))]
          public uint NodeOffset { get; private set; }

          [RAtPointer(nameof(NodeOffset))]
          [SharedReference]
          [WDeferTo("Pool")]
          public SharedItem Node { get; set; } = new();
        }
        """,
        // SharedItem read / write
        ("""
         using System;
         using schema.binary;

         namespace foo.bar;

         public partial class SharedItem {
           public void Read(IBinaryReader br) {
             this.Value = br.ReadByte();
           }
         }

         """,
         """
         using System;
         using schema.binary;

         namespace foo.bar;

         public partial class SharedItem {
           public void Write(IBinaryWriter bw) {
             bw.WriteByte(this.Value);
           }
         }

         """),
        // SharedOwner read / write
        ("""
         using System;
         using schema.binary;

         namespace foo.bar;

         public partial class SharedOwner {
           public void Read(IBinaryReader br) {
             this.NodeOffset = br.ReadUInt32();
             {
               var tempLocation = br.Position;
               br.Position = this.NodeOffset;
               {
                 var _absPos = br.GetAbsolutePosition();
                 if (br.TryGetShared<SharedItem>(_absPos, out var _shared)) {
                   this.Node = _shared;
                 }
                 else {
                   var value = new SharedItem();
                   br.SetShared(_absPos, value);
                   value.Read(br);
                   this.Node = value;
                 }
               }
               br.Position = tempLocation;
             }
           }
         }

         """,
         """
         using System;
         using schema.binary;

         namespace foo.bar;

         public partial class SharedOwner {
           public void Write(IBinaryWriter bw) {
             bw.PushTrackedContainerScope();
             try {
               bw.PushDeferredScope("Pool");
               bw.MarkStartOfMember("NodeOffset");
               bw.WritePointerToMemberRelativeToScope(IntegerType.UInt32, "Node");
               bw.MarkEndOfMember();
               if (bw.TryBeginSharedWrite(this.Node, out var _shared_Node)) {
                 bw.DeferTo("Pool", _bw => {
                   _bw.BeginSharedWrite(_shared_Node);
                   _bw.MarkStartOfMember("Node");
                   this.Node.Write(_bw);
                   _bw.MarkEndOfMember();
                   _bw.EndSharedWrite(_shared_Node);
                 });
               }
               else {
                 bw.MarkSharedMember("Node", _shared_Node);
               }
               bw.PopAndEmitDeferredScope("Pool");
             }
             finally {
               bw.PopContainerScope();
             }
           }
         }

         """));
  }

  [Test]
  public void TestCannotCombineBaseAndSelfRelative() {
    var parsed = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class InvalidBaseCombo : IBinaryConvertible {
          [WPointerTo(nameof(Data), Base = nameof(Anchor), SelfRelative = true)]
          public int Offset { get; private set; }

          public byte Anchor { get; set; }

          [RAtPointer(nameof(Offset))]
          public byte Data { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        parsed.Diagnostics,
        PointerBaseAndSharedValidator
            .CANNOT_COMBINE_POINTER_BASE_MODES_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestMissingBaseDeferredProducesDiagnostic() {
    var parsed = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class MissingSectionBase : IBinaryConvertible {
          [WPointerTo(nameof(Data), BaseDeferred = "MissingSec")]
          public uint Offset { get; private set; }

          [RAtPointer(nameof(Offset))]
          public byte Data { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        parsed[0].Diagnostics,
        DeferredValidator.MISSING_EMIT_DEFERRED_RULE.DiagnosticDescriptor);
  }

  [Test]
  public void TestSelfRelativeCrossContainerRAtPositionProducesDiagnostic() {
    var parsed = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Header : IBinaryDeserializable {
          public int Offset { get; set; }
        }

        [BinarySchema]
        public sealed partial class CrossContainerSelfRel : IBinaryDeserializable {
          public Header Head { get; } = new();

          [RAtPointer(nameof(Head) + "." + nameof(Header.Offset), SelfRelative = true)]
          public byte Data { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        parsed[1].Diagnostics,
        PointerBaseAndSharedValidator
            .SELF_RELATIVE_OFFSET_MUST_BE_LOCAL_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestAtPositionBaseMustBeIntegerProducesDiagnostic() {
    var parsed = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class AnchorBox : IBinaryDeserializable {
          public byte ByteVal { get; set; }
        }

        [BinarySchema]
        public sealed partial class InvalidBaseType : IBinaryDeserializable {
          public AnchorBox Anchor { get; } = new();
          public uint Offset { get; set; }

          [RAtPointer(nameof(Offset), Base = nameof(Anchor))]
          public byte Data { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        parsed[1].Diagnostics,
        PointerBaseAndSharedValidator
            .AT_POSITION_BASE_MUST_BE_INTEGER_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestSharedRequiresPointerOrPositionProducesDiagnostic() {
    var parsed = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class Box : IBinaryConvertible {
          public byte Value { get; set; }
        }

        [BinarySchema]
        public sealed partial class InvalidSharedInline : IBinaryConvertible {
          [SharedReference]
          public Box Item { get; set; } = new();
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        parsed[1].Diagnostics,
        PointerBaseAndSharedValidator
            .SHARED_REQUIRES_POINTER_OR_POSITION_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestSharedRequiresReferenceTypeProducesDiagnostic() {
    var parsed = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class InvalidSharedPrimitive : IBinaryConvertible {
          [WPointerTo(nameof(Val))]
          public uint Offset { get; private set; }

          [RAtPointer(nameof(Offset))]
          [SharedReference]
          public int Val { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        parsed.Diagnostics,
        PointerBaseAndSharedValidator
            .SHARED_REQUIRES_REFERENCE_TYPE_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestIndexedRAtPointerValidationAndInference() {
    var strideWithoutIndex = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadStride : IBinaryDeserializable {
          public uint TablePtr { get; set; }

          [RAtPointer(nameof(TablePtr), Stride = 8)]
          public uint Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        strideWithoutIndex.Diagnostics,
        PointerBaseAndSharedValidator
            .INDEXED_AT_POINTER_STRIDE_REQUIRES_INDEX_RULE
            .DiagnosticDescriptor);

    var indexOnSeqOffset = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadSeqIndex : IBinaryDeserializable {
          [ElementCount(2u)]
          private uint[] offsets_ = [];

          public byte Idx { get; set; }

          [RAtPointer(nameof(offsets_), Index = nameof(Idx), Stride = 4)]
          [ElementCount(2u)]
          public uint[] Values { get; set; } = [];
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        indexOnSeqOffset.Diagnostics,
        PointerBaseAndSharedValidator
            .INDEXED_AT_POINTER_CANNOT_COMBINE_WITH_SEQUENCE_OFFSET_RULE
            .DiagnosticDescriptor);

    var unableToInferStride = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadVarSizeInfer : IBinaryDeserializable {
          public uint TablePtr { get; set; }
          public byte Idx { get; set; }

          [RAtPointer(nameof(TablePtr), Index = nameof(Idx))]
          [NullTerminated]
          public string Name { get; set; } = "";
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        unableToInferStride.Diagnostics,
        PointerBaseAndSharedValidator
            .INDEXED_AT_POINTER_UNABLE_TO_INFER_STRIDE_RULE
            .DiagnosticDescriptor);

    var onConvertible = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadConvertible : IBinaryConvertible {
          public uint TablePtr { get; set; }
          public byte Idx { get; set; }

          [RAtPointer(nameof(TablePtr), Index = nameof(Idx), Stride = 4)]
          public uint Value { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        onConvertible.Diagnostics,
        PointerBaseAndSharedValidator
            .INDEXED_AT_POINTER_NOT_ALLOWED_ON_CONVERTIBLE_RULE
            .DiagnosticDescriptor);
  }

  [Test]
  public void TestOriginMemberNullWhenConditionsAndKeyedPointerValidators() {
    // 1. Conflicting PointerOrigin + PointerOriginMember, invalid origin target, ReadNew Parent.* origin
    var badOrigins = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadOrigins : IBinaryDeserializable {
          public uint BaseOff { get; set; }
          public float NotAnInt { get; set; }
          public uint Off1 { get; set; }
          public uint Off2 { get; set; }

          [RAtPointer(nameof(Off1), PointerOrigin = 4, PointerOriginMember = nameof(BaseOff))]
          public byte A { get; set; }

          [RAtPointer(nameof(Off2), PointerOriginMember = nameof(NotAnInt))]
          public byte B { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badOrigins.Diagnostics,
        PointerBaseAndSharedValidator.CONFLICTING_POINTER_ORIGIN_RULE.DiagnosticDescriptor,
        PointerBaseAndSharedValidator.INVALID_POINTER_ORIGIN_MEMBER_RULE.DiagnosticDescriptor);

    var readNewParentOrigin = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ParentOrigin : IBinaryDeserializable {
          public uint BaseVal { get; set; }
          public ReadNewChild Child { get; } = new();
        }

        [BinarySchema]
        public sealed partial class ReadNewChild : IBinaryDeserializable, IChildOf<ParentOrigin> {
          public ParentOrigin Parent { get; set; } = null!;
          public uint Off { get; init; }

          [RAtPointer(nameof(Off), PointerOriginMember = "Parent.BaseVal")]
          public byte Payload { get; init; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        readNewParentOrigin[1].Diagnostics,
        PointerBaseAndSharedValidator.READ_NEW_PARENT_ORIGIN_RULE.DiagnosticDescriptor);

    // 2. NullWhen/NullIfNot/NullWhenEmpty on WPointerToOrNull & keyed pointers
    var badNullConds = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitDeferredAtEnd("def")]
        public sealed partial class BadNullConds : IBinarySerializable {
          public int NotBool { get; set; }

          [WPointerToOrNull(nameof(Val), NullWhen = nameof(NotBool))]
          public uint PtrA { get; private set; }

          [WPointerToOrNull(nameof(Val), NullWhenEmpty = true)]
          public uint PtrB { get; private set; }

          [WPointerToLabel("lbl")]
          [WPointerToDeferred("def")]
          public uint CombinedPtr { get; private set; }

          [WPointerToLabel("lbl")]
          [IntegerFormat(IntegerType.ULeb128)]
          public uint VarLenKeyedPtr { get; private set; }

          public uint Val { get; set; }

          [WMarkLabel("lbl")]
          [WDeferTo("def")]
          public byte EndTag { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        badNullConds.Diagnostics,
        PointerBaseAndSharedValidator.INVALID_NULL_CONDITION_MEMBER_RULE.DiagnosticDescriptor,
        WPointerToNeedsToBeUsedOnRightNullabilityValidator.NULL_WHEN_EMPTY_REQUIRES_COLLECTION_OR_STRING_RULE.DiagnosticDescriptor,
        PointerBaseAndSharedValidator.CANNOT_COMBINE_POINTER_ATTRIBUTES_RULE.DiagnosticDescriptor,
        ScalingAndByteLengthValidator.VARIABLE_LENGTH_INTEGER_NOT_SUPPORTED_FOR_PATCH_OR_POINTER_RULE.DiagnosticDescriptor);

    // 3. Valid [WPointerToOrNull] targeting NON-nullable string when NullWhenEmpty = true
    var nonNullableWithNullWhenEmpty = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        [WEmitDeferredAtEnd("strs")]
        public sealed partial class NonNullStrNullWhenEmpty : IBinarySerializable {
          [WPointerToOrNull(nameof(Text), NullWhenEmpty = true, NullValue = 0)]
          public uint TextPtr { get; private set; }

          [WDeferTo("strs")]
          [NullTerminated]
          public string Text { get; set; } = "";
        }
        """);
    Assert.IsEmpty(nonNullableWithNullWhenEmpty.Diagnostics);
  }
}
