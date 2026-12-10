using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

using schema.binary.attributes;
using schema.binary.dependencies;
using schema.binary.steps;
using schema.util.asserts;
using schema.util.symbols;
using schema.util.text;


namespace schema.binary.text;

public class BinarySchemaWriterGenerator {
  public const string WRITER = "bw";

  public string Generate(IBinarySchemaContainer container) {
    var type = container.Type;

    var sb = new StringBuilder();
    using var sw = new SourceWriter(new StringWriter(sb));

    {
      var dependencies = new List<string> { "System", "schema.binary" };

      if (container.DependsOnSchemaAttributes()) {
        dependencies.Add("schema.binary.attributes");
      }

      if (container.DependsOnSchemaUtil()) {
        dependencies.Add("schema.util");
      }

      if (container.DependsOnSchemaUtilAsserts()) {
        dependencies.Add("schema.util.asserts");
      }

      if (container.DependsOnWriterCollectionsImports()) {
        dependencies.Add("System.Collections.Generic");
      }

      if (container.DependsOnSystemThreadingTasks()) {
        dependencies.Add("System.Threading.Tasks");
      }

      dependencies.Sort(StringComparer.Ordinal);
      foreach (var dependency in dependencies) {
        sw.WriteLine($"using {dependency};");
      }

      sw.WriteLine("");
    }

    sw.WriteNamespaceAndParentTypeBlocks(
        type,
        () => {
          sw.EnterBlock(type.DeclarationHeader);

          sw.EnterBlock($"public void Write(IBinaryWriter {WRITER})");
          var steps = container.ToBinarySteps();
          var sectionVarMap = InitSectionQueues_(sw, steps);
          WriteUnionTagSyncs_(sw, container);
          HandleSteps_(sw, steps, WRITER, sectionVarMap);
          sw.ExitBlock();

          // TODO: Handle fancier cases here

          // type
          sw.ExitBlock();
        });

    var generatedCode = sb.ToString();
    return generatedCode;
  }

    private static Dictionary<string, string> InitSectionQueues_(
      ISourceWriter sw,
      IEnumerable<IBinaryStep> steps) {
    var sectionVarMap = new Dictionary<string, string>(StringComparer.Ordinal);
    var usedVarNames = new HashSet<string>(StringComparer.Ordinal);

    foreach (var sectionName in CollectSectionNames_(steps)) {
      if (sectionVarMap.ContainsKey(sectionName)) {
        continue;
      }

      var sanitized = new string(
          sectionName.Select(c => char.IsLetterOrDigit(c) || c == '_' ? c : '_')
                     .ToArray());
      var baseVar = string.IsNullOrEmpty(sanitized)
          ? "_section"
          : $"_section_{sanitized}";
      var candidate = baseVar;
      var suffix = 1;
      while (!usedVarNames.Add(candidate)) {
        candidate = $"{baseVar}_{suffix++}";
      }

      sectionVarMap[sectionName] = candidate;
      sw.WriteLine($"var {candidate} = new List<Action>();");
    }

    return sectionVarMap;
  }

  private static IEnumerable<string> CollectSectionNames_(
      IEnumerable<IBinaryStep> steps) {
    foreach (var step in steps) {
      if (step is EmitSectionBinaryStep emitSectionStep) {
        yield return emitSectionStep.Section.Name;
      }
    }

    foreach (var step in steps) {
      switch (step) {
        case SectionBinaryStep sectionStep:
          yield return sectionStep.Section.Name;
          foreach (var child in CollectSectionNames_(sectionStep.Children)) {
            yield return child;
          }
          break;
        case IGroupBinaryStep groupStep:
          foreach (var child in CollectSectionNames_(groupStep.Children)) {
            yield return child;
          }
          break;
      }
    }
  }

    private static void HandleSteps_(
      ISourceWriter sw,
      IEnumerable<IBinaryStep> steps,
      string writerName,
      IReadOnlyDictionary<string, string> sectionVarMap) {
    foreach (var step in steps) {
      HandleStep_(sw, step, writerName, sectionVarMap);
    }
  }

  private static void HandleStep_(
      ISourceWriter sw,
      IBinaryStep step,
      string writerName,
      IReadOnlyDictionary<string, string> sectionVarMap) {
    switch (step) {
      case AlignStartBinaryStep alignStartBinaryStep: {
        var alignStart = alignStartBinaryStep.Attribute;
        var valueName = alignStart.Method switch {
            AlignSourceType.CONST        => $"{alignStart.ConstAlign}",
            AlignSourceType.OTHER_MEMBER => $"{alignStart.OtherMember.Name.EscapeKeyword()}"
        };
        sw.WriteLine($"{writerName}.Align({valueName});");
        break;
      }
      case AlignEndBinaryStep alignEndBinaryStep: {
        var alignEnd = alignEndBinaryStep.Attribute;
        var valueName = alignEnd.Method switch {
            AlignSourceType.CONST => $"{alignEnd.ConstAlign}",
        };
        sw.WriteLine($"{writerName}.Align({valueName});");
        break;
      }
      case PadStartBinaryStep padStartStep: {
        sw.WriteLine($"{writerName}.WriteZeros({padStartStep.Count});");
        break;
      }
      case AtPositionBinarySteps atPositionBinarySteps: {
        // (We ignore the at position logic at write time.)
        HandleSteps_(
            sw,
            atPositionBinarySteps.ValidOffsetChildren,
            writerName,
            sectionVarMap);
        break;
      }
      case IfBooleanBinarySteps ifBooleanBinarySteps: {
        var ifBoolean = ifBooleanBinarySteps.Attribute;
        var member = ifBooleanBinarySteps.Member;
        var memberName = member.Name.EscapeKeyword();
        var shouldSkipWhenNull = member.MemberType.IsNullable;
        if (ifBoolean.SourceType == IfBooleanSourceType.IMMEDIATE_VALUE) {
          sw.WriteLine(
              $"{GetWritePrimitiveText_(SchemaPrimitiveType.BOOLEAN, ifBoolean.ImmediateBooleanType.AsNumberType(), $"this.{memberName} != null", writerName)};");
        }

        if (shouldSkipWhenNull) {
          sw.EnterBlock($"if (this.{memberName} != null)");
        }

        HandleSteps_(sw, ifBooleanBinarySteps.TrueChildren, writerName, sectionVarMap);

        if (shouldSkipWhenNull) {
          sw.ExitBlock();
        }

        break;
      }
      case LocalSpaceBinaryStep localSpaceBinaryStep: {
        sw.WriteLine($"{writerName}.PushLocalSpace();");
        HandleSteps_(sw, localSpaceBinaryStep.Children, writerName, sectionVarMap);
        sw.WriteLine($"{writerName}.PopLocalSpace();");
        break;
      }
      case ContainerEndiannessBinaryStep containerEndiannessBinaryStep: {
        var endianness = containerEndiannessBinaryStep.Endianness;
        sw.WriteLine(
            $"{writerName}.PushContainerEndianness({SchemaGeneratorUtil.GetEndiannessName(endianness)});");
        HandleSteps_(sw,
                     containerEndiannessBinaryStep.Children,
                     writerName,
                     sectionVarMap);
        sw.WriteLine($"{writerName}.PopEndianness();");
        break;
      }
      case MemberEndiannessBinaryStep memberEndiannessBinaryStep: {
        var endianness = memberEndiannessBinaryStep.Endianness;
        sw.WriteLine(
            $"{writerName}.PushMemberEndianness({SchemaGeneratorUtil.GetEndiannessName(endianness)});");
        HandleSteps_(sw,
                     memberEndiannessBinaryStep.Children,
                     writerName,
                     sectionVarMap);
        sw.WriteLine($"{writerName}.PopEndianness();");
        break;
      }
      case SectionBinaryStep sectionBinaryStep: {
        var section = sectionBinaryStep.Section;
        var sectionVar = sectionVarMap[section.Name];
        var member = sectionBinaryStep.Member;
        var needsNullGuard = member.MemberType.IsNullable &&
                             member.IfBoolean == null;
        if (needsNullGuard) {
          sw.EnterBlock($"if (this.{member.Name.EscapeKeyword()} != null)");
        }

        sw.EnterBlock($"{sectionVar}.Add(() =>");
        if (section.Align > 1) {
          sw.WriteLine($"{writerName}.Align({section.Align});");
        }
        HandleSteps_(sw, sectionBinaryStep.Children, writerName, sectionVarMap);
        sw.WriteLine("});");

        if (needsNullGuard) {
          sw.ExitBlock();
        }
        break;
      }
      case EmitSectionBinaryStep emitSectionBinaryStep: {
        var section = emitSectionBinaryStep.Section;
        var sectionVar = sectionVarMap[section.Name];
        if (section.Align > 1) {
          sw.EnterBlock($"if ({sectionVar}.Count > 0)");
          sw.WriteLine($"{writerName}.Align({section.Align});");
          sw.EnterBlock($"foreach (var write in {sectionVar})");
          sw.WriteLine("write();");
          sw.ExitBlock();
          sw.ExitBlock();
        } else {
          sw.EnterBlock($"foreach (var write in {sectionVar})");
          sw.WriteLine("write();");
          sw.ExitBlock();
        }
        break;
      }
      case SubreadSizeBinaryStep subreadSizeBinaryStep: {
        var attr = subreadSizeBinaryStep.Attribute;
        if (attr.Method == SubreadSizeSourceType.IMMEDIATE_VALUE) {
          var sizeType = attr.SizeType;
          var sizeTypeLabel = SchemaGeneratorUtil.GetPrimitiveLabel(
              sizeType.AsNumberType().AsPrimitiveType());
          var sizeSourceVar = $"sizeSource_{writerName}";
          var subWriterVar = $"{writerName}Sub";
          var subSizeVar = $"subSize_{writerName}";

          var delayedExpr = $"{sizeSourceVar}.Task";
          var valueExpr = attr.SizeOffset == 0
              ? "t.Result"
              : $"(t.Result - ({attr.SizeOffset}))";
          if (sizeType != SchemaIntegerType.INT64) {
            var castType =
                SchemaGeneratorUtil.GetTypeName(sizeType.AsNumberType());
            delayedExpr =
                $"{sizeSourceVar}.Task.ContinueWith(t => ({castType}) {valueExpr})";
          } else if (attr.SizeOffset != 0) {
            delayedExpr =
                $"{sizeSourceVar}.Task.ContinueWith(t => t.Result - ({attr.SizeOffset}))";
          }

          sw.EnterBlock();
          sw.WriteLine(
              $"var {sizeSourceVar} = new TaskCompletionSource<long>();");
          sw.WriteLine(
              $"{writerName}.Write{sizeTypeLabel}Delayed({delayedExpr});");
          sw.WriteLine(
              $"var {subWriterVar} = {writerName}.EnterBlock(out var {subSizeVar});");
          sw.WriteLine(
              $"{subSizeVar}.ContinueWith(t => {sizeSourceVar}.SetResult(t.Result), TaskContinuationOptions.ExecuteSynchronously);");
          HandleSteps_(sw, subreadSizeBinaryStep.Children, subWriterVar, sectionVarMap);
          sw.ExitBlock();
        } else {
          HandleSteps_(sw, subreadSizeBinaryStep.Children, writerName, sectionVarMap);
        }
        break;
      }
      case MemberBinaryStep memberBinaryStep: {
        if (memberBinaryStep.Member is ISchemaValueMember valueMmeber) {
          WriteValueMember_(sw, valueMmeber, writerName, sectionVarMap);
        } else if (memberBinaryStep.Member is ISchemaMethodMember {
                       IsWriteLogic: true
                   }) {
          sw.WriteLine(
              $"this.{memberBinaryStep.Member.Name.EscapeKeyword()}({writerName});");
        }
        break;
      }
      case ClearMemberBinaryStep: {
        // (Skip.)
        break;
      }
      default: throw new ArgumentOutOfRangeException(nameof(step));
    }
  }

  private static void WriteValueMember_(
      ISourceWriter sw,
      ISchemaValueMember member,
      string writerName,
      IReadOnlyDictionary<string, string> sectionVarMap) {
    if (member.IsSkipped) {
      return;
    }

    if (member.IsPosition) {
      return;
    }

    var memberType = member.MemberType;
    if (memberType is IGenericMemberType genericMemberType) {
      memberType = genericMemberType.ConstraintType;
    }

    var shouldSkipWhenNull = member.MemberType.IsNullable &&
                             member.MemberType is not IContainerMemberType &&
                             member.IfBoolean == null &&
                             member.Section == null;
    if (shouldSkipWhenNull) {
      sw.EnterBlock($"if (this.{member.Name.EscapeKeyword()} != null)");
    }

    switch (memberType) {
      case IPrimitiveMemberType: {
        WritePrimitive_(sw, member, writerName);
        break;
      }
      case IStringType: {
        WriteString_(sw, member, writerName);
        break;
      }
      case IContainerMemberType containerMemberType: {
        WriteContainer_(
            sw,
            containerMemberType,
            member,
            writerName);
        break;
      }
      case IUnionMemberType unionMemberType: {
        WriteUnion_(sw, unionMemberType, member, writerName);
        break;
      }
      case IKnownStructMemberType knownStructMemberType: {
        WriteKnownStruct_(
            sw,
            knownStructMemberType,
            member,
            writerName);
        break;
      }
      case ISequenceMemberType: {
        WriteArray_(sw, member, writerName, sectionVarMap);
        break;
      }
      default:
        // Anything that makes it down here probably isn't meant to be read.
        throw new NotImplementedException();
    }

    if (shouldSkipWhenNull) {
      sw.ExitBlock();
    }
  }

  private static void HandleMemberTracking_(
      ISourceWriter sw,
      ISchemaValueMember member,
      string writerName,
      Action handler) {
    var shouldTrackStartAndEnd = member.TrackStartAndEnd;
    if (shouldTrackStartAndEnd) {
      sw.WriteLine($"{writerName}.MarkStartOfMember(\"{member.Name}\");");
    }

    handler();

    if (shouldTrackStartAndEnd) {
      sw.WriteLine($"{writerName}.MarkEndOfMember();");
    }
  }

  private static void WritePrimitive_(
      ISourceWriter sw,
      ISchemaValueMember member,
      string writerName) {
    var primitiveMemberType = member.MemberType as IPrimitiveMemberType;
    if (primitiveMemberType == null) {
      Asserts.Fail();
      return;
    }

    var useAltFormat = primitiveMemberType.UseAltFormat;
    var altFormat = primitiveMemberType.AltFormat;
    var primitiveType = primitiveMemberType.PrimitiveType;

    HandleMemberTracking_(
        sw,
        member,
        writerName,
        () => {
          var memberName = member.Name.EscapeKeyword();
          if (member.MemberType is IFloatMemberType {
                  FixedPoint: { } fixedPoint
              } floatMemberType) {
            var target
                = floatMemberType.PrimitiveType is SchemaPrimitiveType.SINGLE
                    ? "Single"
                    : "Double";
            sw.WriteLine(
                $"{GetWritePrimitiveText_(
                    SchemaPrimitiveType.UINT32,
                    fixedPoint.IntegerType.AsNumberType(),
                    $"BitLogic.Convert{target}ToFixedPoint(this.{memberName}, {fixedPoint.SignBits}, {fixedPoint.IntegerBits}, {fixedPoint.FractionBits})",
                    writerName)};");
            return;
          }

          var writeType = useAltFormat
              ? altFormat.AsPrimitiveType()
              : primitiveType;
          var writeTypeLabel =
              SchemaGeneratorUtil.GetPrimitiveLabel(writeType);

          var integerMemberType = primitiveMemberType as IIntegerMemberType;
          var isNotDelayed = integerMemberType
              is null
                 or {
                     SizeOfStream: false,
                     AccessChainToSizeOf: null,
                     PointerToAttribute: null
                 };
          if (isNotDelayed) {
            var accessText = $"this.{memberName}";
            if (member.MemberType.IsNullable) {
              accessText = $"{accessText}.Value";
            }

            var lengthOfStringMembers
                = integerMemberType?.LengthOfStringMembers ?? default;
            var isLengthOfString = lengthOfStringMembers.Count > 0;
            if (isLengthOfString) {
              accessText = GetStringLengthAccessor_(lengthOfStringMembers[0], writerName);

              if (lengthOfStringMembers.Count > 1) {
                sw.WriteLine(
                    $"Asserts.AllEqual({string.Join(", ", lengthOfStringMembers.Select(m => GetStringLengthAccessor_(m, writerName)))});");
              }
            }

            var lengthOfSequenceMembers
                = integerMemberType?.LengthOfSequenceMembers ?? default;
            var isLengthOfSequence = lengthOfSequenceMembers.Count > 0;
            if (isLengthOfSequence) {
              accessText =
                  GetSequenceLengthAccessor_(lengthOfSequenceMembers[0]);

              if (lengthOfSequenceMembers.Count > 1) {
                sw.WriteLine(
                    $"Asserts.AllEqual({string.Join(", ", lengthOfSequenceMembers.Select(GetSequenceLengthAccessor_))});");
              }
            }

            if ((isLengthOfString || isLengthOfSequence) &&
                !primitiveType.AsIntegerType().CanAcceptAnInt32()) {
              sw.WriteLine(
                  $"{GetWritePrimitiveText_(
                      SchemaPrimitiveType.INT32,
                      primitiveType.AsNumberType(),
                      accessText,
                      writerName)};");
            } else {
              sw.WriteLine(
                  $"{GetWritePrimitiveText_(primitiveMemberType, accessText, writerName)};");
            }
          } else {
            var needToCast = primitiveType != SchemaPrimitiveType.INT64;

            var castText = "";
            if (needToCast) {
              var castType =
                  SchemaGeneratorUtil.GetTypeName(
                      primitiveType.AsNumberType());
              castText =
                  $".ContinueWith(task => ({castType}) task.Result)";
            }

            var accessChainToSizeOf = integerMemberType?.AccessChainToSizeOf;
            var pointerToAttribute = integerMemberType?.PointerToAttribute;
            string accessText;
            if (accessChainToSizeOf != null) {
              accessText =
                  $"{writerName}.GetSizeOfMemberRelativeToScope(\"{accessChainToSizeOf.Path}\")";
            } else if (pointerToAttribute != null) {
              var accessChain = pointerToAttribute.AccessChainToOtherMember;
              accessText =
                  $"{writerName}.GetPointerToMemberRelativeToScope(\"{accessChain.Path}\")";

              var nullValue = pointerToAttribute.NullValue;
              if (nullValue != null) {
                var escapedRawPath = string.Join(
                    ".",
                    accessChain.RawPath.Split('.').Select(p => p.EscapeKeyword()));
                accessText =
                    $"(this.{escapedRawPath} == null ? Task.FromResult({nullValue.Value}L) : {accessText})";
              }
            } else {
              accessText = $"{writerName}.GetAbsoluteLength()";
            }

            sw.WriteLine(
                $"{writerName}.Write{writeTypeLabel}Delayed({accessText}{castText});");
          }
        });
  }

  private static void WriteString_(
      ISourceWriter sw,
      ISchemaValueMember member,
      string writerName) {
    HandleMemberTracking_(
        sw,
        member,
        writerName,
        () => {
          var stringType =
              Asserts.CastNonnull(member.MemberType as IStringType);
          var memberName = member.Name.EscapeKeyword();

          var encodingType = "";
          if (stringType.EncodingType != StringEncodingType.ASCII) {
            encodingType = $"StringEncodingType.{stringType.EncodingType}";
          }

          var encodingTypeWithComma =
              encodingType.Length > 0 ? $"{encodingType}, " : "";

          if (stringType.LengthSourceType ==
              StringLengthSourceType.NULL_TERMINATED) {
            sw.WriteLine(
                $"{writerName}.WriteStringNT({encodingTypeWithComma}this.{memberName});");
          } else if (stringType.LengthSourceType ==
                     StringLengthSourceType.CONST) {
            sw.WriteLine(
                $"{writerName}.WriteStringWithExactLength({encodingTypeWithComma}this.{memberName}, {stringType.ConstLength});");
          } else if (stringType.LengthSourceType ==
                     StringLengthSourceType.IMMEDIATE_VALUE) {
            var immediateLengthType = stringType.ImmediateLengthType;

            var needToCast = !immediateLengthType.CanAcceptAnInt32();

            var castText = "";
            if (needToCast) {
              var castType = immediateLengthType.GetTypeName();
              castText = $"({castType}) ";
            }

            var accessText = stringType.EncodingType == StringEncodingType.ASCII
                ? $"this.{memberName}.Length"
                : $"StringEncodingType.{stringType.EncodingType}.GetByteCount(this.{memberName}, {writerName}.Endianness)";

            var writeType = stringType.ImmediateLengthType.GetIntLabel();
            sw.WriteLine(
                  $"{writerName}.Write{writeType}({castText}{accessText});")
              .WriteLine(
                  $"{writerName}.WriteString({encodingTypeWithComma}this.{memberName});");
          } else {
            sw.WriteLine(
                $"{writerName}.WriteString({encodingTypeWithComma}this.{memberName});");
          }
        });
  }

  private static void WriteContainer_(
      ISourceWriter sw,
      IContainerMemberType containerMemberType,
      ISchemaValueMember member,
      string writerName) {
    var memberName = member.Name.EscapeKeyword();
    var isChild = containerMemberType.IsChild;
    var isNullable = containerMemberType.IsNullable;
    var isStruct = containerMemberType.IsStruct;

    if (isNullable && member.IfBoolean == null && member.Section == null) {
      HandleMemberTracking_(
          sw,
          member,
          writerName,
          () => {
            if (!isChild) {
              sw.WriteLine($"this.{memberName}?.Write({writerName});");
              return;
            }

            sw.EnterBlock($"if (this.{memberName} != null)");
            if (isStruct) {
              sw.WriteLine($"var value = this.{memberName}.Value;")
                .WriteLine("value.Parent = this;")
                .WriteLine($"value.Write({writerName});");
            } else {
              sw.WriteLine($"this.{memberName}.Parent = this;")
                .WriteLine($"this.{memberName}.Write({writerName});");
            }
            sw.ExitBlock();
          });
      return;
    }

    var memberAccessor =
        isNullable && isStruct ? $"this.{memberName}.Value" : $"this.{memberName}";

    if (!isStruct) {
      if (isChild) {
        sw.WriteLine($"{memberAccessor}.Parent = this;");
      }

      HandleMemberTracking_(
          sw,
          member,
          writerName,
          () => sw.WriteLine($"{memberAccessor}.Write({writerName});"));
      return;
    }

    HandleMemberTracking_(
        sw,
        member,
        writerName,
        () => {
          if (isChild) {
            sw.EnterBlock()
              .WriteLine($"var value = {memberAccessor};")
              .WriteLine("value.Parent = this;")
              .WriteLine($"value.Write({writerName});")
              .ExitBlock();
          } else {
            sw.WriteLine($"{memberAccessor}.Write({writerName});");
          }
        });
  }

  private static void WriteUnionTagSyncs_(
      ISourceWriter sw,
      IBinarySchemaContainer container) {
    foreach (var member in container.Members.OfType<ISchemaValueMember>()) {
      if (member.IsSkipped ||
          member.MemberType is not IUnionMemberType unionMemberType) {
        continue;
      }

      var memberName = member.Name.EscapeKeyword();
      var tagAccessor =
          $"this.{FormatEscapedMemberPath_(unionMemberType.AccessChainToTag.Path)}";
      var hasNullCase = unionMemberType.Cases.Any(c => c.IsNullCase);
      var needsNullGuard = member.MemberType.IsNullable && !hasNullCase;

      if (needsNullGuard) {
        sw.EnterBlock($"if (this.{memberName} != null)");
      }

      sw.EnterBlock($"{tagAccessor} = this.{memberName} switch");

      foreach (var group in unionMemberType.Cases
                                           .Where(c => !c.IsNullCase)
                                           .GroupBy(
                                               c => c.NonNullableTargetQualifiedName)) {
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
      sw.WriteLine("};");

      if (needsNullGuard) {
        sw.ExitBlock();
      }
    }
  }

  private static void WriteUnion_(
      ISourceWriter sw,
      IUnionMemberType unionMemberType,
      ISchemaValueMember member,
      string writerName) {
    var memberName = member.Name.EscapeKeyword();
    var hasNullCase = unionMemberType.Cases.Any(c => c.IsNullCase);

    HandleMemberTracking_(
        sw,
        member,
        writerName,
        () => {
          sw.EnterBlock($"switch (this.{memberName})");
          foreach (var unionCase in unionMemberType.Cases
                                                 .Where(c => !c.IsNullCase)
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

  private static string FormatEscapedMemberPath_(string path)
    => string.Join(".", path.Split('.').Select(p => p.EscapeKeyword()));

  private static void WriteKnownStruct_(
      ISourceWriter sw,
      IKnownStructMemberType knownStructMemberType,
      ISchemaValueMember member,
      string writerName) {
    HandleMemberTracking_(
        sw,
        member,
        writerName,
        () => {
          var accessText = $"this.{member.Name.EscapeKeyword()}";
          if (knownStructMemberType.IsNullable) {
            accessText += ".Value";
          }

          var knownStructName
              = SchemaGeneratorUtil.GetKnownStructName(
                  knownStructMemberType.KnownStruct);
          sw.WriteLine($"{writerName}.Write{knownStructName}({accessText});");
        });
  }

  private static void WriteArray_(
      ISourceWriter sw,
      ISchemaValueMember member,
      string writerName,
      IReadOnlyDictionary<string, string> sectionVarMap) {
    var sequenceMemberType =
        Asserts.CastNonnull(member.MemberType as ISequenceMemberType);
    if (sequenceMemberType.LengthSourceType !=
        SequenceLengthSourceType.READ_ONLY) {
      var isImmediate =
          sequenceMemberType.LengthSourceType ==
          SequenceLengthSourceType.IMMEDIATE_VALUE;

      if (isImmediate) {
        var arrayLengthName = sequenceMemberType.LengthName;
        var arrayLengthAccessor = $"this.{member.Name.EscapeKeyword()}.{arrayLengthName}";

        sw.WriteLine(
            $"{GetWritePrimitiveText_(SchemaPrimitiveType.INT32, sequenceMemberType.ImmediateLengthType.AsNumberType(), arrayLengthAccessor, writerName)};");
      }
    }

    WriteIntoArray_(sw, member, writerName, sectionVarMap);
  }

  private static void WriteIntoArray_(ISourceWriter sw,
                                      ISchemaValueMember member,
                                      string writerName,
                                      IReadOnlyDictionary<string, string> sectionVarMap) {
    HandleMemberTracking_(
        sw,
        member,
        writerName,
        () => {
          var sequenceMemberType =
              Asserts.CastNonnull(member.MemberType as ISequenceMemberType);
          var sequenceType = sequenceMemberType.SequenceType;
          var memberName = member.Name.EscapeKeyword();

          if (sequenceType.IsISequence()) {
            sw.WriteLine($"this.{memberName}.Write({writerName});");
            return;
          }

          if (sequenceMemberType.PointersToElements is {
                  IsReadOnly: false
              } pointersToElements) {
            WritePointersToElementsArray_(
                sw,
                sequenceMemberType,
                member,
                pointersToElements,
                writerName,
                sectionVarMap);
            return;
          }

          var elementType =
              sequenceMemberType.ElementType;
          if (elementType is IGenericMemberType
              genericElementType) {
            elementType = genericElementType
                .ConstraintType;
          }

          if (TryToWriteManyIntoArrayAtOnce_(sw, sequenceMemberType, member, writerName)) {
            return;
          }

          if (elementType is IPrimitiveMemberType primitiveElementType) {
            // Primitives that *do* need to be cast have to be written individually.
            var arrayLengthName = sequenceMemberType.LengthName;
            sw.EnterBlock(
                  $"for (var i = 0; i < this.{memberName}.{arrayLengthName}; ++i)")
              .WriteLine(
                  $"{GetWritePrimitiveText_(primitiveElementType, $"this.{memberName}[i]", writerName)};")
              .ExitBlock();
            return;
          }

          if (elementType is IContainerMemberType containerElementType) {
            var isStruct = containerElementType.IsStruct;
            var isIndexed = containerElementType.IsIndexed;
            var isChild = containerElementType.IsChild;

            if (!isIndexed && !(isStruct && isChild)) {
              sw.EnterBlock($"foreach (var e in this.{memberName})");

              if (isChild) {
                sw.WriteLine("e.Parent = this;");
              }

              sw.WriteLine($"e.Write({writerName});")
                .ExitBlock();
            } else {
              var arrayLengthName = sequenceMemberType.LengthName;
              sw.EnterBlock(
                    $"for (var i = 0; i < this.{memberName}.{arrayLengthName}; ++i)")
                .WriteLine($"var e = this.{memberName}[i];");

              if (isChild) {
                sw.WriteLine("e.Parent = this;");
              }

              if (isIndexed) {
                sw.WriteLine("e.Index = i;");
              }

              sw.WriteLine($"e.Write({writerName});")
                .ExitBlock();
            }
            return;
          }

          // Anything that makes it down here probably isn't meant to be written.
          throw new NotImplementedException();
        });
  }

  private static void WritePointersToElementsArray_(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member,
      PointersToElementsModel pointersToElements,
      string writerName,
      IReadOnlyDictionary<string, string> sectionVarMap) {
    var elementType = sequenceMemberType.ElementType;
    if (elementType is IGenericMemberType genericElementType) {
      elementType = genericElementType.ConstraintType;
    }

    var memberName = member.Name.EscapeKeyword();
    var arrayLengthName = sequenceMemberType.LengthName;
    var ptrIntType = pointersToElements.PointerType;
    var ptrLabel = SchemaGeneratorUtil.GetIntLabel(ptrIntType);
    var ptrCastType =
        SchemaGeneratorUtil.GetTypeName(ptrIntType.AsNumberType());
    var isNullableElement =
        pointersToElements.NullValue != null || (elementType?.IsNullable ?? false);
    var isValueTypeElement =
        elementType is IPrimitiveMemberType or IKnownStructMemberType
            or IContainerMemberType { IsStruct: true };
    var ptrsVar = $"_ptrs_{memberName}";

    sw.EnterBlock();
    sw.WriteLine(
        $"var {ptrsVar} = new TaskCompletionSource<long>[this.{memberName}.{arrayLengthName}];");

    sw.EnterBlock(
        $"for (var i = 0; i < this.{memberName}.{arrayLengthName}; ++i)");
    var delayedPtrExpr = ptrIntType == SchemaIntegerType.INT64
        ? "_tcs.Task"
        : $"_tcs.Task.ContinueWith(t => ({ptrCastType}) t.Result)";
    if (isNullableElement) {
      var nullValue = pointersToElements.NullValue ?? 0L;
      var isUnsigned = ptrIntType is SchemaIntegerType.BYTE
          or SchemaIntegerType.UINT16
          or SchemaIntegerType.UINT24
          or SchemaIntegerType.UINT32
          or SchemaIntegerType.UINT64;
      var nullExpr = ptrIntType == SchemaIntegerType.INT64
          ? $"Task.FromResult({nullValue}L)"
          : nullValue < 0 && isUnsigned
              ? $"Task.FromResult(unchecked(({ptrCastType}) ({nullValue}L)))"
              : $"Task.FromResult(({ptrCastType}) ({nullValue}L))";
      sw.EnterBlock($"if (this.{memberName}[i] == null)");
      sw.WriteLine($"{writerName}.Write{ptrLabel}Delayed({nullExpr});");
      sw.ExitBlock();
      sw.EnterBlock("else");
      sw.WriteLine("var _tcs = new TaskCompletionSource<long>();");
      sw.WriteLine($"{ptrsVar}[i] = _tcs;");
      sw.WriteLine($"{writerName}.Write{ptrLabel}Delayed({delayedPtrExpr});");
      sw.ExitBlock();
    } else {
      sw.WriteLine("var _tcs = new TaskCompletionSource<long>();");
      sw.WriteLine($"{ptrsVar}[i] = _tcs;");
      sw.WriteLine($"{writerName}.Write{ptrLabel}Delayed({delayedPtrExpr});");
    }
    sw.ExitBlock();

    sw.EnterBlock(
        $"for (var i = 0; i < this.{memberName}.{arrayLengthName}; ++i)");
    if (isNullableElement && isValueTypeElement) {
      sw.WriteLine($"var _nullableElem = this.{memberName}[i];");
      sw.EnterBlock("if (_nullableElem == null)");
      sw.WriteLine("continue;");
      sw.ExitBlock();
      sw.WriteLine("var e = _nullableElem.Value;");
    } else {
      sw.WriteLine($"var e = this.{memberName}[i];");
      if (isNullableElement) {
        sw.EnterBlock("if (e == null)");
        sw.WriteLine("continue;");
        sw.ExitBlock();
      }
    }

    sw.WriteLine($"var _tcs = {ptrsVar}[i];");
    var isIndexed = elementType is IContainerMemberType { IsIndexed: true };
    var hasSection = member.Section is { };
    if (hasSection && isIndexed) {
      sw.WriteLine("var _idx = i;");
    }

    if (hasSection) {
      var section = member.Section!.Value;
      var sectionVar = sectionVarMap[section.Name];
      sw.EnterBlock($"{sectionVar}.Add(() =>");
      if (section.Align > 1) {
        sw.WriteLine($"{writerName}.Align({section.Align});");
      }
      if (member.Endianness != null) {
        sw.WriteLine(
            $"{writerName}.PushMemberEndianness({SchemaGeneratorUtil.GetEndiannessName(member.Endianness.Value)});");
      }
    }

    sw.WriteLine(
        $"{writerName}.GetLocalPosition().ContinueWith(t => _tcs.SetResult(t.Result), TaskContinuationOptions.ExecuteSynchronously);");

    var idxExpr = hasSection ? "_idx" : "i";
    switch (elementType) {
      case IPrimitiveMemberType primitiveElementType: {
        sw.WriteLine(
            $"{GetWritePrimitiveText_(primitiveElementType, "e", writerName)};");
        break;
      }
      case IKnownStructMemberType knownStructElementType: {
        var knownStructName = SchemaGeneratorUtil.GetKnownStructName(
            knownStructElementType.KnownStruct);
        sw.WriteLine($"{writerName}.Write{knownStructName}(e);");
        break;
      }
      case IStringType stringElementType: {
        var encodingType = stringElementType.EncodingType != StringEncodingType.ASCII
            ? $"StringEncodingType.{stringElementType.EncodingType}"
            : "";
        var encodingTypeWithComma =
            encodingType.Length > 0 ? $"{encodingType}, " : "";
        if (stringElementType.LengthSourceType ==
            StringLengthSourceType.NULL_TERMINATED) {
          sw.WriteLine($"{writerName}.WriteStringNT({encodingTypeWithComma}e);");
        } else if (stringElementType.LengthSourceType ==
                   StringLengthSourceType.CONST) {
          sw.WriteLine(
              $"{writerName}.WriteStringWithExactLength({encodingTypeWithComma}e, {stringElementType.ConstLength});");
        } else if (stringElementType.LengthSourceType ==
                   StringLengthSourceType.IMMEDIATE_VALUE) {
          var immediateLengthType = stringElementType.ImmediateLengthType;
          var castText = !immediateLengthType.CanAcceptAnInt32()
              ? $"({immediateLengthType.GetTypeName()}) "
              : "";
          var accessText = stringElementType.EncodingType == StringEncodingType.ASCII
              ? "e.Length"
              : $"StringEncodingType.{stringElementType.EncodingType}.GetByteCount(e, {writerName}.Endianness)";
          var writeLenMethod = immediateLengthType.GetIntLabel();
          sw.WriteLine($"{writerName}.Write{writeLenMethod}({castText}{accessText});")
            .WriteLine($"{writerName}.WriteString({encodingTypeWithComma}e);");
        } else {
          sw.WriteLine($"{writerName}.WriteString({encodingTypeWithComma}e);");
        }
        break;
      }
      case IContainerMemberType containerElementType: {
        if (containerElementType.IsChild) {
          sw.WriteLine("e.Parent = this;");
        }
        if (containerElementType.IsIndexed) {
          sw.WriteLine($"e.Index = {idxExpr};");
        }
        sw.WriteLine($"e.Write({writerName});");
        break;
      }
      default: {
        throw new NotImplementedException();
      }
    }

    if (hasSection) {
      if (member.Endianness != null) {
        sw.WriteLine($"{writerName}.PopEndianness();");
      }
      sw.WriteLine("});");
    }

    sw.ExitBlock();
    sw.ExitBlock();
  }

  private static bool TryToWriteManyIntoArrayAtOnce_(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member,
      string writerName) {
    if (!SchemaGeneratorUtil.TryToGetSequenceAsSpan(sequenceMemberType,
                                                    member,
                                                    out var spanText)) {
      return false;
    }

    var elementType = sequenceMemberType.ElementType;
    if (elementType is IGenericMemberType
        genericElementType) {
      elementType =
          genericElementType.ConstraintType;
    }

    if (!SchemaGeneratorUtil.TryToGetLabelForMethodWithoutCast(
            elementType!,
            out var label)) {
      return false;
    }

    sw.WriteLine($"{writerName}.Write{label}s({spanText});");
    return true;
  }

  private static string GetStringLengthAccessor_(
      IMemberReference member,
      string writerName) {
    var encodingType = member.StringEncoding;
    var memberName = member.Name.EscapeKeyword();
    if (encodingType == StringEncodingType.ASCII) {
      return member.IsNullable
          ? $"{memberName}?.Length ?? 0"
          : $"{memberName}.Length";
    }

    var byteCountExpr =
        $"StringEncodingType.{encodingType}.GetByteCount({memberName}, {writerName}.Endianness)";
    return member.IsNullable
        ? $"({memberName} != null ? {byteCountExpr} : 0)"
        : byteCountExpr;
  }

  private static string GetSequenceLengthAccessor_(IMemberReference member) {
    var lengthName = member.SequenceLengthName;
    var memberName = member.Name.EscapeKeyword();
    return member.IsNullable
        ? $"{memberName}?.{lengthName} ?? 0"
        : $"{memberName}.{lengthName}";
  }

  private static string GetWritePrimitiveText_(
      IPrimitiveMemberType primitiveMemberType,
      string accessText,
      string writerName)
    => GetWritePrimitiveText_(
        primitiveMemberType.UseAltFormat,
        primitiveMemberType.PrimitiveType,
        primitiveMemberType.AltFormat.AsPrimitiveType(),
        accessText,
        writerName);

  private static string GetWritePrimitiveText_(
      bool useAltFormat,
      SchemaPrimitiveType primitiveType,
      SchemaPrimitiveType altFormat,
      string accessText,
      string writerName) {
    var writeType = useAltFormat ? altFormat : primitiveType;
    var writeMethod =
        $"{writerName}.Write{SchemaGeneratorUtil.GetPrimitiveLabel(writeType)}";

    bool needToCast = false;
    if (primitiveType == SchemaPrimitiveType.BOOLEAN) {
      accessText = $"{accessText} ? 1 : 0";
      needToCast = !altFormat.AsIntegerType().CanAcceptAnInt32();
      if (needToCast) {
        accessText = $"({accessText})";
      }
    } else if (useAltFormat) {
      needToCast = primitiveType != altFormat.GetUnderlyingPrimitiveType();
    }

    var castText = "";
    if (needToCast) {
      var castType =
          SchemaGeneratorUtil.GetTypeName(writeType.AsNumberType());
      castText = $"({castType}) ";
    }


    return $"{writeMethod}({castText}{accessText})";
  }


  private static string GetWritePrimitiveText_(
      SchemaPrimitiveType srcType,
      SchemaNumberType dstType,
      string accessText,
      string writerName) {
    var dstPrimitiveType = dstType.AsPrimitiveType();
    var writeType = SchemaGeneratorUtil.GetPrimitiveLabel(dstPrimitiveType);
    var writeMethod = $"{writerName}.Write{writeType}";

    bool needToCast;
    if (srcType == SchemaPrimitiveType.BOOLEAN) {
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