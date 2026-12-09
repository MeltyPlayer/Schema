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
          WriteUnionTagSyncs_(sw, container);
          HandleSteps_(sw, container.ToBinarySteps());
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
      IEnumerable<IBinaryStep> steps) {
    foreach (var step in steps) {
      HandleStep_(sw, step);
    }
  }

  private static void HandleStep_(
      ISourceWriter sw,
      IBinaryStep step) {
    switch (step) {
      case AlignStartBinaryStep alignStartBinaryStep: {
        var alignStart = alignStartBinaryStep.Attribute;
        var valueName = alignStart.Method switch {
            AlignSourceType.CONST        => $"{alignStart.ConstAlign}",
            AlignSourceType.OTHER_MEMBER => $"{alignStart.OtherMember.Name.EscapeKeyword()}"
        };
        sw.WriteLine($"{WRITER}.Align({valueName});");
        break;
      }
      case AlignEndBinaryStep alignEndBinaryStep: {
        var alignEnd = alignEndBinaryStep.Attribute;
        var valueName = alignEnd.Method switch {
            AlignSourceType.CONST => $"{alignEnd.ConstAlign}",
        };
        sw.WriteLine($"{WRITER}.Align({valueName});");
        break;
      }
      case SkipBytesBinaryStep skipBytesStep: {
        sw.WriteLine($"{WRITER}.WriteZeros({skipBytesStep.Count});");
        break;
      }
      case AtPositionBinarySteps atPositionBinarySteps: {
        // (We ignore the at position logic at write time.)
        HandleSteps_(
            sw,
            atPositionBinarySteps.ValidOffsetChildren);
        break;
      }
      case IfBooleanBinarySteps ifBooleanBinarySteps: {
        var ifBoolean = ifBooleanBinarySteps.Attribute;
        var member = ifBooleanBinarySteps.Member;
        var memberName = member.Name.EscapeKeyword();
        var shouldSkipWhenNull = member.MemberType.IsNullable;
        if (ifBoolean.SourceType == IfBooleanSourceType.IMMEDIATE_VALUE) {
          sw.WriteLine(
              $"{GetWritePrimitiveText_(SchemaPrimitiveType.BOOLEAN, ifBoolean.ImmediateBooleanType.AsNumberType(), $"this.{memberName} != null")};");
        }

        if (shouldSkipWhenNull) {
          sw.EnterBlock($"if (this.{memberName} != null)");
        }

        HandleSteps_(sw, ifBooleanBinarySteps.TrueChildren);

        if (shouldSkipWhenNull) {
          sw.ExitBlock();
        }

        break;
      }
      case LocalSpaceBinaryStep localSpaceBinaryStep: {
        sw.WriteLine($"{WRITER}.PushLocalSpace();");
        HandleSteps_(sw, localSpaceBinaryStep.Children);
        sw.WriteLine($"{WRITER}.PopLocalSpace();");
        break;
      }
      case ContainerEndiannessBinaryStep containerEndiannessBinaryStep: {
        var endianness = containerEndiannessBinaryStep.Endianness;
        sw.WriteLine(
            $"{WRITER}.PushContainerEndianness({SchemaGeneratorUtil.GetEndiannessName(endianness)});");
        HandleSteps_(sw,
                     containerEndiannessBinaryStep.Children);
        sw.WriteLine($"{WRITER}.PopEndianness();");
        break;
      }
      case MemberEndiannessBinaryStep memberEndiannessBinaryStep: {
        var endianness = memberEndiannessBinaryStep.Endianness;
        sw.WriteLine(
            $"{WRITER}.PushMemberEndianness({SchemaGeneratorUtil.GetEndiannessName(endianness)});");
        HandleSteps_(sw,
                     memberEndiannessBinaryStep.Children);
        sw.WriteLine($"{WRITER}.PopEndianness();");
        break;
      }
      case MemberBinaryStep memberBinaryStep: {
        if (memberBinaryStep.Member is ISchemaValueMember valueMmeber) {
          WriteValueMember_(sw, valueMmeber);
        } else if (memberBinaryStep.Member is ISchemaMethodMember {
                       IsWriteLogic: true
                   }) {
          sw.WriteLine(
              $"this.{memberBinaryStep.Member.Name.EscapeKeyword()}({WRITER});");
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
      ISchemaValueMember member) {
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
                             member.IfBoolean == null;
    if (shouldSkipWhenNull) {
      sw.EnterBlock($"if (this.{member.Name.EscapeKeyword()} != null)");
    }

    switch (memberType) {
      case IPrimitiveMemberType: {
        WritePrimitive_(sw, member);
        break;
      }
      case IStringType: {
        WriteString_(sw, member);
        break;
      }
      case IContainerMemberType containerMemberType: {
        WriteContainer_(
            sw,
            containerMemberType,
            member);
        break;
      }
      case IUnionMemberType unionMemberType: {
        WriteUnion_(sw, unionMemberType, member);
        break;
      }
      case IKnownStructMemberType knownStructMemberType: {
        WriteKnownStruct_(
            sw,
            knownStructMemberType,
            member);
        break;
      }
      case ISequenceMemberType: {
        WriteArray_(sw, member);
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
      Action handler) {
    var shouldTrackStartAndEnd = member.TrackStartAndEnd;
    if (shouldTrackStartAndEnd) {
      sw.WriteLine($"{WRITER}.MarkStartOfMember(\"{member.Name}\");");
    }

    handler();

    if (shouldTrackStartAndEnd) {
      sw.WriteLine($"{WRITER}.MarkEndOfMember();");
    }
  }

  private static void WritePrimitive_(
      ISourceWriter sw,
      ISchemaValueMember member) {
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
                    $"BitLogic.Convert{target}ToFixedPoint(this.{memberName}, {fixedPoint.SignBits}, {fixedPoint.IntegerBits}, {fixedPoint.FractionBits})")};");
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
              accessText = GetStringLengthAccessor_(lengthOfStringMembers[0]);

              if (lengthOfStringMembers.Count > 1) {
                sw.WriteLine(
                    $"Asserts.AllEqual({string.Join(", ", lengthOfStringMembers.Select(GetStringLengthAccessor_))});");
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
                      accessText)};");
            } else {
              sw.WriteLine(
                  $"{GetWritePrimitiveText_(primitiveMemberType, accessText)};");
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
                  $"{WRITER}.GetSizeOfMemberRelativeToScope(\"{accessChainToSizeOf.Path}\")";
            } else if (pointerToAttribute != null) {
              var accessChain = pointerToAttribute.AccessChainToOtherMember;
              accessText =
                  $"{WRITER}.GetPointerToMemberRelativeToScope(\"{accessChain.Path}\")";

              var nullValue = pointerToAttribute.NullValue;
              if (nullValue != null) {
                var escapedRawPath = string.Join(
                    ".",
                    accessChain.RawPath.Split('.').Select(p => p.EscapeKeyword()));
                accessText =
                    $"(this.{escapedRawPath} == null ? Task.FromResult({nullValue.Value}L) : {accessText})";
              }
            } else {
              accessText = $"{WRITER}.GetAbsoluteLength()";
            }

            sw.WriteLine(
                $"{WRITER}.Write{writeTypeLabel}Delayed({accessText}{castText});");
          }
        });
  }

  private static void WriteString_(
      ISourceWriter sw,
      ISchemaValueMember member) {
    HandleMemberTracking_(
        sw,
        member,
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
                $"{WRITER}.WriteStringNT({encodingTypeWithComma}this.{memberName});");
          } else if (stringType.LengthSourceType ==
                     StringLengthSourceType.CONST) {
            sw.WriteLine(
                $"{WRITER}.WriteStringWithExactLength({encodingTypeWithComma}this.{memberName}, {stringType.ConstLength});");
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
                : $"StringEncodingType.{stringType.EncodingType}.GetByteCount(this.{memberName}, {WRITER}.Endianness)";

            var writeType = stringType.ImmediateLengthType.GetIntLabel();
            sw.WriteLine(
                  $"{WRITER}.Write{writeType}({castText}{accessText});")
              .WriteLine(
                  $"{WRITER}.WriteString({encodingTypeWithComma}this.{memberName});");
          } else {
            sw.WriteLine(
                $"{WRITER}.WriteString({encodingTypeWithComma}this.{memberName});");
          }
        });
  }

  private static void WriteContainer_(
      ISourceWriter sw,
      IContainerMemberType containerMemberType,
      ISchemaValueMember member) {
    var memberName = member.Name.EscapeKeyword();
    var isChild = containerMemberType.IsChild;
    var isNullable = containerMemberType.IsNullable;
    var isStruct = containerMemberType.IsStruct;

    if (isNullable && member.IfBoolean == null) {
      HandleMemberTracking_(
          sw,
          member,
          () => {
            if (!isChild) {
              sw.WriteLine($"this.{memberName}?.Write({WRITER});");
              return;
            }

            sw.EnterBlock($"if (this.{memberName} != null)");
            if (isStruct) {
              sw.WriteLine($"var value = this.{memberName}.Value;")
                .WriteLine("value.Parent = this;")
                .WriteLine($"value.Write({WRITER});");
            } else {
              sw.WriteLine($"this.{memberName}.Parent = this;")
                .WriteLine($"this.{memberName}.Write({WRITER});");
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
          () => sw.WriteLine($"{memberAccessor}.Write({WRITER});"));
      return;
    }

    HandleMemberTracking_(
        sw,
        member,
        () => {
          if (isChild) {
            sw.EnterBlock()
              .WriteLine($"var value = {memberAccessor};")
              .WriteLine("value.Parent = this;")
              .WriteLine($"value.Write({WRITER});")
              .ExitBlock();
          } else {
            sw.WriteLine($"{memberAccessor}.Write({WRITER});");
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
      ISchemaValueMember member) {
    var memberName = member.Name.EscapeKeyword();
    var hasNullCase = unionMemberType.Cases.Any(c => c.IsNullCase);

    HandleMemberTracking_(
        sw,
        member,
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
            sw.WriteLine($"value.Write({WRITER});");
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
      ISchemaValueMember member) {
    HandleMemberTracking_(
        sw,
        member,
        () => {
          var accessText = $"this.{member.Name.EscapeKeyword()}";
          if (knownStructMemberType.IsNullable) {
            accessText += ".Value";
          }

          var knownStructName
              = SchemaGeneratorUtil.GetKnownStructName(
                  knownStructMemberType.KnownStruct);
          sw.WriteLine($"{WRITER}.Write{knownStructName}({accessText});");
        });
  }

  private static void WriteArray_(
      ISourceWriter sw,
      ISchemaValueMember member) {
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
            $"{GetWritePrimitiveText_(SchemaPrimitiveType.INT32, sequenceMemberType.ImmediateLengthType.AsNumberType(), arrayLengthAccessor)};");
      }
    }

    WriteIntoArray_(sw, member);
  }

  private static void WriteIntoArray_(ISourceWriter sw,
                                      ISchemaValueMember member) {
    HandleMemberTracking_(
        sw,
        member,
        () => {
          var sequenceMemberType =
              Asserts.CastNonnull(member.MemberType as ISequenceMemberType);
          var sequenceType = sequenceMemberType.SequenceType;
          var memberName = member.Name.EscapeKeyword();

          if (sequenceType.IsISequence()) {
            sw.WriteLine($"this.{memberName}.Write({WRITER});");
            return;
          }

          var elementType =
              sequenceMemberType.ElementType;
          if (elementType is IGenericMemberType
              genericElementType) {
            elementType = genericElementType
                .ConstraintType;
          }

          if (TryToWriteManyIntoArrayAtOnce_(sw, sequenceMemberType, member)) {
            return;
          }

          if (elementType is IPrimitiveMemberType primitiveElementType) {
            // Primitives that *do* need to be cast have to be written individually.
            var arrayLengthName = sequenceMemberType.LengthName;
            sw.EnterBlock(
                  $"for (var i = 0; i < this.{memberName}.{arrayLengthName}; ++i)")
              .WriteLine(
                  $"{GetWritePrimitiveText_(primitiveElementType, $"this.{memberName}[i]")};")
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

              sw.WriteLine($"e.Write({WRITER});")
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

              sw.WriteLine($"e.Write({WRITER});")
                .ExitBlock();
            }
            return;
          }

          // Anything that makes it down here probably isn't meant to be written.
          throw new NotImplementedException();
        });
  }

  private static bool TryToWriteManyIntoArrayAtOnce_(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member) {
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

    sw.WriteLine($"{WRITER}.Write{label}s({spanText});");
    return true;
  }

  private static string GetStringLengthAccessor_(IMemberReference member) {
    var encodingType = member.StringEncoding;
    var memberName = member.Name.EscapeKeyword();
    if (encodingType == StringEncodingType.ASCII) {
      return member.IsNullable
          ? $"{memberName}?.Length ?? 0"
          : $"{memberName}.Length";
    }

    var byteCountExpr =
        $"StringEncodingType.{encodingType}.GetByteCount({memberName}, {WRITER}.Endianness)";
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
      string accessText)
    => GetWritePrimitiveText_(
        primitiveMemberType.UseAltFormat,
        primitiveMemberType.PrimitiveType,
        primitiveMemberType.AltFormat.AsPrimitiveType(),
        accessText);

  private static string GetWritePrimitiveText_(
      bool useAltFormat,
      SchemaPrimitiveType primitiveType,
      SchemaPrimitiveType altFormat,
      string accessText) {
    var writeType = useAltFormat ? altFormat : primitiveType;
    var writeMethod =
        $"{WRITER}.Write{SchemaGeneratorUtil.GetPrimitiveLabel(writeType)}";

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
      string accessText) {
    var dstPrimitiveType = dstType.AsPrimitiveType();
    var writeType = SchemaGeneratorUtil.GetPrimitiveLabel(dstPrimitiveType);
    var writeMethod = $"{WRITER}.Write{writeType}";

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