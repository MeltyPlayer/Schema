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
    : BMappedNamedTypesWithAttributeGenerator<BitFieldAttribute, BitFieldContainerModel> {
  protected override string[] AdditionalAttributeMetadataNames
    => ["schema.binary.attributes.BitFieldAttribute`1"];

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
    var sb = new StringBuilder();
    using var sw = new SourceWriter(new StringWriter(sb));

    sw.WriteLine("using System;");
    sw.WriteLine("using schema.binary;");
    sw.WriteLine("");

    var is64 = container.BackingBitWidth > 32;
    var calcType = is64 ? "ulong" : "uint";
    var litSuffix = is64 ? "UL" : "u";
    var methodLabel = SchemaGeneratorUtil.GetIntLabel(container.BackingType);

    sw.WriteNamespaceAndParentTypeBlocks(
        container.Type,
        () => {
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
            if (container.Endianness is { } readEndianness) {
              sw.WriteLine(
                  $"{BinarySchemaReaderGenerator.READER}.PushContainerEndianness({SchemaGeneratorUtil.GetEndiannessName(readEndianness)});");
              sw.EnterBlock("try");
            }
            sw.WriteLine(
                $"this.RawValue = {BinarySchemaReaderGenerator.READER}.Read{methodLabel}();");
            if (container.Endianness != null) {
              sw.ExitBlock();
              sw.EnterBlock("finally");
              sw.WriteLine($"{BinarySchemaReaderGenerator.READER}.PopEndianness();");
              sw.ExitBlock();
            }
            sw.ExitBlock();
          }

          if (container.NeedsWrite) {
            sw.WriteLine("");
            sw.EnterBlock($"public void Write(IBinaryWriter {BinarySchemaWriterGenerator.WRITER})");
            if (container.Endianness is { } writeEndianness) {
              sw.WriteLine(
                  $"{BinarySchemaWriterGenerator.WRITER}.PushContainerEndianness({SchemaGeneratorUtil.GetEndiannessName(writeEndianness)});");
              sw.EnterBlock("try");
            }
            sw.WriteLine(
                $"{BinarySchemaWriterGenerator.WRITER}.Write{methodLabel}(this.RawValue);");
            if (container.Endianness != null) {
              sw.ExitBlock();
              sw.EnterBlock("finally");
              sw.WriteLine($"{BinarySchemaWriterGenerator.WRITER}.PopEndianness();");
              sw.ExitBlock();
            }
            sw.ExitBlock();
          }

          sw.ExitBlock();
        });

    return sb.ToString();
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

    sw.EnterBlock($"{member.AccessibilityText} partial {member.PropertyTypeQualifiedName} {propName}");

    if (member.HasGetter) {
      var extractedExpr = EmitExtractExpr_(
          member,
          shift,
          count,
          maskHex,
          calcType);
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
            : $"(({calcType}) value)";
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
      string calcType) {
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

    return $"unchecked(({member.PropertyTypeQualifiedName}) {maskedExpr})";
  }
}

