using schema.binary.attributes;
using schema.util.asserts;
using schema.util.symbols;
using schema.util.text;

namespace schema.binary.text.emitters;

internal static class SequenceCodegen {
  public static void EmitResizeArray(
      ISourceWriter sw,
      ISchemaValueMember member,
      string lengthText,
      string? targetAccessor = null) {
    var sequenceType =
        Asserts.CastNonnull(member.MemberType as ISequenceMemberType);
    var memberName = member.Name.EscapeKeyword();
    var targetExpr = targetAccessor ?? $"this.{memberName}";
    if (sequenceType.SequenceType == SequenceType.MEMORY) {
      if (lengthText == "0") {
        sw.WriteLine(
            $"if (!{targetExpr}.IsEmpty) {{ {targetExpr} = Memory<{sequenceType.ElementQualifiedName}>.Empty; }}");
      } else {
        sw.WriteLine(
            $"if ({targetExpr}.Length != {lengthText}) {{ {targetExpr} = new {sequenceType.ElementQualifiedName}[{lengthText}]; }}");
      }
      return;
    }

    if (sequenceType.SequenceType == SequenceType.MUTABLE_ARRAY) {
      if (lengthText == "0") {
        sw.WriteLine(
            $"{targetExpr} = Array.Empty<{sequenceType.ElementQualifiedName}>();");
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
          $"{targetExpr} = SequencesUtil.{helperName}({targetExpr}, {lengthText});");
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
            ? $"SequencesUtil.ResizeSequenceInPlace({targetExpr}, {lengthText});"
            : $"{targetExpr} = SequencesUtil.CloneAndResizeSequence({targetExpr}, {lengthText});");
  }

  public static void EmitReadArray(
      ISourceWriter sw,
      ISchemaValueMember member,
      string selfAccessor = "this")
    => SequenceReadCodegen.EmitReadArray(
        sw,
        new SequenceTarget(member, selfAccessor: selfAccessor));

  public static void EmitWriteImmediateLength(
      ISourceWriter sw,
      ISchemaValueMember member,
      ISequenceMemberType sequenceMemberType,
      string writerName,
      string selfAccessor = "this",
      string? explicitTargetAccessor = null) {
    if (sequenceMemberType.LengthSourceType !=
        SequenceCountType.ImmediateValue) {
      return;
    }

    var arrayLengthName = sequenceMemberType.LengthName;
    var targetExpr = explicitTargetAccessor ??
                     $"{selfAccessor}.{member.Name.EscapeKeyword()}";
    var arrayLengthAccessor = $"{targetExpr}.{arrayLengthName}";
    if (sequenceMemberType.IsByteLength &&
        SizeUtil.TryGetSizeOfType(
            sequenceMemberType.ElementType,
            out var elemBytes) &&
        elemBytes > 1) {
      arrayLengthAccessor = $"({arrayLengthAccessor} * {elemBytes})";
    }

    if (sequenceMemberType.LengthWidthChain is { } widthChain) {
      var widthExpr =
          $"{selfAccessor}.{CodegenFormatting.FormatEscapedMemberPath(widthChain.RawPath)}";
      sw.WriteLine(
          $"{writerName}.WriteUInt64({widthExpr}, (ulong) ({arrayLengthAccessor}));");
      return;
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

  public static void EmitElementAlign(
      ISourceWriter sw,
      AlignEndModel? align,
      string streamVar,
      string selfAccessor = "this",
      bool guardNotEof = false) {
    if (align is not { } model) {
      return;
    }

    var valueName = model.Method switch {
        AlignSourceType.Const => $"{model.ConstAlign}",
        AlignSourceType.OtherMember =>
            BinarySchemaReaderGenerator.FormatAlignMember_(model.OtherMember!, selfAccessor),
    };
    var fillArg = model.FillByte != 0 ? $", 0x{model.FillByte:X2}" : "";
    if (guardNotEof) {
      sw.EnterBlock($"if (!{streamVar}.Eof)");
    }
    sw.WriteLine($"{streamVar}.Align({valueName}{fillArg});");
    if (guardNotEof) {
      sw.ExitBlock();
    }
  }
}

