using schema.util.symbols;
using schema.util.text;


namespace schema.binary.text.emitters;

internal static class PointersToElementsCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;
  private const string WRITER_ = BinarySchemaWriterGenerator.WRITER;

  public static void EmitReadArray(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member,
      PointersToElementsModel pointersToElements,
      SequenceTarget target) {
    var ptrReadMethod =
        SchemaGeneratorUtil.GetIntLabel(pointersToElements.PointerType);

    var elementType = target.ElementType;

    sw.EnterBlock($"for (var i = 0; i < {target.LengthExpr}; ++i)");
    if (pointersToElements.SelfRelative) {
      sw.WriteLine($"var _ptrPos = {READER_}.Position;");
    }
    sw.WriteLine($"var ptr = {READER_}.Read{ptrReadMethod}();");
    if (pointersToElements.NullValue is { } nullValue) {
      var nullValueExpr = CodegenFormatting.FormatNullSentinelLiteral(
          pointersToElements.PointerType,
          nullValue);
      sw.EnterBlock($"if (ptr == {nullValueExpr})");
      if (target.NeedsSpanSafeDeferredPointerAssign) {
        sw.WriteLine($"{target.WriteIndexExpr("i")} = null;");
      } else {
        sw.WriteLine($"{target.Target}[i] = null;");
      }
      sw.WriteLine("continue;");
      sw.ExitBlock();
    }

    string scaledPtrExpr = pointersToElements.BytesPerUnit > 1
        ? CodegenFormatting.FormatScaledBytes("ptr", pointersToElements.BytesPerUnit)
        : "ptr";
    if (pointersToElements.PointerType == SchemaIntegerType.UInt64 &&
        pointersToElements.BytesPerUnit <= 1 &&
        (pointersToElements.SelfRelative || pointersToElements.BaseChain != null)) {
      scaledPtrExpr = $"(long) {scaledPtrExpr}";
    }

    string targetPosExpr;
    if (pointersToElements.SelfRelative) {
      targetPosExpr = $"_ptrPos + {scaledPtrExpr}";
    } else if (pointersToElements.BaseChain is { } ptrsBaseChain) {
      targetPosExpr =
          $"this.{CodegenFormatting.FormatEscapedMemberPath(ptrsBaseChain.RawPath)} + {scaledPtrExpr}";
    } else {
      targetPosExpr = scaledPtrExpr;
    }

    if (pointersToElements.PointerType == SchemaIntegerType.UInt64 &&
        pointersToElements.BytesPerUnit <= 1 &&
        !pointersToElements.SelfRelative &&
        pointersToElements.BaseChain == null) {
      targetPosExpr = $"(long) ({targetPosExpr})";
    }

    if (target.NeedsSpanSafeDeferredPointerAssign) {
      sw.WriteLine($"{sequenceMemberType.ElementQualifiedName} _ptrElem = default!;");
      sw.WriteLine($"var _prevPos = {READER_}.Position;");
      sw.WriteLine($"{READER_}.Position = {targetPosExpr};");
      ElementCodegen.EmitReadPointerElement(
          sw,
          elementType,
          sequenceMemberType.ElementNonNullableQualifiedName,
          "_ptrElem = ",
          ";",
          member.IsShared);
      sw.WriteLine($"{READER_}.Position = _prevPos;");
      sw.WriteLine($"{target.WriteIndexExpr("i")} = _ptrElem;");
    } else {
      sw.WriteLine($"var _prevPos = {READER_}.Position;");
      sw.WriteLine($"{READER_}.Position = {targetPosExpr};");
      ElementCodegen.EmitReadPointerElement(
          sw,
          elementType,
          sequenceMemberType.ElementNonNullableQualifiedName,
          $"{target.Target}[i] = ",
          ";",
          member.IsShared);
      sw.WriteLine($"{READER_}.Position = _prevPos;");
    }
    sw.ExitBlock();
  }

  public static void EmitWriteArray(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member,
      PointersToElementsModel pointersToElements,
      SequenceTarget target,
      string writerName) {
    var elementType = target.ElementType;

    var arrayLengthName = sequenceMemberType.LengthName;
    var ptrIntType = pointersToElements.PointerType;
    var isNullableElement =
        pointersToElements.NullValue != null || (elementType?.IsNullable ?? false);
    var isValueTypeElement =
        elementType is IPrimitiveMemberType or IKnownStructMemberType
            or IContainerMemberType { IsStruct: true };
    var cleanName = member.Name.TrimStart('@');
    var countVar = $"_ptrsCount_{cleanName}";
    var ptrsVar = $"_ptrs_{cleanName}";

    sw.EnterBlock();
    sw.WriteLine($"var {countVar} = {target.MemberAccessor}.{arrayLengthName};");
    sw.WriteLine(
        $"var {ptrsVar} = {countVar} == 0 ? Array.Empty<WriterLabel>() : System.Buffers.ArrayPool<WriterLabel>.Shared.Rent({countVar});");
    sw.EnterBlock("try");

    void WritePointerForLabel() {
      var bpuArg = pointersToElements.BytesPerUnit != 1
          ? $", bytesPerUnit: {pointersToElements.BytesPerUnit}"
          : "";
      if (pointersToElements.SelfRelative) {
        sw.WriteLine(
            $"{writerName}.WritePointerToLabelRelativeToSelf(SchemaIntegerType.{ptrIntType}, _label{bpuArg});");
      } else if (pointersToElements.BaseChain is { } ptrsBaseChain) {
        sw.WriteLine(
            $"{writerName}.WritePointerToLabelRelativeToMember(SchemaIntegerType.{ptrIntType}, _label, {CodegenFormatting.FormatStringLiteral(ptrsBaseChain.Path)}, {ptrsBaseChain.ParentScopeHops}{bpuArg});");
      } else if (pointersToElements.BaseQueue is { } ptrsBaseQueue) {
        sw.WriteLine(
            $"{writerName}.WritePointerToLabelRelativeToQueue(SchemaIntegerType.{ptrIntType}, _label, {CodegenFormatting.FormatStringLiteral(ptrsBaseQueue)}{bpuArg});");
      } else {
        sw.WriteLine(
            $"{writerName}.WritePointerToLabel(SchemaIntegerType.{ptrIntType}, _label{bpuArg});");
      }
    }

    sw.EnterBlock($"for (var i = 0; i < {countVar}; ++i)");
    if (isNullableElement) {
      var nullValue = pointersToElements.NullValue ?? 0L;
      sw.EnterBlock($"if ({target.WriteIndexExpr("i")} == null)");
      sw.WriteLine(
          $"{PrimitiveCodegen.GetNullWritePrimitiveText(ptrIntType, nullValue, writerName)};");
      sw.ExitBlock();
      sw.EnterBlock("else");
      sw.WriteLine($"var _label = {writerName}.CreateLabel();");
      sw.WriteLine($"{ptrsVar}[i] = _label;");
      WritePointerForLabel();
      sw.ExitBlock();
    } else {
      sw.WriteLine($"var _label = {writerName}.CreateLabel();");
      sw.WriteLine($"{ptrsVar}[i] = _label;");
      WritePointerForLabel();
    }
    sw.ExitBlock();

    sw.EnterBlock($"for (var i = 0; i < {countVar}; ++i)");
    if (isNullableElement && isValueTypeElement) {
      sw.WriteLine($"var _nullableElem = {target.WriteIndexExpr("i")};");
      sw.EnterBlock("if (_nullableElem == null)");
      sw.WriteLine("continue;");
      sw.ExitBlock();
      sw.WriteLine("var e = _nullableElem.Value;");
    } else {
      sw.WriteLine($"var e = {target.WriteIndexExpr("i")};");
      if (isNullableElement) {
        sw.EnterBlock("if (e == null)");
        sw.WriteLine("continue;");
        sw.ExitBlock();
      }
    }

    sw.WriteLine($"var _label = {ptrsVar}[i];");
    var isIndexed = elementType is IContainerMemberType { IsIndexed: true };
    var queueName = member.QueueName;
    var hasQueue = queueName != null;
    if (hasQueue && isIndexed) {
      sw.WriteLine("var _idx = i;");
    }

    if (member.IsShared) {
      sw.EnterBlock(
          $"if ({writerName}.TryBeginSharedWrite(e, out var _shared))");
    }

    var elemWriterName = hasQueue
        ? CodegenFormatting.GetInnerWriterName(writerName, WRITER_)
        : writerName;

    if (hasQueue) {
      sw.EnterBlock(
          $"{writerName}.DeferToQueue({CodegenFormatting.FormatStringLiteral(queueName!)}, {elemWriterName} =>");
      if (member.Endianness != null) {
        sw.WriteLine(
            $"{elemWriterName}.PushMemberEndianness({SchemaGeneratorUtil.GetEndiannessName(member.Endianness.Value)});");
      }
    }

    if (member.IsShared) {
      sw.WriteLine($"{elemWriterName}.BeginSharedWrite(_shared);");
    }

    sw.WriteLine($"{elemWriterName}.MarkLabel(_label);");

    var idxExpr = hasQueue ? "_idx" : "i";
    ElementCodegen.EmitWriteElementValue(
        sw,
        elementType,
        elemWriterName,
        "e",
        idxExpr,
        stringDefaultUnspecifiedAsRaw: false,
        selfAccessor: target.SelfAccessor);

    if (member.IsShared) {
      sw.WriteLine($"{elemWriterName}.EndSharedWrite(_shared);");
    }

    if (hasQueue) {
      if (member.Endianness != null) {
        sw.WriteLine($"{elemWriterName}.PopEndianness();");
      }
      sw.ExitBlock(");");
    }

    if (member.IsShared) {
      sw.ExitBlock();
      sw.EnterBlock("else");
      sw.WriteLine($"{writerName}.AliasLabelToSharedStart(_label, _shared);");
      sw.ExitBlock();
    }

    sw.ExitBlock();
    sw.ExitBlock();
    sw.EnterBlock("finally");
    sw.EnterBlock($"if ({countVar} > 0)");
    sw.WriteLine($"System.Buffers.ArrayPool<WriterLabel>.Shared.Return({ptrsVar});");
    sw.ExitBlock();
    sw.ExitBlock();
    sw.ExitBlock();
  }
}

