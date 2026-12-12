using System;
using System.Linq;

using schema.util.asserts;
using schema.util.symbols;
using schema.util.text;


namespace schema.binary.text.emitters;

internal static class SequenceCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;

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
      ISchemaValueMember member) {
    var arrayType =
        Asserts.CastNonnull(member.MemberType as ISequenceMemberType);

    var sequenceType = arrayType.SequenceType;
    var memberName = member.Name.EscapeKeyword();

    if (arrayType is {
            IsNullable: true,
            SequenceType: not (SequenceType.MUTABLE_ARRAY or SequenceType.IMMUTABLE_ARRAY)
        }) {
      sw.WriteLine(
          $"this.{memberName} = new {arrayType.NonNullableQualifiedName}();");
    }

    if (arrayType.LengthSourceType == SequenceLengthType.UntilEndOfStream) {
      EmitReadUntilEof_(sw, arrayType, memberName);
      return;
    }

    if (arrayType.LengthSourceType == SequenceLengthType.UntilSentinel &&
        arrayType.Until is { } until) {
      EmitReadUntilSentinel_(sw, arrayType, memberName, until);
      return;
    }

    var falseHandler = () => {
      if (sequenceType == SequenceType.IMMUTABLE_ARRAY) {
        sw.WriteLine(
            $"this.{memberName} = System.Collections.Immutable.ImmutableArray<{arrayType.ElementQualifiedName}>.Empty;");
      } else if (sequenceType == SequenceType.READ_ONLY_MEMORY) {
        sw.WriteLine(
            $"this.{memberName} = ReadOnlyMemory<{arrayType.ElementQualifiedName}>.Empty;");
      } else {
        EmitResizeArray(sw, member, "0");
      }
    };

    var elemByteSize = arrayType.IsByteLength &&
                       SizeUtil.TryGetSizeOfType(
                           arrayType.ElementType,
                           out var fixedElemBytes) &&
                       fixedElemBytes > 0
        ? fixedElemBytes
        : 1;

    var hasConstLength = arrayType.LengthSourceType ==
                         SequenceLengthType.ConstLength;
    var effectiveConstLength = arrayType.IsByteLength && hasConstLength
        ? arrayType.ConstLength / (uint) elemByteSize
        : arrayType.ConstLength;
    if (hasConstLength && effectiveConstLength == 0) {
      falseHandler();
      return;
    }

    var isImmediate =
        arrayType.LengthSourceType == SequenceLengthType.ImmediateValue;
    var rawLengthName = arrayType.LengthSourceType switch {
        SequenceLengthType.ImmediateValue => "c",
        SequenceLengthType.OtherMember =>
            $"this.{arrayType.LengthMember!.Name.EscapeKeyword()}",
        SequenceLengthType.ConstLength =>
            $"{effectiveConstLength}",
        SequenceLengthType.ReadOnly =>
            $"this.{memberName}.{arrayType.LengthName}"
    };
    var lengthExpr = arrayType.IsByteLength &&
                     !hasConstLength &&
                     arrayType.LengthSourceType != SequenceLengthType.ReadOnly &&
                     elemByteSize > 1
        ? $"{rawLengthName} / {elemByteSize}"
        : rawLengthName;

    var needsImmutableTemp =
        sequenceType is SequenceType.IMMUTABLE_ARRAY
                     or SequenceType.READ_ONLY_MEMORY &&
        arrayType.LengthSourceType != SequenceLengthType.ReadOnly;

    if (needsImmutableTemp) {
      var castText = GetSequenceLengthCastText_(arrayType, isImmediate);

      sw.EnterBlock();
      if (isImmediate) {
        var readType = SchemaGeneratorUtil.GetIntLabel(
            arrayType.ImmediateLengthType);
        sw.WriteLine($"var {rawLengthName} = {READER_}.Read{readType}();");
      }

      if (arrayType.IsByteLength &&
          arrayType.LengthSourceType != SequenceLengthType.ConstLength &&
          elemByteSize > 1) {
        sw.WriteLine($"Asserts.True({rawLengthName} % {elemByteSize} == 0);");
      }

      var formattedLen = lengthExpr != rawLengthName && castText.Length > 0
          ? $"{castText}({lengthExpr})"
          : $"{castText}{lengthExpr}";
      sw.WriteLine(
          $"var _arr = new {arrayType.ElementQualifiedName}[{formattedLen}];");
      ReadIntoArray_(sw, member, targetAccessor: "_arr", arrayLengthExpr: "_arr.Length");
      if (sequenceType == SequenceType.IMMUTABLE_ARRAY) {
        sw.WriteLine(
            $"this.{memberName} = System.Collections.Immutable.ImmutableArray.Create(_arr);");
      } else {
        sw.WriteLine($"this.{memberName} = _arr;");
      }
      sw.ExitBlock();
      return;
    }

    if (arrayType.LengthSourceType != SequenceLengthType.ReadOnly) {
      var castText = GetSequenceLengthCastText_(arrayType, isImmediate);

      if (isImmediate) {
        var readType = SchemaGeneratorUtil.GetIntLabel(
            arrayType.ImmediateLengthType);
        sw.EnterBlock()
          .WriteLine($"var {rawLengthName} = {READER_}.Read{readType}();");
      }

      if (arrayType.IsByteLength &&
          arrayType.LengthSourceType != SequenceLengthType.ConstLength &&
          elemByteSize > 1) {
        sw.WriteLine($"Asserts.True({rawLengthName} % {elemByteSize} == 0);");
      }

      var formattedLen = lengthExpr != rawLengthName && castText.Length > 0
          ? $"{castText}({lengthExpr})"
          : $"{castText}{lengthExpr}";
      EmitResizeArray(sw, member, formattedLen);

      if (isImmediate) {
        sw.ExitBlock();
      }
    }

    ReadIntoArray_(sw, member);
  }

  public static void EmitWriteArray(
      ISourceWriter sw,
      ISchemaValueMember member,
      string writerName) {
    var sequenceMemberType =
        Asserts.CastNonnull(member.MemberType as ISequenceMemberType);
    if (sequenceMemberType.LengthSourceType != SequenceLengthType.ReadOnly) {
      if (sequenceMemberType.LengthSourceType ==
          SequenceLengthType.ImmediateValue) {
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
    }

    WriteIntoArray_(sw, member, writerName);
  }

  private static string GetSequenceLengthCastText_(
      ISequenceMemberType arrayType,
      bool isImmediate) {
    if ((isImmediate &&
         !arrayType.ImmediateLengthType.CanBeStoredInAnInt32()) ||
        (arrayType.LengthSourceType == SequenceLengthType.OtherMember &&
         !arrayType.LengthMember!.PrimitiveType
          .AsIntegerType()
          .CanBeStoredInAnInt32())) {
      return "(int) ";
    }
    return "";
  }

  private static void EmitReadUntilEof_(
      ISourceWriter sw,
      ISequenceMemberType arrayType,
      string memberName) {
    var sequenceType = arrayType.SequenceType;
    var qualifiedElementName = arrayType.ElementQualifiedName;
    var memberAccessor = $"this.{memberName}";

    var isMutableArray = sequenceType == SequenceType.MUTABLE_ARRAY;
    var isImmutableArray = sequenceType == SequenceType.IMMUTABLE_ARRAY;
    var isMemory = sequenceType is SequenceType.MEMORY or SequenceType.READ_ONLY_MEMORY;
    var isArray = isMutableArray || isImmutableArray || isMemory;

    if (isArray &&
        SizeUtil.TryGetSizeOfType(arrayType.ElementType, out var size)) {
      var remainingLengthAccessor = $"{READER_}.Length - {READER_}.Position";
      var sizeLog2 = Math.Log(size, 2);

      string readCountAccessor;
      if (size == 1) {
        readCountAccessor = remainingLengthAccessor;
      } else if (sizeLog2 % 1 == 0) {
        readCountAccessor = $"({remainingLengthAccessor}) >> {sizeLog2}";
      } else {
        readCountAccessor = $"({remainingLengthAccessor}) / {size}";
      }

      var elementType = arrayType.ElementType;
      if (elementType is IGenericMemberType genericElementType) {
        elementType = genericElementType.ConstraintType;
      }

      if (SchemaGeneratorUtil.TryToGetLabelForMethodWithoutCast(
              elementType!,
              out var label)) {
        var pluralLabel = SchemaGeneratorUtil.GetPluralLabel(label);
        if (isImmutableArray) {
          sw.WriteLine(
              $"{memberAccessor} = System.Collections.Immutable.ImmutableArray.Create({READER_}.Read{pluralLabel}({readCountAccessor}));");
        } else {
          sw.WriteLine(
              $"{memberAccessor} = {READER_}.Read{pluralLabel}({readCountAccessor});");
        }
      } else {
        var useTempArr = isImmutableArray || isMemory;
        var tempArrTarget = useTempArr ? "_arr" : memberAccessor;
        if (useTempArr) {
          sw.EnterBlock();
          sw.WriteLine(
              $"var _arr = new {qualifiedElementName}[{readCountAccessor}];");
        } else {
          sw.WriteLine(
              $"{memberAccessor} = new {qualifiedElementName}[{readCountAccessor}];");
        }

        sw.EnterBlock($"for (var i = 0; i < {tempArrTarget}.Length; ++i)");
        ElementCodegen.EmitReadAssignedElement(
            sw,
            elementType,
            arrayType.ElementNonNullableQualifiedName,
            $"{tempArrTarget}[i] = ",
            ";",
            indexExpr: "i");
        sw.ExitBlock();

        if (isImmutableArray) {
          sw.WriteLine(
              $"{memberAccessor} = System.Collections.Immutable.ImmutableArray.Create(_arr);");
          sw.ExitBlock();
        } else if (isMemory) {
          sw.WriteLine($"{memberAccessor} = _arr;");
          sw.ExitBlock();
        }
      }

      return;
    }

    sw.EnterBlock();
    if (!isArray) {
      sw.WriteLine($"{memberAccessor}.Clear();");
    }

    var target = isArray ? "temp" : $"this.{memberName}";
    if (isArray) {
      sw.WriteLine($"var {target} = new List<{qualifiedElementName}>();");
    }

    {
      var elementType = arrayType.ElementType;
      if (elementType is IGenericMemberType genericElementType) {
        elementType = genericElementType.ConstraintType;
      }
      var isIndexed = elementType is IContainerMemberType { IsIndexed: true };
      if (isIndexed) {
        sw.WriteLine("var i = 0;");
      }

      sw.EnterBlock($"while (!{READER_}.Eof)");
      ElementCodegen.EmitReadAssignedElement(
          sw,
          elementType,
          arrayType.ElementNonNullableQualifiedName,
          $"{target}.Add(",
          ");",
          indexExpr: isIndexed ? "i++" : null);
      sw.ExitBlock();
    }

    if (isMutableArray || isMemory) {
      sw.WriteLine($"this.{memberName} = {target}.ToArray();");
    } else if (isImmutableArray) {
      sw.WriteLine(
          $"this.{memberName} = System.Collections.Immutable.ImmutableArray.CreateRange({target});");
    }

    sw.ExitBlock();
  }

  private static void EmitReadUntilSentinel_(
      ISourceWriter sw,
      ISequenceMemberType arrayType,
      string memberName,
      UntilModel until) {
    var sequenceType = arrayType.SequenceType;
    var qualifiedElementName = arrayType.ElementQualifiedName;
    var memberAccessor = $"this.{memberName}";
    var isMutableArray = sequenceType is SequenceType.MUTABLE_ARRAY
                                      or SequenceType.MEMORY
                                      or SequenceType.READ_ONLY_MEMORY;
    var isImmutableArray = sequenceType == SequenceType.IMMUTABLE_ARRAY;
    var isArray = isMutableArray || isImmutableArray;

    sw.EnterBlock();
    if (!isArray) {
      sw.WriteLine($"{memberAccessor}.Clear();");
    }

    var target = isArray ? "temp" : memberAccessor;
    if (isArray) {
      sw.WriteLine($"var {target} = new List<{qualifiedElementName}>();");
    }

    var elementType = arrayType.ElementType;
    if (elementType is IGenericMemberType genericElementType) {
      elementType = genericElementType.ConstraintType!;
    }

    var isIndexed = elementType is IContainerMemberType { IsIndexed: true };
    if (isIndexed) {
      sw.WriteLine("var i = 0;");
    }

    sw.EnterBlock("while (true)");
    ElementCodegen.EmitReadElementToLocal(
        sw,
        elementType,
        arrayType.ElementNonNullableQualifiedName,
        "e",
        indexExpr: isIndexed ? "i++" : null);

    var condExpr = CodegenFormatting.FormatUntilCondition(until, "e");
    if (until.IncludeTerminator) {
      sw.WriteLine($"{target}.Add(e);");
      sw.EnterBlock($"if ({condExpr})");
      sw.WriteLine("break;");
      sw.ExitBlock();
    } else {
      sw.EnterBlock($"if ({condExpr})");
      sw.WriteLine("break;");
      sw.ExitBlock();
      sw.WriteLine($"{target}.Add(e);");
    }
    sw.ExitBlock();

    if (isMutableArray) {
      sw.WriteLine($"this.{memberName} = {target}.ToArray();");
    } else if (isImmutableArray) {
      sw.WriteLine(
          $"this.{memberName} = System.Collections.Immutable.ImmutableArray.CreateRange({target});");
    }

    sw.ExitBlock();
  }

  private static void ReadIntoArray_(
      ISourceWriter sw,
      ISchemaValueMember member,
      string? targetAccessor = null,
      string? arrayLengthExpr = null) {
    var sequenceMemberType =
        Asserts.CastNonnull(member.MemberType as ISequenceMemberType);
    var sequenceType = sequenceMemberType.SequenceType;
    var memberName = member.Name.EscapeKeyword();
    var target = targetAccessor ?? $"this.{memberName}";
    var lengthExpr = arrayLengthExpr ?? $"{target}.{sequenceMemberType.LengthName}";

    if (sequenceType.IsISequence()) {
      sw.WriteLine($"{target}.Read({READER_});");
      return;
    }

    if (sequenceMemberType.PointersToElements is { } pointersToElements) {
      PointersToElementsCodegen.EmitReadArray(
          sw,
          sequenceMemberType,
          member,
          pointersToElements,
          target,
          lengthExpr);
      return;
    }

    var elementType = sequenceMemberType.ElementType;
    if (elementType is IGenericMemberType genericElementType) {
      elementType = genericElementType.ConstraintType;
    }

    if ((sequenceType is SequenceType.IMMUTABLE_ARRAY
                      or SequenceType.READ_ONLY_MEMORY) &&
        targetAccessor == null) {
      var loopExpr = sequenceType == SequenceType.READ_ONLY_MEMORY
          ? $"{target}.Span"
          : target;
      if (elementType is IPrimitiveMemberType readonlyPrimType) {
        sw.EnterBlock($"foreach (var e in {loopExpr})")
          .WriteLine($"{PrimitiveCodegen.GetAssertOneViaMethodText(readonlyPrimType, "e")};")
          .ExitBlock();
      } else if (elementType is IKnownStructMemberType readonlyKnownStructType) {
        if (readonlyKnownStructType.IsColumnMajor) {
          throw new NotSupportedException(
              "Read-only [ColumnMajor] known struct sequence assertions are not supported.");
        }
        var knownStructName = SchemaGeneratorUtil.GetKnownStructName(
            readonlyKnownStructType.KnownStruct);
        sw.EnterBlock($"foreach (var e in {loopExpr})")
          .WriteLine($"{READER_}.Assert{knownStructName}(e);")
          .ExitBlock();
      } else if (elementType is IStringType readonlyStringType) {
        sw.EnterBlock($"foreach (var e in {loopExpr})");
        StringCodegen.EmitAssertStringValue(sw, readonlyStringType, "e");
        sw.ExitBlock();
      } else if (elementType is IContainerMemberType readonlyContainerType) {
        sw.EnterBlock($"foreach (var e in {loopExpr})");
        ElementCodegen.EmitReadExistingContainer(
            sw,
            readonlyContainerType,
            "e",
            indexExpr: null);
        sw.ExitBlock();
      } else {
        throw new NotImplementedException();
      }
      return;
    }

    if (sequenceType == SequenceType.MULTI_DIM_ARRAY) {
      EmitMultiDimReadLoops_(
          sw,
          sequenceMemberType,
          elementType,
          target);
      return;
    }

    if (elementType is ISequenceMemberType innerSeq) {
      sw.EnterBlock($"foreach (var _row in {target})");
      if (innerSeq.SequenceType == SequenceType.MUTABLE_ARRAY &&
          SchemaGeneratorUtil.TryToGetLabelForMethodWithoutCast(
              innerSeq.ElementType,
              out var innerLabel)) {
        sw.WriteLine(
            $"{READER_}.Read{SchemaGeneratorUtil.GetPluralLabel(innerLabel)}(_row);");
      } else {
        sw.EnterBlock($"for (var _j = 0; _j < _row.{innerSeq.LengthName}; ++_j)");
        ElementCodegen.EmitReadAssignedElement(
            sw,
            innerSeq.ElementType,
            innerSeq.ElementNonNullableQualifiedName,
            "_row[_j] = ",
            ";");
        sw.ExitBlock();
      }
      sw.ExitBlock();
      return;
    }

    if (TryToReadManyIntoArrayViaMethod_(
            sw,
            sequenceMemberType,
            member,
            targetAccessor)) {
      return;
    }

    var targetSpanExpr = sequenceMemberType.SequenceType == SequenceType.MEMORY
        ? $"{target}.Span"
        : target;
    if (elementType is IPrimitiveMemberType primitiveElementType) {
      if (!primitiveElementType.IsReadOnly || targetAccessor != null) {
        sw.EnterBlock($"for (var i = 0; i < {lengthExpr}; ++i)")
          .WriteLine(
              $"{targetSpanExpr}[i] = {PrimitiveCodegen.GetReadOneViaMethodText(primitiveElementType)};")
          .ExitBlock();
      } else {
        sw.EnterBlock($"foreach (var e in {targetSpanExpr})")
          .WriteLine(
              $"{PrimitiveCodegen.GetAssertOneViaMethodText(primitiveElementType, "e")};")
          .ExitBlock();
      }
      return;
    }

    if (elementType is IKnownStructMemberType knownStructElemType) {
      if (knownStructElemType.IsReadOnly && targetAccessor == null) {
        if (knownStructElemType.IsColumnMajor) {
          throw new NotSupportedException(
              "Read-only [ColumnMajor] known struct sequence assertions are not supported.");
        }
        var knownStructName = SchemaGeneratorUtil.GetKnownStructName(
            knownStructElemType.KnownStruct);
        sw.EnterBlock($"foreach (var e in {targetSpanExpr})")
          .WriteLine($"{READER_}.Assert{knownStructName}(e);")
          .ExitBlock();
      } else {
        sw.EnterBlock($"for (var i = 0; i < {lengthExpr}; ++i)")
          .WriteLine(
              $"{targetSpanExpr}[i] = {PrimitiveCodegen.GetReadOneViaMethodText(knownStructElemType)};")
          .ExitBlock();
      }
      return;
    }

    if (elementType is IStringType stringElementType) {
      if (stringElementType.IsReadOnly &&
          targetAccessor == null &&
          sequenceMemberType.LengthSourceType == SequenceLengthType.ReadOnly) {
        sw.EnterBlock($"foreach (var e in {targetSpanExpr})");
        StringCodegen.EmitAssertStringValue(sw, stringElementType, "e");
        sw.ExitBlock();
      } else {
        sw.EnterBlock($"for (var i = 0; i < {lengthExpr}; ++i)");
        ElementCodegen.EmitReadAssignedElement(
            sw,
            stringElementType,
            sequenceMemberType.ElementNonNullableQualifiedName,
            $"{targetSpanExpr}[i] = ",
            ";");
        sw.ExitBlock();
      }
      return;
    }

    if (elementType is IContainerMemberType containerElementType) {
      var isStruct = containerElementType.IsStruct;
      var isIndexed = containerElementType.IsIndexed;

      if (!isStruct && !isIndexed && sequenceType != SequenceType.MEMORY) {
        sw.EnterBlock($"foreach (var e in {targetSpanExpr})");
        ElementCodegen.EmitReadExistingContainer(
            sw,
            containerElementType,
            "e",
            indexExpr: null);
        sw.ExitBlock();
      } else {
        sw.EnterBlock($"for (var i = 0; i < {lengthExpr}; ++i)");
        sw.WriteLine($"var e = {targetSpanExpr}[i];");
        ElementCodegen.EmitReadExistingContainer(
            sw,
            containerElementType,
            "e",
            isIndexed ? "i" : null);
        if (isStruct) {
          sw.WriteLine($"{targetSpanExpr}[i] = e;");
        }
        sw.ExitBlock();
      }

      return;
    }

    throw new NotImplementedException();
  }

  private static bool TryToReadManyIntoArrayViaMethod_(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member,
      string? targetAccessor = null) {
    string spanText;
    if (targetAccessor != null) {
      spanText = targetAccessor;
    } else if (!SchemaGeneratorUtil.TryToGetSequenceAsSpan(
                   sequenceMemberType,
                   member,
                   out spanText)) {
      return false;
    }

    var elementType = sequenceMemberType.ElementType;
    if (elementType is IGenericMemberType genericElementType) {
      elementType = genericElementType.ConstraintType;
    }

    if (targetAccessor == null && elementType!.IsReadOnly) {
      return false;
    }

    if (!SchemaGeneratorUtil.TryToGetLabelForMethodWithoutCast(
            elementType!,
            out var label)) {
      return false;
    }

    sw.WriteLine(
        $"{READER_}.Read{SchemaGeneratorUtil.GetPluralLabel(label)}({spanText});");
    return true;
  }

  private static void WriteIntoArray_(
      ISourceWriter sw,
      ISchemaValueMember member,
      string writerName) {
    PrimitiveCodegen.EmitTrackedMember(
        sw,
        member,
        writerName,
        () => {
          var sequenceMemberType =
              Asserts.CastNonnull(member.MemberType as ISequenceMemberType);
          var sequenceType = sequenceMemberType.SequenceType;
          var memberName = member.Name.EscapeKeyword();

          if (sequenceType.IsISequence()) {
            sw.WriteLine($"this.{memberName}.Write({writerName});");
            return;
          }

          if (sequenceMemberType.PointersToElements is {
                  IsReadOnly: false
              } pointersToElements) {
            PointersToElementsCodegen.EmitWriteArray(
                sw,
                sequenceMemberType,
                member,
                pointersToElements,
                writerName);
            return;
          }

          var elementType = sequenceMemberType.ElementType;
          if (elementType is IGenericMemberType genericElementType) {
            elementType = genericElementType.ConstraintType;
          }

          if (sequenceMemberType.Until is { IncludeTerminator: true } inclusiveUntil) {
            var arrayLengthName = sequenceMemberType.LengthName;
            sw.EnterBlock();
            sw.WriteLine(
                $"Asserts.True(this.{memberName}.{arrayLengthName} > 0);");
            sw.WriteLine(
                $"var _last = this.{memberName}[this.{memberName}.{arrayLengthName} - 1];");
            var lastCondExpr =
                CodegenFormatting.FormatUntilCondition(inclusiveUntil, "_last");
            sw.WriteLine($"Asserts.True({lastCondExpr});");
            sw.ExitBlock();
          }

          WriteAllElements_(sw, sequenceMemberType, elementType, member, writerName);

          if (sequenceMemberType.Until is { IncludeTerminator: false } exclusiveUntil) {
            if (!exclusiveUntil.IsPredicate) {
              if (elementType is IPrimitiveMemberType primitiveElementType) {
                sw.WriteLine(
                    $"{PrimitiveCodegen.GetWritePrimitiveOrFixedPointText(primitiveElementType, exclusiveUntil.SentinelLiteral!, writerName)};");
              } else {
                ElementCodegen.EmitWriteElementValue(
                    sw,
                    elementType,
                    writerName,
                    exclusiveUntil.SentinelLiteral!,
                    $"this.{memberName}.{sequenceMemberType.LengthName}");
              }
            } else {
              sw.EnterBlock();
              var termExpr = exclusiveUntil.IsTerminatorStatic
                  ? exclusiveUntil.TerminatorName!
                  : $"this.{exclusiveUntil.TerminatorName}";
              if (exclusiveUntil.IsTerminatorMethod) {
                termExpr += "()";
              }
              sw.WriteLine($"var _term = {termExpr};");
              ElementCodegen.EmitWriteElementValue(
                  sw,
                  elementType,
                  writerName,
                  "_term",
                  $"this.{memberName}.{sequenceMemberType.LengthName}");
              sw.ExitBlock();
            }
          }
        });
  }

  private static void WriteAllElements_(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      IMemberType? elementType,
      ISchemaValueMember member,
      string writerName) {
    if (TryToWriteManyIntoArrayAtOnce_(
            sw,
            sequenceMemberType,
            member,
            writerName)) {
      return;
    }

    var memberName = member.Name.EscapeKeyword();
    if (sequenceMemberType.SequenceType == SequenceType.MULTI_DIM_ARRAY) {
      EmitMultiDimWriteLoops_(
          sw,
          sequenceMemberType,
          elementType,
          $"this.{memberName}",
          writerName);
      return;
    }

    if (elementType is ISequenceMemberType innerSeq) {
      sw.EnterBlock($"foreach (var _row in this.{memberName})");
      if (innerSeq.SequenceType == SequenceType.MUTABLE_ARRAY &&
          SchemaGeneratorUtil.TryToGetLabelForMethodWithoutCast(
              innerSeq.ElementType,
              out var innerLabel)) {
        sw.WriteLine(
            $"{writerName}.Write{SchemaGeneratorUtil.GetPluralLabel(innerLabel)}(_row);");
      } else {
        sw.EnterBlock($"for (var _j = 0; _j < _row.{innerSeq.LengthName}; ++_j)");
        ElementCodegen.EmitWriteElementValue(
            sw,
            innerSeq.ElementType,
            writerName,
            "_row[_j]");
        sw.ExitBlock();
      }
      sw.ExitBlock();
      return;
    }

    var writeTargetExpr = sequenceMemberType.SequenceType is SequenceType.MEMORY
                                                          or SequenceType.READ_ONLY_MEMORY
        ? $"this.{memberName}.Span"
        : $"this.{memberName}";

    if (elementType is IPrimitiveMemberType primitiveElementType) {
      var arrayLengthName = sequenceMemberType.LengthName;
      sw.EnterBlock(
            $"for (var i = 0; i < this.{memberName}.{arrayLengthName}; ++i)")
        .WriteLine(
            $"{PrimitiveCodegen.GetWritePrimitiveOrFixedPointText(primitiveElementType, $"{writeTargetExpr}[i]", writerName)};")
        .ExitBlock();
      return;
    }

    if (elementType is IKnownStructMemberType knownStructElementType) {
      sw.EnterBlock($"foreach (var e in {writeTargetExpr})")
        .WriteLine(
            $"{KnownStructCodegen.GetWriteKnownStructText(knownStructElementType, "e", writerName)};")
        .ExitBlock();
      return;
    }

    if (elementType is IStringType stringElementType) {
      sw.EnterBlock($"foreach (var e in {writeTargetExpr})");
      ElementCodegen.EmitWriteElementValue(
          sw,
          stringElementType,
          writerName,
          "e",
          stringDefaultUnspecifiedAsRaw: false);
      sw.ExitBlock();
      return;
    }

    if (elementType is IContainerMemberType containerElementType) {
      var isStruct = containerElementType.IsStruct;
      var isIndexed = containerElementType.IsIndexed;
      var isChild = containerElementType.IsChild;
      var isMemory = sequenceMemberType.SequenceType is SequenceType.MEMORY
                                                     or SequenceType.READ_ONLY_MEMORY;

      if (!isIndexed && !(isStruct && isChild) && !isMemory) {
        sw.EnterBlock($"foreach (var e in {writeTargetExpr})");
        if (isChild) {
          sw.WriteLine("e.Parent = this;");
        }
        sw.WriteLine($"e.Write({writerName});");
        sw.ExitBlock();
      } else {
        var arrayLengthName = sequenceMemberType.LengthName;
        sw.EnterBlock(
              $"for (var i = 0; i < this.{memberName}.{arrayLengthName}; ++i)")
          .WriteLine($"var e = {writeTargetExpr}[i];");
        ElementCodegen.EmitWriteElementValue(
            sw,
            containerElementType,
            writerName,
            "e",
            indexExpr: "i");
        sw.ExitBlock();
      }
      return;
    }

    throw new NotImplementedException();
  }

  private static void EmitMultiDimReadLoops_(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      IMemberType? elementType,
      string target) {
    var rank = sequenceMemberType.ArrayRank;
    for (var d = 0; d < rank; ++d) {
      sw.EnterBlock($"for (var _d{d} = 0; _d{d} < {target}.GetLength({d}); ++_d{d})");
    }

    var indices = string.Join(", ", System.Linq.Enumerable.Range(0, rank).Select(d => $"_d{d}"));
    var elemTarget = $"{target}[{indices}]";
    if (elementType is IContainerMemberType containerElementType) {
      sw.WriteLine($"var e = {elemTarget};");
      ElementCodegen.EmitReadExistingContainer(
          sw,
          containerElementType,
          "e",
          indexExpr: null);
      if (containerElementType.IsStruct) {
        sw.WriteLine($"{elemTarget} = e;");
      }
    } else {
      ElementCodegen.EmitReadAssignedElement(
          sw,
          elementType,
          sequenceMemberType.ElementNonNullableQualifiedName,
          $"{elemTarget} = ",
          ";");
    }

    for (var d = 0; d < rank; ++d) {
      sw.ExitBlock();
    }
  }

  private static void EmitMultiDimWriteLoops_(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      IMemberType? elementType,
      string target,
      string writerName) {
    var rank = sequenceMemberType.ArrayRank;
    for (var d = 0; d < rank; ++d) {
      sw.EnterBlock($"for (var _d{d} = 0; _d{d} < {target}.GetLength({d}); ++_d{d})");
    }

    var indices = string.Join(", ", System.Linq.Enumerable.Range(0, rank).Select(d => $"_d{d}"));
    var elemExpr = $"{target}[{indices}]";
    ElementCodegen.EmitWriteElementValue(
        sw,
        elementType,
        writerName,
        elemExpr,
        stringDefaultUnspecifiedAsRaw: false);

    for (var d = 0; d < rank; ++d) {
      sw.ExitBlock();
    }
  }

  private static bool TryToWriteManyIntoArrayAtOnce_(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member,
      string writerName) {
    if (!SchemaGeneratorUtil.TryToGetSequenceAsSpan(
            sequenceMemberType,
            member,
            out var spanText,
            forWrite: true)) {
      return false;
    }

    var elementType = sequenceMemberType.ElementType;
    if (elementType is IGenericMemberType genericElementType) {
      elementType = genericElementType.ConstraintType;
    }

    if (!SchemaGeneratorUtil.TryToGetLabelForMethodWithoutCast(
            elementType!,
            out var label)) {
      return false;
    }

    sw.WriteLine(
        $"{writerName}.Write{SchemaGeneratorUtil.GetPluralLabel(label)}({spanText});");
    return true;
  }
}

