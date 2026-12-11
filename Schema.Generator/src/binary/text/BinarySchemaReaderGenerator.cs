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

public class BinarySchemaReaderGenerator {
  public const string READER = "br";

  public string Generate(IBinarySchemaContainer container) {
    var type = container.Type;

    var sb = new StringBuilder();
    using var sw = new SourceWriter(new StringWriter(sb));

    {
      var dependencies = new List<string> { "System", "schema.binary" };
      if (container.DependsOnSequenceImports()) {
        dependencies.Add("schema.util.sequences");
      }

      if (container.DependsOnSchemaAttributes()) {
        dependencies.Add("schema.binary.attributes");
      }

      if (container.DependsOnSchemaUtil()) {
        dependencies.Add("schema.util");
      }

      if (container.DependsOnCollectionsImports()) {
        dependencies.Add("System.Collections.Generic");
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

          sw.EnterBlock($"public void Read(IBinaryReader {READER})");
          ProvideCodegenHelper.WriteInjectAssignments(sw, container, READER);
          ProvideCodegenHelper.WriteProvideContainerBegin(sw, container, READER);
          foreach (var member in container.Members) {
            if (member is ISchemaValueMember { CaptureReadPosition: true } capMember) {
              sw.WriteLine($"long _pos_{capMember.Name.TrimStart('@')} = 0;");
            }
          }
          HandleSteps_(sw, container.ToBinarySteps(), false);
          ProvideCodegenHelper.WriteProvideContainerEnd(sw, container, READER);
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
      bool inBlock) {
    foreach (var step in steps) {
      HandleStep_(sw, step, inBlock);
    }
  }

  private static void HandleStep_(
      ISourceWriter sw,
      IBinaryStep step,
      bool inBlock) {
    switch (step) {
      case AlignStartBinaryStep alignStartBinaryStep: {
        var alignStart = alignStartBinaryStep.Attribute;
        var valueName = alignStart.Method switch {
            AlignSourceType.CONST        => $"{alignStart.ConstAlign}",
            AlignSourceType.OTHER_MEMBER => $"{alignStart.OtherMember.Name.EscapeKeyword()}"
        };
        sw.WriteLine($"{READER}.Align({valueName});");
        break;
      }
      case AlignEndBinaryStep alignEndBinaryStep: {
        var alignEnd = alignEndBinaryStep.Attribute;
        var valueName = alignEnd.Method switch {
            AlignSourceType.CONST => $"{alignEnd.ConstAlign}",
        };
        sw.WriteLine($"{READER}.Align({valueName});");
        break;
      }
      case PadStartBinaryStep padStartStep: {
        sw.WriteLine($"{READER}.Position += {padStartStep.Count};");
        break;
      }
      case AtPositionBinarySteps atPositionBinarySteps: {
        var offset = atPositionBinarySteps.Offset;
        var nullValue = offset.NullValue;
        var offsetExpr = offset.OffsetMemberName is { } offsetMemberName
            ? $"this.{offsetMemberName.EscapeKeyword()}"
            : $"{offset.ConstOffset}";

        var conditions = new List<string>();
        if (nullValue != null && offset.OffsetMemberName != null) {
          var isUnsignedOffset = offset.OffsetMemberType is SchemaIntegerType.BYTE
              or SchemaIntegerType.UINT16
              or SchemaIntegerType.UINT24
              or SchemaIntegerType.UINT32
              or SchemaIntegerType.UINT64;
          var nullValueExpr = nullValue.Value < 0 && isUnsignedOffset
              ? $"unchecked(({SchemaGeneratorUtil.GetTypeName(offset.OffsetMemberType!.Value.AsNumberType())}) ({nullValue.Value}L))"
              : $"{nullValue.Value}";
          conditions.Add($"{offsetExpr} != {nullValueExpr}");
        }

        string targetPositionExpr;
        if (offset.SelfRelative) {
          targetPositionExpr = offset.OffsetMemberName is { } selfOffsetName
              ? $"(_pos_{selfOffsetName.TrimStart('@')} + {offsetExpr})"
              : $"(tempLocation + {offsetExpr})";
        } else if (offset.BaseChain is { } baseChain) {
          var escapedBasePath = FormatEscapedMemberPath_(baseChain.RawPath);
          targetPositionExpr = $"(this.{escapedBasePath} + {offsetExpr})";
        } else {
          targetPositionExpr = offsetExpr;
        }

        if (offset.OffsetMemberType == SchemaIntegerType.UINT64) {
          targetPositionExpr = $"(long) {targetPositionExpr}";
        }

        HandleMaybeIfBlock_(
            sw,
            conditions,
            enteredBlock => {
              if (!enteredBlock) {
                sw.EnterBlock();
              }

              sw.WriteLine($"var tempLocation = {READER}.Position;")
                .WriteLine(
                    $"{READER}.Position = {targetPositionExpr};");

              HandleSteps_(sw,
                           atPositionBinarySteps.ValidOffsetChildren,
                           true);

              sw.WriteLine($"{READER}.Position = tempLocation;");

              if (!enteredBlock) {
                sw.ExitBlock();
              }
            },
            () => {
              HandleSteps_(sw,
                           atPositionBinarySteps.InvalidValidOffsetChildren,
                           inBlock);
            });
        break;
      }
      case IfBinarySteps ifBinarySteps: {
        var ifAttribute = ifBinarySteps.Attribute;
        if (ifAttribute.SourceType == IfSourceType.IMMEDIATE_VALUE) {
          sw.EnterBlock();
          var booleanNumberType = ifAttribute.ImmediateBooleanType.AsNumberType();
          var booleanPrimitiveType = booleanNumberType.AsPrimitiveType();
          var booleanPrimitiveLabel =
              SchemaGeneratorUtil.GetPrimitiveLabel(booleanPrimitiveType);
          sw.WriteLine(
                $"var b = {READER}.Read{booleanPrimitiveLabel}() != 0;");
          HandleMaybeIfBlock_(
              sw,
              ["b"],
              enteredBlock => {
                HandleSteps_(sw, ifBinarySteps.TrueChildren, inBlock || enteredBlock);
              },
              () => {
                HandleSteps_(sw, ifBinarySteps.FalseChildren, true);
              });
          sw.ExitBlock();
        } else {
          HandleMaybeIfBlock_(
              sw,
              [$"this.{ifAttribute.OtherMember.Name.EscapeKeyword()}"],
              enteredBlock => {
                HandleSteps_(sw, ifBinarySteps.TrueChildren, inBlock || enteredBlock);
              },
              () => {
                HandleSteps_(sw, ifBinarySteps.FalseChildren, true);
              });
        }

        break;
      }
      case LocalSpaceBinaryStep localSpaceBinaryStep: {
        sw.WriteLine($"{READER}.PushPositionScope();");
        HandleSteps_(sw, localSpaceBinaryStep.Children, inBlock);
        sw.WriteLine($"{READER}.PopPositionScope();");
        break;
      }
      case ContainerEndiannessBinaryStep containerEndiannessBinaryStep: {
        var endianness = containerEndiannessBinaryStep.Endianness;
        sw.WriteLine(
            $"{READER}.PushContainerEndianness({SchemaGeneratorUtil.GetEndiannessName(endianness)});");
        HandleSteps_(sw,
                     containerEndiannessBinaryStep.Children,
                     inBlock);
        sw.WriteLine($"{READER}.PopEndianness();");
        break;
      }
      case MemberEndiannessBinaryStep memberEndiannessBinaryStep: {
        var endianness = memberEndiannessBinaryStep.Endianness;
        sw.WriteLine(
            $"{READER}.PushMemberEndianness({SchemaGeneratorUtil.GetEndiannessName(endianness)});");
        HandleSteps_(sw,
                     memberEndiannessBinaryStep.Children,
                     inBlock);
        sw.WriteLine($"{READER}.PopEndianness();");
        break;
      }
      case ScopedSizeBinaryStep scopedSizeBinaryStep: {
        var attr = scopedSizeBinaryStep.Attribute;
        var sizeOffset = attr.SizeOffset;
        switch (attr.Method) {
          case ScopedSizeType.IMMEDIATE_VALUE: {
            var sizeTypeLabel = SchemaGeneratorUtil.GetPrimitiveLabel(
                attr.SizeType.AsNumberType().AsPrimitiveType());
            sw.EnterBlock();
            sw.WriteLine($"var subSize = {READER}.Read{sizeTypeLabel}();");
            var sizeExpr = sizeOffset != 0
                ? $"(long) subSize + ({sizeOffset})"
                : attr.SizeType == SchemaIntegerType.UINT64
                    ? "(long) subSize"
                    : "subSize";
            sw.EnterBlock($"{READER}.ScopedRead({sizeExpr}, () =>");
            HandleSteps_(sw, scopedSizeBinaryStep.Children, true);
            sw.WriteLine("});");
            sw.ExitBlock();
            break;
          }
          case ScopedSizeType.OTHER_MEMBER: {
            var otherMemberName = attr.OtherMember!.Name.EscapeKeyword();
            var sizeExpr = sizeOffset != 0
                ? $"(long) this.{otherMemberName} + ({sizeOffset})"
                : attr.OtherMember.PrimitiveType == SchemaPrimitiveType.UINT64
                    ? $"(long) this.{otherMemberName}"
                    : $"this.{otherMemberName}";
            sw.EnterBlock($"{READER}.ScopedRead({sizeExpr}, () =>");
            HandleSteps_(sw, scopedSizeBinaryStep.Children, true);
            sw.WriteLine("});");
            break;
          }
          case ScopedSizeType.CONST_SIZE: {
            sw.EnterBlock($"{READER}.ScopedRead({attr.ConstSize}, () =>");
            HandleSteps_(sw, scopedSizeBinaryStep.Children, true);
            sw.WriteLine("});");
            break;
          }
          default: throw new ArgumentOutOfRangeException();
        }
        break;
      }
      case SectionBinaryStep sectionBinaryStep: {
        HandleSteps_(sw, sectionBinaryStep.Children, inBlock);
        break;
      }
      case PushSectionScopeBinaryStep or EmitSectionBinaryStep: {
        break;
      }
      case MemberBinaryStep memberBinaryStep: {
        ReadMember_(sw, memberBinaryStep.Member, inBlock);
        break;
      }
      case ProvideBinaryStep provideBinaryStep: {
        ProvideCodegenHelper.WriteProvideStep(sw, provideBinaryStep, READER);
        break;
      }
      case ClearMemberBinaryStep clearMemberBinaryStep: {
        var member = clearMemberBinaryStep.Member;
        var memberName = member.Name.EscapeKeyword();

        if (member.MemberType.IsNullable) {
          sw.WriteLine($"this.{memberName} = null;");
        } else {
          switch (member.MemberType) {
            case IPrimitiveMemberType: {
              sw.WriteLine($"this.{memberName} = default;");
              break;
            }
            case IStringType stringType: {
              var defaultValue = stringType.IsNullable ? "null" : "\"\"";
              sw.WriteLine($"this.{memberName} = {defaultValue};");
              break;
            }
            case IContainerMemberType or IKnownStructMemberType or IGenericMemberType: {
              sw.WriteLine($"this.{memberName} = default;");
              break;
            }
            case ISequenceMemberType clearSeqType: {
              if (clearSeqType.SequenceType == SequenceType.IMMUTABLE_ARRAY) {
                sw.WriteLine(
                    $"this.{memberName} = System.Collections.Immutable.ImmutableArray<{clearSeqType.ElementQualifiedName}>.Empty;");
              } else {
                ResizeArray_(sw, member, "0");
              }
              break;
            }
          }
        }

        break;
      }
      default: throw new ArgumentOutOfRangeException(nameof(step));
    }
  }

  private static void ReadMember_(
      ISourceWriter sw,
      ISchemaMember member,
      bool inBlock) {
    if (member is ISchemaValueMember valueMember) {
      ReadValueMember_(
          sw,
          valueMember,
          inBlock);
    } else if (member is ISchemaMethodMember { IsReadLogic: true }) {
      sw.WriteLine($"this.{member.Name.EscapeKeyword()}({READER});");
    }
  }

  private static void ReadValueMember_(
      ISourceWriter sw,
      ISchemaValueMember member,
      bool inBlock) {
    if (member.IsPosition) {
      var memberName = member.Name.EscapeKeyword();
      if (member.MemberType.IsReadOnly) {
        sw.WriteLine($"{READER}.AssertPosition(this.{memberName});");
      } else {
        sw.WriteLine($"this.{memberName} = {READER}.Position;");
      }

      return;
    }

    var memberType = member.MemberType;
    if (memberType is IGenericMemberType genericMemberType) {
      memberType = genericMemberType.ConstraintType;
    }

    switch (memberType) {
      case IPrimitiveMemberType: {
        ReadPrimitive_(
            sw,
            member);
        break;
      }
      case IStringType: {
        ReadString_(sw, member, inBlock);
        break;
      }
      case IContainerMemberType containerMemberType: {
        ReadContainer_(sw,
                       containerMemberType,
                       member);
        break;
      }
      case IUnionMemberType unionMemberType: {
        ReadUnion_(sw, unionMemberType, member);
        break;
      }
      case IKnownStructMemberType knownStructMemberType: {
        ReadKnownStruct_(sw,
                         knownStructMemberType,
                         member);
        break;
      }
      case ISequenceMemberType: {
        ReadArray_(sw, member);
        break;
      }
      default: {
        // Anything that makes it down here probably isn't meant to be read.
        throw new NotImplementedException();
      }
    }
  }

  private static void HandleMaybeIfBlock_(ISourceWriter sw,
                                          IReadOnlyList<string> conditions,
                                          Action<bool> trueHandler,
                                          Action? falseHandler = null) {
    var conditionText
        = conditions.Count > 0 ? string.Join(" && ", conditions) : null;
    var enteredBlock = conditionText != null;

    if (enteredBlock) {
      sw.EnterBlock($"if ({conditionText})");
    }

    trueHandler(enteredBlock);

    if (!enteredBlock) {
      return;
    }

    sw.ExitBlock();

    if (falseHandler == null) {
      return;
    }

    sw.EnterBlock("else");
    falseHandler();
    sw.ExitBlock();
  }

  private static void ReadPrimitive_(
      ISourceWriter sw,
      ISchemaValueMember member) {
    var primitiveType =
        Asserts.CastNonnull(member.MemberType as IPrimitiveMemberType);
    var memberName = member.Name.EscapeKeyword();

    if (member.CaptureReadPosition) {
      sw.WriteLine($"_pos_{member.Name.TrimStart('@')} = {READER}.Position;");
    }

    if (!primitiveType.IsReadOnly) {
      sw.WriteLine(
          $"this.{memberName} = {GetReadOneViaMethodText_(primitiveType)};");
    } else {
      sw.WriteLine($"{GetAssertOneViaMethodText_(
          primitiveType,
          $"this.{memberName}")};");
    }
  }

  private static void ReadString_(
      ISourceWriter sw,
      ISchemaValueMember member,
      bool inBlock) {
    var stringType =
        Asserts.CastNonnull(member.MemberType as IStringType);
    var memberName = member.Name.EscapeKeyword();

    var encodingType = "";
    if (stringType.EncodingType != StringEncodingType.ASCII) {
      encodingType = $"StringEncodingType.{stringType.EncodingType}";
    }

    var encodingTypeWithComma =
        encodingType.Length > 0 ? $"{encodingType}, " : "";

    if (stringType.IsReadOnly) {
      if (stringType.LengthSourceType ==
          StringLengthType.NULL_TERMINATED) {
        sw.WriteLine(
            $"{READER}.AssertStringNT({encodingTypeWithComma}this.{memberName});");
      } else if (stringType.LengthSourceType ==
                 StringLengthType.TERMINATED_BY) {
        var charLiteral =
            Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(
                stringType.Terminator,
                true);
        sw.WriteLine(
            $"{READER}.AssertString(StringEncodingType.{stringType.EncodingType}, this.{memberName});");
        sw.WriteLine(
            $"{READER}.AssertChar(StringEncodingType.{stringType.EncodingType}, {charLiteral});");
      } else {
        sw.WriteLine(
            $"{READER}.AssertString({encodingTypeWithComma}this.{memberName});");
      }

      return;
    }

    var readMethod = stringType.IsNullTerminated
        ? "ReadStringNT"
        : "ReadString";

    void WriteAssignString(string valueExpr) {
      if (member.IsShared) {
        sw.WriteLine($"{READER}.SetShared(_absPos, {valueExpr});");
      }
      sw.WriteLine($"this.{memberName} = {valueExpr};");
    }

    if (member.IsShared) {
      if (!inBlock) {
        sw.EnterBlock();
      }
      sw.WriteLine($"var _absPos = {READER}.GetAbsolutePosition();");
      sw.EnterBlock($"if ({READER}.TryGetShared<string>(_absPos, out var _shared))");
      sw.WriteLine($"this.{memberName} = _shared;");
      sw.ExitBlock();
      sw.EnterBlock("else");
    }

    if (stringType.LengthSourceType ==
        StringLengthType.NULL_TERMINATED) {
      WriteAssignString($"{READER}.ReadStringNT({encodingType})");
    } else if (stringType.LengthSourceType ==
               StringLengthType.TERMINATED_BY) {
      var charLiteral =
          Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(
              stringType.Terminator,
              true);
      WriteAssignString($"{READER}.ReadUpTo({encodingTypeWithComma}{charLiteral})");
    } else if (stringType.LengthSourceType == StringLengthType.CONST) {
      var constLength = stringType.ConstLength;
      var readValue = constLength == 0
          ? "\"\""
          : $"{READER}.{readMethod}({encodingTypeWithComma}{constLength})";
      WriteAssignString(readValue);
    } else if (stringType.LengthSourceType ==
               StringLengthType.IMMEDIATE_VALUE) {
      var readType =
          SchemaGeneratorUtil.GetIntLabel(
              stringType.ImmediateLengthType);
      if (!inBlock && !member.IsShared) {
        sw.EnterBlock();
      }

      sw.WriteLine($"var l = {READER}.Read{readType}();");
      WriteAssignString($"{READER}.{readMethod}({encodingTypeWithComma}l)");

      if (!inBlock && !member.IsShared) {
        sw.ExitBlock();
      }
    } else if (stringType.LengthSourceType ==
               StringLengthType.OTHER_MEMBER) {
      var lengthMember = stringType.LengthMember!;
      var lengthName = lengthMember.Name.EscapeKeyword();
      var castText = lengthMember.PrimitiveType == SchemaPrimitiveType.UINT64
          ? "(long) "
          : "";
      WriteAssignString($"{READER}.{readMethod}({encodingTypeWithComma}{castText}{lengthName})");
    } else {
      throw new NotImplementedException();
    }

    if (member.IsShared) {
      sw.ExitBlock();
      if (!inBlock) {
        sw.ExitBlock();
      }
    }
  }

  private static void ReadContainer_(
      ISourceWriter sw,
      IContainerMemberType containerMemberType,
      ISchemaValueMember member) {
    var memberName = member.Name.EscapeKeyword();
    var isChild = containerMemberType.IsChild;
    var isNullable = containerMemberType.IsNullable;
    var isStruct = containerMemberType.IsStruct;

    var qualifiedTypeName = containerMemberType.NonNullableQualifiedName;

    if (member.IsShared) {
      sw.EnterBlock()
        .WriteLine($"var _absPos = {READER}.GetAbsolutePosition();")
        .EnterBlock($"if ({READER}.TryGetShared<{qualifiedTypeName}>(_absPos, out var _shared))")
        .WriteLine($"this.{memberName} = _shared;")
        .ExitBlock()
        .EnterBlock("else")
        .WriteLine($"var value = new {qualifiedTypeName}();")
        .WriteLine($"{READER}.SetShared(_absPos, value);");
      if (isChild) {
        sw.WriteLine("value.Parent = this;");
      }
      sw.WriteLine($"value.Read({READER});")
        .WriteLine($"this.{memberName} = value;")
        .ExitBlock()
        .ExitBlock();
      return;
    }

    if (isNullable) {
      if (isChild) {
        sw.EnterBlock()
          .WriteLine($"var value = new {qualifiedTypeName}();")
          .WriteLine("value.Parent = this;")
          .WriteLine($"value.Read({READER});")
          .WriteLine($"this.{memberName} = value;")
          .ExitBlock();
      } else {
        sw.WriteLine(
            $"this.{memberName} = {READER}.ReadNew<{qualifiedTypeName}>();");
      }
    } else if (isStruct) {
      sw.EnterBlock()
        .WriteLine($"var value = this.{memberName};");
      if (isChild) {
        sw.WriteLine("value.Parent = this;");
      }
      sw.WriteLine($"value.Read({READER});")
        .WriteLine($"this.{memberName} = value;")
        .ExitBlock();
    } else {
      if (isChild) {
        sw.WriteLine($"this.{memberName}.Parent = this;");
      }
      sw.WriteLine($"this.{memberName}.Read({READER});");
    }
  }

  private static void ReadUnion_(
      ISourceWriter sw,
      IUnionMemberType unionMemberType,
      ISchemaValueMember member) {
    var memberName = member.Name.EscapeKeyword();
    var tagAccessor = FormatEscapedMemberPath_(unionMemberType.AccessChainToTag.RawPath);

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
        sw.WriteLine($"value.Read({READER});");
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

  private static string FormatEscapedMemberPath_(string path)
    => string.Join(".", path.Split('.').Select(p => p.EscapeKeyword()));

  private static void ReadKnownStruct_(
      ISourceWriter sw,
      IKnownStructMemberType knownStructMemberType,
      ISchemaValueMember member) {
    if (knownStructMemberType.IsReadOnly) {
      throw new NotSupportedException(
          $"Read-only known struct member '{member.Name}' is not supported when reading.");
    }

    sw.WriteLine(
        $"this.{member.Name.EscapeKeyword()} = {GetReadOneViaMethodText_(knownStructMemberType)};");
  }

  private static void ReadArray_(
      ISourceWriter sw,
      ISchemaValueMember member) {
    var arrayType =
        Asserts.CastNonnull(member.MemberType as ISequenceMemberType);

    var sequenceType = arrayType.SequenceType;
    var memberName = member.Name.EscapeKeyword();

    if (arrayType is {
            IsNullable: true,
            SequenceType: not (SequenceType.MUTABLE_ARRAY or SequenceType.IMMUTABLE_ARRAY)
        }) {
      sw.WriteLine(
          $"this.{memberName} = new {arrayType.NonNullableQualifiedName}();");
    }

    // TODO: Not valid for sequences (yet?)
    if (arrayType.LengthSourceType ==
        SequenceLengthType.UNTIL_END_OF_STREAM) {
      var qualifiedElementName = arrayType.ElementQualifiedName;

      var memberAccessor = $"this.{memberName}";

      var isMutableArray = sequenceType == SequenceType.MUTABLE_ARRAY;
      var isImmutableArray = sequenceType == SequenceType.IMMUTABLE_ARRAY;
      var isArray = isMutableArray || isImmutableArray;
      {
        if (isArray &&
            SizeUtil.TryGetSizeOfType(arrayType.ElementType, out var size)) {
          var remainingLengthAccessor =
              $"{READER}.Length - {READER}.Position";

          var sizeLog2 = Math.Log(size, 2);

          string readCountAccessor;
          if (size == 1) {
            readCountAccessor = remainingLengthAccessor;
          } else if (sizeLog2 % 1 == 0) {
            readCountAccessor
                = $"({remainingLengthAccessor}) >> {sizeLog2}";
          } else {
            readCountAccessor = $"({remainingLengthAccessor}) / {size}";
          }

          var elementType = arrayType.ElementType;
          if (elementType is IGenericMemberType genericElementType) {
            elementType = genericElementType.ConstraintType;
          }
          if (SchemaGeneratorUtil.TryToGetLabelForMethodWithoutCast(
                  elementType!,
                  out var label)) {
            if (isImmutableArray) {
              sw.WriteLine(
                  $"{memberAccessor} = System.Collections.Immutable.ImmutableArray.Create({READER}.Read{label}s({readCountAccessor}));");
            } else {
              sw.WriteLine(
                  $"{memberAccessor} = {READER}.Read{label}s({readCountAccessor});");
            }
          } else {
            var tempArrTarget = isImmutableArray ? "_arr" : memberAccessor;
            if (isImmutableArray) {
              sw.EnterBlock();
              sw.WriteLine(
                  $"var _arr = new {qualifiedElementName}[{readCountAccessor}];");
            } else {
              sw.WriteLine(
                  $"{memberAccessor} = new {qualifiedElementName}[{readCountAccessor}];");
            }

            sw.EnterBlock(
                $"for (var i = 0; i < {tempArrTarget}.Length; ++i)");

            if (elementType is IPrimitiveMemberType primitiveElementType) {
              sw.WriteLine($"{tempArrTarget}[i] = {GetReadOneViaMethodText_(primitiveElementType)};");
            } else if (elementType is IContainerMemberType containerElementType) {
              sw.WriteLine(
                  $"var e = new {arrayType.ElementNonNullableQualifiedName}();");

              if (containerElementType.IsChild) {
                sw.WriteLine("e.Parent = this;");
              }

              if (containerElementType.IsIndexed) {
                sw.WriteLine("e.Index = i;");
              }

              sw.WriteLine($"e.Read({READER});");
              sw.WriteLine($"{tempArrTarget}[i] = e;");
            }
            sw.ExitBlock();

            if (isImmutableArray) {
              sw.WriteLine(
                  $"{memberAccessor} = System.Collections.Immutable.ImmutableArray.Create(_arr);");
              sw.ExitBlock();
            }
          }

          return;
        }
      }

      sw.EnterBlock();
      if (!isArray) {
        sw.WriteLine($"{memberAccessor}.Clear();");
      }

      var target = isArray ? "temp" : $"this.{memberName}";

      if (isArray) {
        sw.WriteLine(
            $"var {target} = new List<{qualifiedElementName}>();");
      }

      {
        var elementType = arrayType.ElementType;
        if (elementType is IGenericMemberType genericElementType) {
          elementType = genericElementType.ConstraintType;
        }
        var isIndexed = elementType is IContainerMemberType containerElem &&
                        containerElem.IsIndexed;
        if (isIndexed) {
          sw.WriteLine("var i = 0;");
        }

        sw.EnterBlock($"while (!{READER}.Eof)");
        {
          if (elementType is IPrimitiveMemberType primitiveElementType) {
            sw.WriteLine(
                $"{target}.Add({GetReadOneViaMethodText_(primitiveElementType)});");
          } else if (elementType is IKnownStructMemberType knownStructElementType) {
            sw.WriteLine(
                $"{target}.Add({GetReadOneViaMethodText_(knownStructElementType)});");
          } else if (elementType is IStringType stringElementType) {
            EmitAddStringToTarget_(sw, stringElementType, $"{target}.Add(");
          } else if
              (elementType is IContainerMemberType containerElementType) {
            sw.WriteLine(
                $"var e = new {arrayType.ElementNonNullableQualifiedName}();");

            if (containerElementType.IsChild) {
              sw.WriteLine("e.Parent = this;");
            }

            if (isIndexed) {
              sw.WriteLine("e.Index = i++;");
            }

            sw.WriteLine($"e.Read({READER});");
            sw.WriteLine($"{target}.Add(e);");
          }
        }
        sw.ExitBlock();
      }

      if (isMutableArray) {
        sw.WriteLine($"this.{memberName} = {target}.ToArray();");
      } else if (isImmutableArray) {
        sw.WriteLine(
            $"this.{memberName} = System.Collections.Immutable.ImmutableArray.CreateRange({target});");
      }

      sw.ExitBlock();

      return;
    }

    if (arrayType.LengthSourceType == SequenceLengthType.UNTIL_SENTINEL &&
        arrayType.Until is { } until) {
      var qualifiedElementName = arrayType.ElementQualifiedName;
      var memberAccessor = $"this.{memberName}";
      var isMutableArray = sequenceType == SequenceType.MUTABLE_ARRAY;
      var isImmutableArray = sequenceType == SequenceType.IMMUTABLE_ARRAY;
      var isArray = isMutableArray || isImmutableArray;

      sw.EnterBlock();
      if (!isArray) {
        sw.WriteLine($"{memberAccessor}.Clear();");
      }

      var target = isArray ? "temp" : memberAccessor;
      if (isArray) {
        sw.WriteLine($"var {target} = new List<{qualifiedElementName}>();");
      }

      var elementType = arrayType.ElementType;
      if (elementType is IGenericMemberType genericElementType) {
        elementType = genericElementType.ConstraintType!;
      }

      var isIndexed = elementType is IContainerMemberType containerElem &&
                      containerElem.IsIndexed;
      if (isIndexed) {
        sw.WriteLine("var i = 0;");
      }

      sw.EnterBlock("while (true)");
      {
        switch (elementType) {
          case IPrimitiveMemberType primitiveElementType: {
            sw.WriteLine(
                $"var e = {GetReadOneViaMethodText_(primitiveElementType)};");
            break;
          }
          case IKnownStructMemberType knownStructElementType: {
            sw.WriteLine(
                $"var e = {GetReadOneViaMethodText_(knownStructElementType)};");
            break;
          }
          case IContainerMemberType containerElementType: {
            sw.WriteLine(
                $"var e = new {arrayType.ElementNonNullableQualifiedName}();");
            if (containerElementType.IsChild) {
              sw.WriteLine("e.Parent = this;");
            }
            if (isIndexed) {
              sw.WriteLine("e.Index = i++;");
            }
            sw.WriteLine($"e.Read({READER});");
            break;
          }
          default: {
            throw new NotImplementedException();
          }
        }

        string condExpr;
        if (until.IsPredicate) {
          var predTarget = until.IsPredicateStatic
              ? until.PredicateName!
              : $"this.{until.PredicateName}";
          var argPrefix = until.IsPredicateByIn ? "in " : "";
          condExpr = $"{predTarget}({argPrefix}e)";
        } else {
          var sentinel = until.SentinelLiteral!;
          if (sentinel.EndsWith(".NaN", StringComparison.Ordinal)) {
            var nanMethod =
                sentinel.StartsWith("double.", StringComparison.Ordinal)
                    ? "double.IsNaN"
                    : "float.IsNaN";
            condExpr = $"{nanMethod}(e)";
          } else {
            condExpr = $"e == {sentinel}";
          }
        }

        if (until.IncludeTerminator) {
          sw.WriteLine($"{target}.Add(e);");
          sw.EnterBlock($"if ({condExpr})");
          sw.WriteLine("break;");
          sw.ExitBlock();
        } else {
          sw.EnterBlock($"if ({condExpr})");
          sw.WriteLine("break;");
          sw.ExitBlock();
          sw.WriteLine($"{target}.Add(e);");
        }
      }
      sw.ExitBlock();

      if (isMutableArray) {
        sw.WriteLine($"this.{memberName} = {target}.ToArray();");
      } else if (isImmutableArray) {
        sw.WriteLine(
            $"this.{memberName} = System.Collections.Immutable.ImmutableArray.CreateRange({target});");
      }

      sw.ExitBlock();
      return;
    }

    var falseHandler = () => {
      if (sequenceType == SequenceType.IMMUTABLE_ARRAY) {
        sw.WriteLine(
            $"this.{memberName} = System.Collections.Immutable.ImmutableArray<{arrayType.ElementQualifiedName}>.Empty;");
      } else {
        ResizeArray_(sw, member, "0");
      }
    };

    var hasConstLength = arrayType.LengthSourceType ==
                         SequenceLengthType.CONST_LENGTH;
    if (hasConstLength && arrayType.ConstLength == 0) {
      falseHandler();
    } else {
      var isImmediate =
          arrayType.LengthSourceType ==
          SequenceLengthType.IMMEDIATE_VALUE;
      var lengthName = arrayType.LengthSourceType switch {
          SequenceLengthType.IMMEDIATE_VALUE => "c",
          SequenceLengthType.OTHER_MEMBER =>
              $"this.{arrayType.LengthMember!.Name.EscapeKeyword()}",
          SequenceLengthType.CONST_LENGTH =>
              $"{arrayType.ConstLength}",
          SequenceLengthType.READ_ONLY =>
              $"this.{memberName}.{arrayType.LengthName}"
      };

      var needsImmutableTemp =
          sequenceType == SequenceType.IMMUTABLE_ARRAY &&
          arrayType.LengthSourceType != SequenceLengthType.READ_ONLY;

      if (needsImmutableTemp) {
        var castText = "";
        if ((isImmediate &&
             !arrayType.ImmediateLengthType.CanBeStoredInAnInt32()) ||
            (arrayType.LengthSourceType ==
             SequenceLengthType.OTHER_MEMBER &&
             !arrayType.LengthMember!.PrimitiveType
              .AsIntegerType()
              .CanBeStoredInAnInt32())) {
          castText = "(int) ";
        }

        sw.EnterBlock();
        if (isImmediate) {
          var readType = SchemaGeneratorUtil.GetIntLabel(
              arrayType.ImmediateLengthType);
          sw.WriteLine($"var {lengthName} = {READER}.Read{readType}();");
        }

        sw.WriteLine(
            $"var _arr = new {arrayType.ElementQualifiedName}[{castText}{lengthName}];");
        ReadIntoArray_(sw, member, targetAccessor: "_arr", arrayLengthExpr: "_arr.Length");
        sw.WriteLine(
            $"this.{memberName} = System.Collections.Immutable.ImmutableArray.Create(_arr);");
        sw.ExitBlock();
        return;
      }

      if (arrayType.LengthSourceType !=
          SequenceLengthType.READ_ONLY) {
        var castText = "";
        if ((isImmediate &&
             !arrayType.ImmediateLengthType.CanBeStoredInAnInt32()) ||
            (arrayType.LengthSourceType ==
             SequenceLengthType.OTHER_MEMBER &&
             !arrayType.LengthMember!.PrimitiveType
              .AsIntegerType()
              .CanBeStoredInAnInt32())) {
          castText = "(int) ";
        }

        if (isImmediate) {
          var readType = SchemaGeneratorUtil.GetIntLabel(
              arrayType.ImmediateLengthType);
          sw.EnterBlock()
            .WriteLine($"var {lengthName} = {READER}.Read{readType}();");
        }

        ResizeArray_(sw, member, $"{castText}{lengthName}");

        if (isImmediate) {
          sw.ExitBlock();
        }
      }

      ReadIntoArray_(
          sw,
          member);
    }
  }

  private static void EmitAddStringToTarget_(
      ISourceWriter sw,
      IStringType stringElementType,
      string prefixWithParen) {
    var encodingType = stringElementType.EncodingType != StringEncodingType.ASCII
        ? $"StringEncodingType.{stringElementType.EncodingType}"
        : "";
    var encodingTypeWithComma =
        encodingType.Length > 0 ? $"{encodingType}, " : "";
    var readMethod = stringElementType.IsNullTerminated
        ? "ReadStringNT"
        : "ReadString";
    string readExpr;
    if (stringElementType.LengthSourceType ==
        StringLengthType.TERMINATED_BY) {
      var charLiteral =
          Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(
              stringElementType.Terminator,
              true);
      readExpr = $"{READER}.ReadUpTo({encodingTypeWithComma}{charLiteral})";
    } else if (stringElementType.LengthSourceType ==
               StringLengthType.CONST) {
      readExpr = stringElementType.ConstLength == 0
          ? "\"\""
          : $"{READER}.{readMethod}({encodingTypeWithComma}{stringElementType.ConstLength})";
    } else if (stringElementType.LengthSourceType ==
               StringLengthType.IMMEDIATE_VALUE) {
      var lenReadMethod = SchemaGeneratorUtil.GetIntLabel(
          stringElementType.ImmediateLengthType);
      sw.WriteLine($"var l = {READER}.Read{lenReadMethod}();");
      readExpr = $"{READER}.{readMethod}({encodingTypeWithComma}l)";
    } else {
      readExpr = $"{READER}.ReadStringNT({encodingType})";
    }

    sw.WriteLine($"{prefixWithParen}{readExpr});");
  }

  private static void ResizeArray_(
      ISourceWriter sw,
      ISchemaValueMember member,
      string lengthText) {
    var sequenceType =
        Asserts.CastNonnull(member.MemberType as ISequenceMemberType);
    var memberName = member.Name.EscapeKeyword();
    var inPlace =
        sequenceType.SequenceType == SequenceType.MUTABLE_LIST ||
        sequenceType is {
            SequenceType: SequenceType.MUTABLE_SEQUENCE,
            IsLengthConst: false
        };
    sw.WriteLine(
        inPlace
            ? $"SequencesUtil.ResizeSequenceInPlace(this.{memberName}, {lengthText});"
            : $"this.{memberName} = SequencesUtil.CloneAndResizeSequence(this.{memberName}, {lengthText});");
  }

  private static void ReadIntoArray_(
      ISourceWriter sw,
      ISchemaValueMember member,
      string? targetAccessor = null,
      string? arrayLengthExpr = null) {
    var sequenceMemberType =
        Asserts.CastNonnull(member.MemberType as ISequenceMemberType);
    var sequenceType = sequenceMemberType.SequenceType;
    var memberName = member.Name.EscapeKeyword();
    var target = targetAccessor ?? $"this.{memberName}";
    var lengthExpr = arrayLengthExpr ?? $"{target}.{sequenceMemberType.LengthName}";

    if (sequenceType.IsISequence()) {
      sw.WriteLine($"{target}.Read({READER});");
      return;
    }

    if (sequenceMemberType.PointersToElements is { } pointersToElements) {
      ReadPointersToElementsArray_(
          sw,
          sequenceMemberType,
          member,
          pointersToElements,
          target,
          lengthExpr);
      return;
    }

    var elementType = sequenceMemberType.ElementType;
    if (elementType is IGenericMemberType
        genericElementType) {
      elementType =
          genericElementType.ConstraintType;
    }

    if (sequenceType == SequenceType.IMMUTABLE_ARRAY &&
        targetAccessor == null) {
      if (elementType is IPrimitiveMemberType readonlyPrimType) {
        sw.EnterBlock($"foreach (var e in {target})")
          .WriteLine($"{GetAssertOneViaMethodText_(readonlyPrimType, "e")};")
          .ExitBlock();
      } else if (elementType is IKnownStructMemberType readonlyKnownStructType) {
        var knownStructName = SchemaGeneratorUtil.GetKnownStructName(
            readonlyKnownStructType.KnownStruct);
        sw.EnterBlock($"foreach (var e in {target})")
          .WriteLine($"{READER}.Assert{knownStructName}(e);")
          .ExitBlock();
      } else if (elementType is IContainerMemberType readonlyContainerType) {
        sw.EnterBlock($"foreach (var e in {target})");
        if (readonlyContainerType.IsChild) {
          sw.WriteLine("e.Parent = this;");
        }
        sw.WriteLine($"e.Read({READER});");
        sw.ExitBlock();
      } else {
        throw new NotImplementedException();
      }
      return;
    }

    if (TryToReadManyIntoArrayViaMethod_(sw,
                                         sequenceMemberType,
                                         member,
                                         targetAccessor)) {
      return;
    }

    if (elementType is IPrimitiveMemberType primitiveElementType) {
      // Primitives that *do* need to be cast have to be read individually.
      if (!primitiveElementType.IsReadOnly || targetAccessor != null) {
        sw.EnterBlock(
              $"for (var i = 0; i < {lengthExpr}; ++i)")
          .WriteLine(
              $"{target}[i] = {GetReadOneViaMethodText_(primitiveElementType)};")
          .ExitBlock();
      } else {
        sw.EnterBlock(
              $"foreach (var e in {target})")
          .WriteLine(
              $"{GetAssertOneViaMethodText_(primitiveElementType, "e")};")
          .ExitBlock();
      }

      return;
    }

    if (elementType is IKnownStructMemberType knownStructElemType) {
      var knownStructName = SchemaGeneratorUtil.GetKnownStructName(
          knownStructElemType.KnownStruct);
      if (knownStructElemType.IsReadOnly && targetAccessor == null) {
        sw.EnterBlock($"foreach (var e in {target})")
          .WriteLine($"{READER}.Assert{knownStructName}(e);")
          .ExitBlock();
      } else {
        sw.EnterBlock($"for (var i = 0; i < {lengthExpr}; ++i)")
          .WriteLine($"{target}[i] = {READER}.Read{knownStructName}();")
          .ExitBlock();
      }
      return;
    }

    if (elementType is IContainerMemberType containerElementType) {
      var isStruct = containerElementType.IsStruct;
      var isIndexed = containerElementType.IsIndexed;
      var isChild = containerElementType.IsChild;

      if (!isStruct && !isIndexed) {
        sw.EnterBlock($"foreach (var e in {target})");

        if (isChild) {
          sw.WriteLine("e.Parent = this;");
        }

        sw.WriteLine($"e.Read({READER});");
        sw.ExitBlock();
      } else {
        sw.EnterBlock(
            $"for (var i = 0; i < {lengthExpr}; ++i)");
        sw.WriteLine(
            $"var e = {target}[i];");

        if (isChild) {
          sw.WriteLine("e.Parent = this;");
        }

        if (isIndexed) {
          sw.WriteLine("e.Index = i;");
        }

        sw.WriteLine($"e.Read({READER});");

        if (isStruct) {
          sw.WriteLine($"{target}[i] = e;");
        }

        sw.ExitBlock();
      }

      return;
    }

    // Anything that makes it down here probably isn't meant to be read.
    throw new NotImplementedException();
  }

  private static void ReadPointersToElementsArray_(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member,
      PointersToElementsModel pointersToElements,
      string targetAccessor,
      string arrayLengthExpr) {
    var ptrReadMethod =
        SchemaGeneratorUtil.GetIntLabel(pointersToElements.PointerType);

    var elementType = sequenceMemberType.ElementType;
    if (elementType is IGenericMemberType genericElementType) {
      elementType = genericElementType.ConstraintType;
    }

    sw.EnterBlock(
        $"for (var i = 0; i < {arrayLengthExpr}; ++i)");
    if (pointersToElements.SelfRelative) {
      sw.WriteLine($"var _ptrPos = {READER}.Position;");
    }
    sw.WriteLine($"var ptr = {READER}.Read{ptrReadMethod}();");
    if (pointersToElements.NullValue is { } nullValue) {
      var isUnsigned = pointersToElements.PointerType is SchemaIntegerType.BYTE
          or SchemaIntegerType.UINT16
          or SchemaIntegerType.UINT24
          or SchemaIntegerType.UINT32
          or SchemaIntegerType.UINT64;
      var nullValueExpr = nullValue < 0 && isUnsigned
          ? $"unchecked(({SchemaGeneratorUtil.GetTypeName(pointersToElements.PointerType.AsNumberType())}) ({nullValue}L))"
          : $"{nullValue}";
      sw.EnterBlock($"if (ptr == {nullValueExpr})");
      sw.WriteLine($"{targetAccessor}[i] = null;");
      sw.WriteLine("continue;");
      sw.ExitBlock();
    }

    string targetPosExpr;
    if (pointersToElements.SelfRelative) {
      targetPosExpr = "_ptrPos + ptr";
    } else if (pointersToElements.BaseChain is { } ptrsBaseChain) {
      targetPosExpr =
          $"this.{FormatEscapedMemberPath_(ptrsBaseChain.RawPath)} + ptr";
    } else {
      targetPosExpr = "ptr";
    }

    if (pointersToElements.PointerType == SchemaIntegerType.UINT64) {
      targetPosExpr = $"(long) ({targetPosExpr})";
    }

    sw.EnterBlock($"{READER}.ScopedReadAt({targetPosExpr}, () =>");
    switch (elementType) {
      case IPrimitiveMemberType primitiveElementType: {
        sw.WriteLine(
            $"{targetAccessor}[i] = {GetReadOneViaMethodText_(primitiveElementType)};");
        break;
      }
      case IKnownStructMemberType knownStructElementType: {
        var knownStructName = SchemaGeneratorUtil.GetKnownStructName(
            knownStructElementType.KnownStruct);
        sw.WriteLine(
            $"{targetAccessor}[i] = {READER}.Read{knownStructName}();");
        break;
      }
      case IStringType stringElementType: {
        var encodingType = stringElementType.EncodingType != StringEncodingType.ASCII
            ? $"StringEncodingType.{stringElementType.EncodingType}"
            : "";
        var encodingTypeWithComma =
            encodingType.Length > 0 ? $"{encodingType}, " : "";
        var readMethod = stringElementType.IsNullTerminated
            ? "ReadStringNT"
            : "ReadString";
        string readExpr;
        if (stringElementType.LengthSourceType ==
            StringLengthType.NULL_TERMINATED) {
          readExpr = $"{READER}.ReadStringNT({encodingType})";
        } else if (stringElementType.LengthSourceType ==
                   StringLengthType.TERMINATED_BY) {
          var charLiteral =
              Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(
                  stringElementType.Terminator,
                  true);
          readExpr =
              $"{READER}.ReadUpTo({encodingTypeWithComma}{charLiteral})";
        } else if (stringElementType.LengthSourceType ==
                   StringLengthType.CONST) {
          readExpr = stringElementType.ConstLength == 0
              ? "\"\""
              : $"{READER}.{readMethod}({encodingTypeWithComma}{stringElementType.ConstLength})";
        } else if (stringElementType.LengthSourceType ==
                   StringLengthType.IMMEDIATE_VALUE) {
          var lenReadMethod = SchemaGeneratorUtil.GetIntLabel(
              stringElementType.ImmediateLengthType);
          sw.WriteLine($"var l = {READER}.Read{lenReadMethod}();");
          readExpr = $"{READER}.{readMethod}({encodingTypeWithComma}l)";
        } else if (stringElementType.LengthSourceType ==
                   StringLengthType.OTHER_MEMBER) {
          var lenMember = stringElementType.LengthMember!;
          var lenName = lenMember.Name.EscapeKeyword();
          var castText = lenMember.PrimitiveType == SchemaPrimitiveType.UINT64
              ? "(long) "
              : "";
          readExpr = $"{READER}.{readMethod}({encodingTypeWithComma}{castText}this.{lenName})";
        } else {
          readExpr = $"{READER}.ReadStringNT({encodingType})";
        }

        if (member.IsShared) {
          sw.WriteLine($"var _absPos = {READER}.GetAbsolutePosition();");
          sw.EnterBlock($"if ({READER}.TryGetShared<string>(_absPos, out var _shared))");
          sw.WriteLine($"{targetAccessor}[i] = _shared;");
          sw.ExitBlock();
          sw.EnterBlock("else");
          sw.WriteLine($"var _str = {readExpr};");
          sw.WriteLine($"{READER}.SetShared(_absPos, _str);");
          sw.WriteLine($"{targetAccessor}[i] = _str;");
          sw.ExitBlock();
        } else {
          sw.WriteLine($"{targetAccessor}[i] = {readExpr};");
        }
        break;
      }
      case IContainerMemberType containerElementType: {
        var elemTypeName = sequenceMemberType.ElementNonNullableQualifiedName;
        if (member.IsShared) {
          sw.WriteLine($"var _absPos = {READER}.GetAbsolutePosition();");
          sw.EnterBlock($"if ({READER}.TryGetShared<{elemTypeName}>(_absPos, out var _shared))");
          sw.WriteLine($"{targetAccessor}[i] = _shared;");
          sw.ExitBlock();
          sw.EnterBlock("else");
          sw.WriteLine($"var e = new {elemTypeName}();");
          sw.WriteLine($"{READER}.SetShared(_absPos, e);");
          if (containerElementType.IsChild) {
            sw.WriteLine("e.Parent = this;");
          }
          if (containerElementType.IsIndexed) {
            sw.WriteLine("e.Index = i;");
          }
          sw.WriteLine($"e.Read({READER});");
          sw.WriteLine($"{targetAccessor}[i] = e;");
          sw.ExitBlock();
        } else {
          sw.WriteLine($"var e = new {elemTypeName}();");
          if (containerElementType.IsChild) {
            sw.WriteLine("e.Parent = this;");
          }
          if (containerElementType.IsIndexed) {
            sw.WriteLine("e.Index = i;");
          }
          sw.WriteLine($"e.Read({READER});");
          sw.WriteLine($"{targetAccessor}[i] = e;");
        }
        break;
      }
      default: {
        throw new NotImplementedException();
      }
    }
    sw.WriteLine("});");
    sw.ExitBlock();
  }

  private static bool TryToReadManyIntoArrayViaMethod_(
      ISourceWriter sw,
      ISequenceMemberType sequenceMemberType,
      ISchemaValueMember member,
      string? targetAccessor = null) {
    string spanText;
    if (targetAccessor != null) {
      spanText = targetAccessor;
    } else if (!SchemaGeneratorUtil.TryToGetSequenceAsSpan(sequenceMemberType,
                                                           member,
                                                           out spanText)) {
      return false;
    }

    var elementType = sequenceMemberType.ElementType;
    if (elementType is IGenericMemberType genericElementType) {
      elementType = genericElementType.ConstraintType;
    }

    if (targetAccessor == null && elementType!.IsReadOnly) {
      return false;
    }

    if (!SchemaGeneratorUtil.TryToGetLabelForMethodWithoutCast(
            elementType!,
            out var label)) {
      return false;
    }

    sw.WriteLine($"{READER}.Read{label}s({spanText});");
    return true;
  }

  private static string GetReadOneViaMethodText_(
      IMemberType memberType) {
    if (memberType is IFloatMemberType {
            FixedPoint: { } fixedPoint
        } floatMemberType) {
      var target = floatMemberType.PrimitiveType is SchemaPrimitiveType.SINGLE
          ? "Single"
          : "Double";
      var readIntegerText =
          $"{READER}.Read{SchemaGeneratorUtil.GetIntLabel(fixedPoint.IntegerType)}()";
      return
          $"BitLogic.ConvertFixedPointTo{target}({readIntegerText}, {fixedPoint.SignBits}, {fixedPoint.IntegerBits}, {fixedPoint.FractionBits})";
    }

    var readLabel = SchemaGeneratorUtil.GetLabelForMethod(memberType);
    var readText = $"{READER}.Read{readLabel}()";

    var castText = "";
    if (memberType is IPrimitiveMemberType primitiveMemberType) {
      var primitiveType = primitiveMemberType.PrimitiveType;
      var isBoolean = primitiveType == SchemaPrimitiveType.BOOLEAN;
      if (isBoolean) {
        readText += " != 0";
      }

      var altFormat = primitiveMemberType.AltFormat;
      if (primitiveMemberType.UseAltFormat &&
          !isBoolean &&
          primitiveType !=
          altFormat.AsPrimitiveType().GetUnderlyingPrimitiveType()) {
        var castType = primitiveType == SchemaPrimitiveType.ENUM
            ? primitiveMemberType.EnumQualifiedName
            : SchemaGeneratorUtil.GetTypeName(
                primitiveMemberType.PrimitiveType.AsNumberType());
        castText = $"({castType}) ";
      }
    }

    return $"{castText}{readText}";
  }

  private static string GetAssertOneViaMethodText_(
      IMemberType memberType,
      string accessText) {
    if (memberType is IFloatMemberType {
            FixedPoint: { } fixedPoint
        } floatMemberType) {
      var target = floatMemberType.PrimitiveType is SchemaPrimitiveType.SINGLE
          ? "Single"
          : "Double";
      var assertIntegerText =
          $"{READER}.Assert{SchemaGeneratorUtil.GetIntLabel(fixedPoint.IntegerType)}";
      var valueExpr = floatMemberType.IsNullable ? $"{accessText}.Value" : accessText;
      var convertedExpr =
          $"BitLogic.Convert{target}ToFixedPoint({valueExpr}, {fixedPoint.SignBits}, {fixedPoint.IntegerBits}, {fixedPoint.FractionBits})";
      var castPrefix = fixedPoint.IntegerType == SchemaIntegerType.UINT32
          ? ""
          : $"({SchemaGeneratorUtil.GetTypeName(fixedPoint.IntegerType.AsNumberType())}) ";
      return $"{assertIntegerText}({castPrefix}{convertedExpr})";
    }

    var assertLabel = SchemaGeneratorUtil.GetLabelForMethod(memberType);
    var assertMethod = $"{READER}.Assert{assertLabel}";

    var castText = "";
    if (memberType is IPrimitiveMemberType primitiveMemberType) {
      var primitiveType = primitiveMemberType.PrimitiveType;
      var altFormat = primitiveMemberType.AltFormat;

      var assertType = primitiveMemberType.UseAltFormat
          ? altFormat.AsPrimitiveType()
          : primitiveType;

      bool needToCast;
      if (primitiveType == SchemaPrimitiveType.BOOLEAN) {
        accessText += " ? 1 : 0";
        needToCast = !assertType.AsIntegerType().CanAcceptAnInt32();
        if (needToCast) {
          accessText = $"({accessText})";
        }
      } else {
        needToCast = primitiveMemberType.UseAltFormat &&
                     primitiveType !=
                     altFormat.AsPrimitiveType().GetUnderlyingPrimitiveType();
      }

      if (needToCast) {
        var castType =
            SchemaGeneratorUtil.GetTypeName(assertType.AsNumberType());
        castText = $"({castType}) ";
      }
    }

    return $"{assertMethod}({castText}{accessText})";
  }
}