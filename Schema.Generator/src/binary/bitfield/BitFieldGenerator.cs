using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.binary.attributes;
using schema.binary.codegen;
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
    var methodLabel = container.BackingType.GetIntLabel();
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
              $"public const int {BinarySchemaConstants.SCHEMA_SIZE_NAME} = 0x{container.BackingByteSize:X};");
          sw.WriteLine("");
          sw.WriteLine($"public {container.BackingCSharpTypeName} RawValue {{ get; set; }}");

          foreach (var member in container.Members) {
            sw.WriteLine("");
            EmitBitFieldProperty_(sw, container, member, calcType, litSuffix);
          }

          if (container.NeedsRead) {
            sw.WriteLine("");
            sw.EnterBlock("public void Read(IBinaryReader br)");
            if (container.Endianness is { } readEndianness &&
                container.BackingByteSize > 1) {
              var targetEndian = readEndianness.GetEndiannessName();
              sw.WriteLine(
                  $"var _raw = br.Read{methodLabel}();");
              sw.EnterBlock(
                  $"if (br.Endianness != {targetEndian})");
              EmitReverseRaw_(sw, container.BackingType);
              sw.ExitBlock();
              sw.WriteLine("this.RawValue = _raw;");
            } else {
              sw.WriteLine(
                  $"this.RawValue = br.Read{methodLabel}();");
            }
            sw.ExitBlock();
          }

          if (container.NeedsWrite) {
            sw.WriteLine("");
            sw.EnterBlock("public void Write(IBinaryWriter bw)");
            if (container.Endianness is { } writeEndianness &&
                container.BackingByteSize > 1) {
              var targetEndian = writeEndianness.GetEndiannessName();
              sw.WriteLine("var _raw = this.RawValue;");
              sw.EnterBlock(
                  $"if (bw.Endianness != {targetEndian})");
              EmitReverseRaw_(sw, container.BackingType);
              sw.ExitBlock();
              sw.WriteLine(
                  $"bw.Write{methodLabel}(_raw);");
            } else {
              sw.WriteLine(
                  $"bw.Write{methodLabel}(this.RawValue);");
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
              SharedCodegenHelpers.EmitReadNewSpanFastPathCheck(
                  sw,
                  BinarySchemaReaderGenerator.READER,
                  wrapNet8Guard: false);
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
        var valExpr = member.Kind == BitFieldMemberKind.ENUM
            ? $"(({calcType}) ({member.UnderlyingTypeName}) value)"
            : FormatEncodeExpr_(member, count, calcType);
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
      return FormatDecodeBitLogicExpr_(member, "UNorm", $"{count}", maskedExpr, needsSmallBackingCast);
    }

    if (member.Kind == BitFieldMemberKind.SNORM) {
      return FormatDecodeBitLogicExpr_(member, "SNorm", $"{count}", maskedExpr, needsSmallBackingCast);
    }

    if (member.Kind == BitFieldMemberKind.FIXED_POINT) {
      var fp = member.FixedPoint!.Value;
      return FormatDecodeBitLogicExpr_(member, "FixedPoint", $"{fp.SignBits}, {fp.IntegerBits}, {fp.FractionBits}", maskedExpr, needsSmallBackingCast);
    }

    return $"unchecked(({member.PropertyTypeQualifiedName}) {maskedExpr})";
  }

  private static string FormatEncodeExpr_(
      BitFieldMemberModel member,
      byte count,
      string calcType) {
    if (member.Kind == BitFieldMemberKind.UNORM) {
      return FormatEncodeBitLogicExpr_(member, "UNorm", $"{count}", calcType);
    }

    if (member.Kind == BitFieldMemberKind.SNORM) {
      return FormatEncodeBitLogicExpr_(member, "SNorm", $"{count}", calcType);
    }

    if (member.Kind == BitFieldMemberKind.FIXED_POINT) {
      var fp = member.FixedPoint!.Value;
      return FormatEncodeBitLogicExpr_(member, "FixedPoint", $"{fp.SignBits}, {fp.IntegerBits}, {fp.FractionBits}", calcType);
    }

    return $"(({calcType}) value)";
  }

  private static string FormatDecodeBitLogicExpr_(
      BitFieldMemberModel member,
      string kindLabel,
      string argsSuffix,
      string maskedExpr,
      bool needsSmallBackingCast) {
    // byte/ushort >> shift promotes to int, and int & uint promotes to long, which fails BitLogic overloads.
    var smallCast = needsSmallBackingCast ? "(uint) " : "";
    var doubleCast = kindLabel == "FixedPoint" ? smallCast : "(ulong) ";
    return member.PropertyTypeQualifiedName switch {
        "double"      => $"BitLogic.Convert{kindLabel}ToDouble({doubleCast}{maskedExpr}, {argsSuffix})",
        "System.Half" => $"(System.Half) BitLogic.Convert{kindLabel}ToSingle({smallCast}{maskedExpr}, {argsSuffix})",
        _             => $"BitLogic.Convert{kindLabel}ToSingle({smallCast}{maskedExpr}, {argsSuffix})",
    };
  }

  private static string FormatEncodeBitLogicExpr_(
      BitFieldMemberModel member,
      string kindLabel,
      string argsSuffix,
      string calcType) {
    if (member.PropertyTypeQualifiedName == "double" || calcType == "ulong") {
      var valArg = member.PropertyTypeQualifiedName == "System.Half"
          ? "(double) value"
          : "value";
      return $"(({calcType}) BitLogic.ConvertDoubleTo{kindLabel}64({valArg}, {argsSuffix}))";
    }

    var floatArg = member.PropertyTypeQualifiedName == "System.Half"
        ? "(float) value"
        : "value";
    return $"BitLogic.ConvertSingleTo{kindLabel}({floatArg}, {argsSuffix})";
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

