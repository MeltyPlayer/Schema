using schema.binary.attributes;
using schema.binary.parser;
using schema.util.asserts;
using schema.util.symbols;
using schema.util.text;

namespace schema.binary.codegen.emitters;

internal static class SequenceCodegen {
  internal static bool IsUnmanagedSequenceElement(
      ISequenceMemberType sequenceType) {
    if (sequenceType.IsStructOfArrays || sequenceType.PointersToElements != null) {
      return false;
    }

    var elementType = sequenceType.ElementType;
    if (elementType is IGenericMemberType genericElementType) {
      elementType = genericElementType.ConstraintType;
    }

    return elementType is IPrimitiveMemberType or IKnownStructMemberType or IContainerMemberType {
               BulkStructKind: not BulkStructKind.NONE,
               IsNullable: false,
               IsChild: false,
               IsIndexed: false,
           };
  }

  public static void EmitResizeArray(
      ISourceWriter sw,
      ISchemaValueMember member,
      string lengthText,
      string? targetAccessor = null) {
    var sequenceType =
        Asserts.CastNonnull(member.MemberType as ISequenceMemberType);
    var memberName = member.Name.EscapeKeyword();
    var targetExpr = targetAccessor ?? $"this.{memberName}";
    var useUnmanaged = IsUnmanagedSequenceElement(sequenceType);
    if (sequenceType.SequenceType == SequenceType.MEMORY) {
      if (lengthText == "0") {
        sw.WriteLine(
            $"if (!{targetExpr}.IsEmpty) {{ {targetExpr} = Memory<{sequenceType.ElementQualifiedName}>.Empty; }}");
      } else {
        var allocExpr = useUnmanaged
            ? $"SequencesUtil.AllocateUninitializedArray<{sequenceType.ElementQualifiedName}>({lengthText})"
            : $"new {sequenceType.ElementQualifiedName}[{lengthText}]";
        sw.WriteLine(
            $"if ({targetExpr}.Length != {lengthText}) {{ {targetExpr} = {allocExpr}; }}");
      }
      return;
    }

    if (sequenceType.SequenceType == SequenceType.MUTABLE_ARRAY) {
      if (lengthText == "0") {
        sw.WriteLine(
            $"{targetExpr} = Array.Empty<{sequenceType.ElementQualifiedName}>();");
        return;
      }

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
    if (sequenceType.SequenceType == SequenceType.MUTABLE_LIST &&
        CanPrepareListForOverwrite_(sequenceType)) {
      sw.WriteLine(
          $"SequencesUtil.PrepareListForOverwrite({targetExpr}, {lengthText});");
      return;
    }

    sw.WriteLine(
        inPlace
            ? $"SequencesUtil.ResizeSequenceInPlace({targetExpr}, {lengthText});"
            : $"{targetExpr} = SequencesUtil.CloneAndResizeSequence({targetExpr}, {lengthText});");
  }

  private static bool CanPrepareListForOverwrite_(
      ISequenceMemberType sequenceType) {
    if (sequenceType.PointersToElements != null ||
        sequenceType.ScopedToNextOffset != null) {
      return true;
    }

    var elementType = sequenceType.ElementType;
    if (elementType is IGenericMemberType genericElementType) {
      elementType = genericElementType.ConstraintType;
    }

    if (elementType is IPrimitiveMemberType or IKnownStructMemberType or IStringType or ITupleMemberType) {
      return true;
    }

    if (elementType is IContainerMemberType {
            BulkStructKind: not parser.BulkStructKind.NONE,
            IsNullable: false,
            IsChild: false,
            IsIndexed: false,
        }) {
      return true;
    }

    if (elementType is IContainerMemberType containerElem &&
        ((!containerElem.ImplementsInstanceRead && containerElem.HasStaticReadNew) ||
         containerElem.DiConstructor is { HasDiConstructor: true } ||
         !containerElem.HasAccessibleParameterlessCtor)) {
      return true;
    }

    return elementType is ISequenceMemberType {
               LengthSourceType: SequenceCountType.OtherMember,
               LengthMember: { IsSequence: true }
           };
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

    string arrayLengthAccessor;
    if (sequenceMemberType.ElementType is IIntegerMemberType {
            PointerToAttribute: { TargetIsSequence: true } ptrAttr
        }) {
      var targetPath = CodegenFormatting.FormatEscapedMemberPath(
          ptrAttr.AccessChainToOtherMember.RawPath);
      arrayLengthAccessor =
          $"{selfAccessor}.{targetPath}.{ptrAttr.TargetSequenceLengthName}";
    } else if (sequenceMemberType.ElementType is IIntegerMemberType {
                   LengthOfStringMembers.Count: > 0
               } strCountInt) {
      var selfPrefix = selfAccessor == "this" ? "" : $"{selfAccessor}.";
      arrayLengthAccessor = CodegenFormatting.GetSequenceLengthAccessor(
          strCountInt.LengthOfStringMembers[0],
          selfPrefix);
    } else if (sequenceMemberType.ElementType is IIntegerMemberType {
                   ByteLengthOfStringMembers.Count: > 0
               } strByteInt) {
      var selfPrefix = selfAccessor == "this" ? "" : $"{selfAccessor}.";
      arrayLengthAccessor = CodegenFormatting.GetSequenceLengthAccessor(
          strByteInt.ByteLengthOfStringMembers[0],
          selfPrefix);
    } else if (sequenceMemberType.ElementType is IIntegerMemberType {
                   LengthOfSequenceMembers.Count: > 0
               } seqCountInt) {
      var selfPrefix = selfAccessor == "this" ? "" : $"{selfAccessor}.";
      arrayLengthAccessor = CodegenFormatting.GetSequenceLengthAccessor(
          seqCountInt.LengthOfSequenceMembers[0],
          selfPrefix);
    } else if (sequenceMemberType.ElementType is IIntegerMemberType {
                   ByteLengthOfSequenceMembers.Count: > 0
               } seqByteInt) {
      var selfPrefix = selfAccessor == "this" ? "" : $"{selfAccessor}.";
      arrayLengthAccessor = CodegenFormatting.GetSequenceLengthAccessor(
          seqByteInt.ByteLengthOfSequenceMembers[0],
          selfPrefix);
    } else {
      var arrayLengthName = sequenceMemberType.LengthName;
      var targetExpr = explicitTargetAccessor ??
                       $"{selfAccessor}.{member.Name.EscapeKeyword()}";
      arrayLengthAccessor = $"{targetExpr}.{arrayLengthName}";
      if (sequenceMemberType.IsByteLength &&
          SizeUtil.TryGetSizeOfType(
              sequenceMemberType.ElementType,
              out var elemBytes) &&
          elemBytes > 1) {
        arrayLengthAccessor = $"({arrayLengthAccessor} * {elemBytes})";
      }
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
      string selfAccessor = "this",
      bool trackElementPositions = false)
    => SequenceWriteCodegen.EmitWriteArray(
        sw,
        new SequenceTarget(
            member,
            selfAccessor: selfAccessor,
            trackElementPositions: trackElementPositions),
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

