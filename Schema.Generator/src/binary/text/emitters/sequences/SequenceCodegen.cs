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
      sw.WriteLine(
          $"if (this.{memberName}.Length != {lengthText}) {{ this.{memberName} = new {sequenceType.ElementQualifiedName}[{lengthText}]; }}");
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
      string writerName) {
    if (sequenceMemberType.LengthSourceType !=
        SequenceLengthType.ImmediateValue) {
      return;
    }

    var arrayLengthName = sequenceMemberType.LengthName;
    var arrayLengthAccessor =
        $"this.{member.Name.EscapeKeyword()}.{arrayLengthName}";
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
      string writerName)
    => SequenceWriteCodegen.EmitWriteArray(
        sw,
        new SequenceTarget(member),
        writerName);
}

