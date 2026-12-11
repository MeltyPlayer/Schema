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
          ProvideCodegenHelper.WriteInjectAssignments(sw, container, WRITER);
          WriteUnionTagSyncs_(sw, container);
          sw.WriteLine($"{WRITER}.PushContainerScope();");
          ProvideCodegenHelper.WriteProvideContainerBegin(
              sw,
              container,
              WRITER,
              alreadyInTry: true);
          sw.EnterBlock("try");
          HandleSteps_(sw, steps, WRITER);
          sw.ExitBlock();
          sw.EnterBlock("finally");
          ProvideCodegenHelper.WriteProvideContainerEnd(
              sw,
              container,
              WRITER,
              keepTryOpen: true);
          sw.WriteLine($"{WRITER}.PopContainerScope();");
          sw.ExitBlock();
          sw.ExitBlock();

          // TODO: Handle fancier cases here

          // type
          sw.ExitBlock();
        });

    var generatedCode = sb.ToString();
    return generatedCode;
  }

    private static void HandleSteps_(
      ISourceWriter sw,
      IEnumerable<IBinaryStep> steps,
      string writerName) {
    foreach (var step in steps) {
      HandleStep_(sw, step, writerName);
    }
  }

  private static void HandleStep_(
      ISourceWriter sw,
      IBinaryStep step,
      string writerName) {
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
            writerName);
        break;
      }
      case IfBinarySteps ifBinarySteps: {
        var ifAttribute = ifBinarySteps.Attribute;
        var member = ifBinarySteps.Member;
        var memberName = member.Name.EscapeKeyword();
        var shouldSkipWhenNull = member.MemberType.IsNullable;
        if (ifAttribute.SourceType == IfSourceType.IMMEDIATE_VALUE) {
          sw.WriteLine(
              $"{GetWritePrimitiveText_(SchemaPrimitiveType.BOOLEAN, ifAttribute.ImmediateBooleanType.AsNumberType(), $"this.{memberName} != null", writerName)};");
        }

        if (shouldSkipWhenNull) {
          sw.EnterBlock($"if (this.{memberName} != null)");
        }

        HandleSteps_(sw, ifBinarySteps.TrueChildren, writerName);

        if (shouldSkipWhenNull) {
          sw.ExitBlock();
        }

        break;
      }
      case LocalSpaceBinaryStep localSpaceBinaryStep: {
        sw.WriteLine($"{writerName}.PushPositionScope();");
        HandleSteps_(sw, localSpaceBinaryStep.Children, writerName);
        sw.WriteLine($"{writerName}.PopPositionScope();");
        break;
      }
      case ContainerEndiannessBinaryStep containerEndiannessBinaryStep: {
        var endianness = containerEndiannessBinaryStep.Endianness;
        sw.WriteLine(
            $"{writerName}.PushContainerEndianness({SchemaGeneratorUtil.GetEndiannessName(endianness)});");
        HandleSteps_(sw,
                     containerEndiannessBinaryStep.Children,
                     writerName);
        sw.WriteLine($"{writerName}.PopEndianness();");
        break;
      }
      case MemberEndiannessBinaryStep memberEndiannessBinaryStep: {
        var endianness = memberEndiannessBinaryStep.Endianness;
        sw.WriteLine(
            $"{writerName}.PushMemberEndianness({SchemaGeneratorUtil.GetEndiannessName(endianness)});");
        HandleSteps_(sw,
                     memberEndiannessBinaryStep.Children,
                     writerName);
        sw.WriteLine($"{writerName}.PopEndianness();");
        break;
      }
      case PushSectionScopeBinaryStep pushSectionScopeBinaryStep: {
        sw.WriteLine(
            $"{writerName}.PushQueueScope({FormatStringLiteral_(pushSectionScopeBinaryStep.SectionName)});");
        break;
      }
      case SectionBinaryStep sectionBinaryStep: {
        var sectionNameLit = FormatStringLiteral_(sectionBinaryStep.SectionName);
        var member = sectionBinaryStep.Member;
        var memberName = member.Name.EscapeKeyword();
        var needsNullGuard = member.MemberType.IsNullable &&
                             member.If == null;
        if (needsNullGuard) {
          sw.EnterBlock($"if (this.{memberName} != null)");
        }

        var sharedVar = $"_shared_{member.Name.TrimStart('@')}";
        if (member.IsShared) {
          sw.EnterBlock(
              $"if ({writerName}.TryBeginSharedWrite(this.{memberName}, out var {sharedVar}))");
        }

        var innerWriterName = GetInnerSectionWriterName_(writerName);
        sw.EnterBlock($"{writerName}.DeferToQueue({sectionNameLit}, {innerWriterName} =>");
        HandleSteps_(sw, sectionBinaryStep.Children, innerWriterName);
        sw.WriteLine("});");

        if (member.IsShared) {
          sw.ExitBlock();
          sw.EnterBlock("else");
          sw.WriteLine(
              $"{writerName}.MarkSharedMember(\"{member.Name}\", {sharedVar});");
          sw.ExitBlock();
        }

        if (needsNullGuard) {
          sw.ExitBlock();
        }
        break;
      }
      case EmitSectionBinaryStep emitSectionBinaryStep: {
        sw.WriteLine(
            $"{writerName}.PopAndEmitQueueScope({FormatStringLiteral_(emitSectionBinaryStep.SectionName)});");
        break;
      }
      case ScopedSizeBinaryStep scopedSizeBinaryStep: {
        var attr = scopedSizeBinaryStep.Attribute;
        if (attr.Method == ScopedSizeType.IMMEDIATE_VALUE) {
          var sizeType = attr.SizeType;
          var sizePatchVar = $"_sizePatch_{writerName}";
          var subSizeVar = $"_subSize_{writerName}";
          var resolvedExpr = attr.SizeOffset == 0
              ? subSizeVar
              : $"{subSizeVar} - ({attr.SizeOffset})";

          sw.EnterBlock();
          sw.WriteLine(
              $"var {sizePatchVar} = {writerName}.ReservePatch(SchemaIntegerType.{sizeType});");
          sw.EnterBlock(
              $"var {subSizeVar} = {writerName}.ScopedWrite(() =>");
          HandleSteps_(sw, scopedSizeBinaryStep.Children, writerName);
          sw.WriteLine("});");
          sw.WriteLine(
              $"{writerName}.ResolvePatch({sizePatchVar}, {resolvedExpr});");
          sw.ExitBlock();
        } else if (attr.Method == ScopedSizeType.CONST_SIZE) {
          var subSizeVar = $"_subSize_{writerName}";
          sw.EnterBlock();
          sw.EnterBlock(
              $"var {subSizeVar} = {writerName}.ScopedWrite(() =>");
          HandleSteps_(sw, scopedSizeBinaryStep.Children, writerName);
          sw.WriteLine("});");
          sw.WriteLine($"Asserts.True({subSizeVar} <= {attr.ConstSize});");
          sw.EnterBlock($"if ({subSizeVar} < {attr.ConstSize})");
          sw.WriteLine(
              $"{writerName}.WriteZeros((uint) ({attr.ConstSize} - {subSizeVar}));");
          sw.ExitBlock();
          sw.ExitBlock();
        } else {
          HandleSteps_(sw, scopedSizeBinaryStep.Children, writerName);
        }
        break;
      }
      case MemberBinaryStep memberBinaryStep: {
        if (memberBinaryStep.Member is ISchemaValueMember valueMmeber) {
          WriteValueMember_(sw, valueMmeber, writerName);
        } else if (memberBinaryStep.Member is ISchemaMethodMember {
                       IsWriteLogic: true
                   }) {
          sw.WriteLine(
              $"this.{memberBinaryStep.Member.Name.EscapeKeyword()}({writerName});");
        }
        break;
      }
      case ProvideBinaryStep provideBinaryStep: {
        ProvideCodegenHelper.WriteProvideStep(sw, provideBinaryStep, writerName);
        break;
      }
      case ClearMemberBinaryStep: {
        // (Skip.)
        break;
      }
      default: throw new ArgumentOutOfRangeException(nameof(step));
    }
  }

  private static string FormatStringLiteral_(string text)
    => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(
        text,
        quote: true);

  private static string GetInnerSectionWriterName_(string writerName)
    => writerName == WRITER ? "_bw" : $"_{writerName}";

  private static void WriteValueMember_(
      ISourceWriter sw,
      ISchemaValueMember member,
      string writerName) {
    if (member.IsSkipped) {
      return;
    }

    if (member.IsPosition) {
      sw.WriteLine($"{writerName}.MarkStartOfMember(\"{member.Name}\");");
      sw.WriteLine($"{writerName}.MarkEndOfMember();");
      return;
    }

    var memberType = member.MemberType;
    if (memberType is IGenericMemberType genericMemberType) {
      memberType = genericMemberType.ConstraintType;
    }

    var isPointersToElements =
        memberType is ISequenceMemberType { PointersToElements: not null };
    var hasSectionWrapper = member.SectionName != null && !isPointersToElements;
    var wrapInlineShared = member.IsShared && !hasSectionWrapper && !isPointersToElements;
    var wrapSectionShared = member.IsShared && hasSectionWrapper;
    var shouldSkipWhenNull = member.MemberType.IsNullable &&
                             (member.MemberType is not IContainerMemberType ||
                              wrapInlineShared) &&
                             member.If == null &&
                             member.SectionName == null;
    if (shouldSkipWhenNull) {
      sw.EnterBlock($"if (this.{member.Name.EscapeKeyword()} != null)");
    }

    var sharedVar = $"_shared_{member.Name.TrimStart('@')}";
    if (wrapInlineShared) {
      sw.EnterBlock(
          $"if ({writerName}.TryBeginSharedWrite(this.{member.Name.EscapeKeyword()}, out var {sharedVar}))");
      sw.WriteLine($"{writerName}.BeginSharedWrite({sharedVar});");
    } else if (wrapSectionShared) {
      sw.WriteLine($"{writerName}.BeginSharedWrite({sharedVar});");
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
        WriteArray_(sw, member, writerName);
        break;
      }
      default:
        // Anything that makes it down here probably isn't meant to be read.
        throw new NotImplementedException();
    }

    if (wrapInlineShared) {
      sw.WriteLine($"{writerName}.EndSharedWrite({sharedVar});");
      sw.ExitBlock();
      sw.EnterBlock("else");
      sw.WriteLine(
          $"{writerName}.MarkSharedMember(\"{member.Name}\", {sharedVar});");
      sw.ExitBlock();
    } else if (wrapSectionShared) {
      sw.WriteLine($"{writerName}.EndSharedWrite({sharedVar});");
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
    sw.WriteLine($"{writerName}.MarkStartOfMember(\"{member.Name}\");");
    handler();
    sw.WriteLine($"{writerName}.MarkEndOfMember();");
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
            var valueAccess = member.MemberType.IsNullable
                ? $"this.{memberName}.Value"
                : $"this.{memberName}";
            sw.WriteLine(
                $"{GetWritePrimitiveText_(
                    SchemaPrimitiveType.UINT32,
                    fixedPoint.IntegerType.AsNumberType(),
                    $"BitLogic.Convert{target}ToFixedPoint({valueAccess}, {fixedPoint.SignBits}, {fixedPoint.IntegerBits}, {fixedPoint.FractionBits})",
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
                (useAltFormat || primitiveType != SchemaPrimitiveType.ENUM) &&
                !writeType.AsIntegerType().CanAcceptAnInt32()) {
              sw.WriteLine(
                  $"{GetWritePrimitiveText_(
                      SchemaPrimitiveType.INT32,
                      useAltFormat ? altFormat : primitiveType.AsNumberType(),
                      accessText,
                      writerName)};");
            } else {
              sw.WriteLine(
                  $"{GetWritePrimitiveText_(primitiveMemberType, accessText, writerName)};");
            }
          } else {
            var writeIntType = writeType.AsIntegerType();
            var accessChainToSizeOf = integerMemberType?.AccessChainToSizeOf;
            var pointerToAttribute = integerMemberType?.PointerToAttribute;
            if (accessChainToSizeOf != null) {
              var hopsArg = accessChainToSizeOf.ParentScopeHops > 0
                  ? $", {accessChainToSizeOf.ParentScopeHops}"
                  : "";
              sw.WriteLine(
                  $"{writerName}.WriteSizeOfMemberRelativeToScope(SchemaIntegerType.{writeIntType}, {FormatStringLiteral_(accessChainToSizeOf.Path)}{hopsArg});");
            } else if (pointerToAttribute != null) {
              var accessChain = pointerToAttribute.AccessChainToOtherMember;
              var targetHops = accessChain.ParentScopeHops;
              var hopsArg = targetHops > 0 ? $", {targetHops}" : "";
              string nonNullCall;
              if (pointerToAttribute.SelfRelative) {
                nonNullCall =
                    $"{writerName}.WritePointerToMemberRelativeToSelf(SchemaIntegerType.{writeIntType}, {FormatStringLiteral_(accessChain.Path)}{hopsArg});";
              } else if (pointerToAttribute.AccessChainToBaseMember is { } baseChain) {
                nonNullCall =
                    $"{writerName}.WritePointerToMemberRelativeToMember(SchemaIntegerType.{writeIntType}, {FormatStringLiteral_(accessChain.Path)}, {targetHops}, {FormatStringLiteral_(baseChain.Path)}, {baseChain.ParentScopeHops});";
              } else if (pointerToAttribute.BaseQueue is { } baseQueue) {
                nonNullCall =
                    $"{writerName}.WritePointerToMemberRelativeToQueue(SchemaIntegerType.{writeIntType}, {FormatStringLiteral_(accessChain.Path)}, {targetHops}, {FormatStringLiteral_(baseQueue)});";
              } else {
                nonNullCall =
                    $"{writerName}.WritePointerToMemberRelativeToScope(SchemaIntegerType.{writeIntType}, {FormatStringLiteral_(accessChain.Path)}{hopsArg});";
              }

              var nullValue = pointerToAttribute.NullValue;
              if (nullValue != null) {
                var escapedRawPath = string.Join(
                    ".",
                    accessChain.RawPath.Split('.').Select(p => p.EscapeKeyword()));
                sw.EnterBlock($"if (this.{escapedRawPath} == null)");
                sw.WriteLine(
                    $"{GetNullWritePrimitiveText_(writeIntType, nullValue.Value, writerName)};");
                sw.ExitBlock();
                sw.EnterBlock("else");
                sw.WriteLine(nonNullCall);
                sw.ExitBlock();
              } else {
                sw.WriteLine(nonNullCall);
              }
            } else {
              sw.WriteLine(
                  $"{writerName}.WriteSizeOfStream(SchemaIntegerType.{writeIntType});");
            }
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
              StringLengthType.NULL_TERMINATED) {
            sw.WriteLine(
                $"{writerName}.WriteStringNT({encodingTypeWithComma}this.{memberName});");
          } else if (stringType.LengthSourceType ==
                     StringLengthType.TERMINATED_BY) {
            var charLiteral =
                Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(
                    stringType.Terminator,
                    true);
            sw.WriteLine(
                $"{writerName}.WriteString(StringEncodingType.{stringType.EncodingType}, this.{memberName});");
            sw.WriteLine(
                $"{writerName}.WriteChar(StringEncodingType.{stringType.EncodingType}, {charLiteral});");
          } else if (stringType.LengthSourceType ==
                     StringLengthType.CONST) {
            sw.WriteLine(
                $"{writerName}.WriteStringWithExactLength({encodingTypeWithComma}this.{memberName}, {stringType.ConstLength});");
          } else if (stringType.LengthSourceType ==
                     StringLengthType.IMMEDIATE_VALUE) {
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

    if (isNullable && member.If == null && member.SectionName == null) {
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
          $"this.{FormatEscapedMemberPath_(unionMemberType.AccessChainToTag.RawPath)}";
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
      string writerName) {
    var sequenceMemberType =
        Asserts.CastNonnull(member.MemberType as ISequenceMemberType);
    if (sequenceMemberType.LengthSourceType !=
        SequenceLengthType.READ_ONLY) {
      var isImmediate =
          sequenceMemberType.LengthSourceType ==
          SequenceLengthType.IMMEDIATE_VALUE;

      if (isImmediate) {
        var arrayLengthName = sequenceMemberType.LengthName;
        var arrayLengthAccessor = $"this.{member.Name.EscapeKeyword()}.{arrayLengthName}";

        sw.WriteLine(
            $"{GetWritePrimitiveText_(SchemaPrimitiveType.INT32, sequenceMemberType.ImmediateLengthType.AsNumberType(), arrayLengthAccessor, writerName)};");
      }
    }

    WriteIntoArray_(sw, member, writerName);
  }

  private static void WriteIntoArray_(ISourceWriter sw,
                                      ISchemaValueMember member,
                                      string writerName) {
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
                writerName);
            return;
          }

          var elementType =
              sequenceMemberType.ElementType;
          if (elementType is IGenericMemberType
              genericElementType) {
            elementType = genericElementType
                .ConstraintType;
          }

          if (sequenceMemberType.Until is { IncludeTerminator: true } inclusiveUntil) {
            var arrayLengthName = sequenceMemberType.LengthName;
            sw.EnterBlock();
            sw.WriteLine(
                $"Asserts.True(this.{memberName}.{arrayLengthName} > 0);");
            sw.WriteLine(
                $"var _last = this.{memberName}[this.{memberName}.{arrayLengthName} - 1];");
            string lastCondExpr;
            if (inclusiveUntil.IsPredicate) {
              var predTarget = inclusiveUntil.IsPredicateStatic
                  ? inclusiveUntil.PredicateName!
                  : $"this.{inclusiveUntil.PredicateName}";
              var argPrefix = inclusiveUntil.IsPredicateByIn ? "in " : "";
              lastCondExpr = $"{predTarget}({argPrefix}_last)";
            } else {
              var sentinel = inclusiveUntil.SentinelLiteral!;
              if (sentinel.EndsWith(".NaN", StringComparison.Ordinal)) {
                var nanMethod =
                    sentinel.StartsWith("double.", StringComparison.Ordinal)
                        ? "double.IsNaN"
                        : "float.IsNaN";
                lastCondExpr = $"{nanMethod}(_last)";
              } else {
                lastCondExpr = $"_last == {sentinel}";
              }
            }
            sw.WriteLine($"Asserts.True({lastCondExpr});");
            sw.ExitBlock();
          }

          void WriteAllElements_() {
            if (TryToWriteManyIntoArrayAtOnce_(
                    sw,
                    sequenceMemberType,
                    member,
                    writerName)) {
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

            if (elementType is IKnownStructMemberType knownStructElementType) {
              var knownStructName =
                  SchemaGeneratorUtil.GetKnownStructName(
                      knownStructElementType.KnownStruct);
              sw.EnterBlock($"foreach (var e in this.{memberName})")
                .WriteLine($"{writerName}.Write{knownStructName}(e);")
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

                sw.WriteLine($"e.Write({writerName});");
                sw.ExitBlock();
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

                sw.WriteLine($"e.Write({writerName});");
                sw.ExitBlock();
              }
              return;
            }

            // Anything that makes it down here probably isn't meant to be written.
            throw new NotImplementedException();
          }

          WriteAllElements_();

          if (sequenceMemberType.Until is { IncludeTerminator: false } exclusiveUntil) {
            if (!exclusiveUntil.IsPredicate) {
              var primitiveElementType =
                  Asserts.CastNonnull(elementType as IPrimitiveMemberType);
              sw.WriteLine(
                  $"{GetWritePrimitiveText_(primitiveElementType, exclusiveUntil.SentinelLiteral!, writerName)};");
            } else {
              sw.EnterBlock();
              var termExpr = exclusiveUntil.IsTerminatorStatic
                  ? exclusiveUntil.TerminatorName!
                  : $"this.{exclusiveUntil.TerminatorName}";
              if (exclusiveUntil.IsTerminatorMethod) {
                termExpr += "()";
              }
              sw.WriteLine($"var _term = {termExpr};");
              switch (elementType) {
                case IPrimitiveMemberType primitiveElementType: {
                  sw.WriteLine(
                      $"{GetWritePrimitiveText_(primitiveElementType, "_term", writerName)};");
                  break;
                }
                case IKnownStructMemberType knownStructElementType: {
                  var knownStructName =
                      SchemaGeneratorUtil.GetKnownStructName(
                          knownStructElementType.KnownStruct);
                  sw.WriteLine($"{writerName}.Write{knownStructName}(_term);");
                  break;
                }
                case IContainerMemberType containerElementType: {
                  if (containerElementType.IsChild) {
                    sw.WriteLine("_term.Parent = this;");
                  }
                  if (containerElementType.IsIndexed) {
                    sw.WriteLine(
                        $"_term.Index = this.{memberName}.{sequenceMemberType.LengthName};");
                  }
                  sw.WriteLine($"_term.Write({writerName});");
                  break;
                }
                default: {
                  throw new NotImplementedException();
                }
              }
              sw.ExitBlock();
            }
          }
        });
  }

  private static void WritePointersToElementsArray_(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member,
      PointersToElementsModel pointersToElements,
      string writerName) {
    var elementType = sequenceMemberType.ElementType;
    if (elementType is IGenericMemberType genericElementType) {
      elementType = genericElementType.ConstraintType;
    }

    var memberName = member.Name.EscapeKeyword();
    var arrayLengthName = sequenceMemberType.LengthName;
    var ptrIntType = pointersToElements.PointerType;
    var isNullableElement =
        pointersToElements.NullValue != null || (elementType?.IsNullable ?? false);
    var isValueTypeElement =
        elementType is IPrimitiveMemberType or IKnownStructMemberType
            or IContainerMemberType { IsStruct: true };
    var ptrsVar = $"_ptrs_{member.Name.TrimStart('@')}";

    sw.EnterBlock();
    sw.WriteLine(
        $"var {ptrsVar} = new WriterLabel[this.{memberName}.{arrayLengthName}];");

    void WritePointerForLabel() {
      if (pointersToElements.SelfRelative) {
        sw.WriteLine(
            $"{writerName}.WritePointerToLabelRelativeToSelf(SchemaIntegerType.{ptrIntType}, _label);");
      } else if (pointersToElements.BaseChain is { } ptrsBaseChain) {
        sw.WriteLine(
            $"{writerName}.WritePointerToLabelRelativeToMember(SchemaIntegerType.{ptrIntType}, _label, {FormatStringLiteral_(ptrsBaseChain.Path)}, {ptrsBaseChain.ParentScopeHops});");
      } else if (pointersToElements.BaseQueue is { } ptrsBaseQueue) {
        sw.WriteLine(
            $"{writerName}.WritePointerToLabelRelativeToQueue(SchemaIntegerType.{ptrIntType}, _label, {FormatStringLiteral_(ptrsBaseQueue)});");
      } else {
        sw.WriteLine(
            $"{writerName}.WritePointerToLabel(SchemaIntegerType.{ptrIntType}, _label);");
      }
    }

    sw.EnterBlock(
        $"for (var i = 0; i < this.{memberName}.{arrayLengthName}; ++i)");
    if (isNullableElement) {
      var nullValue = pointersToElements.NullValue ?? 0L;
      sw.EnterBlock($"if (this.{memberName}[i] == null)");
      sw.WriteLine($"{GetNullWritePrimitiveText_(ptrIntType, nullValue, writerName)};");
      sw.ExitBlock();
      sw.EnterBlock("else");
      sw.WriteLine($"var _label = {writerName}.CreateLabel();");
      sw.WriteLine($"{ptrsVar}[i] = _label;");
      WritePointerForLabel();
      sw.ExitBlock();
    } else {
      sw.WriteLine($"var _label = {writerName}.CreateLabel();");
      sw.WriteLine($"{ptrsVar}[i] = _label;");
      WritePointerForLabel();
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

    sw.WriteLine($"var _label = {ptrsVar}[i];");
    var isIndexed = elementType is IContainerMemberType { IsIndexed: true };
    var sectionName = member.SectionName;
    var hasSection = sectionName != null;
    if (hasSection && isIndexed) {
      sw.WriteLine("var _idx = i;");
    }

    if (member.IsShared) {
      sw.EnterBlock(
          $"if ({writerName}.TryBeginSharedWrite(e, out var _shared))");
    }

    var elemWriterName = hasSection
        ? GetInnerSectionWriterName_(writerName)
        : writerName;

    if (hasSection) {
      sw.EnterBlock(
          $"{writerName}.DeferToQueue({FormatStringLiteral_(sectionName!)}, {elemWriterName} =>");
      if (member.Endianness != null) {
        sw.WriteLine(
            $"{elemWriterName}.PushMemberEndianness({SchemaGeneratorUtil.GetEndiannessName(member.Endianness.Value)});");
      }
    }

    if (member.IsShared) {
      sw.WriteLine($"{elemWriterName}.BeginSharedWrite(_shared);");
    }

    sw.WriteLine($"{elemWriterName}.MarkLabel(_label);");

    var idxExpr = hasSection ? "_idx" : "i";
    switch (elementType) {
      case IPrimitiveMemberType primitiveElementType: {
        sw.WriteLine(
            $"{GetWritePrimitiveText_(primitiveElementType, "e", elemWriterName)};");
        break;
      }
      case IKnownStructMemberType knownStructElementType: {
        var knownStructName = SchemaGeneratorUtil.GetKnownStructName(
            knownStructElementType.KnownStruct);
        sw.WriteLine($"{elemWriterName}.Write{knownStructName}(e);");
        break;
      }
      case IStringType stringElementType: {
        var encodingType = stringElementType.EncodingType != StringEncodingType.ASCII
            ? $"StringEncodingType.{stringElementType.EncodingType}"
            : "";
        var encodingTypeWithComma =
            encodingType.Length > 0 ? $"{encodingType}, " : "";
        if (stringElementType.LengthSourceType is
            StringLengthType.NULL_TERMINATED or StringLengthType.UNSPECIFIED) {
          sw.WriteLine($"{elemWriterName}.WriteStringNT({encodingTypeWithComma}e);");
        } else if (stringElementType.LengthSourceType ==
                   StringLengthType.TERMINATED_BY) {
          var charLiteral =
              Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(
                  stringElementType.Terminator,
                  true);
          sw.WriteLine(
              $"{elemWriterName}.WriteString(StringEncodingType.{stringElementType.EncodingType}, e);");
          sw.WriteLine(
              $"{elemWriterName}.WriteChar(StringEncodingType.{stringElementType.EncodingType}, {charLiteral});");
        } else if (stringElementType.LengthSourceType ==
                   StringLengthType.CONST) {
          sw.WriteLine(
              $"{elemWriterName}.WriteStringWithExactLength({encodingTypeWithComma}e, {stringElementType.ConstLength});");
        } else if (stringElementType.LengthSourceType ==
                   StringLengthType.IMMEDIATE_VALUE) {
          var immediateLengthType = stringElementType.ImmediateLengthType;
          var castText = !immediateLengthType.CanAcceptAnInt32()
              ? $"({immediateLengthType.GetTypeName()}) "
              : "";
          var accessText = stringElementType.EncodingType == StringEncodingType.ASCII
              ? "e.Length"
              : $"StringEncodingType.{stringElementType.EncodingType}.GetByteCount(e, {elemWriterName}.Endianness)";
          var writeLenMethod = immediateLengthType.GetIntLabel();
          sw.WriteLine($"{elemWriterName}.Write{writeLenMethod}({castText}{accessText});")
            .WriteLine($"{elemWriterName}.WriteString({encodingTypeWithComma}e);");
        } else {
          sw.WriteLine($"{elemWriterName}.WriteString({encodingTypeWithComma}e);");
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
        sw.WriteLine($"e.Write({elemWriterName});");
        break;
      }
      default: {
        throw new NotImplementedException();
      }
    }

    if (member.IsShared) {
      sw.WriteLine($"{elemWriterName}.EndSharedWrite(_shared);");
    }

    if (hasSection) {
      if (member.Endianness != null) {
        sw.WriteLine($"{elemWriterName}.PopEndianness();");
      }
      sw.WriteLine("});");
    }

    if (member.IsShared) {
      sw.ExitBlock();
      sw.EnterBlock("else");
      sw.WriteLine($"{writerName}.AliasLabelToSharedStart(_label, _shared);");
      sw.ExitBlock();
    }

    sw.ExitBlock();
    sw.ExitBlock();
  }

  private static string GetNullWritePrimitiveText_(
      SchemaIntegerType intType,
      long nullValue,
      string writerName) {
    var writeLabel = intType.GetIntLabel();
    if (intType == SchemaIntegerType.INT64) {
      return $"{writerName}.WriteInt64({nullValue}L)";
    }

    var castType = SchemaGeneratorUtil.GetTypeName(intType.AsNumberType());
    var isUnsigned = intType is SchemaIntegerType.BYTE
        or SchemaIntegerType.UINT16
        or SchemaIntegerType.UINT24
        or SchemaIntegerType.UINT32
        or SchemaIntegerType.UINT64;
    var arg = nullValue < 0 && isUnsigned
        ? $"unchecked(({castType}) ({nullValue}L))"
        : $"({castType}) ({nullValue}L)";
    return $"{writerName}.Write{writeLabel}({arg})";
  }

  private static bool TryToWriteManyIntoArrayAtOnce_(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member,
      string writerName) {
    if (!SchemaGeneratorUtil.TryToGetSequenceAsSpan(sequenceMemberType,
                                                    member,
                                                    out var spanText,
                                                    forWrite: true)) {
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
    var memberName = string.Join(
        ".",
        member.Name.Split('.').Select(s => s.EscapeKeyword()));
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
    var memberName = string.Join(
        ".",
        member.Name.Split('.').Select(s => s.EscapeKeyword()));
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