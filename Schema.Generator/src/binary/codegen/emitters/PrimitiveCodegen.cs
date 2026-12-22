using System;
using System.Linq;

using schema.util.asserts;
using schema.util.generators;
using schema.util.symbols;
using schema.util.text;


namespace schema.binary.codegen.emitters;

internal static class PrimitiveCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;

  public static void EmitReadMember(
      ISourceWriter sw,
      ISchemaValueMember member,
      string targetPrefix = "this.") {
    var primitiveType =
        Asserts.CastNonnull(member.MemberType as IPrimitiveMemberType);
    var targetExpr = CodegenFormatting.FormatMemberAccess(member.Name, targetPrefix);

    if (primitiveType.NullIf is { } nullIf) {
      var cleanName = member.Name.TrimStart('@');
      var rawVar = $"_nullIf_{cleanName}";
      var readRawExpr = GetNullIfRawReadExpr_(primitiveType, nullIf);
      sw.WriteLine($"var {rawVar} = {readRawExpr};");
      var decodedExpr = FormatNullIfDecodedExpr_(primitiveType, nullIf, rawVar);
      if (!primitiveType.IsReadOnly) {
        sw.WriteLine($"{targetExpr} = {decodedExpr};");
      } else {
        var decodedVar = $"_decoded_{cleanName}";
        sw.WriteLine($"var {decodedVar} = {decodedExpr};");
        sw.WriteLine($"Asserts.True({decodedVar} == {targetExpr});");
      }
      return;
    }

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
            KeyedPointer: null,
            Checksum: null,
        };
    if (isNotDelayed) {
      var selfPrefix = selfAccessor == "this" ? "" : $"{selfAccessor}.";
      var accessText = $"{selfAccessor}.{memberName}";
      if (primitiveMemberType.NullIf is { } nullIf) {
        EmitNullIfWrite_(sw, primitiveMemberType, nullIf, accessText, member.Name.TrimStart('@'), writerName);
        return;
      }

      if (member.MemberType.IsNullable) {
        accessText = $"{accessText}.Value";
      }

      if (integerMemberType is { HasValueFlags.Count: > 0 }) {
        var targetPrefix = CodegenFormatting.GetTargetPrefix(selfAccessor);
        var flagsVar = $"_flags_{member.Name.TrimStart('@')}";
        EmitHasValueFlagComputation(
            sw,
            integerMemberType,
            accessText,
            targetPrefix,
            flagsVar);
        sw.WriteLine(
            $"{GetWritePrimitiveText(primitiveMemberType, flagsVar, writerName, selfAccessor)};");
        return;
      }

      bool ResolveDerivedAccessors<TMember>(
          EquatableArray<TMember> members,
          Func<TMember, string> formatAccessor) {
        if (members.Count == 0) {
          return false;
        }
        accessText = formatAccessor(members[0]);
        if (members.Count > 1) {
          sw.WriteLine(
              $"Asserts.AllEqual({string.Join(", ", members.Select(formatAccessor))});");
        }
        return true;
      }

      var isLengthOfString = ResolveDerivedAccessors(
          integerMemberType?.LengthOfStringMembers ?? default,
          m => CodegenFormatting.GetStringLengthAccessor(m, selfPrefix));
      var isByteLengthOfString = ResolveDerivedAccessors(
          integerMemberType?.ByteLengthOfStringMembers ?? default,
          m => CodegenFormatting.GetStringByteCountAccessor(m, writerName, selfPrefix));
      var isLengthOfSequence = ResolveDerivedAccessors(
          integerMemberType?.LengthOfSequenceMembers ?? default,
          m => CodegenFormatting.GetSequenceLengthAccessor(m, selfPrefix));
      var isByteLengthOfSequence = ResolveDerivedAccessors(
          integerMemberType?.ByteLengthOfSequenceMembers ?? default,
          m => CodegenFormatting.GetSequenceByteLengthAccessor(m, selfPrefix));
      var isHasValue = ResolveDerivedAccessors(
          integerMemberType?.HasValueTargets ?? default,
          t => $"{selfAccessor}.{CodegenFormatting.FormatEscapedMemberPath(t.Member.Name)} {(t.ExpectNull ? "== null" : "!= null")}");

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
                $"{FormatConstantWriteCall(writeIntType, foldedConstValue, writerName)};";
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
            var extraArgs = CodegenFormatting.FormatSizeExtraArgs(
                integerMemberType!.SizeOfMemberBytesPerUnit,
                integerMemberType.SizeOfMemberIncludedHeaderBytes);
            sw.WriteLine(
                $"{writerName}.WriteSizeOfMemberRelativeToScope(IntegerType.{writeIntType}, {CodegenFormatting.FormatStringLiteral(accessChainToSizeOf.Path)}{hopsArg}{extraArgs});");
          } else if (integerMemberType?.KeyedPointer is { } keyedPtr) {
            var nonNullCall = CodegenFormatting.FormatWriteKeyedPointerToCall(
                writerName,
                writeIntType,
                keyedPtr,
                selfAccessor);
            var targetPrefix = CodegenFormatting.GetTargetPrefix(selfAccessor);
            var preNullConds = new System.Collections.Generic.List<string>();
            if (keyedPtr.NullWhenChain is { } nwChain) {
              preNullConds.Add(
                  CodegenFormatting.FormatMemberAccess(nwChain.RawPath, targetPrefix));
            }
            if (keyedPtr.NullIfNotChain is { } ninChain) {
              preNullConds.Add(
                  $"!({CodegenFormatting.FormatMemberAccess(ninChain.RawPath, targetPrefix)})");
            }
            if (keyedPtr.NullValue is { } nullValue && preNullConds.Count > 0) {
              sw.EnterBlock($"if ({string.Join(" || ", preNullConds)})");
              sw.WriteLine(
                  $"{GetNullWritePrimitiveText(writeIntType, nullValue, writerName)};");
              sw.ExitBlock();
              sw.EnterBlock("else");
              sw.WriteLine(nonNullCall);
              sw.ExitBlock();
            } else {
              sw.WriteLine(nonNullCall);
            }
          } else if (pointerToAttribute != null) {
            var accessChain = pointerToAttribute.AccessChainToOtherMember;
            var originExpr = CodegenFormatting.FormatPointerOriginExpr(
                pointerToAttribute.PointerOrigin,
                pointerToAttribute.PointerOriginMemberChain,
                selfAccessor);
            var nonNullCall = CodegenFormatting.FormatWritePointerToCall(
                writerName,
                writeIntType,
                isLabelTarget: false,
                accessChain.Path,
                accessChain.ParentScopeHops,
                pointerToAttribute.SelfRelative,
                pointerToAttribute.AccessChainToBaseMember,
                pointerToAttribute.BaseDeferred,
                pointerToAttribute.BaseLabel,
                pointerToAttribute.BytesPerUnit,
                pointerToAttribute.OffsetBias,
                originExpr);

            if (pointerToAttribute.NullValue is { } nullValue) {
              var targetPrefix = CodegenFormatting.GetTargetPrefix(selfAccessor);
              var targetAccess = CodegenFormatting.FormatMemberAccess(
                  accessChain.RawPath,
                  targetPrefix);
              var targetNullable = accessChain.Target.IsNullable;
              var nullConds = new System.Collections.Generic.List<string>();

              if (pointerToAttribute.NullWhenEmpty) {
                if (pointerToAttribute.TargetIsString) {
                  nullConds.Add($"string.IsNullOrEmpty({targetAccess})");
                } else if (pointerToAttribute.TargetIsSequence) {
                  if (pointerToAttribute.TargetSequenceType == SequenceType.IMMUTABLE_ARRAY) {
                    nullConds.Add(targetNullable
                        ? $"({targetAccess} == null || {targetAccess}.Value.IsDefaultOrEmpty)"
                        : $"{targetAccess}.IsDefaultOrEmpty");
                  } else {
                    var lenName = pointerToAttribute.TargetSequenceLengthName;
                    nullConds.Add(targetNullable
                        ? $"({targetAccess} == null || {targetAccess}.{lenName} == 0)"
                        : $"{targetAccess}.{lenName} == 0");
                  }
                } else if (targetNullable) {
                  nullConds.Add($"{targetAccess} == null");
                }
              } else if (targetNullable) {
                nullConds.Add($"{targetAccess} == null");
              }

              if (pointerToAttribute.NullWhenChain is { } nwChain) {
                nullConds.Add(
                    CodegenFormatting.FormatMemberAccess(nwChain.RawPath, targetPrefix));
              }
              if (pointerToAttribute.NullIfNotChain is { } ninChain) {
                nullConds.Add(
                    $"!({CodegenFormatting.FormatMemberAccess(ninChain.RawPath, targetPrefix)})");
              }

              if (nullConds.Count > 0) {
                sw.EnterBlock($"if ({string.Join(" || ", nullConds)})");
                sw.WriteLine(
                    $"{GetNullWritePrimitiveText(writeIntType, nullValue, writerName)};");
                sw.ExitBlock();
                sw.EnterBlock("else");
                sw.WriteLine(nonNullCall);
                sw.ExitBlock();
              } else {
                sw.WriteLine(nonNullCall);
              }
            } else {
              sw.WriteLine(nonNullCall);
            }
          } else if (integerMemberType!.SizeOfBasePositionScope) {
            var extraArgs = CodegenFormatting.FormatSizeExtraArgs(
                integerMemberType.SizeOfBasePositionScopeBytesPerUnit,
                integerMemberType.SizeOfBasePositionScopeIncludedHeaderBytes);
            sw.WriteLine(
                $"{writerName}.WriteSizeOfBasePositionScope(IntegerType.{writeIntType}{extraArgs});");
          } else {
            var extraArgs = CodegenFormatting.FormatSizeExtraArgs(
                integerMemberType!.SizeOfStreamBytesPerUnit,
                integerMemberType.SizeOfStreamIncludedHeaderBytes);
            sw.WriteLine(
                $"{writerName}.WriteSizeOfStream(IntegerType.{writeIntType}{extraArgs});");
          }
  }

  public static string FormatConstantWriteCall(
      IntegerType type,
      long value,
      string writerName) {
    var label = SchemaGeneratorUtil.GetIntLabel(type);
    var arg = type switch {
        IntegerType.Byte   => $"(byte) {value}",
        IntegerType.SByte  => $"(sbyte) {value}",
        IntegerType.Int16  => $"(short) {value}",
        IntegerType.UInt16 => $"(ushort) {value}",
        IntegerType.Int24  => $"{value}",
        IntegerType.UInt24 => $"{value}u",
        IntegerType.Int32  => $"{value}",
        IntegerType.UInt32 => $"{value}u",
        IntegerType.Int64  => $"{value}L",
        IntegerType.UInt64 => $"{value}UL",
        _                  => $"{value}",
    };
    return $"{writerName}.Write{label}({arg})";
  }

  public static bool TryGetExpectationRawBytes(
      FixedExpectationModel exp,
      out byte[] rawBytes,
      out string? utf8Literal) {
    utf8Literal = null;
    if (!analysis.ExpectationEncoder.TryGetRawBytes(exp, out rawBytes)) {
      return false;
    }

    if (exp.Kind == FixedExpectationKind.MAGIC_STRING &&
        exp.MagicEncoding is not (TextEncoding.Utf16 or TextEncoding.Utf32)) {
      if (exp.MagicReverseBytes) {
        if (TryFormatUtf8BytesLiteral_(rawBytes, out utf8Literal)) {
          return true;
        }
      } else {
        TryFormatUtf8Literal_(exp.MagicValue ?? "", exp.MagicNullTerminated, out utf8Literal);
      }
    }
    return true;
  }

  private static bool TryFormatUtf8BytesLiteral_(
      byte[] rawBytes,
      out string? utf8Literal) {
    var chars = new char[rawBytes.Length];
    for (var i = 0; i < rawBytes.Length; ++i) {
      chars[i] = (char) rawBytes[i];
    }
    return TryFormatUtf8Literal_(new string(chars), nullTerm: false, out utf8Literal);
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
      string readerName)
    => EmitExpectation_(sw, exp, readerName, isRead: true);

  public static void EmitWriteExpectation(
      ISourceWriter sw,
      FixedExpectationModel exp,
      string writerName)
    => EmitExpectation_(sw, exp, writerName, isRead: false);

  private static void EmitExpectation_(
      ISourceWriter sw,
      FixedExpectationModel exp,
      string ioName,
      bool isRead) {
    var verb = isRead ? "Assert" : "Write";
    if (TryGetExpectationRawBytes(exp, out var rawBytes, out var utf8Literal)) {
      if (rawBytes.Length == 0) {
        return;
      }
      if (rawBytes.Length == 1 && exp.Kind == FixedExpectationKind.BYTES) {
        sw.WriteLine($"{ioName}.{verb}Byte(0x{rawBytes[0]:X2});");
        return;
      }
      if (utf8Literal != null) {
        sw.WriteLine($"{ioName}.{verb}Bytes({utf8Literal});");
        return;
      }
      var listText = string.Join(", ", rawBytes.Select(b => $"0x{b:X2}"));
      sw.WriteLine($"{ioName}.{verb}Bytes([{listText}]);");
      return;
    }

    var strLit = CodegenFormatting.FormatStringLiteral(exp.MagicValue ?? "");
    var (_, encodingWithComma) =
        CodegenFormatting.GetEncodingArgs(exp.MagicEncoding);
    var suffix = exp.MagicNullTerminated ? "NullTerminatedString" : "String";
    sw.WriteLine($"{ioName}.{verb}{suffix}({encodingWithComma}{strLit});");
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

  private static string GetNullIfRawReadExpr_(
      IPrimitiveMemberType primitiveType,
      NullIfModel nullIf) {
    var readLabel = SchemaGeneratorUtil.GetLabelForMethod(primitiveType);
    var readCall = $"{READER_}.Read{readLabel}()";
    return nullIf.IsBoolSentinel ? $"{readCall} != 0" : readCall;
  }

  internal static string FormatNullIfCondition(
      IPrimitiveMemberType primitiveType,
      NullIfModel nullIf,
      string rawVar) {
    if (nullIf.CompareIsNaN) {
      var nanFn = primitiveType.PrimitiveType switch {
          SchemaPrimitiveType.Double     => "double.IsNaN",
          SchemaPrimitiveType.SystemHalf => "System.Half.IsNaN",
          _                              => "float.IsNaN",
      };
      return nullIf.CompareOp == attributes.IfCompare.NotEqual
          ? $"!{nanFn}({rawVar})"
          : $"{nanFn}({rawVar})";
    }

    var opText = nullIf.CompareOp switch {
        attributes.IfCompare.Equal          => "==",
        attributes.IfCompare.NotEqual       => "!=",
        attributes.IfCompare.Less           => "<",
        attributes.IfCompare.LessOrEqual    => "<=",
        attributes.IfCompare.Greater        => ">",
        attributes.IfCompare.GreaterOrEqual => ">=",
        _                                   => "==",
    };
    return $"{rawVar} {opText} ({nullIf.WireCompareLiteral})";
  }

  internal static string FormatNullIfDecodedExpr_(
      IPrimitiveMemberType primitiveType,
      NullIfModel nullIf,
      string rawVar) {
    var cond = FormatNullIfCondition(primitiveType, nullIf, rawVar);
    if (primitiveType.PrimitiveType == SchemaPrimitiveType.Boolean) {
      return nullIf.IsBoolSentinel
          ? $"({cond}) ? (bool?) null : {rawVar}"
          : $"({cond}) ? (bool?) null : ({rawVar} != 0)";
    }

    if (primitiveType.PrimitiveType == SchemaPrimitiveType.Enum) {
      var enumType = primitiveType.EnumQualifiedName;
      return $"({cond}) ? ({enumType}?) null : ({enumType}) {rawVar}";
    }

    var csharpType = primitiveType.PrimitiveType switch {
        SchemaPrimitiveType.Char       => "char",
        SchemaPrimitiveType.Decimal    => "decimal",
        SchemaPrimitiveType.SystemHalf => "System.Half",
        _ => SchemaGeneratorUtil.GetTypeName(primitiveType.PrimitiveType.AsNumberType()),
    };
    if (primitiveType is IIntegerMemberType && primitiveType.UseAltFormat) {
      return $"({cond}) ? ({csharpType}?) null : ({csharpType}) {rawVar}";
    }

    return $"({cond}) ? ({csharpType}?) null : {rawVar}";
  }

  internal static void EmitHasValueFlagComputation(
      ISourceWriter sw,
      IIntegerMemberType intMember,
      string memberAccess,
      string targetPrefix,
      string tempVarName) {
    var flagPrim = attributes.HasValueFlagUtil.ResolveFlagComputePrimitive_(intMember);
    var flagCSharp = SchemaGeneratorUtil.GetTypeName(flagPrim.AsNumberType());
    sw.WriteLine($"var {tempVarName} = ({flagCSharp}) ({memberAccess});");
    foreach (var entry in intMember.HasValueFlags) {
      var targetAccess = CodegenFormatting.FormatMemberAccess(entry.Target.Name, targetPrefix);
      var cond = entry.ExpectNull
          ? $"{targetAccess} == null"
          : $"{targetAccess} != null";
      sw.WriteLine(
          $"{tempVarName} = {cond} ? ({flagCSharp}) ({tempVarName} | {entry.FlagLiteral}) : ({flagCSharp}) ({tempVarName} & ~({entry.FlagLiteral}));");
    }
  }

  private static void EmitNullIfWrite_(
      ISourceWriter sw,
      IPrimitiveMemberType primitiveType,
      NullIfModel nullIf,
      string memberAccess,
      string cleanName,
      string writerName) {
    if (primitiveType.PrimitiveType is SchemaPrimitiveType.Boolean or SchemaPrimitiveType.Enum ||
        (primitiveType is IIntegerMemberType && primitiveType.UseAltFormat)) {
      var writeNumType = primitiveType.UseAltFormat
          ? primitiveType.AltFormat
          : primitiveType.PrimitiveType == SchemaPrimitiveType.Boolean
              ? NumberType.Byte
              : attributes.HasValueFlagUtil.ResolveFlagComputePrimitive_((IIntegerMemberType) primitiveType).AsNumberType();
      var writeLabel = SchemaGeneratorUtil.GetPrimitiveLabel(writeNumType.AsPrimitiveType());
      var argExpr = FormatNullIfWireWriteArg_(primitiveType, nullIf, memberAccess, $"_nullIfV_{cleanName}");
      sw.WriteLine($"{writerName}.Write{writeLabel}({argExpr});");
      return;
    }

    var fallbackExpr = $"({memberAccess} ?? {nullIf.WireSentinelLiteral})";
    sw.WriteLine($"{GetWritePrimitiveText(primitiveType, fallbackExpr, writerName)};");
  }

  internal static string FormatNullIfWireWriteArg_(
      IPrimitiveMemberType primitiveType,
      NullIfModel nullIf,
      string memberAccess,
      string localVarName) {
    var writeNumType = primitiveType.UseAltFormat
        ? primitiveType.AltFormat
        : primitiveType.PrimitiveType == SchemaPrimitiveType.Boolean
            ? NumberType.Byte
            : primitiveType.PrimitiveType == SchemaPrimitiveType.Enum
                ? attributes.HasValueFlagUtil.ResolveFlagComputePrimitive_((IIntegerMemberType) primitiveType).AsNumberType()
                : primitiveType.PrimitiveType.AsNumberType();
    var writeCast = SchemaGeneratorUtil.GetTypeName(writeNumType);

    if (primitiveType.PrimitiveType == SchemaPrimitiveType.Boolean) {
      return $"({memberAccess} is {{ }} {localVarName} ? ({writeCast}) ({localVarName} ? 1 : 0) : {nullIf.WireSentinelLiteral})";
    }

    if (primitiveType.PrimitiveType == SchemaPrimitiveType.Enum ||
        (primitiveType is IIntegerMemberType && primitiveType.UseAltFormat)) {
      return $"({memberAccess} is {{ }} {localVarName} ? ({writeCast}) {localVarName} : {nullIf.WireSentinelLiteral})";
    }

    return $"({memberAccess} ?? {nullIf.WireSentinelLiteral})";
  }
}

