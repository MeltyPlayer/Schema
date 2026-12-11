using System;

using schema.util.symbols;
using schema.util.text;


namespace schema.binary.text.emitters;

internal static class ElementCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;

  public static void EmitReadAssignedElement(
      ISourceWriter sw,
      IMemberType? elementType,
      string elemNonNullableQualifiedName,
      string assignPrefix,
      string assignSuffix,
      string? indexExpr = null) {
    switch (elementType) {
      case IPrimitiveMemberType primitiveElementType: {
        sw.WriteLine(
            $"{assignPrefix}{PrimitiveCodegen.GetReadOneViaMethodText(primitiveElementType)}{assignSuffix}");
        break;
      }
      case IKnownStructMemberType knownStructElementType: {
        sw.WriteLine(
            $"{assignPrefix}{PrimitiveCodegen.GetReadOneViaMethodText(knownStructElementType)}{assignSuffix}");
        break;
      }
      case IStringType stringElementType: {
        var readExpr = StringCodegen.EmitReadElementExpr(
            sw,
            stringElementType,
            includeOtherMemberLength: true);
        sw.WriteLine($"{assignPrefix}{readExpr}{assignSuffix}");
        break;
      }
      case IContainerMemberType containerElementType: {
        EmitReadNewContainer(
            sw,
            containerElementType,
            elemNonNullableQualifiedName,
            "e",
            indexExpr);
        sw.WriteLine($"{assignPrefix}e{assignSuffix}");
        break;
      }
      default: {
        throw new NotImplementedException();
      }
    }
  }

  public static void EmitReadElementToLocal(
      ISourceWriter sw,
      IMemberType? elementType,
      string elemNonNullableQualifiedName,
      string varName,
      string? indexExpr = null) {
    switch (elementType) {
      case IPrimitiveMemberType primitiveElementType: {
        sw.WriteLine(
            $"var {varName} = {PrimitiveCodegen.GetReadOneViaMethodText(primitiveElementType)};");
        break;
      }
      case IKnownStructMemberType knownStructElementType: {
        sw.WriteLine(
            $"var {varName} = {PrimitiveCodegen.GetReadOneViaMethodText(knownStructElementType)};");
        break;
      }
      case IStringType stringElementType: {
        var readExpr = StringCodegen.EmitReadElementExpr(
            sw,
            stringElementType,
            includeOtherMemberLength: true);
        sw.WriteLine($"var {varName} = {readExpr};");
        break;
      }
      case IContainerMemberType containerElementType: {
        EmitReadNewContainer(
            sw,
            containerElementType,
            elemNonNullableQualifiedName,
            varName,
            indexExpr);
        break;
      }
      default: {
        throw new NotImplementedException();
      }
    }
  }

  public static void EmitReadPointerElement(
      ISourceWriter sw,
      IMemberType? elementType,
      string elemNonNullableQualifiedName,
      string targetAccessor,
      bool isShared) {
    switch (elementType) {
      case IPrimitiveMemberType primitiveElementType: {
        sw.WriteLine(
            $"{targetAccessor}[i] = {PrimitiveCodegen.GetReadOneViaMethodText(primitiveElementType)};");
        break;
      }
      case IKnownStructMemberType knownStructElementType: {
        var knownStructName = SchemaGeneratorUtil.GetKnownStructName(
            knownStructElementType.KnownStruct);
        sw.WriteLine(
            $"{targetAccessor}[i] = {READER_}.Read{knownStructName}();");
        break;
      }
      case IStringType stringElementType: {
        var readExpr = StringCodegen.EmitReadElementExpr(
            sw,
            stringElementType,
            includeOtherMemberLength: true);

        if (isShared) {
          sw.WriteLine($"var _absPos = {READER_}.GetAbsolutePosition();");
          sw.EnterBlock(
              $"if ({READER_}.TryGetShared<string>(_absPos, out var _shared))");
          sw.WriteLine($"{targetAccessor}[i] = _shared;");
          sw.ExitBlock();
          sw.EnterBlock("else");
          sw.WriteLine($"var _str = {readExpr};");
          sw.WriteLine($"{READER_}.SetShared(_absPos, _str);");
          sw.WriteLine($"{targetAccessor}[i] = _str;");
          sw.ExitBlock();
        } else {
          sw.WriteLine($"{targetAccessor}[i] = {readExpr};");
        }
        break;
      }
      case IContainerMemberType containerElementType: {
        if (isShared) {
          sw.WriteLine($"var _absPos = {READER_}.GetAbsolutePosition();");
          sw.EnterBlock(
              $"if ({READER_}.TryGetShared<{elemNonNullableQualifiedName}>(_absPos, out var _shared))");
          sw.WriteLine($"{targetAccessor}[i] = _shared;");
          sw.ExitBlock();
          sw.EnterBlock("else");
          sw.WriteLine($"var e = new {elemNonNullableQualifiedName}();");
          sw.WriteLine($"{READER_}.SetShared(_absPos, e);");
          EmitReadExistingContainer(
              sw,
              containerElementType,
              "e",
              containerElementType.IsIndexed ? "i" : null);
          sw.WriteLine($"{targetAccessor}[i] = e;");
          sw.ExitBlock();
        } else {
          EmitReadNewContainer(
              sw,
              containerElementType,
              elemNonNullableQualifiedName,
              "e",
              containerElementType.IsIndexed ? "i" : null);
          sw.WriteLine($"{targetAccessor}[i] = e;");
        }
        break;
      }
      default: {
        throw new NotImplementedException();
      }
    }
  }

  public static void EmitReadNewContainer(
      ISourceWriter sw,
      IContainerMemberType containerElementType,
      string elemNonNullableQualifiedName,
      string varName,
      string? indexExpr) {
    sw.WriteLine($"var {varName} = new {elemNonNullableQualifiedName}();");
    EmitReadExistingContainer(sw, containerElementType, varName, indexExpr);
  }

  public static void EmitReadExistingContainer(
      ISourceWriter sw,
      IContainerMemberType containerElementType,
      string varName,
      string? indexExpr) {
    if (containerElementType.IsChild) {
      sw.WriteLine($"{varName}.Parent = this;");
    }
    if (containerElementType.IsIndexed && indexExpr != null) {
      sw.WriteLine($"{varName}.Index = {indexExpr};");
    }
    sw.WriteLine($"{varName}.Read({READER_});");
  }

  public static void EmitWriteElementValue(
      ISourceWriter sw,
      IMemberType? elementType,
      string writerName,
      string valueExpr,
      string? indexExpr = null,
      bool stringDefaultUnspecifiedAsRaw = false) {
    switch (elementType) {
      case IPrimitiveMemberType primitiveElementType: {
        sw.WriteLine(
            $"{PrimitiveCodegen.GetWritePrimitiveText(primitiveElementType, valueExpr, writerName)};");
        break;
      }
      case IKnownStructMemberType knownStructElementType: {
        var knownStructName = SchemaGeneratorUtil.GetKnownStructName(
            knownStructElementType.KnownStruct);
        sw.WriteLine($"{writerName}.Write{knownStructName}({valueExpr});");
        break;
      }
      case IStringType stringElementType: {
        StringCodegen.EmitWriteStringValue(
            sw,
            stringElementType,
            valueExpr,
            writerName,
            defaultUnspecifiedAsRaw: stringDefaultUnspecifiedAsRaw);
        break;
      }
      case IContainerMemberType containerElementType: {
        if (containerElementType.IsChild) {
          sw.WriteLine($"{valueExpr}.Parent = this;");
        }
        if (containerElementType.IsIndexed && indexExpr != null) {
          sw.WriteLine($"{valueExpr}.Index = {indexExpr};");
        }
        sw.WriteLine($"{valueExpr}.Write({writerName});");
        break;
      }
      default: {
        throw new NotImplementedException();
      }
    }
  }
}
