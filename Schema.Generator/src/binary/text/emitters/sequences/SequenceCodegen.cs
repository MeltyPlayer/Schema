using schema.binary.attributes;
using schema.util.asserts;
using schema.util.symbols;
using schema.util.text;

namespace schema.binary.text.emitters;

internal static class SequenceCodegen {
  public static void EmitResizeArray(
      ISourceWriter sw,
      ISchemaValueMember member,
      string lengthText) {
    var sequenceType =
        Asserts.CastNonnull(member.MemberType as ISequenceMemberType);
    var memberName = member.Name.EscapeKeyword();
    if (sequenceType.SequenceType == SequenceType.MEMORY) {
      if (lengthText == "0") {
        sw.WriteLine(
            $"if (!this.{memberName}.IsEmpty) {{ this.{memberName} = Memory<{sequenceType.ElementQualifiedName}>.Empty; }}");
      } else {
        sw.WriteLine(
            $"if (this.{memberName}.Length != {lengthText}) {{ this.{memberName} = new {sequenceType.ElementQualifiedName}[{lengthText}]; }}");
      }
      return;
    }

    if (sequenceType.SequenceType == SequenceType.MUTABLE_ARRAY) {
      if (lengthText == "0") {
        sw.WriteLine(
            $"this.{memberName} = Array.Empty<{sequenceType.ElementQualifiedName}>();");
        return;
      }

      var elementType = sequenceType.ElementType;
      if (elementType is IGenericMemberType genericElementType) {
        elementType = genericElementType.ConstraintType;
      }

      var useUnmanaged =
          sequenceType.PointersToElements == null &&
          elementType is IPrimitiveMemberType or IKnownStructMemberType;
      var helperName = useUnmanaged
          ? "AllocateOrReuseUnmanagedArray"
          : "AllocateOrReuseArray";
      sw.WriteLine(
          $"this.{memberName} = SequencesUtil.{helperName}(this.{memberName}, {lengthText});");
      return;
    }

    var inPlace =
        sequenceType.SequenceType == SequenceType.MUTABLE_LIST ||
        sequenceType is {
            SequenceType: SequenceType.MUTABLE_SEQUENCE,
            IsLengthConst: false
        };
    sw.WriteLine(
        inPlace
            ? $"SequencesUtil.ResizeSequenceInPlace(this.{memberName}, {lengthText});"
            : $"this.{memberName} = SequencesUtil.CloneAndResizeSequence(this.{memberName}, {lengthText});");
  }

  public static void EmitReadArray(
      ISourceWriter sw,
      ISchemaValueMember member)
    => SequenceReadCodegen.EmitReadArray(sw, new SequenceTarget(member));

  public static void EmitWriteImmediateLength(
      ISourceWriter sw,
      ISchemaValueMember member,
      ISequenceMemberType sequenceMemberType,
      string writerName,
      string selfAccessor = "this") {
    if (sequenceMemberType.LengthSourceType !=
        SequenceCountType.ImmediateValue) {
      return;
    }

    var arrayLengthName = sequenceMemberType.LengthName;
    var arrayLengthAccessor =
        $"{selfAccessor}.{member.Name.EscapeKeyword()}.{arrayLengthName}";
    if (sequenceMemberType.IsByteLength &&
        SizeUtil.TryGetSizeOfType(
            sequenceMemberType.ElementType,
            out var elemBytes) &&
        elemBytes > 1) {
      arrayLengthAccessor = $"({arrayLengthAccessor} * {elemBytes})";
    }

    sw.WriteLine(
        $"{PrimitiveCodegen.GetWritePrimitiveText(SchemaPrimitiveType.Int32, sequenceMemberType.ImmediateLengthType.AsNumberType(), arrayLengthAccessor, writerName)};");
  }

  public static void EmitWriteArray(
      ISourceWriter sw,
      ISchemaValueMember member,
      string writerName,
      string selfAccessor = "this")
    => SequenceWriteCodegen.EmitWriteArray(
        sw,
        new SequenceTarget(member, selfAccessor: selfAccessor),
        writerName);
}

