using System;
using System.Collections.Generic;

using schema.binary.attributes;
using schema.binary.dependencies;
using schema.binary.steps;
using schema.binary.text.emitters;
using schema.util.symbols;
using schema.util.text;


namespace schema.binary.text;

public class BinarySchemaReaderGenerator {
  public const string READER = "br";

  public string Generate(IBinarySchemaContainer container) {
    var dependencies = new HashSet<string>(StringComparer.Ordinal);
    this.CollectUsings(container, dependencies);

    return BinarySchemaFileGenerator.GenerateWrapped(
        container.Type,
        dependencies,
        sw => {
          sw.EnterBlock(container.Type.DeclarationHeader);
          this.WriteBody(sw, container);
          sw.ExitBlock();
        });
  }

  internal void CollectUsings(
      IBinarySchemaContainer container,
      ISet<string> dependencies) {
    dependencies.Add("System");
    dependencies.Add("schema.binary");
    if (container.DependsOnSequenceImports()) {
      dependencies.Add("schema.util.sequences");
    }

    if (container.DependsOnSchemaAttributes()) {
      dependencies.Add("schema.binary.attributes");
    }

    if (container.DependsOnSchemaUtil()) {
      dependencies.Add("schema.util");
    }

    if (container.DependsOnReaderAsserts()) {
      dependencies.Add("schema.util.asserts");
    }

    if (container.DependsOnCollectionsImports()) {
      dependencies.Add("System.Collections.Generic");
    }
  }

  internal void WriteBody(
      ISourceWriter sw,
      IBinarySchemaContainer container) {
    var steps = container.ToBinarySteps();
    sw.EnterBlock($"public void Read(IBinaryReader {READER})");
    ProvideCodegen.WriteInjectAssignments(sw, container, READER);
    if (container.IsBlittable) {
      sw.EnterBlock($"if ({READER}.TryReadBlittable<{container.Type.FullTypeKey}>(out var _blitted))");
      sw.WriteLine("this = _blitted;");
      ValidationCodegen.EmitAllValidationsForBlittable(sw, container);
      sw.WriteLine("return;");
      sw.ExitBlock();
    }
    ProvideCodegen.WriteProvideContainerBegin(sw, container, READER);
    EmitCapturedPositionDeclarations_(sw, steps);
    HandleSteps_(sw, steps, false);
    ValidationCodegen.EmitContainerValidations(sw, container);
    ProvideCodegen.WriteProvideContainerEnd(sw, container, READER);
    sw.ExitBlock();
  }

  private static void EmitCapturedPositionDeclarations_(
      ISourceWriter sw,
      IEnumerable<IBinaryStep> steps) {
    foreach (var step in steps) {
      switch (step) {
        case CapturePositionBinaryStep capStep: {
          sw.WriteLine($"long _pos_{capStep.MemberName.TrimStart('@')} = 0;");
          break;
        }
        case AtPositionBinarySteps atPos: {
          EmitCapturedPositionDeclarations_(sw, atPos.ValidOffsetChildren);
          EmitCapturedPositionDeclarations_(sw, atPos.InvalidValidOffsetChildren);
          break;
        }
        case IfBinarySteps ifSteps: {
          EmitCapturedPositionDeclarations_(sw, ifSteps.TrueChildren);
          EmitCapturedPositionDeclarations_(sw, ifSteps.FalseChildren);
          break;
        }
        case IGroupBinaryStep groupStep: {
          EmitCapturedPositionDeclarations_(sw, groupStep.Children);
          break;
        }
      }
    }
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
            AlignSourceType.Const       => $"{alignStart.ConstAlign}",
            AlignSourceType.OtherMember => FormatAlignMember_(alignStart.OtherMember!),
        };
        var fillArg = alignStart.FillByte != 0 ? $", 0x{alignStart.FillByte:X2}" : "";
        sw.WriteLine($"{READER}.Align({valueName}{fillArg});");
        break;
      }
      case AlignEndBinaryStep alignEndBinaryStep: {
        var alignEnd = alignEndBinaryStep.Attribute;
        var valueName = alignEnd.Method switch {
            AlignSourceType.Const       => $"{alignEnd.ConstAlign}",
            AlignSourceType.OtherMember => FormatAlignMember_(alignEnd.OtherMember!),
        };
        var fillArg = alignEnd.FillByte != 0 ? $", 0x{alignEnd.FillByte:X2}" : "";
        sw.WriteLine($"{READER}.Align({valueName}{fillArg});");
        break;
      }
      case PadStartBinaryStep padStartStep: {
        var fillArg = padStartStep.FillByte != 0 ? $", 0x{padStartStep.FillByte:X2}" : "";
        sw.WriteLine($"{READER}.SkipPadding({padStartStep.Count}{fillArg});");
        break;
      }
      case PadEndBinaryStep padEndStep: {
        var fillArg = padEndStep.FillByte != 0 ? $", 0x{padEndStep.FillByte:X2}" : "";
        sw.WriteLine($"{READER}.SkipPadding({padEndStep.Count}{fillArg});");
        break;
      }
      case FixedExpectationBinaryStep expStep: {
        PrimitiveCodegen.EmitReadExpectation(sw, expStep.Expectation, READER);
        break;
      }
      case AtPositionBinarySteps atPositionBinarySteps: {
        var offset = atPositionBinarySteps.Offset;
        var nullValue = offset.NullValue;
        var offsetExpr = offset.OffsetMemberName is { } offsetMemberName
            ? $"this.{CodegenFormatting.FormatEscapedMemberPath(offsetMemberName)}"
            : $"{offset.ConstOffset}";

        var conditions = new List<string>();
        if (nullValue != null && offset.OffsetMemberName != null) {
          var nullValueExpr = offset.OffsetMemberType is { } offsetMemberType
              ? CodegenFormatting.FormatNullSentinelLiteral(
                  offsetMemberType,
                  nullValue.Value)
              : $"{nullValue.Value}";
          conditions.Add($"{offsetExpr} != {nullValueExpr}");
        }

        string targetPositionExpr;
        if (offset.AddressMask != 0 ||
            offset.SubtractBase != 0 ||
            offset.OffsetBias != 0 ||
            offset.FromEnd) {
          var selfBaseExpr = offset.SelfRelative
              ? offset.OffsetMemberName is { } selfOffName
                  ? $"_pos_{selfOffName.TrimStart('@')}"
                  : "tempLocation"
              : null;
          var explicitBaseExpr = offset.BaseChain is { } baseChain
              ? $"this.{CodegenFormatting.FormatEscapedMemberPath(baseChain.RawPath)}"
              : null;
          targetPositionExpr =
              CodegenFormatting.FormatExtendedPointerTargetPositionExpr(
                  offsetExpr,
                  offset.BytesPerUnit,
                  offset.AddressMask,
                  offset.SubtractBase,
                  offset.OffsetBias,
                  offset.FromEnd,
                  offset.SelfRelative,
                  selfBaseExpr,
                  explicitBaseExpr,
                  READER);
        } else {
          string scaledOffsetExpr = offset.BytesPerUnit > 1
              ? CodegenFormatting.FormatScaledBytes(offsetExpr, offset.BytesPerUnit)
              : offsetExpr;
          if (offset.OffsetMemberType == IntegerType.UInt64 &&
              offset.BytesPerUnit <= 1 &&
              (offset.SelfRelative || offset.BaseChain != null)) {
            scaledOffsetExpr = $"(long) {scaledOffsetExpr}";
          }

          if (offset.SelfRelative) {
            targetPositionExpr = offset.OffsetMemberName is { } selfOffsetName
                ? $"(_pos_{selfOffsetName.TrimStart('@')} + {scaledOffsetExpr})"
                : $"(tempLocation + {scaledOffsetExpr})";
          } else if (offset.BaseChain is { } baseChain) {
            var escapedBasePath = CodegenFormatting.FormatEscapedMemberPath(baseChain.RawPath);
            targetPositionExpr = $"(this.{escapedBasePath} + {scaledOffsetExpr})";
          } else {
            targetPositionExpr = scaledOffsetExpr;
          }

          if (offset.OffsetMemberType == IntegerType.UInt64 &&
              offset.BytesPerUnit <= 1 &&
              !offset.SelfRelative &&
              offset.BaseChain == null) {
            targetPositionExpr = $"(long) {targetPositionExpr}";
          }
        }

        HandleMaybeIfBlock_(
            sw,
            conditions,
            enteredBlock => {
              if (!enteredBlock) {
                sw.EnterBlock();
              }

              sw.WriteLine($"var tempLocation = {READER}.Position;")
                .WriteLine($"{READER}.Position = {targetPositionExpr};");

              HandleSteps_(sw, atPositionBinarySteps.ValidOffsetChildren, true);

              sw.WriteLine($"{READER}.Position = tempLocation;");

              if (!enteredBlock) {
                sw.ExitBlock();
              }
            },
            () => {
              HandleSteps_(
                  sw,
                  atPositionBinarySteps.InvalidValidOffsetChildren,
                  inBlock);
            });
        break;
      }
      case IfBinarySteps ifBinarySteps: {
        if (ifBinarySteps.IsNotEof) {
          HandleMaybeIfBlock_(
              sw,
              [$"!{READER}.Eof"],
              enteredBlock => {
                HandleSteps_(sw, ifBinarySteps.TrueChildren, inBlock || enteredBlock);
              },
              () => {
                HandleSteps_(sw, ifBinarySteps.FalseChildren, true);
              });
          break;
        }

        var ifAttribute = ifBinarySteps.Attribute!;
        if (ifAttribute.SourceType == IfSourceType.ImmediateValue) {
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
              [CodegenFormatting.FormatIfCondition(ifAttribute)],
              enteredBlock => {
                HandleSteps_(sw, ifBinarySteps.TrueChildren, inBlock || enteredBlock);
              },
              () => {
                HandleSteps_(sw, ifBinarySteps.FalseChildren, true);
              });
        }
        break;
      }
      case PositionScopeBinaryStep positionScopeBinaryStep: {
        sw.WriteLine($"{READER}.PushBasePositionScope();");
        HandleSteps_(sw, positionScopeBinaryStep.Children, inBlock);
        sw.WriteLine($"{READER}.PopBasePositionScope();");
        break;
      }
      case ChunkLoopBinaryStep chunkLoopStep: {
        UnionCodegen.EmitChunkLoopRead(sw, chunkLoopStep.ChunkLoop);
        break;
      }
      case ContainerEndiannessBinaryStep containerEndiannessBinaryStep: {
        var endianness = containerEndiannessBinaryStep.Endianness;
        if (endianness.Kind == EndiannessBindingKind.BOM) {
          var bomArg = endianness.BigEndianBom == 0xFEFF
              ? ""
              : $"0x{endianness.BigEndianBom:X4}";
          sw.WriteLine(
              $"{READER}.PushContainerEndianness({READER}.ReadBom({bomArg}));");
        } else {
          sw.WriteLine(
              $"{READER}.PushContainerEndianness({CodegenFormatting.FormatEndiannessArg(endianness)});");
        }
        HandleSteps_(sw, containerEndiannessBinaryStep.Children, inBlock);
        sw.WriteLine($"{READER}.PopEndianness();");
        break;
      }
      case MemberEndiannessBinaryStep memberEndiannessBinaryStep: {
        var endianness = memberEndiannessBinaryStep.Endianness;
        sw.WriteLine(
            $"{READER}.PushMemberEndianness({CodegenFormatting.FormatEndiannessArg(endianness)});");
        HandleSteps_(sw, memberEndiannessBinaryStep.Children, inBlock);
        sw.WriteLine($"{READER}.PopEndianness();");
        break;
      }
      case ScopedSizeBinaryStep scopedSizeBinaryStep: {
        var attr = scopedSizeBinaryStep.Attribute;
        var includedHeaderBytes = attr.IncludedHeaderBytes;
        var bytesPerUnit = attr.BytesPerUnit;
        switch (attr.Method) {
          case ScopedSizeType.ImmediateValue: {
            var sizeTypeLabel = SchemaGeneratorUtil.GetPrimitiveLabel(
                attr.SizeType.AsNumberType().AsPrimitiveType());
            sw.EnterBlock();
            sw.WriteLine($"var subSize = {READER}.Read{sizeTypeLabel}();");
            var scaledExpr = CodegenFormatting.FormatScaledBytes(
                "subSize",
                bytesPerUnit,
                needsLongCast: includedHeaderBytes != 0 ||
                               attr.SizeType == IntegerType.UInt64);
            var sizeExpr = includedHeaderBytes != 0
                ? $"({scaledExpr} - ({includedHeaderBytes}))"
                : scaledExpr;
            sw.WriteLine($"var _scopedEnd = {READER}.BeginScopedRead({sizeExpr});");
            sw.EnterBlock("try");
            HandleSteps_(sw, scopedSizeBinaryStep.Children, true);
            sw.ExitBlock();
            sw.EnterBlock("finally");
            sw.WriteLine($"{READER}.EndScopedRead();");
            sw.WriteLine($"{READER}.Position = _scopedEnd;");
            sw.ExitBlock();
            sw.ExitBlock();
            break;
          }
          case ScopedSizeType.OtherMember: {
            var otherMemberName =
                CodegenFormatting.FormatEscapedMemberPath(attr.OtherMember!.Name);
            var rawExpr = $"this.{otherMemberName}";
            var scaledExpr = CodegenFormatting.FormatScaledBytes(
                rawExpr,
                bytesPerUnit,
                needsLongCast: includedHeaderBytes != 0 ||
                               attr.OtherMember.PrimitiveType == SchemaPrimitiveType.UInt64);
            var sizeExpr = includedHeaderBytes != 0
                ? $"({scaledExpr} - ({includedHeaderBytes}))"
                : scaledExpr;
            sw.EnterBlock();
            sw.WriteLine($"var _scopedEnd = {READER}.BeginScopedRead({sizeExpr});");
            sw.EnterBlock("try");
            HandleSteps_(sw, scopedSizeBinaryStep.Children, true);
            sw.ExitBlock();
            sw.EnterBlock("finally");
            sw.WriteLine($"{READER}.EndScopedRead();");
            sw.WriteLine($"{READER}.Position = _scopedEnd;");
            sw.ExitBlock();
            sw.ExitBlock();
            break;
          }
          case ScopedSizeType.ConstSize: {
            sw.EnterBlock();
            sw.WriteLine($"var _scopedEnd = {READER}.BeginScopedRead({attr.ConstSize});");
            sw.EnterBlock("try");
            HandleSteps_(sw, scopedSizeBinaryStep.Children, true);
            sw.ExitBlock();
            sw.EnterBlock("finally");
            sw.WriteLine($"{READER}.EndScopedRead();");
            sw.WriteLine($"{READER}.Position = _scopedEnd;");
            sw.ExitBlock();
            sw.ExitBlock();
            break;
          }
          default: throw new ArgumentOutOfRangeException();
        }
        break;
      }
      case QueueBinaryStep queueBinaryStep: {
        HandleSteps_(sw, queueBinaryStep.Children, inBlock);
        break;
      }
      case PushQueueScopeBinaryStep or EmitQueueBinaryStep: {
        break;
      }
      case CapturePositionBinaryStep capStep: {
        sw.WriteLine(
            $"_pos_{capStep.MemberName.TrimStart('@')} = {READER}.Position;");
        break;
      }
      case UnionTagSyncBinaryStep or AssignParentBinaryStep
          or WriteSequenceImmediateLengthBinaryStep: {
        break;
      }
      case TransformBinaryStep transformStep: {
        sw.WriteLine(
            $"{READER}.BeginTransformRead(static _raw => new {transformStep.Transform.TransformQualifiedName}().Decode(_raw));");
        sw.EnterBlock("try");
        HandleSteps_(sw, transformStep.Children, true);
        sw.ExitBlock();
        sw.EnterBlock("finally");
        sw.WriteLine($"{READER}.EndTransformRead();");
        sw.ExitBlock();
        break;
      }
      case ValidateMemberBinaryStep validateStep: {
        HandleSteps_(sw, validateStep.Children, inBlock);
        ValidationCodegen.EmitMemberValidations(sw, validateStep.Member);
        break;
      }
      case MemberTrackingBinaryStep or SharedMemberBinaryStep
          or SharedMemberBeginEndBinaryStep or NullableGuardBinaryStep: {
        HandleSteps_(sw, ((IGroupBinaryStep) step).Children, inBlock);
        break;
      }
      case MemberBinaryStep memberBinaryStep: {
        ReadMember_(sw, memberBinaryStep.Member, inBlock);
        break;
      }
      case ProvideBinaryStep provideBinaryStep: {
        ProvideCodegen.WriteProvideStep(sw, provideBinaryStep, READER);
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
              } else if (clearSeqType.SequenceType == SequenceType.MEMORY) {
                sw.WriteLine(
                    $"this.{memberName} = Memory<{clearSeqType.ElementQualifiedName}>.Empty;");
              } else if (clearSeqType.SequenceType == SequenceType.READ_ONLY_MEMORY) {
                sw.WriteLine(
                    $"this.{memberName} = ReadOnlyMemory<{clearSeqType.ElementQualifiedName}>.Empty;");
              } else {
                SequenceCodegen.EmitResizeArray(sw, member, "0");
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
      ReadValueMember_(sw, valueMember, inBlock);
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
        PrimitiveCodegen.EmitReadMember(sw, member);
        break;
      }
      case IStringType: {
        StringCodegen.EmitReadMember(sw, member, inBlock);
        break;
      }
      case IContainerMemberType containerMemberType: {
        ContainerCodegen.EmitReadMember(sw, containerMemberType, member);
        break;
      }
      case IUnionMemberType unionMemberType: {
        UnionCodegen.EmitReadMember(sw, unionMemberType, member);
        break;
      }
      case IKnownStructMemberType knownStructMemberType: {
        KnownStructCodegen.EmitReadMember(sw, knownStructMemberType, member);
        break;
      }
      case ISequenceMemberType: {
        SequenceCodegen.EmitReadArray(sw, member);
        break;
      }
      case IConverterMemberType converterMemberType: {
        if (converterMemberType.IsConverterValid) {
          var memberName = member.Name.EscapeKeyword();
          sw.WriteLine(
              $"this.{memberName} = new {converterMemberType.ConverterQualifiedName}().Read({READER});");
        }
        break;
      }
      default: {
        throw new NotImplementedException();
      }
    }
  }

  private static void HandleMaybeIfBlock_(
      ISourceWriter sw,
      IReadOnlyList<string> conditions,
      Action<bool> trueHandler,
      Action? falseHandler = null) {
    var conditionText =
        conditions.Count > 0 ? string.Join(" && ", conditions) : null;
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

  internal static string FormatAlignMember_(
      IMemberReference otherMember,
      string selfAccessor = "this") {
    var access =
        $"{selfAccessor}.{CodegenFormatting.FormatEscapedMemberPath(otherMember.Name)}";
    return otherMember.PrimitiveType is SchemaPrimitiveType.Byte
                                     or SchemaPrimitiveType.UInt16
                                     or SchemaPrimitiveType.UInt32
        ? access
        : $"checked((uint) {access})";
  }
}