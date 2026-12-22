using System.Collections.Generic;
using System.Linq;

using schema.binary.attributes;
using schema.util.symbols;
using schema.util.text;


namespace schema.binary.codegen.emitters;

internal static class UnionCodegen {
  private const string READER_ = BinarySchemaReaderGenerator.READER;

  public static void EmitReadMember(
      ISourceWriter sw,
      IUnionMemberType unionMemberType,
      ISchemaValueMember member,
      string targetPrefix = "this.") {
    var targetExpr = CodegenFormatting.FormatMemberAccess(member.Name, targetPrefix);
    var tagAccessor = CodegenFormatting.FormatMemberAccess(
        unionMemberType.AccessChainToTag.RawPath,
        targetPrefix);

    var selfAccessor = CodegenFormatting.GetSelfAccessorFromTargetPrefix(targetPrefix);
    sw.EnterBlock($"switch ({tagAccessor})");
    foreach (var unionCase in unionMemberType.Cases) {
      if (EmitUnionCaseLabels_(
              sw,
              unionCase,
              unionMemberType.TagKind,
              unionMemberType.TagIntegerType,
              tagAccessor,
              unionMemberType.IsTagNullable,
              usePackedAsciiTag: false,
              tagCharCount: 0)) {
        EmitReadCasePayload(sw, unionCase, targetExpr, selfAccessor, tagAccessor);
        sw.WriteLine("break;");
        sw.ExitBlock();
      }
    }

    sw.EnterBlock("default:");
    if (unionMemberType.DefaultCase is { } defaultCase) {
      EmitReadCasePayload(sw, defaultCase, targetExpr, selfAccessor, tagAccessor);
      sw.WriteLine("break;");
    } else {
      sw.WriteLine(
          $"throw new InvalidOperationException(\"Unsupported union tag '\" + {tagAccessor} + \"' for member '{member.Name}'.\");");
    }
    sw.ExitBlock();

    sw.ExitBlock();
  }

  private static bool EmitUnionCaseLabels_(
      ISourceWriter sw,
      UnionCaseModel unionCase,
      SwitchTagKind tagKind,
      IntegerType tagIntType,
      string tagExpr,
      bool isTagNullable,
      bool usePackedAsciiTag,
      uint tagCharCount) {
    if (unionCase.HasEmptyTagList) {
      return false;
    }

    if (unionCase.IsRange) {
      if (unionCase.IsRangeReversed || unionCase.HasUnsupportedRangeTagType) {
        return false;
      }

      if (tagKind == SwitchTagKind.ENUM &&
          tagIntType != IntegerType.Undefined &&
          unionCase.RangeStartUnderlyingLiteral != null &&
          unionCase.RangeEndUnderlyingLiteral != null) {
        var underlyingType = SchemaGeneratorUtil.GetTypeName(tagIntType.AsNumberType());
        var labelHeader = isTagNullable
            ? $"case not null when (({underlyingType}) ({tagExpr}!)) is >= {unionCase.RangeStartUnderlyingLiteral} and <= {unionCase.RangeEndUnderlyingLiteral}:"
            : $"case var _ when (({underlyingType}) ({tagExpr})) is >= {unionCase.RangeStartUnderlyingLiteral} and <= {unionCase.RangeEndUnderlyingLiteral}:";
        sw.EnterBlock(labelHeader);
      } else {
        var endLit = unionCase.RangeEndLiteral ?? unionCase.TagLiteral;
        sw.EnterBlock($"case >= {unionCase.TagLiteral} and <= {endLit}:");
      }
      return true;
    }

    var allLiterals = new List<string>(1 + unionCase.AdditionalTagLiterals.Count);
    if (usePackedAsciiTag &&
        TryPackAsciiTagLiteral_(unionCase.TagLiteral, tagCharCount, out var firstPacked)) {
      allLiterals.Add(FormatPackedTagLiteral_(firstPacked, tagCharCount));
    } else if (!usePackedAsciiTag) {
      allLiterals.Add(unionCase.TagLiteral);
    }

    foreach (var extraLit in unionCase.AdditionalTagLiterals) {
      if (usePackedAsciiTag &&
          TryPackAsciiTagLiteral_(extraLit, tagCharCount, out var extraPacked)) {
        allLiterals.Add(FormatPackedTagLiteral_(extraPacked, tagCharCount));
      } else if (!usePackedAsciiTag) {
        allLiterals.Add(extraLit);
      }
    }

    var distinctLiterals = allLiterals.Distinct().ToArray();
    if (distinctLiterals.Length == 0) {
      return false;
    }

    for (var i = 0; i < distinctLiterals.Length - 1; ++i) {
      sw.WriteLine($"case {distinctLiterals[i]}:");
    }
    sw.EnterBlock($"case {distinctLiterals[distinctLiterals.Length - 1]}:");
    return true;
  }

  public static void EmitReadCasePayload(
      ISourceWriter sw,
      UnionCaseModel unionCase,
      string assignTargetExpr,
      string selfAccessor = "this",
      string? tagValueExpr = null) {
    if (unionCase.IsNullCase) {
      sw.WriteLine($"{assignTargetExpr} = null;");
      return;
    }

    if (unionCase.InlineMemberType is { } inlineType) {
      ElementCodegen.EmitReadPointerElement(
          sw,
          inlineType,
          unionCase.NonNullableTargetQualifiedName,
          $"{assignTargetExpr} = ",
          ";",
          isShared: false,
          targetPrefix: CodegenFormatting.GetTargetPrefix(selfAccessor));
      return;
    }

    string? passSwitchTagExpr = null;
    if (unionCase.HasSwitchTag &&
        !unionCase.HasSwitchTagTypeMismatch &&
        tagValueExpr != null) {
      passSwitchTagExpr =
          unionCase.NeedsSwitchTagCast &&
          !string.IsNullOrEmpty(unionCase.SwitchTagQualifiedTypeName)
              ? $"({unionCase.SwitchTagQualifiedTypeName}) ({tagValueExpr})"
              : tagValueExpr;
    }

    if (!unionCase.ImplementsInstanceRead && unionCase.HasStaticReadNew) {
      if (passSwitchTagExpr != null) {
        sw.WriteLine(
            $"{assignTargetExpr} = {unionCase.NonNullableTargetQualifiedName}.ReadNew({READER_}, {passSwitchTagExpr});");
      } else {
        sw.WriteLine(
            $"{assignTargetExpr} = {unionCase.NonNullableTargetQualifiedName}.ReadNew({READER_});");
      }
      return;
    }

    var hasDiCtor = unionCase.DiConstructor is {
                        HasDiConstructor: true,
                        IsValid: true
                    };
    if (hasDiCtor &&
        !unionCase.IsTargetChild &&
        passSwitchTagExpr == null &&
        unionCase.HasStaticReadNew) {
      sw.WriteLine(
          $"{assignTargetExpr} = {unionCase.NonNullableTargetQualifiedName}.ReadNew({READER_});");
      return;
    }

    if (hasDiCtor) {
      sw.EnterBlock();
      ProvideCodegen.WriteDiConstructorLocals(
          sw,
          unionCase.DiConstructor!,
          READER_,
          "_unionDi_");
      sw.WriteLine(
          $"var value = {SharedCodegenHelpers.FormatDiConstructorCall(unionCase.NonNullableTargetQualifiedName, unionCase.DiConstructor!.Params, "_unionDi_")};");
      if (passSwitchTagExpr != null &&
          unionCase.IsSwitchTagWritableMember &&
          !string.IsNullOrEmpty(unionCase.SwitchTagMemberName)) {
        sw.WriteLine(
            $"value.{unionCase.SwitchTagMemberName!.EscapeKeyword()} = {passSwitchTagExpr};");
      }
      if (unionCase.IsTargetChild) {
        sw.WriteLine($"value.Parent = {selfAccessor};");
      }
      sw.WriteLine($"value.Read({READER_});");
      sw.WriteLine($"{assignTargetExpr} = value;");
      sw.ExitBlock();
      return;
    }

    sw.WriteLine(
        $"var value = new {unionCase.NonNullableTargetQualifiedName}();");
    if (passSwitchTagExpr != null &&
        unionCase.IsSwitchTagWritableMember &&
        !string.IsNullOrEmpty(unionCase.SwitchTagMemberName)) {
      sw.WriteLine(
          $"value.{unionCase.SwitchTagMemberName!.EscapeKeyword()} = {passSwitchTagExpr};");
    }
    if (unionCase.IsTargetChild) {
      sw.WriteLine($"value.Parent = {selfAccessor};");
    }
    sw.WriteLine($"value.Read({READER_});");
    sw.WriteLine($"{assignTargetExpr} = value;");
  }

  public static void EmitWriteCasePayload(
      ISourceWriter sw,
      UnionCaseModel unionCase,
      string valueExpr,
      string writerName,
      string selfAccessor = "this") {
    if (unionCase.InlineMemberType is { } inlineType) {
      ElementCodegen.EmitWriteElementValue(
          sw,
          inlineType,
          writerName,
          valueExpr,
          selfAccessor: selfAccessor,
          stringDefaultUnspecifiedAsRaw: false);
      return;
    }

    if (unionCase.IsTargetChild) {
      sw.WriteLine($"{valueExpr}.Parent = {selfAccessor};");
    }
    sw.WriteLine($"{valueExpr}.Write({writerName});");
  }

  public static string GetReadSwitchTagExpr(
      SwitchTagKind tagKind,
      IntegerType tagIntType,
      string tagQualifiedName,
      uint tagCharCount,
      bool reverseBytes = false) {
    if (tagKind == SwitchTagKind.STRING) {
      if (tagCharCount > 0) {
        return reverseBytes
            ? $"SchemaBinaryTagHelper.ReadReversedString({READER_}, {tagCharCount})"
            : $"{READER_}.ReadString({tagCharCount})";
      }
      return $"{READER_}.ReadNullTerminatedString()";
    }

    var label = SchemaGeneratorUtil.GetIntLabel(tagIntType);
    var readCall = $"{READER_}.Read{label}()";
    return tagKind == SwitchTagKind.ENUM
        ? $"({tagQualifiedName}) ({readCall})"
        : readCall;
  }

  public static void EmitWriteSwitchTag(
      ISourceWriter sw,
      SwitchTagKind tagKind,
      IntegerType tagIntType,
      uint tagCharCount,
      string tagExpr,
      string writerName,
      bool castIntExpr = false,
      bool reverseBytes = false) {
    if (tagKind == SwitchTagKind.STRING) {
      if (tagCharCount > 0) {
        if (reverseBytes) {
          sw.WriteLine(
              $"SchemaBinaryTagHelper.WriteReversedString({writerName}, {tagExpr}, {tagCharCount});");
        } else {
          sw.WriteLine(
              $"{writerName}.WriteStringWithExactCharCount({tagExpr}, {tagCharCount});");
        }
      } else {
        sw.WriteLine($"{writerName}.WriteNullTerminatedString({tagExpr});");
      }
      return;
    }

    var castTarget = SchemaGeneratorUtil.GetTypeName(tagIntType.AsNumberType());
    var argExpr = tagKind == SwitchTagKind.ENUM || castIntExpr
        ? $"({castTarget}) ({tagExpr})"
        : tagExpr;
    var label = SchemaGeneratorUtil.GetIntLabel(tagIntType);
    sw.WriteLine($"{writerName}.Write{label}({argExpr});");
  }

  public static void EmitWriteTagSync(
      ISourceWriter sw,
      ISchemaValueMember member,
      IUnionMemberType unionMemberType,
      string selfAccessor = "this") {
    var memberName = member.Name.EscapeKeyword();
    var tagAccessor =
        $"{selfAccessor}.{CodegenFormatting.FormatEscapedMemberPath(unionMemberType.AccessChainToTag.RawPath)}";
    var hasNullCase = unionMemberType.Cases.Any(c => c.IsNullCase);
    var hasDefaultNullCase = unionMemberType.DefaultCase is { IsNullCase: true };
    var needsNullGuard = member.MemberType.IsNullable && !hasNullCase && !hasDefaultNullCase;

    var hasEnumRange =
        unionMemberType.TagKind == SwitchTagKind.ENUM &&
        unionMemberType.TagIntegerType != IntegerType.Undefined &&
        unionMemberType.Cases.Any(c => c.IsRange);
    var underlyingTypeName = hasEnumRange
        ? SchemaGeneratorUtil.GetTypeName(unionMemberType.TagIntegerType.AsNumberType())
        : null;

    static IEnumerable<string> CollectCasePatternStrings(
        IEnumerable<UnionCaseModel> cases,
        string? enumUnderlyingType) {
      foreach (var c in cases) {
        if (c.HasEmptyTagList) {
          continue;
        }
        if (c.IsRange) {
          if (c.IsRangeReversed || c.HasUnsupportedRangeTagType) {
            continue;
          }
          if (enumUnderlyingType != null &&
              c.RangeStartUnderlyingLiteral != null &&
              c.RangeEndUnderlyingLiteral != null) {
            yield return $"(>= {c.RangeStartUnderlyingLiteral} and <= {c.RangeEndUnderlyingLiteral})";
          } else {
            yield return $"(>= {c.TagLiteral} and <= {c.RangeEndLiteral ?? c.TagLiteral})";
          }
          continue;
        }

        if (enumUnderlyingType != null) {
          yield return $"({enumUnderlyingType}) ({c.TagLiteral})";
          foreach (var extra in c.AdditionalTagLiterals) {
            yield return $"({enumUnderlyingType}) ({extra})";
          }
        } else {
          yield return c.TagLiteral;
          foreach (var extra in c.AdditionalTagLiterals) {
            yield return extra;
          }
        }
      }
    }

    string FormatTagMatchesExpr(IReadOnlyList<string> patterns) {
      var joined = patterns.Count == 1 ? patterns[0] : string.Join(" or ", patterns);
      if (underlyingTypeName != null) {
        return unionMemberType.IsTagNullable
            ? $"{tagAccessor} is {{ }} _t && (({underlyingTypeName}) _t) is ({joined})"
            : $"(({underlyingTypeName}) ({tagAccessor})) is ({joined})";
      }
      return $"{tagAccessor} is ({joined})";
    }

    string FormatTagNotMatchesExpr(IReadOnlyList<string> patterns) {
      var joined = string.Join(" or ", patterns);
      if (underlyingTypeName != null) {
        return unionMemberType.IsTagNullable
            ? $"({tagAccessor} is not {{ }} _t || (({underlyingTypeName}) _t) is not ({joined}))"
            : $"(({underlyingTypeName}) ({tagAccessor})) is not ({joined})";
      }
      return $"{tagAccessor} is not ({joined})";
    }

    if (needsNullGuard) {
      sw.EnterBlock($"if ({selfAccessor}.{memberName} != null)");
    }

    sw.EnterBlock($"{tagAccessor} = {selfAccessor}.{memberName} switch");

    var allExplicitPatterns =
        CollectCasePatternStrings(unionMemberType.Cases, underlyingTypeName)
            .Distinct()
            .ToArray();

    var allTagSyncArms =
        (unionMemberType.DefaultCase is {
            IsNullCase: false,
            NonNullableTargetQualifiedName: var defTargetName,
            WriteOrderIndex: var defWriteOrder
        }
            ? [(
                TargetTypeName: defTargetName,
                MinWriteOrder: defWriteOrder,
                IsDefault: true,
                Cases: System.Array.Empty<UnionCaseModel>())]
            : Enumerable.Empty<(string TargetTypeName, int MinWriteOrder, bool IsDefault, UnionCaseModel[] Cases)>())
        .Concat(
            unionMemberType
                .Cases
                .Where(c => !c.IsNullCase && !c.HasEmptyTagList)
                .GroupBy(c => c.NonNullableTargetQualifiedName)
                .Select(g => (
                    TargetTypeName: g.Key,
                    MinWriteOrder: g.Min(c => c.WriteOrderIndex),
                    IsDefault: false,
                    Cases: g.ToArray())))
        .OrderBy(a => a.IsDefault ? 0 : 1)
        .ThenBy(a => a.MinWriteOrder);

    foreach (var arm in allTagSyncArms) {
      if (arm.IsDefault) {
        if (allExplicitPatterns.Length == 0) {
          sw.WriteLine($"{arm.TargetTypeName} => {tagAccessor},");
        } else {
          sw.WriteLine(
              $"{arm.TargetTypeName} when {FormatTagNotMatchesExpr(allExplicitPatterns)} => {tagAccessor},");
        }
      } else {
        var isSinglePointCase =
            arm.Cases.Length == 1 &&
            !arm.Cases[0].IsRange &&
            arm.Cases[0].AdditionalTagLiterals.Count == 0;
        if (isSinglePointCase) {
          sw.WriteLine($"{arm.TargetTypeName} => {arm.Cases[0].TagLiteral},");
        } else {
          var armPatterns = CollectCasePatternStrings(arm.Cases, underlyingTypeName)
              .Distinct()
              .ToArray();
          if (armPatterns.Length > 0) {
            sw.WriteLine(
                $"{arm.TargetTypeName} when {FormatTagMatchesExpr(armPatterns)} => {tagAccessor},");
          }
          sw.WriteLine($"{arm.TargetTypeName} => {arm.Cases[0].TagLiteral},");
        }
      }
    }

    if (hasDefaultNullCase) {
      if (allExplicitPatterns.Length == 0) {
        sw.WriteLine($"null => {tagAccessor},");
      } else {
        sw.WriteLine(
            $"null when {FormatTagNotMatchesExpr(allExplicitPatterns)} => {tagAccessor},");
      }
    }

    if (hasNullCase) {
      var nullCaseList = unionMemberType.Cases.Where(c => c.IsNullCase).ToArray();
      var nullPatterns = CollectCasePatternStrings(nullCaseList, underlyingTypeName)
          .Distinct()
          .ToArray();
      if (nullCaseList.Length == 1 &&
          !nullCaseList[0].IsRange &&
          nullCaseList[0].AdditionalTagLiterals.Count == 0) {
        sw.WriteLine($"null => {nullCaseList[0].TagLiteral},");
      } else {
        if (nullPatterns.Length > 0) {
          sw.WriteLine(
              $"null when {FormatTagMatchesExpr(nullPatterns)} => {tagAccessor},");
        }
        sw.WriteLine($"null => {nullCaseList[0].TagLiteral},");
      }
    }

    sw.WriteLine(
        $"_ => throw new InvalidOperationException(\"Unsupported union value '\" + {selfAccessor}.{memberName} + \"' for member '{member.Name}'.\"),");
    sw.ExitBlock(";");

    if (needsNullGuard) {
      sw.ExitBlock();
    }
  }

  public static void EmitWriteMember(
      ISourceWriter sw,
      IUnionMemberType unionMemberType,
      ISchemaValueMember member,
      string writerName,
      string selfAccessor = "this") {
    var memberName = member.Name.EscapeKeyword();
    var hasNullCase = unionMemberType.Cases.Any(c => c.IsNullCase) ||
                      unionMemberType.DefaultCase is { IsNullCase: true };

    sw.EnterBlock($"switch ({selfAccessor}.{memberName})");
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
      EmitWriteCasePayload(sw, unionCase, "value", writerName, selfAccessor);
      sw.WriteLine("break;");
      sw.ExitBlock();
    }

    if (hasNullCase || unionMemberType.IsNullable) {
      sw.EnterBlock("case null:");
      sw.WriteLine("break;");
      sw.ExitBlock();
    }

    sw.ExitBlock();
  }

  private static bool TryParseSimpleStringLiteral_(
      string csharpLiteral,
      out string value) {
    value = string.Empty;
    if (csharpLiteral.Length < 2 ||
        csharpLiteral[0] != '"' ||
        csharpLiteral[csharpLiteral.Length - 1] != '"') {
      return false;
    }

    var sb = new System.Text.StringBuilder(csharpLiteral.Length - 2);
    for (var i = 1; i < csharpLiteral.Length - 1; ++i) {
      var ch = csharpLiteral[i];
      if (ch == '\\') {
        if (++i >= csharpLiteral.Length - 1) {
          return false;
        }
        switch (csharpLiteral[i]) {
          case '0': sb.Append('\0'); break;
          case 'n': sb.Append('\n'); break;
          case 'r': sb.Append('\r'); break;
          case 't': sb.Append('\t'); break;
          case '\\': sb.Append('\\'); break;
          case '"': sb.Append('"'); break;
          default: return false;
        }
      } else {
        sb.Append(ch);
      }
    }

    value = sb.ToString();
    return true;
  }

  private static bool TryPackAsciiTagLiteral_(
      string? csharpLiteral,
      uint tagCharCount,
      out ulong packed) {
    packed = 0;
    if (csharpLiteral == null ||
        tagCharCount == 0 ||
        tagCharCount > 8 ||
        !TryParseSimpleStringLiteral_(csharpLiteral, out var raw)) {
      return false;
    }

    // ReadString(tagCharCount) trims at first '\0'; disallow embedded NUL followed by chars
    var zeroIdx = raw.IndexOf('\0');
    var trimmedLen = zeroIdx >= 0 ? zeroIdx : raw.Length;
    if (raw.Length > (int) tagCharCount ||
        (zeroIdx >= 0 && zeroIdx != raw.Length - 1 && raw.Substring(zeroIdx).Any(c => c != '\0'))) {
      return false;
    }

    for (var i = 0; i < trimmedLen; ++i) {
      var c = raw[i];
      if (c is < '\x01' or > '\x7F') {
        return false;
      }
      packed |= (ulong) c << (i << 3);
    }

    return true;
  }

  private static string FormatPackedTagLiteral_(ulong packed, uint tagCharCount)
    => tagCharCount <= 4
        ? $"0x{(uint) packed:X8}u"
        : $"0x{packed:X16}UL";

  private static void EmitReadTagOrPackedKey_(
      ISourceWriter sw,
      SwitchTagKind tagKind,
      IntegerType tagIntegerType,
      string tagQualifiedName,
      uint tagCharCount,
      bool usePackedAsciiTag,
      string tagVar,
      string keyVar,
      bool reverseBytes = false) {
    if (usePackedAsciiTag) {
      var helperMethod = tagCharCount <= 4
          ? "ReadPackedAsciiTag32"
          : "ReadPackedAsciiTag64";
      var reverseArg = reverseBytes ? ", true" : "";
      sw.WriteLine(
          $"var {keyVar} = SchemaBinaryTagHelper.{helperMethod}({READER_}, {tagCharCount}{reverseArg});");
    } else {
      var readTagExpr = GetReadSwitchTagExpr(
          tagKind,
          tagIntegerType,
          tagQualifiedName,
          tagCharCount,
          reverseBytes);
      sw.WriteLine($"var {tagVar} = {readTagExpr};");
    }
  }

  private static void EmitEndTagCheckPrefix_(
      ISourceWriter sw,
      string endTagLit,
      uint tagCharCount,
      bool usePackedAsciiTag,
      string tagVar,
      string keyVar,
      IntegerType sizeType,
      bool endTagIncludesSize,
      int includedHeaderBytes,
      string? rewindPosExpr = null) {
    if (usePackedAsciiTag &&
        TryPackAsciiTagLiteral_(endTagLit, tagCharCount, out var endPacked)) {
      sw.EnterBlock(
          $"if ({keyVar} == {FormatPackedTagLiteral_(endPacked, tagCharCount)})");
    } else {
      sw.EnterBlock($"if ({tagVar} == {endTagLit})");
    }
    if (rewindPosExpr != null) {
      sw.WriteLine($"{READER_}.Position = {rewindPosExpr};");
    } else if (sizeType != IntegerType.Undefined && endTagIncludesSize) {
      var sizeLabel = SchemaGeneratorUtil.GetIntLabel(sizeType);
      sw.WriteLine($"var _endSize = {READER_}.Read{sizeLabel}();");
      var endPayloadExpr = includedHeaderBytes != 0
          ? $"(long) _endSize - ({includedHeaderBytes})"
          : "(long) _endSize";
      sw.WriteLine($"var _endScopedEnd = {READER_}.BeginScopedRead({endPayloadExpr});");
      sw.WriteLine($"{READER_}.EndScopedRead();");
      sw.WriteLine($"{READER_}.Position = _endScopedEnd;");
    }
    sw.WriteLine("break;");
    sw.ExitBlock();
  }

  private static void EmitBeginSizedPayloadTry_(
      ISourceWriter sw,
      IntegerType sizeType,
      int includedHeaderBytes) {
    var sizeLabel = SchemaGeneratorUtil.GetIntLabel(sizeType);
    sw.WriteLine($"var _chunkSize = {READER_}.Read{sizeLabel}();");
    var payloadExpr = includedHeaderBytes != 0
        ? $"(long) _chunkSize - ({includedHeaderBytes})"
        : "(long) _chunkSize";
    sw.WriteLine($"var _scopedEnd = {READER_}.BeginScopedRead({payloadExpr});");
    sw.EnterBlock("try");
  }

  private static void EmitUnpackAsciiTagIfNeeded_(
      ISourceWriter sw,
      bool usePackedAsciiTag,
      uint tagCharCount,
      string tagVar,
      string keyVar) {
    if (usePackedAsciiTag) {
      var unpackMethod = tagCharCount <= 4
          ? "UnpackAsciiTag32"
          : "UnpackAsciiTag64";
      sw.WriteLine(
          $"var {tagVar} = SchemaBinaryTagHelper.{unpackMethod}({keyVar});");
    }
  }

  public static void EmitSwitchOnElementsReadSequence(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member,
      SwitchOnElementsModel inlineTag,
      SequenceTarget target) {
    var elementQualified = sequenceMemberType.ElementQualifiedName;
    var hasFixedCount =
        !sequenceMemberType.IsByteLength &&
        inlineTag.EndTagLiteral == null &&
        sequenceMemberType.LengthSourceType is SequenceCountType.ConstLength
                                            or SequenceCountType.ImmediateValue
                                            or SequenceCountType.OtherMember;
    var breaksOnEof =
        sequenceMemberType.IsByteLength ||
        (!hasFixedCount &&
         sequenceMemberType.LengthSourceType == SequenceCountType.UntilEndOfStream);

    void EmitLoopBody(string assignPrefix, string assignSuffix) {
      if (sequenceMemberType.ElementAlignStart != null) {
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignStart,
            READER_,
            target.SelfAccessor);
        if (breaksOnEof) {
          sw.EnterBlock($"if ({READER_}.Eof)");
          sw.WriteLine("break;");
          sw.ExitBlock();
        }
      }

      var endTagLit = inlineTag.EndTagLiteral ?? sequenceMemberType.Until?.SentinelLiteral;
      var usePackedAsciiTag =
          inlineTag.TagKind == SwitchTagKind.STRING &&
          inlineTag.TagCharCount is > 0 and <= 8 &&
          (endTagLit == null || TryPackAsciiTagLiteral_(endTagLit, inlineTag.TagCharCount, out _)) &&
          inlineTag.Cases.All(c =>
              !c.HasEmptyTagList &&
              !c.IsRange &&
              TryPackAsciiTagLiteral_(c.TagLiteral, inlineTag.TagCharCount, out _) &&
              c.AdditionalTagLiterals.All(extra => TryPackAsciiTagLiteral_(extra, inlineTag.TagCharCount, out _)));

      if (inlineTag.PeekTag || (inlineTag.PeekEndTag && endTagLit != null)) {
        sw.WriteLine($"var _tagPos = {READER_}.Position;");
      }

      EmitReadTagOrPackedKey_(
          sw,
          inlineTag.TagKind,
          inlineTag.TagIntegerType,
          inlineTag.TagQualifiedName,
          inlineTag.TagCharCount,
          usePackedAsciiTag,
          "_tag",
          "_tagKey",
          inlineTag.ReverseBytes);

      if (endTagLit != null) {
        EmitEndTagCheckPrefix_(
            sw,
            endTagLit,
            inlineTag.TagCharCount,
            usePackedAsciiTag,
            "_tag",
            "_tagKey",
            inlineTag.SizeType,
            inlineTag.EndTagIncludesSize,
            inlineTag.IncludedHeaderBytes,
            rewindPosExpr: inlineTag.PeekEndTag ? "_tagPos" : null);
      }

      if (inlineTag.PeekTag) {
        sw.WriteLine($"{READER_}.Position = _tagPos;");
      }

      sw.WriteLine($"{elementQualified} _elem = default!;");
      if (inlineTag.SizeType != IntegerType.Undefined) {
        EmitBeginSizedPayloadTry_(sw, inlineTag.SizeType, inlineTag.IncludedHeaderBytes);
      }

      sw.EnterBlock(usePackedAsciiTag ? "switch (_tagKey)" : "switch (_tag)");
      foreach (var unionCase in inlineTag.Cases) {
        if (EmitUnionCaseLabels_(
                sw,
                unionCase,
                inlineTag.TagKind,
                inlineTag.TagIntegerType,
                "_tag",
                isTagNullable: false,
                usePackedAsciiTag,
                inlineTag.TagCharCount)) {
          string? passTagExpr = "_tag";
          if (unionCase.HasSwitchTag) {
            EmitUnpackAsciiTagIfNeeded_(sw, usePackedAsciiTag, inlineTag.TagCharCount, "_tag", "_tagKey");
          } else if (usePackedAsciiTag) {
            passTagExpr = null;
          }
          EmitReadCasePayload(sw, unionCase, "_elem", target.SelfAccessor, passTagExpr);
          sw.WriteLine("break;");
          sw.ExitBlock();
        }
      }

      sw.EnterBlock("default:");
      if (inlineTag.DefaultCase is { } defaultCase) {
        if (defaultCase.IsNullCase &&
            inlineTag.SizeType != IntegerType.Undefined &&
            !sequenceMemberType.ElementType.IsNullable &&
            !hasFixedCount) {
          sw.WriteLine("continue;");
        } else {
          string? passDefTagExpr = "_tag";
          if (defaultCase.HasSwitchTag) {
            EmitUnpackAsciiTagIfNeeded_(sw, usePackedAsciiTag, inlineTag.TagCharCount, "_tag", "_tagKey");
          } else if (usePackedAsciiTag) {
            passDefTagExpr = null;
          }
          EmitReadCasePayload(sw, defaultCase, "_elem", target.SelfAccessor, passDefTagExpr);
          sw.WriteLine("break;");
        }
      } else {
        EmitUnpackAsciiTagIfNeeded_(sw, usePackedAsciiTag, inlineTag.TagCharCount, "_tag", "_tagKey");
        sw.WriteLine(
            $"throw new InvalidOperationException(\"Unsupported inline switch tag '\" + _tag + \"' for member '{member.Name}'.\");");
      }
      sw.ExitBlock();
      sw.ExitBlock();

      if (inlineTag.SizeType != IntegerType.Undefined) {
        sw.ExitBlock();
        sw.EnterBlock("finally");
        sw.WriteLine($"{READER_}.EndScopedRead();");
        sw.WriteLine($"{READER_}.Position = _scopedEnd;");
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignEnd,
            READER_,
            target.SelfAccessor,
            guardNotEof: true);
        sw.ExitBlock();
      } else {
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignEnd,
            READER_,
            target.SelfAccessor,
            guardNotEof: true);
      }

      sw.WriteLine($"{assignPrefix}_elem{assignSuffix}");
    }

    sw.EnterBlock();
    if (hasFixedCount) {
      var countExpr = ResolveFixedCountExpr_(sequenceMemberType, target.SelfAccessor);
      if (target.Kind == SequenceType.MUTABLE_LIST) {
        target.EmitInitializeNullableIfNeeded(sw);
        sw.WriteLine($"var _count = (int) ({countExpr});");
        sw.WriteLine($"SequencesUtil.PrepareListForRead({target.Target}, _count);");
        sw.EnterBlock("for (var i = 0; i < _count; ++i)");
        EmitLoopBody($"{target.Target}.Add(", ");");
        sw.ExitBlock();
      } else if (target.IsSpanMemory) {
        sw.WriteLine($"var _arr = new {elementQualified}[(int) ({countExpr})];");
        sw.EnterBlock("for (var i = 0; i < _arr.Length; ++i)");
        EmitLoopBody("_arr[i] = ", ";");
        sw.ExitBlock();
        target.EmitCommitFromArray(sw, "_arr");
      } else if (target.SequenceTypeInfo.IsLengthConst) {
        sw.WriteLine($"var _count = (int) ({countExpr});");
        sw.EnterBlock("for (var i = 0; i < _count; ++i)");
        EmitLoopBody($"{target.ReadIndexTarget}[i] = ", ";");
        sw.ExitBlock();
      } else {
        sw.WriteLine($"var _arr = new {elementQualified}[(int) ({countExpr})];");
        sw.EnterBlock("for (var i = 0; i < _arr.Length; ++i)");
        EmitLoopBody("_arr[i] = ", ";");
        sw.ExitBlock();
        target.EmitCommitFromArray(sw, "_arr");
      }
    } else if (sequenceMemberType.IsByteLength) {
      var isMutableList = target.Kind == SequenceType.MUTABLE_LIST;
      if (isMutableList) {
        target.EmitInitializeNullableIfNeeded(sw);
        sw.WriteLine($"{target.Target}.Clear();");
      } else {
        sw.WriteLine($"var temp = new List<{elementQualified}>();");
      }
      var listTarget = isMutableList ? target.Target : "temp";
      var byteCountExpr = ResolveByteLengthExpr_(sequenceMemberType, target.SelfAccessor);
      sw.WriteLine($"var _seqEnd = {READER_}.BeginScopedRead((long) ({byteCountExpr}));");
      sw.EnterBlock("try");
      sw.EnterBlock($"while (!{READER_}.Eof)");
      EmitLoopBody($"{listTarget}.Add(", ");");
      sw.ExitBlock();
      sw.ExitBlock();
      sw.EnterBlock("finally");
      sw.WriteLine($"{READER_}.EndScopedRead();");
      sw.WriteLine($"{READER_}.Position = _seqEnd;");
      sw.ExitBlock();
      if (!isMutableList) {
        target.EmitCommitFromList(sw, "temp");
      }
    } else {
      var isMutableList = target.Kind == SequenceType.MUTABLE_LIST;
      var condition = sequenceMemberType.LengthSourceType == SequenceCountType.UntilEndOfStream
          ? $"!{READER_}.Eof"
          : "true";
      if (isMutableList) {
        target.EmitInitializeNullableIfNeeded(sw);
        sw.WriteLine($"{target.Target}.Clear();");
      } else {
        sw.WriteLine($"var temp = new List<{elementQualified}>();");
      }
      var listTarget = isMutableList ? target.Target : "temp";
      sw.EnterBlock($"while ({condition})");
      EmitLoopBody($"{listTarget}.Add(", ");");
      sw.ExitBlock();
      if (!isMutableList) {
        target.EmitCommitFromList(sw, "temp");
      }
    }
    sw.ExitBlock();
  }

  public static void EmitSwitchOnElementsWriteSequence(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member,
      SwitchOnElementsModel inlineTag,
      SequenceTarget target,
      string writerName) {
    var allCasesByType =
        (inlineTag.DefaultCase is { IsNullCase: false } defWriteCase
            ? inlineTag.Cases.Append(defWriteCase)
            : inlineTag.Cases)
        .Where(c => !c.IsNullCase)
        .OrderBy(c => c.WriteOrderIndex)
        .GroupBy(c => c.NonNullableTargetQualifiedName)
        .Select(g => g.First())
        .ToArray();

    sw.EnterBlock();
    var writeExpr = target.WriteEnumerableExpr;
    sw.EnterBlock(target.IsSpanMemory
        ? $"for (var _i = 0; _i < {writeExpr}.Length; ++_i)"
        : $"foreach (var _elem in {writeExpr})");
    if (target.IsSpanMemory) {
      sw.WriteLine($"var _elem = {writeExpr}[_i];");
    }

    SequenceCodegen.EmitElementAlign(
        sw,
        sequenceMemberType.ElementAlignStart,
        writerName,
        target.SelfAccessor);

    sw.EnterBlock("switch (_elem)");
    foreach (var unionCase in allCasesByType) {
      var explicitCaseForType = inlineTag.Cases.FirstOrDefault(
          c => !c.IsNullCase &&
               c.NonNullableTargetQualifiedName == unionCase.NonNullableTargetQualifiedName);
      var useSwitchTagMember =
          unionCase.HasSwitchTag &&
          !unionCase.HasSwitchTagTypeMismatch &&
          !string.IsNullOrEmpty(unionCase.SwitchTagMemberName);
      if (explicitCaseForType == null && !inlineTag.PeekTag && !useSwitchTagMember) {
        continue;
      }

      sw.EnterBlock($"case {unionCase.NonNullableTargetQualifiedName} _typed:");
      if (!inlineTag.PeekTag) {
        var tagWriteExpr = useSwitchTagMember
            ? $"_typed.{unionCase.SwitchTagMemberName!.EscapeKeyword()}"
            : explicitCaseForType!.TagLiteral;
        EmitWriteSwitchTag(
            sw,
            inlineTag.TagKind,
            inlineTag.TagIntegerType,
            inlineTag.TagCharCount,
            tagWriteExpr,
            writerName,
            castIntExpr: useSwitchTagMember,
            reverseBytes: inlineTag.ReverseBytes);
      }

      if (inlineTag.SizeType != IntegerType.Undefined) {
        sw.WriteLine(
            $"var _sizePatch = {writerName}.ReservePatch(IntegerType.{inlineTag.SizeType});");
        sw.WriteLine($"var _scopedStart = {writerName}.GetAbsolutePosition();");
        EmitWriteCasePayload(sw, unionCase, "_typed", writerName, target.SelfAccessor);
        sw.WriteLine($"var _subSize = {writerName}.GetAbsolutePosition() - _scopedStart;");
        var resolvedExpr = inlineTag.IncludedHeaderBytes == 0
            ? "_subSize"
            : $"_subSize + ({inlineTag.IncludedHeaderBytes})";
        sw.WriteLine($"{writerName}.ResolvePatch(_sizePatch, {resolvedExpr});");
      } else {
        EmitWriteCasePayload(sw, unionCase, "_typed", writerName, target.SelfAccessor);
      }
      sw.WriteLine("break;");
      sw.ExitBlock();
    }

    var nullCase = inlineTag.Cases.FirstOrDefault(c => c.IsNullCase);
    if (nullCase != null) {
      sw.EnterBlock("case null:");
      EmitWriteSwitchTag(
          sw,
          inlineTag.TagKind,
          inlineTag.TagIntegerType,
          inlineTag.TagCharCount,
          nullCase.TagLiteral,
          writerName,
          reverseBytes: inlineTag.ReverseBytes);
      if (inlineTag.SizeType != IntegerType.Undefined) {
        EmitWriteSwitchTag(
            sw,
            SwitchTagKind.INTEGER,
            inlineTag.SizeType,
            0,
            inlineTag.IncludedHeaderBytes == 0 ? "0" : $"({inlineTag.IncludedHeaderBytes})",
            writerName);
      }
      sw.WriteLine("break;");
      sw.ExitBlock();
    }

    sw.EnterBlock("default:");
    sw.WriteLine(
        $"throw new InvalidOperationException(\"Unsupported inline switch element '\" + _elem + \"' for member '{member.Name}'.\");");
    sw.ExitBlock();
    sw.ExitBlock();
    SequenceCodegen.EmitElementAlign(
        sw,
        sequenceMemberType.ElementAlignEnd,
        writerName,
        target.SelfAccessor);
    sw.ExitBlock();

    var endTagLit = inlineTag.EndTagLiteral ?? sequenceMemberType.Until?.SentinelLiteral;
    if (endTagLit != null && !inlineTag.PeekEndTag) {
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignStart,
          writerName,
          target.SelfAccessor);
      EmitWriteSwitchTag(
          sw,
          inlineTag.TagKind,
          inlineTag.TagIntegerType,
          inlineTag.TagCharCount,
          endTagLit,
          writerName,
          reverseBytes: inlineTag.ReverseBytes);
      if (inlineTag.SizeType != IntegerType.Undefined && inlineTag.EndTagIncludesSize) {
        var zeroSizeExpr = inlineTag.IncludedHeaderBytes == 0
            ? "0"
            : $"({inlineTag.IncludedHeaderBytes})";
        var sizeLabel = SchemaGeneratorUtil.GetIntLabel(inlineTag.SizeType);
        sw.WriteLine($"{writerName}.Write{sizeLabel}({zeroSizeExpr});");
      }
    }
    sw.ExitBlock();
  }

  private static string ResolveFixedCountExpr_(
      ISequenceMemberType seq,
      string selfAccessor = "this") {
    var targetPrefix = CodegenFormatting.GetTargetPrefix(selfAccessor);
    if (seq.LengthSourceType == SequenceCountType.ConstLength) {
      return $"{seq.ConstLength}";
    }
    if (seq.LengthSourceType == SequenceCountType.OtherMember) {
      return CodegenFormatting.FormatMemberAccess(seq.LengthMember!.Name, targetPrefix);
    }
    if (seq.LengthWidthChain is { } widthChain) {
      return $"{READER_}.ReadUInt64({CodegenFormatting.FormatMemberAccess(widthChain.RawPath, targetPrefix)})";
    }
    var immLabel = SchemaGeneratorUtil.GetIntLabel(seq.ImmediateLengthType);
    return $"{READER_}.Read{immLabel}()";
  }

  private static string ResolveByteLengthExpr_(
      ISequenceMemberType seq,
      string selfAccessor = "this") {
    var targetPrefix = CodegenFormatting.GetTargetPrefix(selfAccessor);
    if (seq.LengthSourceType == SequenceCountType.ConstLength) {
      return $"{seq.ConstLength}";
    }
    if (seq.LengthSourceType == SequenceCountType.OtherMember) {
      return CodegenFormatting.FormatMemberAccess(seq.LengthMember!.Name, targetPrefix);
    }
    var immLabel = SchemaGeneratorUtil.GetIntLabel(seq.ImmediateLengthType);
    return $"{READER_}.Read{immLabel}()";
  }

  public static void EmitChunksRead(
      ISourceWriter sw,
      ChunksModel chunkLoop,
      string targetPrefix = "this.") {
    var usesOrderedChunks = BinarySchemaChunksGenerator.CanEmitInterfaceAndMembers(chunkLoop);
    if (usesOrderedChunks) {
      sw.WriteLine($"{targetPrefix}ClearChunks();");
    } else {
      // Initialize repeatable lists before reading
      foreach (var chunk in chunkLoop.Chunks) {
        var memAccess = CodegenFormatting.FormatMemberAccess(chunk.MemberName, targetPrefix);
        if (chunk.IsRepeatableList) {
          if (chunk.IsNullable || targetPrefix != "this.") {
            sw.WriteLine($"{memAccess} ??= new();");
          }
          sw.WriteLine($"{memAccess}.Clear();");
        } else if (chunk.IsNullable) {
          sw.WriteLine($"{memAccess} = null;");
        }
      }
    }

    var caseChunks = chunkLoop.Chunks
        .Where(c => !c.IsDefault &&
                    c.IsTagValid &&
                    c.IsSupportedMemberType &&
                    !c.HasCombinedCaseAndDefault &&
                    !c.HasChunkEntryOnChunkCase &&
                    !c.HasDisallowedByteArrayWithoutSize)
        .ToList();
    var defaultChunk = chunkLoop.Chunks.FirstOrDefault(
        c => c.IsDefault &&
             c.IsSupportedMemberType &&
             !c.HasCombinedCaseAndDefault &&
             !c.HasDefaultWithoutSizeType &&
             !c.HasDisallowedByteArrayWithoutSize &&
             !c.HasInvalidChunkEntryTagType);

    var usePackedAsciiTag =
        chunkLoop.TagKind == SwitchTagKind.STRING &&
        chunkLoop.TagCharCount is > 0 and <= 8 &&
        (chunkLoop.EndTagLiteral == null ||
         TryPackAsciiTagLiteral_(chunkLoop.EndTagLiteral, chunkLoop.TagCharCount, out _)) &&
        caseChunks.All(c => TryPackAsciiTagLiteral_(c.TagLiteral, chunkLoop.TagCharCount, out _));

    sw.EnterBlock($"while (!{READER_}.Eof)");
    EmitReadTagOrPackedKey_(
        sw,
        chunkLoop.TagKind,
        chunkLoop.TagIntegerType,
        chunkLoop.TagQualifiedName,
        chunkLoop.TagCharCount,
        usePackedAsciiTag,
        "_chunkTag",
        "_chunkTagKey",
        chunkLoop.ReverseBytes);

    if (chunkLoop.EndTagLiteral is { } endTagLit) {
      EmitEndTagCheckPrefix_(
          sw,
          endTagLit,
          chunkLoop.TagCharCount,
          usePackedAsciiTag,
          "_chunkTag",
          "_chunkTagKey",
          chunkLoop.SizeType,
          chunkLoop.EndTagIncludesSize,
          chunkLoop.IncludedHeaderBytes);
    }

    var hasSizedPayload = chunkLoop.SizeType != IntegerType.Undefined;
    if (hasSizedPayload) {
      EmitBeginSizedPayloadTry_(sw, chunkLoop.SizeType, chunkLoop.IncludedHeaderBytes);
    }

    void EmitReadChunkPayload(ChunkMemberEntry chunk, string tempVar, string selfExpr) {
      if (chunk.IsRawByteArray) {
        sw.WriteLine(
            $"var {tempVar} = {READER_}.ReadBytes(checked((int) (_scopedEnd - {READER_}.Position)));");
        return;
      }

      if (chunk.IsChunkEntryByteArray) {
        sw.WriteLine(
            $"var _rawChunkBytes = {READER_}.ReadBytes(checked((int) (_scopedEnd - {READER_}.Position)));");
        sw.WriteLine(
            $"var {tempVar} = new ChunkEntry<{chunkLoop.TagQualifiedName}, byte[]>(_chunkTag, _rawChunkBytes);");
        return;
      }

      var chunkContainer = chunk.ChunkValueType as IContainerMemberType;
      var fakeCase = new UnionCaseModel(
          chunk.TagLiteral,
          false,
          chunk.NonNullableElementQualifiedName,
          chunk.IsElementChild,
          chunk.IsElementStruct,
          true,
          InlineMemberType: chunkContainer != null ? null : chunk.ChunkValueType,
          ImplementsInstanceRead: chunkContainer?.ImplementsInstanceRead ?? true,
          HasStaticReadNew: chunkContainer?.HasStaticReadNew ?? false,
          DiConstructor: chunkContainer?.DiConstructor);
      sw.WriteLine($"{chunk.NonNullableElementQualifiedName} {tempVar};");
      EmitReadCasePayload(sw, fakeCase, tempVar, selfExpr);
    }

    sw.EnterBlock(usePackedAsciiTag ? "switch (_chunkTagKey)" : "switch (_chunkTag)");
    foreach (var chunk in caseChunks) {
      var memAccess = CodegenFormatting.FormatMemberAccess(chunk.MemberName, targetPrefix);
      var tempVar = $"_chunkVal_{chunk.MemberName.TrimStart('@')}";
      if (usePackedAsciiTag &&
          TryPackAsciiTagLiteral_(chunk.TagLiteral, chunkLoop.TagCharCount, out var casePacked)) {
        sw.EnterBlock($"case {FormatPackedTagLiteral_(casePacked, chunkLoop.TagCharCount)}:");
      } else {
        sw.EnterBlock($"case {chunk.TagLiteral}:");
      }
      var selfExpr = targetPrefix == "this."
          ? "this"
          : targetPrefix.TrimEnd('.');
      EmitReadChunkPayload(chunk, tempVar, selfExpr);
      if (usesOrderedChunks) {
        var cleanName = chunk.MemberName.TrimStart('@');
        var mutator = chunk.IsRepeatableList ? $"Add{cleanName}" : $"Set{cleanName}";
        sw.WriteLine($"{targetPrefix}{mutator}({tempVar});");
      } else if (chunk.IsRepeatableList) {
        sw.WriteLine($"{memAccess}.Add({tempVar});");
      } else {
        sw.WriteLine($"{memAccess} = {tempVar};");
      }
      sw.WriteLine("break;");
      sw.ExitBlock();
    }
    sw.EnterBlock("default:");
    if (!hasSizedPayload) {
      EmitUnpackAsciiTagIfNeeded_(sw, usePackedAsciiTag, chunkLoop.TagCharCount, "_chunkTag", "_chunkTagKey");
      sw.WriteLine(
          "throw new InvalidOperationException(\"Unknown unsized chunk tag '\" + _chunkTag + \"'.\");");
    } else if (defaultChunk != null && !chunkLoop.HasMultipleChunkDefaults) {
      EmitUnpackAsciiTagIfNeeded_(sw, usePackedAsciiTag, chunkLoop.TagCharCount, "_chunkTag", "_chunkTagKey");
      var memAccess = CodegenFormatting.FormatMemberAccess(defaultChunk.MemberName, targetPrefix);
      var tempVar = $"_chunkVal_{defaultChunk.MemberName.TrimStart('@')}";
      var selfExpr = targetPrefix == "this."
          ? "this"
          : targetPrefix.TrimEnd('.');
      EmitReadChunkPayload(defaultChunk, tempVar, selfExpr);
      if (usesOrderedChunks) {
        var cleanName = defaultChunk.MemberName.TrimStart('@');
        var mutator = defaultChunk.IsRepeatableList ? $"Add{cleanName}" : $"Set{cleanName}";
        sw.WriteLine($"{targetPrefix}{mutator}(_chunkTag, {tempVar});");
      } else if (defaultChunk.IsRepeatableList) {
        sw.WriteLine($"{memAccess}.Add({tempVar});");
      } else {
        sw.WriteLine($"{memAccess} = {tempVar};");
      }
    }
    sw.WriteLine("break;");
    sw.ExitBlock();
    sw.ExitBlock();

    if (hasSizedPayload) {
      sw.ExitBlock();
      sw.EnterBlock("finally");
      sw.WriteLine($"{READER_}.EndScopedRead();");
      sw.WriteLine($"{READER_}.Position = _scopedEnd;");
      if (chunkLoop.Align > 1) {
        sw.EnterBlock($"if (!{READER_}.Eof)");
        sw.WriteLine($"{READER_}.Align({chunkLoop.Align});");
        sw.ExitBlock();
      }
      sw.ExitBlock();
    } else if (chunkLoop.Align > 1) {
      sw.EnterBlock($"if (!{READER_}.Eof)");
      sw.WriteLine($"{READER_}.Align({chunkLoop.Align});");
      sw.ExitBlock();
    }
    sw.ExitBlock();
  }

  public static void EmitChunksWrite(
      ISourceWriter sw,
      ChunksModel chunkLoop,
      string writerName,
      string selfAccessor = "this") {
    void EmitWriteChunkPayload(ChunkMemberEntry chunk, string valExpr) {
      if (chunk.IsRawByteArray) {
        sw.WriteLine($"{writerName}.WriteBytes({valExpr});");
        return;
      }

      if (chunk.IsChunkEntryByteArray) {
        sw.WriteLine($"{writerName}.WriteBytes({valExpr}.Value);");
        return;
      }

      var fakeCase = new UnionCaseModel(
          chunk.TagLiteral,
          false,
          chunk.NonNullableElementQualifiedName,
          chunk.IsElementChild,
          chunk.IsElementStruct,
          true,
          InlineMemberType: chunk.ChunkValueType is IContainerMemberType ? null : chunk.ChunkValueType);
      EmitWriteCasePayload(sw, fakeCase, valExpr, writerName, selfAccessor);
    }

    void EmitSingleChunkWrite(ChunkMemberEntry chunk, string valExpr) {
      EmitWriteSwitchTag(
          sw,
          chunkLoop.TagKind,
          chunkLoop.TagIntegerType,
          chunkLoop.TagCharCount,
          chunk.TagLiteral,
          writerName,
          reverseBytes: chunkLoop.ReverseBytes);
      if (chunkLoop.SizeType != IntegerType.Undefined) {
        sw.WriteLine(
            $"var _chunkSizePatch = {writerName}.ReservePatch(IntegerType.{chunkLoop.SizeType});");
        sw.WriteLine($"var _chunkStart = {writerName}.GetAbsolutePosition();");
        EmitWriteChunkPayload(chunk, valExpr);
        sw.WriteLine($"var _chunkPayloadSize = {writerName}.GetAbsolutePosition() - _chunkStart;");
        var resolvedExpr = chunkLoop.IncludedHeaderBytes == 0
            ? "_chunkPayloadSize"
            : $"_chunkPayloadSize + ({chunkLoop.IncludedHeaderBytes})";
        sw.WriteLine($"{writerName}.ResolvePatch(_chunkSizePatch, {resolvedExpr});");
      } else {
        EmitWriteChunkPayload(chunk, valExpr);
      }

      if (chunkLoop.Align > 1) {
        sw.WriteLine($"{writerName}.Align({chunkLoop.Align});");
      }
    }

    if (BinarySchemaChunksGenerator.CanEmitInterfaceAndMembers(chunkLoop)) {
      sw.EnterBlock($"foreach (var _chunkEntry in {selfAccessor}.Chunks)");
      EmitWriteSwitchTag(
          sw,
          chunkLoop.TagKind,
          chunkLoop.TagIntegerType,
          chunkLoop.TagCharCount,
          "_chunkEntry.Tag",
          writerName,
          reverseBytes: chunkLoop.ReverseBytes);
      if (chunkLoop.SizeType != IntegerType.Undefined) {
        sw.WriteLine(
            $"var _chunkSizePatch = {writerName}.ReservePatch(IntegerType.{chunkLoop.SizeType});");
        sw.WriteLine($"var _chunkStart = {writerName}.GetAbsolutePosition();");
      }

      var writeDefaultChunk = chunkLoop.Chunks.FirstOrDefault(
          c => c.IsDefault &&
               c.IsSupportedMemberType &&
               !c.HasCombinedCaseAndDefault &&
               !c.HasDefaultWithoutSizeType &&
               !c.HasDisallowedByteArrayWithoutSize &&
               !c.HasInvalidChunkEntryTagType &&
               !c.HasNonPartialOrSetterInOrderedMode &&
               !c.HasNonReadOnlyListInOrderedMode &&
               !c.HasChunksNameCollision &&
               !c.HasIncompatibleValueBase);

      sw.EnterBlock("switch (_chunkEntry.Tag)");
      foreach (var chunk in chunkLoop.Chunks) {
        if (chunk.IsDefault ||
            !chunk.IsTagValid ||
            !chunk.IsSupportedMemberType ||
            chunk.HasCombinedCaseAndDefault ||
            chunk.HasChunkEntryOnChunkCase ||
            chunk.HasDisallowedByteArrayWithoutSize ||
            chunk.HasNonPartialOrSetterInOrderedMode ||
            chunk.HasNonReadOnlyListInOrderedMode ||
            chunk.HasChunksNameCollision ||
            chunk.HasIncompatibleValueBase) {
          continue;
        }

        sw.EnterBlock($"case {chunk.TagLiteral}:");
        sw.WriteLine(
            $"var _typedChunkVal = ({chunk.NonNullableElementQualifiedName}) _chunkEntry.Value!;");
        EmitWriteChunkPayload(chunk, "_typedChunkVal");
        sw.WriteLine("break;");
        sw.ExitBlock();
      }
      sw.EnterBlock("default:");
      if (writeDefaultChunk != null) {
        sw.WriteLine(
            $"var _typedChunkVal = ({writeDefaultChunk.NonNullableElementQualifiedName}) _chunkEntry.Value!;");
        EmitWriteChunkPayload(writeDefaultChunk, "_typedChunkVal");
        sw.WriteLine("break;");
      } else {
        sw.WriteLine(
            "throw new InvalidOperationException(\"Unsupported chunk tag '\" + _chunkEntry.Tag + \"'.\");");
      }
      sw.ExitBlock();
      sw.ExitBlock();

      if (chunkLoop.SizeType != IntegerType.Undefined) {
        sw.WriteLine($"var _chunkPayloadSize = {writerName}.GetAbsolutePosition() - _chunkStart;");
        var resolvedExpr = chunkLoop.IncludedHeaderBytes == 0
            ? "_chunkPayloadSize"
            : $"_chunkPayloadSize + ({chunkLoop.IncludedHeaderBytes})";
        sw.WriteLine($"{writerName}.ResolvePatch(_chunkSizePatch, {resolvedExpr});");
      }

      if (chunkLoop.Align > 1) {
        sw.WriteLine($"{writerName}.Align({chunkLoop.Align});");
      }
      sw.ExitBlock();
    } else {
      foreach (var chunk in chunkLoop.Chunks) {
        if (!chunk.IsTagValid || !chunk.IsSupportedMemberType) {
          continue;
        }

        var memName = chunk.MemberName.EscapeKeyword();
        var accessExpr = $"{selfAccessor}.{memName}";
        if (chunk.IsRepeatableList) {
          if (chunk.IsNullable) {
            sw.EnterBlock($"if ({accessExpr} != null)");
          }
          sw.EnterBlock($"foreach (var _chunkElem in {accessExpr})");
          EmitSingleChunkWrite(chunk, "_chunkElem");
          sw.ExitBlock();
          if (chunk.IsNullable) {
            sw.ExitBlock();
          }
        } else {
          var valVar = $"_chunkVal_{chunk.MemberName.TrimStart('@')}";
          if (chunk.IsNullable) {
            sw.EnterBlock($"if ({accessExpr} is {{ }} {valVar})");
            EmitSingleChunkWrite(chunk, valVar);
            sw.ExitBlock();
          } else {
            sw.EnterBlock();
            sw.WriteLine($"var {valVar} = {accessExpr};");
            EmitSingleChunkWrite(chunk, valVar);
            sw.ExitBlock();
          }
        }
      }
    }

    if (chunkLoop.EndTagLiteral is { } endTagLit) {
      EmitWriteSwitchTag(
          sw,
          chunkLoop.TagKind,
          chunkLoop.TagIntegerType,
          chunkLoop.TagCharCount,
          endTagLit,
          writerName,
          reverseBytes: chunkLoop.ReverseBytes);
      if (chunkLoop.SizeType != IntegerType.Undefined && chunkLoop.EndTagIncludesSize) {
        var zeroSizeExpr = chunkLoop.IncludedHeaderBytes == 0
            ? "0"
            : $"({chunkLoop.IncludedHeaderBytes})";
        var sizeLabel = SchemaGeneratorUtil.GetIntLabel(chunkLoop.SizeType);
        sw.WriteLine($"{writerName}.Write{sizeLabel}({zeroSizeExpr});");
      }
    }
  }
}
