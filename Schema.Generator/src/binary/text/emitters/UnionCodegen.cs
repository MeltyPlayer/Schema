using System.Linq;

using schema.util.symbols;
using schema.util.text;


namespace schema.binary.text.emitters;

internal static class UnionCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;

  public static void EmitReadMember(
      ISourceWriter sw,
      IUnionMemberType unionMemberType,
      ISchemaValueMember member) {
    var memberName = member.Name.EscapeKeyword();
    var tagAccessor =
        CodegenFormatting.FormatEscapedMemberPath(
            unionMemberType.AccessChainToTag.RawPath);

    sw.EnterBlock($"switch (this.{tagAccessor})");
    foreach (var unionCase in unionMemberType.Cases) {
      sw.EnterBlock($"case {unionCase.TagLiteral}:");
      if (unionCase.IsNullCase) {
        sw.WriteLine($"this.{memberName} = null;");
      } else {
        sw.WriteLine(
            $"var value = new {unionCase.NonNullableTargetQualifiedName}();");
        if (unionCase.IsTargetChild) {
          sw.WriteLine("value.Parent = this;");
        }
        sw.WriteLine($"value.Read({READER_});");
        sw.WriteLine($"this.{memberName} = value;");
      }
      sw.WriteLine("break;");
      sw.ExitBlock();
    }

    sw.EnterBlock("default:");
    sw.WriteLine(
        $"throw new InvalidOperationException(\"Unsupported union tag '\" + this.{tagAccessor} + \"' for member '{member.Name}'.\");");
    sw.ExitBlock();

    sw.ExitBlock();
  }

  public static void EmitWriteTagSyncs(
      ISourceWriter sw,
      IBinarySchemaContainer container) {
    foreach (var member in container.Members.OfType<ISchemaValueMember>()) {
      if (member.IsSkipped ||
          member.MemberType is not IUnionMemberType unionMemberType) {
        continue;
      }

      var memberName = member.Name.EscapeKeyword();
      var tagAccessor =
          $"this.{CodegenFormatting.FormatEscapedMemberPath(unionMemberType.AccessChainToTag.RawPath)}";
      var hasNullCase = unionMemberType.Cases.Any(c => c.IsNullCase);
      var needsNullGuard = member.MemberType.IsNullable && !hasNullCase;

      if (needsNullGuard) {
        sw.EnterBlock($"if (this.{memberName} != null)");
      }

      sw.EnterBlock($"{tagAccessor} = this.{memberName} switch");

      foreach (var group in unionMemberType.Cases
                                           .Where(c => !c.IsNullCase)
                                           .GroupBy(
                                               c => c.NonNullableTargetQualifiedName)
                                           .OrderBy(g => g.Min(c => c.WriteOrderIndex))) {
        var tags = group.Select(g => g.TagLiteral).ToArray();
        if (tags.Length == 1) {
          sw.WriteLine($"{group.Key} => {tags[0]},");
        } else {
          sw.WriteLine(
              $"{group.Key} when {tagAccessor} is {string.Join(" or ", tags)} => {tagAccessor},");
          sw.WriteLine($"{group.Key} => {tags[0]},");
        }
      }

      if (hasNullCase) {
        var nullTags = unionMemberType.Cases
                                      .Where(c => c.IsNullCase)
                                      .Select(c => c.TagLiteral)
                                      .ToArray();
        if (nullTags.Length == 1) {
          sw.WriteLine($"null => {nullTags[0]},");
        } else {
          sw.WriteLine(
              $"null when {tagAccessor} is {string.Join(" or ", nullTags)} => {tagAccessor},");
          sw.WriteLine($"null => {nullTags[0]},");
        }
      }

      sw.WriteLine(
          $"_ => throw new InvalidOperationException(\"Unsupported union value '\" + this.{memberName} + \"' for member '{member.Name}'.\"),");
      sw.ExitBlock(";");

      if (needsNullGuard) {
        sw.ExitBlock();
      }
    }
  }

  public static void EmitWriteMember(
      ISourceWriter sw,
      IUnionMemberType unionMemberType,
      ISchemaValueMember member,
      string writerName) {
    var memberName = member.Name.EscapeKeyword();
    var hasNullCase = unionMemberType.Cases.Any(c => c.IsNullCase);

    PrimitiveCodegen.EmitTrackedMember(
        sw,
        member,
        writerName,
        () => {
          sw.EnterBlock($"switch (this.{memberName})");
          foreach (var unionCase in unionMemberType.Cases
                                                 .Where(c => !c.IsNullCase)
                                                 .OrderBy(c => c.WriteOrderIndex)
                                                 .GroupBy(
                                                     c => c.NonNullableTargetQualifiedName)
                                                 .Select(g => g.First())) {
            sw.EnterBlock(
                $"case {unionCase.NonNullableTargetQualifiedName} value:");
            if (unionCase.IsTargetChild) {
              sw.WriteLine("value.Parent = this;");
            }
            sw.WriteLine($"value.Write({writerName});");
            sw.WriteLine("break;");
            sw.ExitBlock();
          }

          if (hasNullCase || unionMemberType.IsNullable) {
            sw.EnterBlock("case null:");
            sw.WriteLine("break;");
            sw.ExitBlock();
          }

          sw.ExitBlock();
        });
  }
}
