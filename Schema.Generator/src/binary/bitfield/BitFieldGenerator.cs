using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary.attributes;
using schema.binary.text;
using schema.util.diagnostics;
using schema.util.generators;
using schema.util.symbols;
using schema.util.text;


namespace schema.binary.bitfield;

[Generator(LanguageNames.CSharp)]
public sealed class BitFieldGenerator
    : BMappedNamedTypesWithAttributeGenerator<BitFieldSchemaAttribute, BitFieldContainerModel> {
  protected override string[] AdditionalAttributeMetadataNames
    => ["schema.binary.attributes.BitFieldSchemaAttribute`1"];

  public override BitFieldContainerModel Map(
      TypeDeclarationSyntax syntax,
      INamedTypeSymbol typeSymbol,
      BetterSymbolCache symbolCache) {
    var betterSymbol = symbolCache.FromType(typeSymbol);
    BitFieldContainerModel model;
    try {
      model = BitFieldParser.Parse(betterSymbol);
    } catch (Exception e) {
      betterSymbol.ReportException(e);
      model = BitFieldParser.Stub(betterSymbol);
    }

    if (betterSymbol.DiagnosticModels.Count > 0) {
      model = BitFieldParser.Stub(betterSymbol);
    }

    return model;
  }

  public override IEnumerable<DiagnosticModel>
      GetDiagnosticsForMappedNamedType(BitFieldContainerModel mapped)
    => mapped.DiagnosticModels;

  public override IEnumerable<(string fileName, string source)>
      GenerateSourcesForMappedNamedType(BitFieldContainerModel mapped) {
    if (mapped.DiagnosticModels.Count > 0) {
      yield break;
    }

    yield return ($"{mapped.Type.UniqueGeneratorName}_bitfield.g",
                  GenerateCode(mapped));
  }

  public static string GenerateCode(BitFieldContainerModel container) {
    var sb = new StringBuilder(2048);
    using var sw = new SourceWriter(new StringWriter(sb));

    sw.WriteLine("using System;");
    sw.WriteLine("using schema.binary;");
    if (HasFloatChannel_(container)) {
      sw.WriteLine("using schema.util;");
    }
    sw.WriteLine("");

    var is64 = container.BackingBitWidth > 32;
    var calcType = is64 ? "ulong" : "uint";
    var litSuffix = is64 ? "UL" : "u";
    var methodLabel = SchemaGeneratorUtil.GetIntLabel(container.BackingType);
    var hexDigits = container.BackingByteSize * 2;

    sw.WriteNamespaceAndParentTypeBlocks(
        container.Type,
        () => {
          if (container.NeedsRead || container.NeedsWrite) {
            var spanIfaces = new System.Collections.Generic.List<string>(4);
            if (container.NeedsRead) {
              spanIfaces.Add(
                  container.NeedsWrite
                      ? $"IBinaryConvertible<{container.Type.FullTypeKey}>"
                      : $"IBinaryDeserializable<{container.Type.FullTypeKey}>");
              spanIfaces.Add("ISchemaSpanFastMutableReadable");
              spanIfaces.Add($"ISchemaSpanFastReadable<{container.Type.FullTypeKey}>");
            }
            if (container.NeedsWrite) {
              spanIfaces.Add("ISchemaSpanFastWritable");
            }
            sw.WriteLine("#if NET8_0_OR_GREATER");
            sw.WriteLine(
                $"{container.Type.DeclarationHeader} : {string.Join(", ", spanIfaces)};");
            sw.WriteLine("#endif");
          }
          WriteStructRemarks_(sw, container, hexDigits);
          sw.EnterBlock(container.Type.DeclarationHeader);
          sw.WriteLine(
              $"public const int {BinarySchemaOffsetsGenerator.SCHEMA_SIZE_NAME} = 0x{container.BackingByteSize:X};");
          sw.WriteLine("");
          sw.WriteLine($"public {container.BackingCSharpTypeName} RawValue {{ get; set; }}");

          foreach (var member in container.Members) {
            sw.WriteLine("");
            EmitBitFieldProperty_(sw, container, member, calcType, litSuffix);
          }

          if (container.NeedsRead) {
            sw.WriteLine("");
            sw.EnterBlock($"public void Read(IBinaryReader {BinarySchemaReaderGenerator.READER})");
            if (container.Endianness is { } readEndianness &&
                container.BackingByteSize > 1) {
              var targetEndian = SchemaGeneratorUtil.GetEndiannessName(readEndianness);
              sw.WriteLine(
                  $"var _raw = {BinarySchemaReaderGenerator.READER}.Read{methodLabel}();");
              sw.EnterBlock(
                  $"if ({BinarySchemaReaderGenerator.READER}.Endianness != {targetEndian})");
              EmitReverseRaw_(sw, container.BackingType);
              sw.ExitBlock();
              sw.WriteLine("this.RawValue = _raw;");
            } else {
              sw.WriteLine(
                  $"this.RawValue = {BinarySchemaReaderGenerator.READER}.Read{methodLabel}();");
            }
            sw.ExitBlock();
          }

          if (container.NeedsWrite) {
            sw.WriteLine("");
            sw.EnterBlock($"public void Write(IBinaryWriter {BinarySchemaWriterGenerator.WRITER})");
            if (container.Endianness is { } writeEndianness &&
                container.BackingByteSize > 1) {
              var targetEndian = SchemaGeneratorUtil.GetEndiannessName(writeEndianness);
              sw.WriteLine("var _raw = this.RawValue;");
              sw.EnterBlock(
                  $"if ({BinarySchemaWriterGenerator.WRITER}.Endianness != {targetEndian})");
              EmitReverseRaw_(sw, container.BackingType);
              sw.ExitBlock();
              sw.WriteLine(
                  $"{BinarySchemaWriterGenerator.WRITER}.Write{methodLabel}(_raw);");
            } else {
              sw.WriteLine(
                  $"{BinarySchemaWriterGenerator.WRITER}.Write{methodLabel}(this.RawValue);");
            }
            sw.ExitBlock();
          }

          if (container.NeedsRead || container.NeedsWrite) {
            sw.WriteLine("");
            sw.WriteLine("#if NET8_0_OR_GREATER");
            if (container.NeedsRead) {
              var readRevExpr = container.Endianness is { } re
                  ? (re == Endianness.BigEndian ? "BitConverter.IsLittleEndian" : "!BitConverter.IsLittleEndian")
                  : "sr.IsOppositeEndiannessOfSystem";
              var readRevArg = container.BackingByteSize > 1 ? $", {readRevExpr}" : "";

              sw.EnterBlock(
                  $"public static {container.Type.FullTypeKey} ReadNew(IBinaryReader {BinarySchemaReaderGenerator.READER})");
              sw.EnterBlock(
                  $"if ({BinarySchemaReaderGenerator.READER} is ISchemaSpanReaderSource {{ CanUseSpanFastPath: true }} _srs && _srs.TryGetRemainingContiguousSpan(out var _span))");
              sw.WriteLine(
                  "var _sr = new SchemaSpanReader(_span, _srs.Endianness, _srs.IsOppositeEndiannessOfSystem, _srs.Position);");
              sw.EnterBlock("if (TryReadFast(ref _sr, out var _fastVal))");
              sw.WriteLine("_srs.AdvanceContiguousSpan(_sr.Position);");
              sw.WriteLine("return _fastVal;");
              sw.ExitBlock();
              sw.ExitBlock();
              sw.WriteLine($"var _result = new {container.Type.FullTypeKey}();");
              sw.WriteLine($"_result.Read({BinarySchemaReaderGenerator.READER});");
              sw.WriteLine("return _result;");
              sw.ExitBlock();
              sw.WriteLine("");

              sw.EnterBlock("public bool TryReadFast(ref SchemaSpanReader sr)");
              sw.EnterBlock($"if (!sr.TryConsumeSpan({container.BackingByteSize}, out var _s))");
              sw.WriteLine("return false;");
              sw.ExitBlock();
              sw.WriteLine($"this.RawValue = SchemaSpanReader.Read{methodLabel}(_s, 0{readRevArg});");
              sw.WriteLine("return true;");
              sw.ExitBlock();
              sw.WriteLine("");

              sw.EnterBlock(
                  $"public static bool TryReadFast(ref SchemaSpanReader sr, out {container.Type.FullTypeKey} value)");
              sw.EnterBlock($"if (!sr.TryConsumeSpan({container.BackingByteSize}, out var _s))");
              sw.WriteLine("value = default;");
              sw.WriteLine("return false;");
              sw.ExitBlock();
              sw.WriteLine(
                  $"value = new {container.Type.FullTypeKey} {{ RawValue = SchemaSpanReader.Read{methodLabel}(_s, 0{readRevArg}) }};");
              sw.WriteLine("return true;");
              sw.ExitBlock();
            }

            if (container.NeedsWrite) {
              if (container.NeedsRead) {
                sw.WriteLine("");
              }

              var writeRevExpr = container.Endianness is { } we
                  ? (we == Endianness.BigEndian ? "BitConverter.IsLittleEndian" : "!BitConverter.IsLittleEndian")
                  : "sw.IsOppositeEndiannessOfSystem";
              var writeRevArg = container.BackingByteSize > 1 ? $", {writeRevExpr}" : "";

              sw.WriteLine($"public int? FastStaticByteSize => {container.BackingByteSize};");
              sw.WriteLine("");
              sw.EnterBlock("public void WriteFast(ref SchemaSpanWriter sw)");
              sw.WriteLine($"var _s = sw.AllocateSpan({container.BackingByteSize});");
              sw.WriteLine($"SchemaSpanWriter.Write{methodLabel}(_s, 0, this.RawValue{writeRevArg});");
              sw.ExitBlock();
            }

            sw.WriteLine("#endif");
          }

          sw.ExitBlock();
        });

    return sb.ToString();
  }

  private static void EmitReverseRaw_(
      ISourceWriter sw,
      IntegerType backingType) {
    if (backingType == IntegerType.UInt24) {
      sw.WriteLine("_raw = ((_raw & 0xFFu) << 16) | (_raw & 0xFF00u) | ((_raw >> 16) & 0xFFu);");
      return;
    }

    sw.WriteLine("#if NET8_0_OR_GREATER");
    sw.WriteLine("_raw = System.Buffers.Binary.BinaryPrimitives.ReverseEndianness(_raw);");
    sw.WriteLine("#else");
    switch (backingType) {
      case IntegerType.UInt16:
        sw.WriteLine("_raw = unchecked((ushort) ((_raw >> 8) | (_raw << 8)));");
        break;
      case IntegerType.Int16:
        sw.WriteLine("_raw = unchecked((short) (((_raw >> 8) & 0xFF) | ((_raw & 0xFF) << 8)));");
        break;
      case IntegerType.UInt32:
        sw.WriteLine("_raw = (_raw >> 24) | ((_raw >> 8) & 0xFF00u) | ((_raw & 0xFF00u) << 8) | (_raw << 24);");
        break;
      case IntegerType.Int32:
        sw.WriteLine("_raw = unchecked((int) ((((uint) _raw) >> 24) | ((((uint) _raw) >> 8) & 0xFF00u) | ((((uint) _raw) & 0xFF00u) << 8) | (((uint) _raw) << 24)));");
        break;
      case IntegerType.UInt64:
        sw.WriteLine("_raw = (_raw >> 56) | ((_raw >> 40) & 0xFF00UL) | ((_raw >> 24) & 0xFF0000UL) | ((_raw >> 8) & 0xFF000000UL) | ((_raw & 0xFF000000UL) << 8) | ((_raw & 0xFF0000UL) << 24) | ((_raw & 0xFF00UL) << 40) | (_raw << 56);");
        break;
      case IntegerType.Int64:
        sw.WriteLine("_raw = unchecked((long) ((((ulong) _raw) >> 56) | ((((ulong) _raw) >> 40) & 0xFF00UL) | ((((ulong) _raw) >> 24) & 0xFF0000UL) | ((((ulong) _raw) >> 8) & 0xFF000000UL) | ((((ulong) _raw) & 0xFF000000UL) << 8) | ((((ulong) _raw) & 0xFF0000UL) << 24) | ((((ulong) _raw) & 0xFF00UL) << 40) | (((ulong) _raw) << 56)));");
        break;
    }
    sw.WriteLine("#endif");
  }

  private static bool HasFloatChannel_(BitFieldContainerModel container) {
    foreach (var m in container.Members) {
      if (m.Kind is BitFieldMemberKind.UNORM
                 or BitFieldMemberKind.SNORM
                 or BitFieldMemberKind.FIXED_POINT) {
        return true;
      }
    }
    return false;
  }

  private static void EmitBitFieldProperty_(
      ISourceWriter sw,
      BitFieldContainerModel container,
      BitFieldMemberModel member,
      string calcType,
      string litSuffix) {
    var shift = member.LsbShift;
    var count = member.Count;
    var isFullWidth = count == 64 || (calcType == "uint" && count == 32);
    var maskVal = count == 64 ? ulong.MaxValue : ((1UL << count) - 1);
    var maskHex = $"0x{maskVal:X}{litSuffix}";
    var shiftedMaskVal = maskVal << shift;
    var shiftedMaskHex = $"0x{shiftedMaskVal:X}{litSuffix}";
    var propName = member.Name.EscapeKeyword();
    var hexDigits = container.BackingByteSize * 2;

    sw.WriteLine(
        $"/// <remarks>{FormatPropertyBitSpec_(shift, count, hexDigits, shiftedMaskVal)}</remarks>");
    sw.EnterBlock($"{member.AccessibilityText} partial {member.PropertyTypeQualifiedName} {propName}");

    if (member.HasGetter) {
      var needsSmallBackingCast = container.BackingBitWidth <= 16 && shift > 0;
      var extractedExpr = EmitExtractExpr_(
          member,
          shift,
          count,
          maskHex,
          calcType,
          needsSmallBackingCast);
      sw.WriteLine($"{member.GetModifierPrefix}get => {extractedExpr};");
    }

    if (member.HasSetter) {
      string setExpr;
      if (member.Kind == BitFieldMemberKind.BOOL) {
        setExpr =
            $"this.RawValue = value ? ({container.BackingCSharpTypeName}) (this.RawValue | {shiftedMaskHex}) : unchecked(({container.BackingCSharpTypeName}) (this.RawValue & ~{shiftedMaskHex}))";
      } else {
        var valExpr = member.Kind switch {
            BitFieldMemberKind.ENUM =>
                $"(({calcType}) ({member.UnderlyingTypeName}) value)",
            BitFieldMemberKind.UNORM =>
                FormatEncodeUNormExpr_(member, count, calcType),
            BitFieldMemberKind.SNORM =>
                FormatEncodeSNormExpr_(member, count, calcType),
            BitFieldMemberKind.FIXED_POINT =>
                FormatEncodeFixedPointExpr_(member, calcType),
            _ => $"(({calcType}) value)",
        };
        var maskedValExpr = isFullWidth
            ? valExpr
            : $"({valExpr} & {maskHex})";
        var placedExpr = shift == 0
            ? maskedValExpr
            : $"({maskedValExpr} << {shift})";

        if (isFullWidth && shift == 0) {
          setExpr = $"this.RawValue = unchecked(({container.BackingCSharpTypeName}) {maskedValExpr})";
        } else {
          setExpr =
              $"this.RawValue = unchecked(({container.BackingCSharpTypeName}) ((this.RawValue & ~{shiftedMaskHex}) | {placedExpr}))";
        }
      }

      var setterKeyword = member.IsInitOnly ? "init" : "set";
      sw.WriteLine($"{member.SetModifierPrefix}{setterKeyword} => {setExpr};");
    }

    sw.ExitBlock();
  }

  private static string EmitExtractExpr_(
      BitFieldMemberModel member,
      byte shift,
      byte count,
      string maskHex,
      string calcType,
      bool needsSmallBackingCast) {
    var shiftedExpr = shift == 0
        ? "this.RawValue"
        : $"(this.RawValue >> {shift})";

    if (member.Kind == BitFieldMemberKind.BOOL) {
      return $"(({shiftedExpr} & 1{ (calcType == "ulong" ? "UL" : "u") }) != 0)";
    }

    var isFullCalcMask = (calcType == "ulong" && count == 64) ||
                         (calcType == "uint" && count == 32);
    var maskedExpr = isFullCalcMask
        ? $"(({calcType}) {shiftedExpr})"
        : $"({shiftedExpr} & {maskHex})";

    string numericExpr;
    if (member.ShouldSignExtend && count < member.UnderlyingBitWidth) {
      if (member.UnderlyingBitWidth <= 32 && count <= 32) {
        var extShift = 32 - count;
        numericExpr = $"(((int) {maskedExpr} << {extShift}) >> {extShift})";
      } else {
        var extShift = 64 - count;
        numericExpr = $"(((long) {maskedExpr} << {extShift}) >> {extShift})";
      }

      if (member.Kind == BitFieldMemberKind.SIGNED) {
        return member.UnderlyingBitWidth < 32 || (member.UnderlyingBitWidth == 32 && member.UnderlyingTypeName != "int")
            ? $"unchecked(({member.PropertyTypeQualifiedName}) {numericExpr})"
            : member.UnderlyingBitWidth == 64 && count <= 32
                ? $"(long) {numericExpr}"
                : numericExpr;
      }

      // signed enum
      return $"unchecked(({member.PropertyTypeQualifiedName}) ({member.UnderlyingTypeName}) {numericExpr})";
    }

    if (member.Kind == BitFieldMemberKind.ENUM) {
      return $"unchecked(({member.PropertyTypeQualifiedName}) {maskedExpr})";
    }

    if (member.Kind == BitFieldMemberKind.UNORM) {
      return FormatDecodeUNormExpr_(member, count, maskedExpr, needsSmallBackingCast);
    }

    if (member.Kind == BitFieldMemberKind.SNORM) {
      return FormatDecodeSNormExpr_(member, count, maskedExpr, needsSmallBackingCast);
    }

    if (member.Kind == BitFieldMemberKind.FIXED_POINT) {
      return FormatDecodeFixedPointExpr_(member, maskedExpr, needsSmallBackingCast);
    }

    return $"unchecked(({member.PropertyTypeQualifiedName}) {maskedExpr})";
  }

  private static string FormatDecodeUNormExpr_(
      BitFieldMemberModel member,
      byte count,
      string maskedExpr,
      bool needsSmallBackingCast) {
    // byte/ushort >> shift promotes to int, and int & uint promotes to long, which fails BitLogic overloads.
    var smallCast = needsSmallBackingCast ? "(uint) " : "";
    return member.PropertyTypeQualifiedName switch {
        "double" => $"BitLogic.ConvertUNormToDouble((ulong) {maskedExpr}, {count})",
        "System.Half" => $"(System.Half) BitLogic.ConvertUNormToSingle({smallCast}{maskedExpr}, {count})",
        _ => $"BitLogic.ConvertUNormToSingle({smallCast}{maskedExpr}, {count})",
    };
  }

  private static string FormatEncodeUNormExpr_(
      BitFieldMemberModel member,
      byte count,
      string calcType) {
    if (member.PropertyTypeQualifiedName == "double" || calcType == "ulong") {
      var valArg = member.PropertyTypeQualifiedName == "System.Half"
          ? "(double) value"
          : "value";
      return $"(({calcType}) BitLogic.ConvertDoubleToUNorm64({valArg}, {count}))";
    }

    var floatArg = member.PropertyTypeQualifiedName == "System.Half"
        ? "(float) value"
        : "value";
    return $"BitLogic.ConvertSingleToUNorm({floatArg}, {count})";
  }

  private static string FormatDecodeSNormExpr_(
      BitFieldMemberModel member,
      byte count,
      string maskedExpr,
      bool needsSmallBackingCast) {
    var smallCast = needsSmallBackingCast ? "(uint) " : "";
    return member.PropertyTypeQualifiedName switch {
        "double" => $"BitLogic.ConvertSNormToDouble((ulong) {maskedExpr}, {count})",
        "System.Half" => $"(System.Half) BitLogic.ConvertSNormToSingle({smallCast}{maskedExpr}, {count})",
        _ => $"BitLogic.ConvertSNormToSingle({smallCast}{maskedExpr}, {count})",
    };
  }

  private static string FormatDecodeSNormExpr_(
      BitFieldMemberModel member,
      byte count,
      string maskedExpr)
    => FormatDecodeSNormExpr_(member, count, maskedExpr, false);

  private static string FormatEncodeSNormExpr_(
      BitFieldMemberModel member,
      byte count,
      string calcType) {
    if (member.PropertyTypeQualifiedName == "double" || calcType == "ulong") {
      var valArg = member.PropertyTypeQualifiedName == "System.Half"
          ? "(double) value"
          : "value";
      return $"(({calcType}) BitLogic.ConvertDoubleToSNorm64({valArg}, {count}))";
    }

    var floatArg = member.PropertyTypeQualifiedName == "System.Half"
        ? "(float) value"
        : "value";
    return $"BitLogic.ConvertSingleToSNorm({floatArg}, {count})";
  }

  private static string FormatDecodeFixedPointExpr_(
      BitFieldMemberModel member,
      string maskedExpr,
      bool needsSmallBackingCast) {
    var fp = member.FixedPoint!.Value;
    var smallCast = needsSmallBackingCast ? "(uint) " : "";
    return member.PropertyTypeQualifiedName switch {
        "double" => $"BitLogic.ConvertFixedPointToDouble({smallCast}{maskedExpr}, {fp.SignBits}, {fp.IntegerBits}, {fp.FractionBits})",
        "System.Half" => $"(System.Half) BitLogic.ConvertFixedPointToSingle({smallCast}{maskedExpr}, {fp.SignBits}, {fp.IntegerBits}, {fp.FractionBits})",
        _ => $"BitLogic.ConvertFixedPointToSingle({smallCast}{maskedExpr}, {fp.SignBits}, {fp.IntegerBits}, {fp.FractionBits})",
    };
  }

  private static string FormatEncodeFixedPointExpr_(
      BitFieldMemberModel member,
      string calcType) {
    var fp = member.FixedPoint!.Value;
    if (member.PropertyTypeQualifiedName == "double" || calcType == "ulong") {
      var valArg = member.PropertyTypeQualifiedName == "System.Half"
          ? "(double) value"
          : "value";
      return $"(({calcType}) BitLogic.ConvertDoubleToFixedPoint64({valArg}, {fp.SignBits}, {fp.IntegerBits}, {fp.FractionBits}))";
    }

    var floatArg = member.PropertyTypeQualifiedName == "System.Half"
        ? "(float) value"
        : "value";
    return $"BitLogic.ConvertSingleToFixedPoint({floatArg}, {fp.SignBits}, {fp.IntegerBits}, {fp.FractionBits})";
  }

  private static void WriteStructRemarks_(
      ISourceWriter sw,
      BitFieldContainerModel container,
      int hexDigits) {
    sw.WriteLine("/// <remarks>");

    var backingLabel = SchemaRemarksFormatting.FormatIntegerType(container.BackingType);
    var endianSuffix = container.Endianness is { } endianness
        ? $", {endianness}"
        : "";
    sw.WriteLine(
        $"///   Backing: {backingLabel} (0x{container.BackingByteSize:X} / {SchemaRemarksFormatting.FormatBytesWord(container.BackingByteSize)}, {container.BitOrder}{endianSuffix})<br/>");
    sw.WriteLine("///<br/>");

    if (container.LayoutEntries.Count == 0) {
      sw.WriteLine("///   Bits: (none)<br/>");
    } else {
      sw.WriteLine("///   Bits:<br/>");
      foreach (var entry in container.LayoutEntries) {
        var rangeText = FormatBitRange_(entry.LsbShift, entry.Count);
        var bitCountWord = entry.Count == 1 ? "1 bit" : $"{entry.Count} bits";
        string line;
        if (entry.IsPadding) {
          line = $"{rangeText}: {entry.Name} ({bitCountWord})";
        } else {
          var widthMask = entry.Count >= 64 ? ulong.MaxValue : ((1UL << entry.Count) - 1);
          var shiftedMask = entry.LsbShift >= 64 ? 0UL : widthMask << entry.LsbShift;
          var maskHex = $"0x{shiftedMask.ToString($"X{hexDigits}")}";
          var shortType = SchemaRemarksFormatting.FormatShortTypeName(
              entry.PropertyTypeQualifiedName ?? "");
          line = $"{rangeText}: {entry.Name} ({bitCountWord}, {shortType}, mask {maskHex})";
        }
        sw.WriteLine($"///     - {SchemaRemarksFormatting.Escape(line)}<br/>");
      }
    }

    sw.WriteLine("/// </remarks>");
  }

  private static string FormatBitRange_(byte lsbShift, byte count)
    => count == 1
        ? $"bit {lsbShift}"
        : $"bits {lsbShift}..{lsbShift + count - 1}";

  private static string FormatPropertyBitSpec_(
      byte lsbShift,
      byte count,
      int hexDigits,
      ulong shiftedMask) {
    var rangeText = FormatBitRange_(lsbShift, count);
    var maskHex = $"0x{shiftedMask.ToString($"X{hexDigits}")}";
    if (count == 1) {
      return $"{rangeText} (mask {maskHex})";
    }

    return $"{rangeText} ({count} bits, mask {maskHex})";
  }
}

