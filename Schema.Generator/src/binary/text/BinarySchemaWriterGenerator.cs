using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using schema.binary.attributes;
using schema.binary.dependencies;
using schema.binary.steps;
using schema.binary.text.emitters;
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
          ProvideCodegen.WriteInjectAssignments(sw, container, WRITER);
          UnionCodegen.EmitWriteTagSyncs(sw, container);
          sw.WriteLine($"{WRITER}.PushContainerScope();");
          ProvideCodegen.WriteProvideContainerBegin(
              sw,
              container,
              WRITER,
              alreadyInTry: true);
          sw.EnterBlock("try");
          HandleSteps_(sw, steps, WRITER);
          sw.ExitBlock();
          sw.EnterBlock("finally");
          ProvideCodegen.WriteProvideContainerEnd(
              sw,
              container,
              WRITER,
              keepTryOpen: true);
          sw.WriteLine($"{WRITER}.PopContainerScope();");
          sw.ExitBlock();
          sw.ExitBlock();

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
            AlignSourceType.Const       => $"{alignStart.ConstAlign}",
            AlignSourceType.OtherMember => BinarySchemaReaderGenerator.FormatAlignMember_(alignStart.OtherMember!),
        };
        var fillArg = alignStart.FillByte != 0 ? $", 0x{alignStart.FillByte:X2}" : "";
        sw.WriteLine($"{writerName}.Align({valueName}{fillArg});");
        break;
      }
      case AlignEndBinaryStep alignEndBinaryStep: {
        var alignEnd = alignEndBinaryStep.Attribute;
        var valueName = alignEnd.Method switch {
            AlignSourceType.Const       => $"{alignEnd.ConstAlign}",
            AlignSourceType.OtherMember => BinarySchemaReaderGenerator.FormatAlignMember_(alignEnd.OtherMember!),
        };
        var fillArg = alignEnd.FillByte != 0 ? $", 0x{alignEnd.FillByte:X2}" : "";
        sw.WriteLine($"{writerName}.Align({valueName}{fillArg});");
        break;
      }
      case PadStartBinaryStep padStartStep: {
        if (padStartStep.FillByte == 0) {
          sw.WriteLine($"{writerName}.WriteZeros({padStartStep.Count});");
        } else {
          sw.WriteLine($"{writerName}.Fill({padStartStep.Count}, 0x{padStartStep.FillByte:X2});");
        }
        break;
      }
      case PadEndBinaryStep padEndStep: {
        if (padEndStep.FillByte == 0) {
          sw.WriteLine($"{writerName}.WriteZeros({padEndStep.Count});");
        } else {
          sw.WriteLine($"{writerName}.Fill({padEndStep.Count}, 0x{padEndStep.FillByte:X2});");
        }
        break;
      }
      case FixedExpectationBinaryStep expStep: {
        PrimitiveCodegen.EmitWriteExpectation(sw, expStep.Expectation, writerName);
        break;
      }
      case AtPositionBinarySteps atPositionBinarySteps: {
        HandleSteps_(sw, atPositionBinarySteps.ValidOffsetChildren, writerName);
        break;
      }
      case IfBinarySteps ifBinarySteps: {
        var ifAttribute = ifBinarySteps.Attribute;
        var member = ifBinarySteps.Member;
        var memberName = member.Name.EscapeKeyword();
        var shouldSkipWhenNull = member.MemberType.IsNullable;
        if (ifAttribute.SourceType == IfSourceType.ImmediateValue) {
          sw.WriteLine(
              $"{PrimitiveCodegen.GetWritePrimitiveText(SchemaPrimitiveType.Boolean, ifAttribute.ImmediateBooleanType.AsNumberType(), $"this.{memberName} != null", writerName)};");
        }

        if (shouldSkipWhenNull) {
          sw.EnterBlock($"if (this.{memberName} != null)");
        }

        HandleSteps_(sw, ifBinarySteps.TrueChildren, writerName);

        if (shouldSkipWhenNull) {
          sw.ExitBlock();
          if (member.SectionName == null) {
            sw.EnterBlock("else");
            sw.WriteLine($"{writerName}.MarkStartOfMember(\"{member.Name}\");");
            sw.WriteLine($"{writerName}.MarkEndOfMember();");
            sw.ExitBlock();
          }
        }
        break;
      }
      case PositionScopeBinaryStep positionScopeBinaryStep: {
        sw.WriteLine($"{writerName}.PushPositionScope();");
        HandleSteps_(sw, positionScopeBinaryStep.Children, writerName);
        sw.WriteLine($"{writerName}.PopPositionScope();");
        break;
      }
      case ContainerEndiannessBinaryStep containerEndiannessBinaryStep: {
        var endianness = containerEndiannessBinaryStep.Endianness;
        sw.WriteLine(
            $"{writerName}.PushContainerEndianness({SchemaGeneratorUtil.GetEndiannessName(endianness)});");
        HandleSteps_(sw, containerEndiannessBinaryStep.Children, writerName);
        sw.WriteLine($"{writerName}.PopEndianness();");
        break;
      }
      case MemberEndiannessBinaryStep memberEndiannessBinaryStep: {
        var endianness = memberEndiannessBinaryStep.Endianness;
        sw.WriteLine(
            $"{writerName}.PushMemberEndianness({SchemaGeneratorUtil.GetEndiannessName(endianness)});");
        HandleSteps_(sw, memberEndiannessBinaryStep.Children, writerName);
        sw.WriteLine($"{writerName}.PopEndianness();");
        break;
      }
      case PushQueueScopeBinaryStep pushQueueScopeBinaryStep: {
        sw.WriteLine(
            $"{writerName}.PushQueueScope({CodegenFormatting.FormatStringLiteral(pushQueueScopeBinaryStep.QueueName)});");
        break;
      }
      case QueueBinaryStep queueBinaryStep: {
        var queueNameLit =
            CodegenFormatting.FormatStringLiteral(queueBinaryStep.QueueName);
        var member = queueBinaryStep.Member;
        var memberName = member.Name.EscapeKeyword();
        var needsNullGuard = member.MemberType.IsNullable && member.If == null;
        if (needsNullGuard) {
          sw.EnterBlock($"if (this.{memberName} != null)");
        }

        var sharedVar = $"_shared_{member.Name.TrimStart('@')}";
        if (member.IsShared) {
          sw.EnterBlock(
              $"if ({writerName}.TryBeginSharedWrite(this.{memberName}, out var {sharedVar}))");
        }

        var innerWriterName =
            CodegenFormatting.GetInnerWriterName(writerName, WRITER);
        sw.EnterBlock($"{writerName}.DeferToQueue({queueNameLit}, {innerWriterName} =>");
        HandleSteps_(sw, queueBinaryStep.Children, innerWriterName);
        sw.ExitBlock(");");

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
      case EmitQueueBinaryStep emitQueueBinaryStep: {
        sw.WriteLine(
            $"{writerName}.PopAndEmitQueueScope({CodegenFormatting.FormatStringLiteral(emitQueueBinaryStep.QueueName)});");
        break;
      }
      case ScopedSizeBinaryStep scopedSizeBinaryStep: {
        var attr = scopedSizeBinaryStep.Attribute;
        if (attr.Method == ScopedSizeType.ImmediateValue) {
          var sizeType = attr.SizeType;
          var sizePatchVar = $"_sizePatch_{writerName}";
          var subSizeVar = $"_subSize_{writerName}";
          var biasedExpr = attr.IncludedHeaderBytes == 0
              ? subSizeVar
              : $"{subSizeVar} + ({attr.IncludedHeaderBytes})";

          sw.EnterBlock();
          sw.WriteLine(
              $"var {sizePatchVar} = {writerName}.ReservePatch(SchemaIntegerType.{sizeType});");
          sw.EnterBlock($"var {subSizeVar} = {writerName}.ScopedWrite(() =>");
          HandleSteps_(sw, scopedSizeBinaryStep.Children, writerName);
          sw.ExitBlock(");");
          if (attr.BytesPerUnit > 1) {
            sw.WriteLine(
                $"Asserts.True(({biasedExpr}) % {attr.BytesPerUnit} == 0);");
          }
          var resolvedExpr = attr.BytesPerUnit <= 1
              ? biasedExpr
              : CodegenFormatting.TryGetPow2Shift(attr.BytesPerUnit, out var shift)
                  ? $"({biasedExpr}) >> {shift}"
                  : $"({biasedExpr}) / {attr.BytesPerUnit}";
          sw.WriteLine(
              $"{writerName}.ResolvePatch({sizePatchVar}, {resolvedExpr});");
          sw.ExitBlock();
        } else if (attr.Method == ScopedSizeType.ConstSize) {
          var subSizeVar = $"_subSize_{writerName}";
          sw.EnterBlock();
          sw.EnterBlock($"var {subSizeVar} = {writerName}.ScopedWrite(() =>");
          HandleSteps_(sw, scopedSizeBinaryStep.Children, writerName);
          sw.ExitBlock(");");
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
        if (memberBinaryStep.Member is ISchemaValueMember valueMember) {
          WriteValueMember_(sw, valueMember, writerName);
        } else if (memberBinaryStep.Member is ISchemaMethodMember {
                       IsWriteLogic: true
                   }) {
          sw.WriteLine(
              $"this.{memberBinaryStep.Member.Name.EscapeKeyword()}({writerName});");
        }
        break;
      }
      case ProvideBinaryStep provideBinaryStep: {
        ProvideCodegen.WriteProvideStep(sw, provideBinaryStep, writerName);
        break;
      }
      case ClearMemberBinaryStep: {
        break;
      }
      default: throw new ArgumentOutOfRangeException(nameof(step));
    }
  }

  private static void WriteValueMember_(
      ISourceWriter sw,
      ISchemaValueMember member,
      string writerName) {
    if (member.IsSkipped) {
      return;
    }

    if (member.IsPosition) {
      sw.WriteLine($"{writerName}.MarkStartOfMember(\"{member.Name}\");");
      foreach (var exp in member.Expectations) {
        PrimitiveCodegen.EmitWriteExpectation(sw, exp, writerName);
      }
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
    var wrapInlineShared =
        member.IsShared && !hasSectionWrapper && !isPointersToElements;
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

    var hasMemberExpectations = member.Expectations.Count > 0;
    if (hasMemberExpectations) {
      sw.WriteLine($"{writerName}.MarkStartOfMember(\"{member.Name}\");");
      var guardExpectationsForNullableContainer =
          memberType is IContainerMemberType &&
          member.MemberType.IsNullable &&
          !shouldSkipWhenNull;
      if (guardExpectationsForNullableContainer) {
        sw.EnterBlock($"if (this.{member.Name.EscapeKeyword()} != null)");
      }
      foreach (var exp in member.Expectations) {
        PrimitiveCodegen.EmitWriteExpectation(sw, exp, writerName);
      }
      if (guardExpectationsForNullableContainer) {
        sw.ExitBlock();
      }
    }

    switch (memberType) {
      case IPrimitiveMemberType: {
        PrimitiveCodegen.EmitWriteMember(sw, member, writerName);
        break;
      }
      case IStringType: {
        StringCodegen.EmitWriteMember(sw, member, writerName);
        break;
      }
      case IContainerMemberType containerMemberType: {
        ContainerCodegen.EmitWriteMember(
            sw,
            containerMemberType,
            member,
            writerName);
        break;
      }
      case IUnionMemberType unionMemberType: {
        UnionCodegen.EmitWriteMember(sw, unionMemberType, member, writerName);
        break;
      }
      case IKnownStructMemberType knownStructMemberType: {
        KnownStructCodegen.EmitWriteMember(
            sw,
            knownStructMemberType,
            member,
            writerName);
        break;
      }
      case ISequenceMemberType: {
        SequenceCodegen.EmitWriteArray(sw, member, writerName);
        break;
      }
      default: {
        throw new NotImplementedException();
      }
    }

    if (hasMemberExpectations) {
      sw.WriteLine($"{writerName}.MarkEndOfMember();");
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
      if (hasMemberExpectations) {
        sw.EnterBlock("else");
        sw.WriteLine($"{writerName}.MarkStartOfMember(\"{member.Name}\");");
        sw.WriteLine($"{writerName}.MarkEndOfMember();");
        sw.ExitBlock();
      }
    }
  }
}