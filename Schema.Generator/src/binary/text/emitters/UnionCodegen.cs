using System.Collections.Generic;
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
    if (unionMemberType.DefaultCase is { } defaultCase) {
      if (defaultCase.IsNullCase) {
        sw.WriteLine($"this.{memberName} = null;");
      } else {
        sw.WriteLine(
            $"var value = new {defaultCase.NonNullableTargetQualifiedName}();");
        if (defaultCase.IsTargetChild) {
          sw.WriteLine("value.Parent = this;");
        }
        sw.WriteLine($"value.Read({READER_});");
        sw.WriteLine($"this.{memberName} = value;");
      }
      sw.WriteLine("break;");
    } else {
      sw.WriteLine(
          $"throw new InvalidOperationException(\"Unsupported union tag '\" + this.{tagAccessor} + \"' for member '{member.Name}'.\");");
    }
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
      var hasDefaultNullCase = unionMemberType.DefaultCase is { IsNullCase: true };
      var needsNullGuard = member.MemberType.IsNullable && !hasNullCase && !hasDefaultNullCase;

      if (needsNullGuard) {
        sw.EnterBlock($"if (this.{memberName} != null)");
      }

      sw.EnterBlock($"{tagAccessor} = this.{memberName} switch");

      var explicitCaseNames =
          new HashSet<string>(
              unionMemberType.Cases
                             .Where(c => !c.IsNullCase)
                             .Select(c => c.NonNullableTargetQualifiedName));
      var allExplicitTags =
          unionMemberType.Cases.Select(c => c.TagLiteral).Distinct().ToArray();

      var allTagSyncArms = unionMemberType
          .Cases
          .Where(c => !c.IsNullCase)
          .GroupBy(c => c.NonNullableTargetQualifiedName)
          .Select(g => (
              TargetTypeName: g.Key,
              MinWriteOrder: g.Min(c => c.WriteOrderIndex),
              IsDefault: false,
              Tags: g.Select(x => x.TagLiteral).ToArray()))
          .Concat(
              unionMemberType.DefaultCase is {
                  IsNullCase: false,
                  NonNullableTargetQualifiedName: var defTargetName,
                  WriteOrderIndex: var defWriteOrder
              } && !explicitCaseNames.Contains(defTargetName)
                  ? [(
                      TargetTypeName: defTargetName,
                      MinWriteOrder: defWriteOrder,
                      IsDefault: true,
                      Tags: System.Array.Empty<string>())]
                  : [])
          .OrderBy(a => a.MinWriteOrder);

      foreach (var arm in allTagSyncArms) {
        if (arm.IsDefault) {
          if (allExplicitTags.Length == 0) {
            sw.WriteLine($"{arm.TargetTypeName} => {tagAccessor},");
          } else {
            sw.WriteLine(
                $"{arm.TargetTypeName} when {tagAccessor} is not ({string.Join(" or ", allExplicitTags)}) => {tagAccessor},");
          }
        } else if (arm.Tags.Length == 1) {
          sw.WriteLine($"{arm.TargetTypeName} => {arm.Tags[0]},");
        } else {
          sw.WriteLine(
              $"{arm.TargetTypeName} when {tagAccessor} is {string.Join(" or ", arm.Tags)} => {tagAccessor},");
          sw.WriteLine($"{arm.TargetTypeName} => {arm.Tags[0]},");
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
      } else if (hasDefaultNullCase) {
        if (allExplicitTags.Length == 0) {
          sw.WriteLine($"null => {tagAccessor},");
        } else {
          sw.WriteLine(
              $"null when {tagAccessor} is not ({string.Join(" or ", allExplicitTags)}) => {tagAccessor},");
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
    var hasNullCase = unionMemberType.Cases.Any(c => c.IsNullCase) ||
                      unionMemberType.DefaultCase is { IsNullCase: true };

    PrimitiveCodegen.EmitTrackedMember(
        sw,
        member,
        writerName,
        () => {
          sw.EnterBlock($"switch (this.{memberName})");
          var allWriteCases =
              (unionMemberType.DefaultCase is { IsNullCase: false } defWriteCase
                  ? unionMemberType.Cases.Append(defWriteCase)
                  : unionMemberType.Cases)
              .Where(c => !c.IsNullCase)
              .OrderBy(c => c.WriteOrderIndex)
              .GroupBy(c => c.NonNullableTargetQualifiedName)
              .Select(g => g.First());
          foreach (var unionCase in allWriteCases) {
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
