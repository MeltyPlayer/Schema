using NUnit.Framework;

using schema.binary.attributes;
using schema.binary.validators;


namespace schema.binary;

public class WPointerToDiagnosticsTests {
  [Test]
  [TestCase(false)]
  [TestCase(true)]
  public void TestNotAnInteger(bool isNullableField) {
    var structure = BinarySchemaTestUtil.ParseFirst(
        $$"""
          using schema.binary;
          using schema.binary.attributes;

          namespace foo.bar {
            [BinarySchema]
            public partial class Wrapper {
              [{{(isNullableField ? nameof(WPointerToOrNullAttribute) : nameof(WPointerToAttribute))}}(nameof(Wrapper.field))]
              public char pointer;
            
              public byte{{(isNullableField ? "?" : "")}} field;
            }
          }
          """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        isNullableField
            ? WPointerToCanOnlyBeUsedOnIntegersValidator
              .WPOINTER_TO_OR_NULL_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
              .DiagnosticDescriptor
            : WPointerToCanOnlyBeUsedOnIntegersValidator
              .WPOINTER_TO_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
              .DiagnosticDescriptor);
  }
  
  [Test]
  [TestCase(false)]
  [TestCase(true)]
  public void TestWrongNullability(bool isNullableField) {
    var structure = BinarySchemaTestUtil.ParseFirst(
        $$"""
          using schema.binary;
          using schema.binary.attributes;
          
          namespace foo.bar {
            [BinarySchema]
            public partial class Wrapper {
              [{{(isNullableField ? nameof(WPointerToAttribute) : nameof(WPointerToOrNullAttribute))}}(nameof(Wrapper.field))]
              public int pointer;
            
              public byte{{(isNullableField ? "?" : "")}} field;
            }
          }
          """);
    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        isNullableField
            ? WPointerToNeedsToBeUsedOnRightNullabilityValidator
              .WPOINTER_TO_CAN_ONLY_BE_USED_ON_NON_NULLABLE_RULE
              .DiagnosticDescriptor
            : WPointerToNeedsToBeUsedOnRightNullabilityValidator
              .WPOINTER_TO_OR_NULL_CAN_ONLY_BE_USED_ON_NULLABLE_RULE
              .DiagnosticDescriptor);
  }

  [Test]
  public void TestInt128WriteConflictsAndAtPointerTargetDiagnostics() {
    var int128Write = BinarySchemaTestUtil.ParseFirst(
        """
        using System;
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BigWritePtr : IBinarySerializable {
          [WPointerTo(nameof(Target))]
          public UInt128 Pointer { get; set; }

          public byte Target { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        int128Write.Diagnostics,
        WPointerToCanOnlyBeUsedOnIntegersValidator
            .WPOINTER_TO_CAN_ONLY_BE_USED_ON_INTEGERS_RULE
            .DiagnosticDescriptor);

    var conflictingWriteAttrs = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class ConflictingWrites : IBinarySerializable {
          [WPointerTo(nameof(Target))]
          [WSizeOfMember(nameof(Target))]
          public uint Multi { get; set; }

          public byte Target { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        conflictingWriteAttrs.Diagnostics,
        WLengthOfAndSizeOfCanOnlyBeUsedOnIntegersValidator
            .CONFLICTING_WRITE_ATTRIBUTES_RULE
            .DiagnosticDescriptor);

    var conflictingAtPtrAttrs = BinarySchemaTestUtil.ParseFirst(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public sealed partial class BadAtPointers : IBinaryDeserializable {
          public uint Ptr { get; private set; }

          [Ignore]
          public uint IgnoredPtr { get; set; }

          [RAtPointer(nameof(Ptr))]
          [RAtPointerOrNull(nameof(Ptr))]
          public byte? Both { get; set; }

          [RAtPointer(nameof(IgnoredPtr), SelfRelative = true)]
          public byte SelfRelToIgnored { get; set; }
        }
        """);
    BinarySchemaTestUtil.AssertDiagnostics(
        conflictingAtPtrAttrs.Diagnostics,
        PointerBaseAndSharedValidator
            .CANNOT_COMBINE_AT_POINTER_ATTRIBUTES_RULE
            .DiagnosticDescriptor,
        PointerBaseAndSharedValidator
            .SELF_RELATIVE_OFFSET_MUST_BE_SERIALIZED_RULE
            .DiagnosticDescriptor);
  }
}