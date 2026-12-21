using System;
using System.Linq;

using schema.util.asserts;
using schema.util.symbols;
using schema.util.text;


namespace schema.binary.text.emitters;

internal static class PrimitiveCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;

  public static void EmitReadMember(
      ISourceWriter sw,
      ISchemaValueMember member,
      string targetPrefix = "this.") {
    var primitiveType =
        Asserts.CastNonnull(member.MemberType as IPrimitiveMemberType);
    var targetExpr = CodegenFormatting.FormatMemberAccess(member.Name, targetPrefix);

    if (!primitiveType.IsReadOnly) {
      sw.WriteLine(
          $"{targetExpr} = {GetReadOneViaMethodText(primitiveType, targetPrefix)};");
    } else {
      sw.WriteLine(
          $"{GetAssertOneViaMethodText(primitiveType, targetExpr, targetPrefix)};");
    }
  }

  public static void EmitWriteMember(
      ISourceWriter sw,
      ISchemaValueMember member,
      string writerName,
      string selfAccessor = "this",
      long? constantFixupValue = null) {
    var primitiveMemberType = member.MemberType as IPrimitiveMemberType;
    if (primitiveMemberType == null) {
      Asserts.Fail();
      return;
    }

    var useAltFormat = primitiveMemberType.UseAltFormat;
    var altFormat = primitiveMemberType.AltFormat;
    var primitiveType = primitiveMemberType.PrimitiveType;

    var memberName = member.Name.EscapeKeyword();
    if (member.MemberType is IFloatMemberType {
            FixedPoint: not null
        }) {
      var valueAccess = member.MemberType.IsNullable
          ? $"{selfAccessor}.{memberName}.Value"
          : $"{selfAccessor}.{memberName}";
      sw.WriteLine(
          $"{GetWritePrimitiveOrFixedPointText(primitiveMemberType, valueAccess, writerName)};");
      return;
    }

    var writeType = useAltFormat
        ? altFormat.AsPrimitiveType()
        : primitiveType;

    var integerMemberType = primitiveMemberType as IIntegerMemberType;
    var isNotDelayed = integerMemberType is null
        or {
            SizeOfStream: false,
            SizeOfBasePositionScope: false,
            AccessChainToSizeOf: null,
            PointerToAttribute: null,
            Checksum: null,
        };
    if (isNotDelayed) {
      var selfPrefix = selfAccessor == "this" ? "" : $"{selfAccessor}.";
      var accessText = $"{selfAccessor}.{memberName}";
      if (member.MemberType.IsNullable) {
        accessText = $"{accessText}.Value";
      }

      var lengthOfStringMembers =
          integerMemberType?.LengthOfStringMembers ?? default;
      var isLengthOfString = lengthOfStringMembers.Count > 0;
      if (isLengthOfString) {
        accessText = CodegenFormatting.GetStringLengthAccessor(
            lengthOfStringMembers[0],
            selfPrefix);

        if (lengthOfStringMembers.Count > 1) {
          sw.WriteLine(
                    $"Asserts.AllEqual({string.Join(", ", lengthOfStringMembers.Select(m => CodegenFormatting.GetStringLengthAccessor(m, selfPrefix)))});");
              }
            }

            var byteLengthOfStringMembers =
                integerMemberType?.ByteLengthOfStringMembers ?? default;
            var isByteLengthOfString = byteLengthOfStringMembers.Count > 0;
            if (isByteLengthOfString) {
              accessText = CodegenFormatting.GetStringByteCountAccessor(
                  byteLengthOfStringMembers[0],
                  writerName,
                  selfPrefix);

              if (byteLengthOfStringMembers.Count > 1) {
                sw.WriteLine(
                    $"Asserts.AllEqual({string.Join(", ", byteLengthOfStringMembers.Select(m => CodegenFormatting.GetStringByteCountAccessor(m, writerName, selfPrefix)))});");
              }
            }

            var lengthOfSequenceMembers =
                integerMemberType?.LengthOfSequenceMembers ?? default;
            var isLengthOfSequence = lengthOfSequenceMembers.Count > 0;
            if (isLengthOfSequence) {
              accessText = CodegenFormatting.GetSequenceLengthAccessor(
                  lengthOfSequenceMembers[0],
                  selfPrefix);

              if (lengthOfSequenceMembers.Count > 1) {
                sw.WriteLine(
                    $"Asserts.AllEqual({string.Join(", ", lengthOfSequenceMembers.Select(m => CodegenFormatting.GetSequenceLengthAccessor(m, selfPrefix)))});");
              }
            }

            var byteLengthOfSequenceMembers =
                integerMemberType?.ByteLengthOfSequenceMembers ?? default;
            var isByteLengthOfSequence = byteLengthOfSequenceMembers.Count > 0;
            if (isByteLengthOfSequence) {
              accessText = CodegenFormatting.GetSequenceByteLengthAccessor(
                  byteLengthOfSequenceMembers[0],
                  selfPrefix);

              if (byteLengthOfSequenceMembers.Count > 1) {
                sw.WriteLine(
                    $"Asserts.AllEqual({string.Join(", ", byteLengthOfSequenceMembers.Select(m => CodegenFormatting.GetSequenceByteLengthAccessor(m, selfPrefix)))});");
              }
            }

            var hasValueMembers =
                integerMemberType?.HasValueMembers ?? default;
            var isHasValue = hasValueMembers.Count > 0;
            if (isHasValue) {
              accessText = $"{selfAccessor}.{CodegenFormatting.FormatEscapedMemberPath(hasValueMembers[0].Name)} != null";

              if (hasValueMembers.Count > 1) {
                sw.WriteLine(
                    $"Asserts.AllEqual({string.Join(", ", hasValueMembers.Select(m => $"{selfAccessor}.{CodegenFormatting.FormatEscapedMemberPath(m.Name)} != null"))});");
              }
            }

            if (isHasValue) {
              if (primitiveType == SchemaPrimitiveType.Boolean) {
                sw.WriteLine(
                    $"{GetWritePrimitiveText(primitiveMemberType, accessText, writerName, selfAccessor)};");
              } else if (integerMemberType?.DynamicFormatWidthChain != null) {
                sw.WriteLine(
                    $"{GetWriteDynamicWidthText_(integerMemberType, accessText, writerName, selfAccessor, isBooleanExpr: true)};");
              } else {
                sw.WriteLine(
                    $"{GetWritePrimitiveText(
                        SchemaPrimitiveType.Boolean,
                        useAltFormat ? altFormat : primitiveType.AsNumberType(),
                        accessText,
                        writerName)};");
              }
            } else if (integerMemberType?.DynamicFormatWidthChain != null) {
              sw.WriteLine(
                  $"{GetWriteDynamicWidthText_(integerMemberType, accessText, writerName, selfAccessor)};");
            } else if ((isLengthOfString ||
                        isByteLengthOfString ||
                        isLengthOfSequence ||
                        isByteLengthOfSequence) &&
                (useAltFormat || primitiveType != SchemaPrimitiveType.Enum) &&
                !writeType.AsIntegerType().CanAcceptAnInt32()) {
              sw.WriteLine(
                  $"{GetWritePrimitiveText(
                      SchemaPrimitiveType.Int32,
                      useAltFormat ? altFormat : primitiveType.AsNumberType(),
                      accessText,
                      writerName)};");
            } else {
              sw.WriteLine(
                  $"{GetWritePrimitiveText(primitiveMemberType, accessText, writerName, selfAccessor)};");
            }
            return;
          }

          var writeIntType = writeType.AsIntegerType();
          var accessChainToSizeOf = integerMemberType?.AccessChainToSizeOf;
          var pointerToAttribute = integerMemberType?.PointerToAttribute;
          if (constantFixupValue is { } foldedConstValue) {
            var foldedCall =
                $"{ConstantFixupResolver.FormatConstantWriteCall(writeIntType, foldedConstValue, writerName)};";
            if (pointerToAttribute?.NullValue is { } nullVal) {
              var escapedRawPath = CodegenFormatting.FormatEscapedMemberPath(
                  pointerToAttribute.AccessChainToOtherMember.RawPath);
              sw.EnterBlock($"if ({selfAccessor}.{escapedRawPath} == null)");
              sw.WriteLine(
                  $"{GetNullWritePrimitiveText(writeIntType, nullVal, writerName)};");
              sw.ExitBlock();
              sw.EnterBlock("else");
              sw.WriteLine(foldedCall);
              sw.ExitBlock();
            } else {
              sw.WriteLine(foldedCall);
            }
            return;
          }
          if (integerMemberType?.Checksum is {
                  HasInvalidCompute: false,
                  HasInvalidTarget: false
              } checksum) {
            var computeTarget = checksum.IsComputeStatic
                ? checksum.ComputeMethodName
                : $"{selfAccessor}.{checksum.ComputeMethodName}";
            var helperName = $"__SchemaChecksum_{member.Name.TrimStart('@')}";
            var handlerExpr = checksum.ReturnsLong
                ? computeTarget
                : (checksum.IsComputeStatic
                    ? helperName
                    : $"{selfAccessor}.{helperName}");
            var startLiteral = CodegenFormatting.FormatStringLiteral(checksum.StartChain.Path);
            var startHops = checksum.StartChain.ParentScopeHops;
            var endArgs = "";
            if (checksum.EndChain is { } endChain) {
              endArgs =
                  $", {CodegenFormatting.FormatStringLiteral(endChain.Path)}, {endChain.ParentScopeHops}";
            }
            sw.WriteLine(
                $"{writerName}.WriteComputedFixupRelativeToScope(IntegerType.{writeIntType}, {startLiteral}, {startHops}, {handlerExpr}{endArgs});");
          } else if (accessChainToSizeOf != null) {
            var hopsArg = accessChainToSizeOf.ParentScopeHops > 0
                ? $", {accessChainToSizeOf.ParentScopeHops}"
                : "";
            var bpu = integerMemberType!.SizeOfMemberBytesPerUnit;
            var hdr = integerMemberType.SizeOfMemberIncludedHeaderBytes;
            var extraArgs = "";
            if (bpu != 1) {
              extraArgs += $", bytesPerUnit: {bpu}";
            }
            if (hdr != 0) {
              extraArgs += $", includedHeaderBytes: {hdr}";
            }
            sw.WriteLine(
                $"{writerName}.WriteSizeOfMemberRelativeToScope(IntegerType.{writeIntType}, {CodegenFormatting.FormatStringLiteral(accessChainToSizeOf.Path)}{hopsArg}{extraArgs});");
          } else if (pointerToAttribute != null) {
            var accessChain = pointerToAttribute.AccessChainToOtherMember;
            var targetHops = accessChain.ParentScopeHops;
            var hopsArg = targetHops > 0 ? $", {targetHops}" : "";
            var extraPtrArgs = "";
            if (pointerToAttribute.BytesPerUnit != 1) {
              extraPtrArgs += $", bytesPerUnit: {pointerToAttribute.BytesPerUnit}";
            }
            if (pointerToAttribute.OffsetBias != 0) {
              extraPtrArgs += $", offsetBias: {pointerToAttribute.OffsetBias}";
            }
            if (pointerToAttribute.PointerOrigin != 0) {
              extraPtrArgs += $", pointerOrigin: {pointerToAttribute.PointerOrigin}";
            }
            string nonNullCall;
            if (pointerToAttribute.SelfRelative) {
              nonNullCall =
                  $"{writerName}.WritePointerToMemberRelativeToSelf(IntegerType.{writeIntType}, {CodegenFormatting.FormatStringLiteral(accessChain.Path)}{hopsArg}{extraPtrArgs});";
            } else if (pointerToAttribute.AccessChainToBaseMember is { } baseChain) {
              nonNullCall =
                  $"{writerName}.WritePointerToMemberRelativeToMember(IntegerType.{writeIntType}, {CodegenFormatting.FormatStringLiteral(accessChain.Path)}, {targetHops}, {CodegenFormatting.FormatStringLiteral(baseChain.Path)}, {baseChain.ParentScopeHops}{extraPtrArgs});";
            } else if (pointerToAttribute.BaseQueue is { } baseQueue) {
              nonNullCall =
                  $"{writerName}.WritePointerToMemberRelativeToQueue(IntegerType.{writeIntType}, {CodegenFormatting.FormatStringLiteral(accessChain.Path)}, {targetHops}, {CodegenFormatting.FormatStringLiteral(baseQueue)}{extraPtrArgs});";
            } else {
              nonNullCall =
                  $"{writerName}.WritePointerToMemberRelativeToScope(IntegerType.{writeIntType}, {CodegenFormatting.FormatStringLiteral(accessChain.Path)}{hopsArg}{extraPtrArgs});";
            }

            if (pointerToAttribute.NullValue is { } nullValue) {
              var escapedRawPath =
                  CodegenFormatting.FormatEscapedMemberPath(accessChain.RawPath);
              sw.EnterBlock($"if ({selfAccessor}.{escapedRawPath} == null)");
              sw.WriteLine(
                  $"{GetNullWritePrimitiveText(writeIntType, nullValue, writerName)};");
              sw.ExitBlock();
              sw.EnterBlock("else");
              sw.WriteLine(nonNullCall);
              sw.ExitBlock();
            } else {
              sw.WriteLine(nonNullCall);
            }
          } else if (integerMemberType!.SizeOfBasePositionScope) {
            var bpu = integerMemberType.SizeOfBasePositionScopeBytesPerUnit;
            var hdr = integerMemberType.SizeOfBasePositionScopeIncludedHeaderBytes;
            var extraArgs = "";
            if (bpu != 1) {
              extraArgs += $", bytesPerUnit: {bpu}";
            }
            if (hdr != 0) {
              extraArgs += $", includedHeaderBytes: {hdr}";
            }
            sw.WriteLine(
                $"{writerName}.WriteSizeOfBasePositionScope(IntegerType.{writeIntType}{extraArgs});");
          } else {
            var bpu = integerMemberType!.SizeOfStreamBytesPerUnit;
            var hdr = integerMemberType.SizeOfStreamIncludedHeaderBytes;
            var extraArgs = "";
            if (bpu != 1) {
              extraArgs += $", bytesPerUnit: {bpu}";
            }
            if (hdr != 0) {
              extraArgs += $", includedHeaderBytes: {hdr}";
            }
            sw.WriteLine(
                $"{writerName}.WriteSizeOfStream(IntegerType.{writeIntType}{extraArgs});");
          }
  }

  public static bool TryGetExpectationRawBytes(
      FixedExpectationModel exp,
      out byte[] rawBytes,
      out string? utf8Literal) {
    utf8Literal = null;
    if (exp.Kind == FixedExpectationKind.BYTES) {
      rawBytes = exp.ExpectedBytes.ToArray();
      return true;
    }

    var text = exp.MagicValue ?? "";
    var nullTerm = exp.MagicNullTerminated;
    switch (exp.MagicEncoding) {
      case TextEncoding.Ascii: {
        foreach (var ch in text) {
          if (ch > 0x7F) {
            rawBytes = [];
            return false;
          }
        }
        rawBytes = new byte[text.Length + (nullTerm ? 1 : 0)];
        for (var i = 0; i < text.Length; ++i) {
          rawBytes[i] = (byte) text[i];
        }
        if (TryFormatUtf8Literal_(text, nullTerm, out utf8Literal)) {
          return true;
        }
        return true;
      }
      case TextEncoding.Utf8: {
        var encoded = System.Text.Encoding.UTF8.GetBytes(text);
        if (nullTerm) {
          rawBytes = new byte[encoded.Length + 1];
          Array.Copy(encoded, rawBytes, encoded.Length);
        } else {
          rawBytes = encoded;
        }
        TryFormatUtf8Literal_(text, nullTerm, out utf8Literal);
        return true;
      }
      case TextEncoding.Latin1: {
        foreach (var ch in text) {
          if (ch > 0xFF) {
            rawBytes = [];
            return false;
          }
        }
        rawBytes = new byte[text.Length + (nullTerm ? 1 : 0)];
        for (var i = 0; i < text.Length; ++i) {
          rawBytes[i] = (byte) chAt(text, i);
        }
        TryFormatUtf8Literal_(text, nullTerm, out utf8Literal);
        return true;

        static char chAt(string s, int idx) => s[idx];
      }
      case TextEncoding.Windows1252: {
        foreach (var ch in text) {
          if (ch > 0x7F) {
            rawBytes = [];
            return false;
          }
        }
        rawBytes = new byte[text.Length + (nullTerm ? 1 : 0)];
        for (var i = 0; i < text.Length; ++i) {
          rawBytes[i] = (byte) text[i];
        }
        TryFormatUtf8Literal_(text, nullTerm, out utf8Literal);
        return true;
      }
      default:
        rawBytes = [];
        return false;
    }
  }

  private static bool TryFormatUtf8Literal_(
      string text,
      bool nullTerm,
      out string? utf8Literal) {
    foreach (var ch in text) {
      if (ch is < (char) 0x20 or > (char) 0x7E) {
        if (ch is not ('\0' or '\t' or '\r' or '\n')) {
          utf8Literal = null;
          return false;
        }
      }
    }

    var rawWithNull = nullTerm ? text + '\0' : text;
    utf8Literal = $"{CodegenFormatting.FormatStringLiteral(rawWithNull)}u8";
    return true;
  }

  public static void EmitReadExpectation(
      ISourceWriter sw,
      FixedExpectationModel exp,
      string readerName) {
    if (TryGetExpectationRawBytes(exp, out var rawBytes, out var utf8Literal)) {
      if (rawBytes.Length == 0) {
        return;
      }
      if (rawBytes.Length == 1 && exp.Kind == FixedExpectationKind.BYTES) {
        sw.WriteLine($"{readerName}.AssertByte(0x{rawBytes[0]:X2});");
        return;
      }
      if (utf8Literal != null) {
        sw.WriteLine($"{readerName}.AssertBytes({utf8Literal});");
        return;
      }
      var listText = string.Join(", ", rawBytes.Select(b => $"0x{b:X2}"));
      sw.WriteLine($"{readerName}.AssertBytes([{listText}]);");
      return;
    }

    var strLit = CodegenFormatting.FormatStringLiteral(exp.MagicValue ?? "");
    var (_, encodingWithComma) =
        CodegenFormatting.GetEncodingArgs(exp.MagicEncoding);
    var method = exp.MagicNullTerminated
        ? "AssertNullTerminatedString"
        : "AssertString";
    sw.WriteLine($"{readerName}.{method}({encodingWithComma}{strLit});");
  }

  public static void EmitWriteExpectation(
      ISourceWriter sw,
      FixedExpectationModel exp,
      string writerName) {
    if (TryGetExpectationRawBytes(exp, out var rawBytes, out var utf8Literal)) {
      if (rawBytes.Length == 0) {
        return;
      }
      if (rawBytes.Length == 1 && exp.Kind == FixedExpectationKind.BYTES) {
        sw.WriteLine($"{writerName}.WriteByte(0x{rawBytes[0]:X2});");
        return;
      }
      if (utf8Literal != null) {
        sw.WriteLine($"{writerName}.WriteBytes({utf8Literal});");
        return;
      }
      var listText = string.Join(", ", rawBytes.Select(b => $"0x{b:X2}"));
      sw.WriteLine($"{writerName}.WriteBytes([{listText}]);");
      return;
    }

    var strLit = CodegenFormatting.FormatStringLiteral(exp.MagicValue ?? "");
    var (_, encodingWithComma) =
        CodegenFormatting.GetEncodingArgs(exp.MagicEncoding);
    var method = exp.MagicNullTerminated
        ? "WriteNullTerminatedString"
        : "WriteString";
    sw.WriteLine($"{writerName}.{method}({encodingWithComma}{strLit});");
  }

  public static string GetReadOneViaMethodText(
      IMemberType memberType,
      string targetPrefix = "this.") {
    if (memberType is IFloatMemberType {
            FixedPoint: { } fixedPoint
        } floatMemberType) {
      var target = floatMemberType.PrimitiveType is SchemaPrimitiveType.Single
                                                 or SchemaPrimitiveType.SystemHalf
          ? "Single"
          : "Double";
      var readIntegerText =
          $"{READER_}.Read{SchemaGeneratorUtil.GetIntLabel(fixedPoint.IntegerType)}()";
      var callExpr =
          $"BitLogic.ConvertFixedPointTo{target}({readIntegerText}, {fixedPoint.SignBits}, {fixedPoint.IntegerBits}, {fixedPoint.FractionBits})";
      return floatMemberType.PrimitiveType switch {
          SchemaPrimitiveType.SystemHalf => $"(System.Half) {callExpr}",
          SchemaPrimitiveType.Decimal    => $"(decimal) {callExpr}",
          _                              => callExpr,
      };
    }

    if (memberType is IKnownStructMemberType knownStructForRead) {
      if (knownStructForRead.IsColumnMajor) {
        return knownStructForRead.KnownStruct switch {
            KnownStruct.MATRIX4X4
                => $"System.Numerics.Matrix4x4.Transpose({READER_}.ReadMatrix4x4())",
            KnownStruct.MATRIX3X2
                => $"{READER_}.ReadMatrix3x2Transposed()",
            _ => $"{READER_}.Read{SchemaGeneratorUtil.GetKnownStructName(knownStructForRead.KnownStruct)}()",
        };
      }

      if (knownStructForRead.DynamicFormatNumberChain is { } dynNumChain) {
        var fmtExpr = CodegenFormatting.FormatMemberAccess(dynNumChain.RawPath, targetPrefix);
        var name = SchemaGeneratorUtil.GetKnownStructName(knownStructForRead.KnownStruct);
        return $"{READER_}.Read{name}({fmtExpr})";
      }

      if (knownStructForRead.NumberFormat is not (NumberType.Undefined or NumberType.Single)) {
        var name = SchemaGeneratorUtil.GetKnownStructName(knownStructForRead.KnownStruct);
        return $"{READER_}.Read{name}(NumberType.{knownStructForRead.NumberFormat})";
      }
    }

    if (memberType is IPrimitiveMemberType { DynamicFormatNumberChain: { } dynPrimNumChain } dynPrim) {
      var fmtExpr = CodegenFormatting.FormatMemberAccess(dynPrimNumChain.RawPath, targetPrefix);
      return dynPrim.PrimitiveType switch {
          SchemaPrimitiveType.Single     => $"{READER_}.ReadSingle({fmtExpr})",
          SchemaPrimitiveType.SystemHalf => $"(System.Half) {READER_}.ReadSingle({fmtExpr})",
          SchemaPrimitiveType.Double     => $"{READER_}.ReadDouble({fmtExpr})",
          SchemaPrimitiveType.Decimal    => $"(decimal) {READER_}.ReadDouble({fmtExpr})",
          _ => $"(({SchemaGeneratorUtil.GetTypeName(dynPrim.PrimitiveType.AsNumberType())}) {READER_}.ReadDouble({fmtExpr}))",
      };
    }

    if (memberType is IIntegerMemberType { BomBigEndian: { } bomVal } bomInt) {
      var bomArg = bomVal == 0xFEFF ? "" : $"0x{bomVal:X4}";
      return bomInt.PrimitiveType == SchemaPrimitiveType.UInt16
          ? $"{READER_}.ReadBomUInt16({bomArg})"
          : $"{READER_}.ReadBom({bomArg})";
    }

    if (memberType is IIntegerMemberType { DynamicFormatWidthChain: { } dynWidthChain } dynInt) {
      var widthExpr = CodegenFormatting.FormatMemberAccess(dynWidthChain.RawPath, targetPrefix);
      if (dynInt.PrimitiveType == SchemaPrimitiveType.Boolean) {
        return $"{READER_}.ReadUInt64({widthExpr}) != 0";
      }
      var isSigned = IsSignedDynamicWidthType_(dynInt);
      var method = isSigned ? "ReadInt64" : "ReadUInt64";
      var targetCast = dynInt.PrimitiveType == SchemaPrimitiveType.Enum
          ? dynInt.EnumQualifiedName
          : SchemaGeneratorUtil.GetTypeName(dynInt.PrimitiveType.AsNumberType());
      return $"({targetCast}) ({READER_}.{method}({widthExpr}))";
    }

    var readLabel = SchemaGeneratorUtil.GetLabelForMethod(memberType);
    var readText = $"{READER_}.Read{readLabel}()";

    var castText = "";
    if (memberType is IPrimitiveMemberType primitiveMemberType) {
      var primitiveType = primitiveMemberType.PrimitiveType;
      var isBoolean = primitiveType == SchemaPrimitiveType.Boolean;
      if (isBoolean) {
        readText += " != 0";
      }

      var altFormat = primitiveMemberType.AltFormat;
      if (primitiveMemberType.UseAltFormat &&
          !isBoolean &&
          primitiveType !=
          altFormat.AsPrimitiveType().GetUnderlyingPrimitiveType()) {
        var castType = primitiveType == SchemaPrimitiveType.Enum
            ? primitiveMemberType.EnumQualifiedName
            : SchemaGeneratorUtil.GetTypeName(
                primitiveMemberType.PrimitiveType.AsNumberType());
        castText = $"({castType}) ";
      }
    }

    return $"{castText}{readText}";
  }

  public static string GetAssertOneViaMethodText(
      IMemberType memberType,
      string accessText,
      string targetPrefix = "this.") {
    if (memberType is IFloatMemberType {
            FixedPoint: { } fixedPoint
        } floatMemberType) {
      var target = floatMemberType.PrimitiveType is SchemaPrimitiveType.Single
                                                 or SchemaPrimitiveType.SystemHalf
          ? "Single"
          : "Double";
      var assertIntegerText =
          $"{READER_}.Assert{SchemaGeneratorUtil.GetIntLabel(fixedPoint.IntegerType)}";
      var valueExpr = floatMemberType.IsNullable ? $"{accessText}.Value" : accessText;
      var argExpr = floatMemberType.PrimitiveType switch {
          SchemaPrimitiveType.SystemHalf => $"(float) ({valueExpr})",
          SchemaPrimitiveType.Decimal    => $"(double) ({valueExpr})",
          _                              => valueExpr,
      };
      var suffix = fixedPoint.IntegerType == IntegerType.UInt64 ? "64" : "";
      var convertedExpr =
          $"BitLogic.Convert{target}ToFixedPoint{suffix}({argExpr}, {fixedPoint.SignBits}, {fixedPoint.IntegerBits}, {fixedPoint.FractionBits})";
      var castPrefix = fixedPoint.IntegerType is IntegerType.UInt32
                                                or IntegerType.UInt64
          ? ""
          : $"({SchemaGeneratorUtil.GetTypeName(fixedPoint.IntegerType.AsNumberType())}) ";
      return $"{assertIntegerText}({castPrefix}{convertedExpr})";
    }

    if (memberType is IKnownStructMemberType dynKs) {
      if (dynKs.DynamicFormatNumberChain is { } dynKsNumChain) {
        var fmtExpr = CodegenFormatting.FormatMemberAccess(dynKsNumChain.RawPath, targetPrefix);
        var name = SchemaGeneratorUtil.GetKnownStructName(dynKs.KnownStruct);
        return $"{READER_}.Assert{name}({accessText}, {fmtExpr})";
      }
      if (dynKs.NumberFormat is not (NumberType.Undefined or NumberType.Single)) {
        var name = SchemaGeneratorUtil.GetKnownStructName(dynKs.KnownStruct);
        return $"{READER_}.Assert{name}({accessText}, NumberType.{dynKs.NumberFormat})";
      }
    }

    if (memberType is IPrimitiveMemberType { DynamicFormatNumberChain: { } dynPrimNumChain } dynPrim) {
      var fmtExpr = CodegenFormatting.FormatMemberAccess(dynPrimNumChain.RawPath, targetPrefix);
      return dynPrim.PrimitiveType switch {
          SchemaPrimitiveType.Single     => $"{READER_}.AssertSingle({accessText}, {fmtExpr})",
          SchemaPrimitiveType.SystemHalf => $"{READER_}.AssertSingle((float) ({accessText}), {fmtExpr})",
          SchemaPrimitiveType.Double     => $"{READER_}.AssertDouble({accessText}, {fmtExpr})",
          SchemaPrimitiveType.Decimal    => $"{READER_}.AssertDouble((double) ({accessText}), {fmtExpr})",
          _                              => $"{READER_}.AssertDouble((double) ({accessText}), {fmtExpr})",
      };
    }

    if (memberType is IIntegerMemberType { BomBigEndian: { } bomVal } bomInt) {
      var bomArg = bomVal == 0xFEFF ? "" : $", 0x{bomVal:X4}";
      return bomInt.PrimitiveType == SchemaPrimitiveType.UInt16
          ? $"{READER_}.AssertBomUInt16({accessText}{bomArg})"
          : $"{READER_}.AssertBom({accessText}{bomArg})";
    }

    if (memberType is IIntegerMemberType { DynamicFormatWidthChain: { } dynWidthChain } dynInt) {
      var widthExpr = CodegenFormatting.FormatMemberAccess(dynWidthChain.RawPath, targetPrefix);
      if (dynInt.PrimitiveType == SchemaPrimitiveType.Boolean) {
        return $"{READER_}.AssertUInt64({widthExpr}, ({accessText}) ? 1UL : 0UL)";
      }
      var isSigned = IsSignedDynamicWidthType_(dynInt);
      return isSigned
          ? $"{READER_}.AssertInt64({widthExpr}, (long) ({accessText}))"
          : $"{READER_}.AssertUInt64({widthExpr}, (ulong) ({accessText}))";
    }

    var assertLabel = SchemaGeneratorUtil.GetLabelForMethod(memberType);
    var assertMethod = $"{READER_}.Assert{assertLabel}";

    var castText = "";
    if (memberType is IPrimitiveMemberType primitiveMemberType) {
      var primitiveType = primitiveMemberType.PrimitiveType;
      var altFormat = primitiveMemberType.AltFormat;

      var assertType = primitiveMemberType.UseAltFormat
          ? altFormat.AsPrimitiveType()
          : primitiveType;

      bool needToCast;
      if (primitiveType == SchemaPrimitiveType.Boolean) {
        accessText += " ? 1 : 0";
        needToCast = !assertType.AsIntegerType().CanAcceptAnInt32();
        if (needToCast) {
          accessText = $"({accessText})";
        }
      } else {
        needToCast = primitiveMemberType.UseAltFormat &&
                     primitiveType !=
                     altFormat.AsPrimitiveType().GetUnderlyingPrimitiveType();
      }

      if (needToCast) {
        var castType =
            SchemaGeneratorUtil.GetTypeName(assertType.AsNumberType());
        castText = $"({castType}) ";
      }
    }

    return $"{assertMethod}({castText}{accessText})";
  }

  public static string GetNullWritePrimitiveText(
      IntegerType intType,
      long nullValue,
      string writerName) {
    var writeLabel = intType.GetIntLabel();
    if (intType == IntegerType.Int64) {
      return $"{writerName}.WriteInt64({nullValue}L)";
    }

    var castType = SchemaGeneratorUtil.GetTypeName(intType.AsNumberType());
    var arg = nullValue < 0 && CodegenFormatting.IsUnsignedInteger(intType)
        ? $"unchecked(({castType}) ({nullValue}L))"
        : $"({castType}) ({nullValue}L)";
    return $"{writerName}.Write{writeLabel}({arg})";
  }

  public static string GetWritePrimitiveOrFixedPointText(
      IPrimitiveMemberType primitiveMemberType,
      string accessText,
      string writerName,
      string selfAccessor = "this") {
    if (primitiveMemberType is IFloatMemberType {
            FixedPoint: { } fixedPoint
        } floatMemberType) {
      var target =
          floatMemberType.PrimitiveType is SchemaPrimitiveType.Single
                                        or SchemaPrimitiveType.SystemHalf
              ? "Single"
              : "Double";
      var argExpr = floatMemberType.PrimitiveType switch {
          SchemaPrimitiveType.SystemHalf => $"(float) ({accessText})",
          SchemaPrimitiveType.Decimal    => $"(double) ({accessText})",
          _                              => accessText,
      };
      var is64 = fixedPoint.IntegerType == IntegerType.UInt64;
      var suffix = is64 ? "64" : "";
      var srcPrim = is64
          ? SchemaPrimitiveType.UInt64
          : SchemaPrimitiveType.UInt32;
      return GetWritePrimitiveText(
          srcPrim,
          fixedPoint.IntegerType.AsNumberType(),
          $"BitLogic.Convert{target}ToFixedPoint{suffix}({argExpr}, {fixedPoint.SignBits}, {fixedPoint.IntegerBits}, {fixedPoint.FractionBits})",
          writerName);
    }

    return GetWritePrimitiveText(primitiveMemberType, accessText, writerName, selfAccessor);
  }

  public static string GetWritePrimitiveText(
      IPrimitiveMemberType primitiveMemberType,
      string accessText,
      string writerName,
      string selfAccessor = "this") {
    if (primitiveMemberType is IIntegerMemberType { BomBigEndian: { } bomVal } bomInt) {
      var bomArg = bomVal == 0xFEFF ? "" : $", 0x{bomVal:X4}";
      return bomInt.PrimitiveType == SchemaPrimitiveType.UInt16
          ? $"{writerName}.WriteBomUInt16({accessText}{bomArg})"
          : $"{writerName}.WriteBom({accessText}{bomArg})";
    }

    if (primitiveMemberType.DynamicFormatNumberChain is { } dynNumChain) {
      var targetPrefix = CodegenFormatting.GetTargetPrefix(selfAccessor);
      var fmtExpr = CodegenFormatting.FormatMemberAccess(dynNumChain.RawPath, targetPrefix);
      return primitiveMemberType.PrimitiveType switch {
          SchemaPrimitiveType.Single     => $"{writerName}.WriteSingle({accessText}, {fmtExpr})",
          SchemaPrimitiveType.SystemHalf => $"{writerName}.WriteSingle((float) ({accessText}), {fmtExpr})",
          SchemaPrimitiveType.Double     => $"{writerName}.WriteDouble({accessText}, {fmtExpr})",
          SchemaPrimitiveType.Decimal    => $"{writerName}.WriteDouble((double) ({accessText}), {fmtExpr})",
          _                              => $"{writerName}.WriteDouble((double) ({accessText}), {fmtExpr})",
      };
    }

    if (primitiveMemberType is IIntegerMemberType { DynamicFormatWidthChain: not null } dynInt) {
      return GetWriteDynamicWidthText_(dynInt, accessText, writerName, selfAccessor);
    }

    return GetWritePrimitiveText(
        primitiveMemberType.UseAltFormat,
        primitiveMemberType.PrimitiveType,
        primitiveMemberType.AltFormat.AsPrimitiveType(),
        accessText,
        writerName);
  }

  private static string GetWriteDynamicWidthText_(
      IIntegerMemberType dynInt,
      string accessText,
      string writerName,
      string selfAccessor,
      bool isBooleanExpr = false) {
    var targetPrefix = CodegenFormatting.GetTargetPrefix(selfAccessor);
    var widthExpr = CodegenFormatting.FormatMemberAccess(
        dynInt.DynamicFormatWidthChain!.RawPath,
        targetPrefix);
    if (isBooleanExpr || dynInt.PrimitiveType == SchemaPrimitiveType.Boolean) {
      return $"{writerName}.WriteUInt64({widthExpr}, ({accessText}) ? 1UL : 0UL)";
    }

    var isSigned = IsSignedDynamicWidthType_(dynInt);
    return isSigned
        ? $"{writerName}.WriteInt64({widthExpr}, (long) ({accessText}))"
        : $"{writerName}.WriteUInt64({widthExpr}, (ulong) ({accessText}))";
  }

  private static bool IsSignedDynamicWidthType_(IIntegerMemberType dynInt)
    => dynInt.PrimitiveType is SchemaPrimitiveType.SByte
                            or SchemaPrimitiveType.Int16
                            or SchemaPrimitiveType.Int24
                            or SchemaPrimitiveType.Int32
                            or SchemaPrimitiveType.Int64 ||
       (dynInt.PrimitiveType == SchemaPrimitiveType.Enum && dynInt.EnumIsSigned);

  public static string GetWritePrimitiveText(
      bool useAltFormat,
      SchemaPrimitiveType primitiveType,
      SchemaPrimitiveType altFormat,
      string accessText,
      string writerName) {
    var writeType = useAltFormat ? altFormat : primitiveType;
    var writeMethod =
        $"{writerName}.Write{SchemaGeneratorUtil.GetPrimitiveLabel(writeType)}";

    var needToCast = false;
    if (primitiveType == SchemaPrimitiveType.Boolean) {
      accessText = $"{accessText} ? 1 : 0";
      needToCast = !altFormat.AsIntegerType().CanAcceptAnInt32();
      if (needToCast) {
        accessText = $"({accessText})";
      }
    } else if (useAltFormat) {
      needToCast = primitiveType != altFormat.GetUnderlyingPrimitiveType();
      if (needToCast && accessText.Contains("??")) {
        accessText = $"({accessText})";
      }
    }

    var castText = "";
    if (needToCast) {
      var castType =
          SchemaGeneratorUtil.GetTypeName(writeType.AsNumberType());
      castText = $"({castType}) ";
    }

    return $"{writeMethod}({castText}{accessText})";
  }

  public static string GetWritePrimitiveText(
      SchemaPrimitiveType srcType,
      NumberType dstType,
      string accessText,
      string writerName) {
    var dstPrimitiveType = dstType.AsPrimitiveType();
    var writeType = SchemaGeneratorUtil.GetPrimitiveLabel(dstPrimitiveType);
    var writeMethod = $"{writerName}.Write{writeType}";

    bool needToCast;
    if (srcType == SchemaPrimitiveType.Boolean) {
      accessText = $"{accessText} ? 1 : 0";
      needToCast = !dstPrimitiveType.AsIntegerType().CanAcceptAnInt32();
      if (needToCast) {
        accessText = $"({accessText})";
      }
    } else {
      needToCast = dstType.AsPrimitiveType() !=
                   srcType.GetUnderlyingPrimitiveType();
      if (needToCast && accessText.Contains("??")) {
        accessText = $"({accessText})";
      }
    }

    var castText = "";
    if (needToCast) {
      var castType = SchemaGeneratorUtil.GetTypeName(dstType);
      castText = $"({castType}) ";
    }

    return $"{writeMethod}({castText}{accessText})";
  }
}

