using System;

using schema.util.symbols;
using schema.util.text;

namespace schema.binary.codegen.emitters;

internal static class TupleCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;

  public static void EmitReadMember(
      ISourceWriter sw,
      ITupleMemberType tupleType,
      ISchemaValueMember member,
      string targetPrefix = "this.") {
    var targetExpr = CodegenFormatting.FormatMemberAccess(member.Name, targetPrefix);
    var counter = 0;
    sw.EnterBlock();
    var tupleExpr = EmitReadTupleExpression(
        sw,
        tupleType,
        CodegenFormatting.GetSelfAccessorFromTargetPrefix(targetPrefix),
        ref counter);

    if (!tupleType.IsReadOnly) {
      sw.WriteLine($"{targetExpr} = {tupleExpr};");
    } else {
      var expectedExpr = tupleType.IsNullable
          ? $"({tupleType.NonNullableQualifiedName}?) {tupleExpr}"
          : tupleExpr;
      sw.WriteLine($"Asserts.Equal({targetExpr}, {expectedExpr});");
    }
    sw.ExitBlock();
  }

  public static string EmitReadTupleExpression(
      ISourceWriter sw,
      ITupleMemberType tupleType,
      string selfAccessor,
      ref int localCounter,
      string localPrefix = "_t") {
    var elementExprs = new string[tupleType.Elements.Count];
    var targetPrefix = CodegenFormatting.GetTargetPrefix(selfAccessor);

    for (var i = 0; i < tupleType.Elements.Count; ++i) {
      var elem = tupleType.Elements[i];
      if (elem.MemberType is ITupleMemberType nestedTuple) {
        elementExprs[i] = EmitReadTupleExpression(
            sw,
            nestedTuple,
            selfAccessor,
            ref localCounter,
            localPrefix);
        continue;
      }

      var localName = $"{localPrefix}{localCounter++}";
      ElementCodegen.EmitReadElementToLocal(
          sw,
          elem.MemberType,
          elem.NonNullableQualifiedName,
          localName,
          indexExpr: null,
          targetPrefix: targetPrefix);
      elementExprs[i] = localName;
    }

    return $"({string.Join(", ", elementExprs)})";
  }

  public static void EmitReadAssignedTuple(
      ISourceWriter sw,
      ITupleMemberType tupleType,
      string assignPrefix,
      string assignSuffix,
      string selfAccessor = "this") {
    var counter = 0;
    var tupleExpr = EmitReadTupleExpression(sw, tupleType, selfAccessor, ref counter);
    sw.WriteLine($"{assignPrefix}{tupleExpr}{assignSuffix}");
  }

  public static void EmitWriteMember(
      ISourceWriter sw,
      ITupleMemberType tupleType,
      ISchemaValueMember member,
      string writerName,
      string selfAccessor = "this") {
    var accessText = $"{selfAccessor}.{member.Name.EscapeKeyword()}";
    if (tupleType.IsNullable) {
      accessText += ".Value";
    }

    EmitWriteTupleValue(
        sw,
        tupleType,
        writerName,
        accessText,
        selfAccessor);
  }

  public static void EmitWriteTupleValue(
      ISourceWriter sw,
      ITupleMemberType tupleType,
      string writerName,
      string valueExpr,
      string selfAccessor = "this",
      int depth = 0) {
    var localName = depth == 0 ? "_tv" : $"_tv{depth}";
    if (depth == 0) {
      sw.EnterBlock();
    }
    sw.WriteLine($"var {localName} = {valueExpr};");

    foreach (var elem in tupleType.Elements) {
      var elemAccess = $"{localName}.{elem.Name.EscapeKeyword()}";
      if (elem.MemberType is ITupleMemberType nestedTuple) {
        EmitWriteTupleValue(
            sw,
            nestedTuple,
            writerName,
            elemAccess,
            selfAccessor,
            depth + 1);
      } else {
        ElementCodegen.EmitWriteElementValue(
            sw,
            elem.MemberType,
            writerName,
            elemAccess,
            selfAccessor: selfAccessor);
      }
    }
    if (depth == 0) {
      sw.ExitBlock();
    }
  }
}
