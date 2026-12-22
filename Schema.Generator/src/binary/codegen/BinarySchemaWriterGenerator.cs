using System;
using System.Collections.Generic;

using schema.binary.analysis;
using schema.binary.attributes;
using schema.binary.dependencies;
using schema.binary.steps;
using schema.binary.codegen.emitters;
using schema.util.generators;
using schema.util.symbols;
using schema.util.text;


namespace schema.binary.codegen;

public class BinarySchemaWriterGenerator {
  public const string WRITER = "bw";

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

    if (container.DependsOnSchemaAttributes()) {
      dependencies.Add("schema.binary.attributes");
    }

    if (container.DependsOnSchemaUtil()) {
      dependencies.Add("schema.util");
    }

    if (container.DependsOnSchemaUtilAsserts()) {
      dependencies.Add("schema.util.asserts");
    }

    if (container.Chunks != null) {
      dependencies.Add("System.Collections.Generic");
    }
  }

  internal void WriteBody(
      ISourceWriter sw,
      IBinarySchemaContainer container) {
    var steps = container.ToBinarySteps();
    var constantFixups = ConstantFixupResolver.ComputeConstantFixups(container, steps);
    this.WriteBody(sw, container, steps, constantFixups);
  }

  internal void WriteBody(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      EquatableArray<IBinaryStep> steps,
      IReadOnlyDictionary<string, long> constantFixups) {
    sw.EnterBlock($"public void Write(IBinaryWriter {WRITER})");
    ProvideCodegen.WriteInjectAssignments(sw, container, WRITER);
    ValidationCodegen.EmitContainerValidations(sw, container);
    foreach (var step in steps) {
      if (step is UnionTagSyncBinaryStep tagSyncStep) {
        UnionCodegen.EmitWriteTagSync(
            sw,
            tagSyncStep.Member,
            tagSyncStep.UnionMemberType);
      }
    }

    CollectScopeTrackingInfo_(
        container,
        steps,
        constantFixups,
        out var emitMemberScopes,
        out var needsTrackedContainerScope,
        out var targetedChildMembers,
        out var targetedElementMembers);

    var writeContext = new WriteEmissionContext(
        IsValueType: container.IsValueType,
        EmitMemberScopes: emitMemberScopes,
        TargetedChildMembers: targetedChildMembers,
        TargetedElementMembers: targetedElementMembers,
        ConstantFixupValues: constantFixups);

    if (emitMemberScopes) {
      var pushScopeMethod = needsTrackedContainerScope
          ? "PushTrackedContainerScope"
          : "PushContainerScope";
      sw.WriteLine($"{WRITER}.{pushScopeMethod}();");
      ProvideCodegen.WriteProvideContainerBegin(
          sw,
          container,
          WRITER,
          alreadyInTry: true);
      sw.EnterBlock("try");
      HandleSteps_(sw, steps, WRITER, "this", writeContext);
      sw.ExitBlock();
      sw.EnterBlock("finally");
      ProvideCodegen.WriteProvideContainerEnd(
          sw,
          container,
          WRITER,
          keepTryOpen: true);
      sw.WriteLine($"{WRITER}.PopContainerScope();");
      sw.ExitBlock();
    } else {
      ProvideCodegen.WriteProvideContainerBegin(
          sw,
          container,
          WRITER,
          alreadyInTry: false);
      HandleSteps_(sw, steps, WRITER, "this", writeContext);
      ProvideCodegen.WriteProvideContainerEnd(
          sw,
          container,
          WRITER,
          keepTryOpen: false);
    }

    sw.ExitBlock();
  }

  internal readonly record struct WriteEmissionContext(
      bool IsValueType,
      bool EmitMemberScopes,
      HashSet<string> TargetedChildMembers,
      HashSet<string> TargetedElementMembers,
      IReadOnlyDictionary<string, long> ConstantFixupValues,
      int TransformDepth = 0,
      int ScopedSizeDepth = 0);

  private static void CollectScopeTrackingInfo_(
      IBinarySchemaContainer container,
      EquatableArray<IBinaryStep> steps,
      IReadOnlyDictionary<string, long> constantFixups,
      out bool emitMemberScopes,
      out bool needsTrackedContainerScope,
      out HashSet<string> targetedChildMembers,
      out HashSet<string> targetedElementMembers) {
    var targets = new HashSet<string>(StringComparer.Ordinal);
    var elemTargets = new HashSet<string>(container.ExternallyTrackedElementMembers, StringComparer.Ordinal);
    var hasLocalMemberRefs = false;
    var hasUpwardParentRefs = false;

    void ScanPointerToAttr(IPointerToAttribute ptrAttr) {
      hasLocalMemberRefs = true;
      var targetChain = ptrAttr.AccessChainToOtherMember;
      if (targetChain.ParentScopeHops > 0) {
        hasUpwardParentRefs = true;
      } else {
        AddFirstSegmentIfMulti_(targetChain.Path, targets);
        if (targetChain.Path.IndexOf('.') < 0 && ptrAttr.TargetIsSequence) {
          elemTargets.Add(targetChain.Path);
        }
      }

      if (ptrAttr.AccessChainToBaseMember is { } baseChain) {
        if (baseChain.ParentScopeHops > 0) {
          hasUpwardParentRefs = true;
        } else {
          AddFirstSegmentIfMulti_(baseChain.Path, targets);
        }
      }
    }

    void ScanSteps(IEnumerable<IBinaryStep> list) {
      foreach (var s in list) {
        switch (s) {
          case MemberBinaryStep { Member: ISchemaValueMember vm }: {
            var isConstantFolded = constantFixups.ContainsKey(vm.Name);
            var mt = vm.MemberType is IGenericMemberType g ? g.ConstraintType : vm.MemberType;
            if (mt is IIntegerMemberType intType) {
              if (!isConstantFolded && intType.AccessChainToSizeOf is { } sizeChain) {
                hasLocalMemberRefs = true;
                if (sizeChain.ParentScopeHops > 0) {
                  hasUpwardParentRefs = true;
                } else {
                  AddFirstSegmentIfMulti_(sizeChain.Path, targets);
                }
              }

              if (!isConstantFolded && intType.PointerToAttribute is { } ptrAttr) {
                ScanPointerToAttr(ptrAttr);
              }

              if (intType.KeyedPointer is { AccessChainToBaseMember: { } kpBaseChain }) {
                hasLocalMemberRefs = true;
                if (kpBaseChain.ParentScopeHops > 0) {
                  hasUpwardParentRefs = true;
                } else {
                  AddFirstSegmentIfMulti_(kpBaseChain.Path, targets);
                }
              }

              if (intType.Checksum is { HasInvalidTarget: false } checksum) {
                hasLocalMemberRefs = true;
                if (checksum.StartChain.ParentScopeHops > 0) {
                  hasUpwardParentRefs = true;
                } else {
                  AddFirstSegmentIfMulti_(checksum.StartChain.Path, targets);
                }

                if (checksum.EndChain is { } checksumEndChain) {
                  if (checksumEndChain.ParentScopeHops > 0) {
                    hasUpwardParentRefs = true;
                  } else {
                    AddFirstSegmentIfMulti_(checksumEndChain.Path, targets);
                  }
                }
              }
            } else if (mt is ISequenceMemberType {
                           ElementType: IIntegerMemberType {
                               PointerToAttribute: { } seqPtrAttr
                           }
                       }) {
              ScanPointerToAttr(seqPtrAttr);
            } else if (mt is ISequenceMemberType {
                           PointersToElements.BaseChain: { } ptrsBase
                       }) {
              hasLocalMemberRefs = true;
              if (ptrsBase.ParentScopeHops > 0) {
                hasUpwardParentRefs = true;
              } else {
                AddFirstSegmentIfMulti_(ptrsBase.Path, targets);
              }
            }
            break;
          }
          case IfBinarySteps ifSteps: {
            ScanSteps(ifSteps.TrueChildren);
            ScanSteps(ifSteps.FalseChildren);
            break;
          }
          case AtPositionBinarySteps atPosSteps: {
            ScanSteps(atPosSteps.ValidOffsetChildren);
            ScanSteps(atPosSteps.InvalidValidOffsetChildren);
            break;
          }
          case IGroupBinaryStep groupStep: {
            ScanSteps(groupStep.Children);
            break;
          }
        }
      }
    }

    ScanSteps(steps);
    targetedChildMembers = targets;
    targetedElementMembers = elemTargets;
    needsTrackedContainerScope =
        hasLocalMemberRefs ||
        hasUpwardParentRefs ||
        elemTargets.Count > 0 ||
        container.HasExternalMemberTrackingReference ||
        container.HasTrackMemberScopesAttribute;
    emitMemberScopes = needsTrackedContainerScope;
  }

  private static void AddFirstSegmentIfMulti_(
      string path,
      HashSet<string> targetedChildMembers) {
    var dot = path.IndexOf('.');
    if (dot > 0) {
      targetedChildMembers.Add(path.Substring(0, dot));
    }
  }

  private static bool ContainsSharedBeginEnd_(IReadOnlyList<IBinaryStep> steps) {
    foreach (var step in steps) {
      if (step is SharedMemberBeginEndBinaryStep) {
        return true;
      }

      if (step is IGroupBinaryStep group && ContainsSharedBeginEnd_(group.Children)) {
        return true;
      }

      if (step is IfBinarySteps ifSteps &&
          (ContainsSharedBeginEnd_(ifSteps.TrueChildren) ||
           ContainsSharedBeginEnd_(ifSteps.FalseChildren))) {
        return true;
      }

      if (step is AtPositionBinarySteps atPosSteps &&
          (ContainsSharedBeginEnd_(atPosSteps.ValidOffsetChildren) ||
           ContainsSharedBeginEnd_(atPosSteps.InvalidValidOffsetChildren))) {
        return true;
      }
    }

    return false;
  }

  internal static void EmitSteps(
      ISourceWriter sw,
      IEnumerable<IBinaryStep> steps,
      string writerName,
      string selfAccessor,
      WriteEmissionContext ctx)
    => HandleSteps_(sw, steps, writerName, selfAccessor, ctx);

  private static void HandleSteps_(
      ISourceWriter sw,
      IEnumerable<IBinaryStep> steps,
      string writerName,
      string selfAccessor,
      WriteEmissionContext ctx) {
    foreach (var step in steps) {
      HandleStep_(sw, step, writerName, selfAccessor, ctx);
    }
  }

  private static void HandleStep_(
      ISourceWriter sw,
      IBinaryStep step,
      string writerName,
      string selfAccessor,
      WriteEmissionContext ctx) {
    switch (step) {
      case AlignStartBinaryStep alignStartBinaryStep: {
        var alignStart = alignStartBinaryStep.Attribute;
        var valueName = alignStart.Method switch {
            AlignSourceType.Const       => $"{alignStart.ConstAlign}",
            AlignSourceType.OtherMember => BinarySchemaReaderGenerator.FormatAlignMember_(alignStart.OtherMember!, selfAccessor),
        };
        var fillArg = alignStart.FillByte != 0 ? $", 0x{alignStart.FillByte:X2}" : "";
        sw.WriteLine($"{writerName}.Align({valueName}{fillArg});");
        break;
      }
      case AlignEndBinaryStep alignEndBinaryStep: {
        var alignEnd = alignEndBinaryStep.Attribute;
        var valueName = alignEnd.Method switch {
            AlignSourceType.Const       => $"{alignEnd.ConstAlign}",
            AlignSourceType.OtherMember => BinarySchemaReaderGenerator.FormatAlignMember_(alignEnd.OtherMember!, selfAccessor),
        };
        var fillArg = alignEnd.FillByte != 0 ? $", 0x{alignEnd.FillByte:X2}" : "";
        sw.WriteLine($"{writerName}.Align({valueName}{fillArg});");
        break;
      }
      case PadStartBinaryStep padStartStep: {
        if (padStartStep.FillByte == 0) {
          sw.WriteLine($"{writerName}.WriteZeros({padStartStep.Count});");
        } else {
          sw.WriteLine($"{writerName}.WriteRepeated(0x{padStartStep.FillByte:X2}, {padStartStep.Count});");
        }
        break;
      }
      case PadEndBinaryStep padEndStep: {
        if (padEndStep.FillByte == 0) {
          sw.WriteLine($"{writerName}.WriteZeros({padEndStep.Count});");
        } else {
          sw.WriteLine($"{writerName}.WriteRepeated(0x{padEndStep.FillByte:X2}, {padEndStep.Count});");
        }
        break;
      }
      case CaptureContainerStartBinaryStep: {
        sw.WriteLine($"var _containerStartPos = {writerName}.GetLocalPosition();");
        break;
      }
      case CaptureMemberStartBinaryStep captureMemberStep: {
        var cleanName = captureMemberStep.MemberName.TrimStart('@');
        sw.WriteLine($"var _memberStartPos_{cleanName} = {writerName}.GetLocalPosition();");
        break;
      }
      case SkipToPositionBinaryStep skipStep: {
        var fillArg = skipStep.FillByte != 0 ? $", 0x{skipStep.FillByte:X2}" : "";
        var targetExpr = CodegenFormatting.FormatDynamicFrameOffsetExpr(
            skipStep.DynamicBytePositionChain,
            skipStep.ConstBytePosition,
            skipStep.DynamicBytePositionIsUInt64,
            $"{selfAccessor}.");
        sw.WriteLine(
            $"{writerName}.WritePaddingToContainerOffset(_containerStartPos, {targetExpr}{fillArg});");
        break;
      }
      case FixedSizeBinaryStep fixedStep: {
        var startVar = fixedStep.MemberName != null
            ? $"_memberStartPos_{fixedStep.MemberName.TrimStart('@')}"
            : "_containerStartPos";
        var fillArg = fixedStep.FillByte != 0 ? $", 0x{fixedStep.FillByte:X2}" : "";
        var sizeExpr = CodegenFormatting.FormatDynamicFrameOffsetExpr(
            fixedStep.DynamicSizeChain,
            fixedStep.ConstSizeBytes,
            fixedStep.DynamicSizeIsUInt64,
            $"{selfAccessor}.");
        sw.WriteLine(
            $"{writerName}.WritePaddingToContainerOffset({startVar}, {sizeExpr}{fillArg});");
        if (fixedStep.AlignEnd > 0) {
          sw.WriteLine($"{writerName}.Align({fixedStep.AlignEnd}{fillArg});");
        }
        break;
      }
      case FixedExpectationBinaryStep expStep: {
        PrimitiveCodegen.EmitWriteExpectation(sw, expStep.Expectation, writerName);
        break;
      }
      case AtPositionBinarySteps atPositionBinarySteps: {
        HandleSteps_(sw, atPositionBinarySteps.ValidOffsetChildren, writerName, selfAccessor, ctx);
        break;
      }
      case IfBinarySteps ifBinarySteps: {
        var ifAttribute = ifBinarySteps.Attribute;
        var member = ifBinarySteps.Member;
        var memberName = member.Name.EscapeKeyword();
        var shouldSkipWhenNull = member.MemberType.IsNullable;
        if (!ifBinarySteps.IsNotEof &&
            ifBinarySteps.MinRemainingBytes == null &&
            ifAttribute?.SourceType == IfSourceType.ImmediateValue) {
          sw.WriteLine(
              $"{PrimitiveCodegen.GetWritePrimitiveText(SchemaPrimitiveType.Boolean, ifAttribute.ImmediateBooleanType.AsNumberType(), $"{selfAccessor}.{memberName} != null", writerName)};");
        }

        if (shouldSkipWhenNull) {
          sw.EnterBlock($"if ({selfAccessor}.{memberName} != null)");
        }

        HandleSteps_(sw, ifBinarySteps.TrueChildren, writerName, selfAccessor, ctx);

        if (shouldSkipWhenNull) {
          sw.ExitBlock();
          if (ctx.EmitMemberScopes && member.DeferredKey.IsEmpty) {
            sw.EnterBlock("else");
            sw.WriteLine($"{writerName}.MarkStartOfMember(\"{member.Name}\");");
            sw.WriteLine($"{writerName}.MarkEndOfMember();");
            sw.ExitBlock();
          }
        }
        break;
      }
      case PositionScopeBinaryStep positionScopeBinaryStep: {
        sw.WriteLine($"{writerName}.PushBasePositionScope();");
        HandleSteps_(sw, positionScopeBinaryStep.Children, writerName, selfAccessor, ctx);
        sw.WriteLine($"{writerName}.PopBasePositionScope();");
        break;
      }
      case ContainerEndiannessBinaryStep containerEndiannessBinaryStep: {
        var endianness = containerEndiannessBinaryStep.Endianness;
        if (endianness.Kind == EndiannessBindingKind.BOM) {
          var bomArg = endianness.BigEndianBom == 0xFEFF
              ? ""
              : $", 0x{endianness.BigEndianBom:X4}";
          sw.EnterBlock();
          sw.WriteLine($"var _bomEndianness = {writerName}.Endianness;");
          sw.WriteLine($"{writerName}.WriteBom(_bomEndianness{bomArg});");
          sw.WriteLine($"{writerName}.PushContainerEndianness(_bomEndianness);");
          HandleSteps_(sw, containerEndiannessBinaryStep.Children, writerName, selfAccessor, ctx);
          sw.WriteLine($"{writerName}.PopEndianness();");
          sw.ExitBlock();
        } else {
          sw.WriteLine(
              $"{writerName}.PushContainerEndianness({CodegenFormatting.FormatEndiannessArg(endianness, selfAccessor)});");
          HandleSteps_(sw, containerEndiannessBinaryStep.Children, writerName, selfAccessor, ctx);
          sw.WriteLine($"{writerName}.PopEndianness();");
        }
        break;
      }
      case MemberEndiannessBinaryStep memberEndiannessBinaryStep: {
        var endianness = memberEndiannessBinaryStep.Endianness;
        sw.WriteLine(
            $"{writerName}.PushMemberEndianness({CodegenFormatting.FormatEndiannessArg(endianness, selfAccessor)});");
        HandleSteps_(sw, memberEndiannessBinaryStep.Children, writerName, selfAccessor, ctx);
        sw.WriteLine($"{writerName}.PopEndianness();");
        break;
      }
      case PushDeferredScopeBinaryStep pushDeferredScopeStep: {
        sw.WriteLine(
            $"{writerName}.PushDeferredScope({CodegenFormatting.FormatSchemaKeyArgument(pushDeferredScopeStep.DeferredKey)});");
        break;
      }
      case MarkLabelBinaryStep markLabelStep: {
        sw.WriteLine(
            $"{writerName}.MarkLabel({CodegenFormatting.FormatSchemaKeyArgument(markLabelStep.LabelKey)});");
        break;
      }
      case UnionTagSyncBinaryStep or CapturePositionBinaryStep
          or ClearMemberBinaryStep: {
        break;
      }
      case AssignParentBinaryStep assignParentStep: {
        sw.WriteLine(
            $"{selfAccessor}.{assignParentStep.MemberName.EscapeKeyword()}.Parent = {selfAccessor};");
        break;
      }
      case WriteSequenceImmediateLengthBinaryStep writeSeqLenStep: {
        SequenceCodegen.EmitWriteImmediateLength(
            sw,
            writeSeqLenStep.Member,
            writeSeqLenStep.SequenceMemberType,
            writerName,
            selfAccessor);
        break;
      }
      case NullableGuardBinaryStep nullableGuardStep: {
        var memberName = nullableGuardStep.MemberName.EscapeKeyword();
        sw.EnterBlock($"if ({selfAccessor}.{memberName} != null)");
        HandleSteps_(sw, nullableGuardStep.Children, writerName, selfAccessor, ctx);
        sw.ExitBlock();
        if (ctx.EmitMemberScopes && nullableGuardStep.EmitEmptyTrackInElse) {
          sw.EnterBlock("else");
          sw.WriteLine(
              $"{writerName}.MarkStartOfMember(\"{nullableGuardStep.MemberName}\");");
          sw.WriteLine($"{writerName}.MarkEndOfMember();");
          sw.ExitBlock();
        }
        break;
      }
      case SharedMemberBinaryStep sharedMemberStep: {
        var member = sharedMemberStep.Member;
        var memberName = member.Name.EscapeKeyword();
        var sharedVar = $"_shared_{member.Name.TrimStart('@')}";
        sw.EnterBlock(
            $"if ({writerName}.TryBeginSharedWrite({selfAccessor}.{memberName}, out var {sharedVar}))");
        HandleSteps_(sw, sharedMemberStep.Children, writerName, selfAccessor, ctx);
        sw.ExitBlock();
        if (ctx.EmitMemberScopes) {
          sw.EnterBlock("else");
          sw.WriteLine(
              $"{writerName}.MarkSharedMember(\"{member.Name}\", {sharedVar});");
          sw.ExitBlock();
        }
        break;
      }
      case SharedMemberBeginEndBinaryStep sharedBeginEndStep: {
        var member = sharedBeginEndStep.Member;
        var sharedVar = $"_shared_{member.Name.TrimStart('@')}";
        sw.WriteLine($"{writerName}.BeginSharedWrite({sharedVar});");
        HandleSteps_(sw, sharedBeginEndStep.Children, writerName, selfAccessor, ctx);
        sw.WriteLine($"{writerName}.EndSharedWrite({sharedVar});");
        break;
      }
      case MemberTrackingBinaryStep trackingStep: {
        if (!ctx.EmitMemberScopes) {
          HandleSteps_(sw, trackingStep.Children, writerName, selfAccessor, ctx);
          break;
        }

        var isTrackedSubtree = ctx.TargetedChildMembers.Contains(trackingStep.MemberName);
        var startMethod = isTrackedSubtree
            ? "MarkStartOfTrackedMember"
            : "MarkStartOfMember";
        var endMethod = isTrackedSubtree
            ? "MarkEndOfTrackedMember"
            : "MarkEndOfMember";
        sw.WriteLine(
            $"{writerName}.{startMethod}(\"{trackingStep.MemberName}\");");
        HandleSteps_(sw, trackingStep.Children, writerName, selfAccessor, ctx);
        sw.WriteLine($"{writerName}.{endMethod}();");
        break;
      }
      case DeferredBinaryStep deferredBinaryStep: {
        var deferredKeyArg =
            CodegenFormatting.FormatSchemaKeyArgument(deferredBinaryStep.DeferredKey);
        var innerWriterName =
            CodegenFormatting.GetInnerWriterName(writerName, WRITER);
        var canUseStatic =
            !ctx.IsValueType &&
            selfAccessor == "this" &&
            writerName == WRITER &&
            !ContainsSharedBeginEnd_(deferredBinaryStep.Children);
        if (canUseStatic) {
          sw.EnterBlock(
              $"{writerName}.DeferTo({deferredKeyArg}, this, static ({innerWriterName}, _self) =>");
          HandleSteps_(sw, deferredBinaryStep.Children, innerWriterName, "_self", ctx);
          sw.ExitBlock(");");
        } else {
          sw.EnterBlock(
              $"{writerName}.DeferTo({deferredKeyArg}, {innerWriterName} =>");
          HandleSteps_(sw, deferredBinaryStep.Children, innerWriterName, selfAccessor, ctx);
          sw.ExitBlock(");");
        }
        break;
      }
      case EmitDeferredBinaryStep emitDeferredBinaryStep: {
        var deferredKeyArg =
            CodegenFormatting.FormatSchemaKeyArgument(emitDeferredBinaryStep.DeferredKey);
        var alignArg = emitDeferredBinaryStep.Align > 0
            ? $", {emitDeferredBinaryStep.Align}"
            : "";
        sw.WriteLine(
            $"{writerName}.PopAndEmitDeferredScope({deferredKeyArg}{alignArg});");
        break;
      }
      case ChunksBinaryStep chunksStep: {
        UnionCodegen.EmitChunksWrite(
            sw,
            chunksStep.Chunks,
            writerName,
            selfAccessor);
        break;
      }
      case ScopedSizeBinaryStep scopedSizeBinaryStep: {
        var attr = scopedSizeBinaryStep.Attribute;
        var scopedSuffix = ctx.ScopedSizeDepth == 0 ? "" : $"_{ctx.ScopedSizeDepth}";
        var childCtx = ctx with { ScopedSizeDepth = ctx.ScopedSizeDepth + 1 };
        if (attr.Method == ScopedSizeType.ImmediateValue) {
          var sizeType = attr.SizeType;
          var sizePatchVar = $"_sizePatch_{writerName}{scopedSuffix}";
          var scopedStartVar = $"_scopedStart_{writerName}{scopedSuffix}";
          var subSizeVar = $"_subSize_{writerName}{scopedSuffix}";
          var biasedExpr = attr.IncludedHeaderBytes == 0
              ? subSizeVar
              : $"{subSizeVar} + ({attr.IncludedHeaderBytes})";

          sw.EnterBlock();
          sw.WriteLine(
              $"var {sizePatchVar} = {writerName}.ReservePatch(IntegerType.{sizeType});");
          sw.WriteLine(
              $"var {scopedStartVar} = {writerName}.GetAbsolutePosition();");
          HandleSteps_(sw, scopedSizeBinaryStep.Children, writerName, selfAccessor, childCtx);
          sw.WriteLine(
              $"var {subSizeVar} = {writerName}.GetAbsolutePosition() - {scopedStartVar};");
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
          var scopedStartVar = $"_scopedStart_{writerName}{scopedSuffix}";
          var subSizeVar = $"_subSize_{writerName}{scopedSuffix}";
          sw.EnterBlock();
          sw.WriteLine(
              $"var {scopedStartVar} = {writerName}.GetAbsolutePosition();");
          HandleSteps_(sw, scopedSizeBinaryStep.Children, writerName, selfAccessor, childCtx);
          sw.WriteLine(
              $"var {subSizeVar} = {writerName}.GetAbsolutePosition() - {scopedStartVar};");
          sw.WriteLine($"Asserts.True({subSizeVar} <= {attr.ConstSize});");
          sw.EnterBlock($"if ({subSizeVar} < {attr.ConstSize})");
          sw.WriteLine(
              $"{writerName}.WriteZeros((uint) ({attr.ConstSize} - {subSizeVar}));");
          sw.ExitBlock();
          sw.ExitBlock();
        } else {
          HandleSteps_(sw, scopedSizeBinaryStep.Children, writerName, selfAccessor, ctx);
        }
        break;
      }
      case TransformBinaryStep transformStep: {
        var tx = transformStep.Transform;
        var depthSuffix = ctx.TransformDepth == 0 ? "" : $"_{ctx.TransformDepth}";
        var txOkVar = $"_txOk{depthSuffix}";
        var childCtx = ctx with { TransformDepth = ctx.TransformDepth + 1 };
        if (tx.Kind == TransformKind.SELECTOR_METHOD) {
          var callTarget = tx.IsSelectorStatic
              ? tx.SelectorMethodName!
              : $"{selfAccessor}.{tx.SelectorMethodName}";
          var txVar = $"_tx{depthSuffix}";
          sw.EnterBlock();
          sw.WriteLine($"var {txVar} = {callTarget}();");
          sw.EnterBlock($"if ({txVar} != null)");
          sw.WriteLine($"{writerName}.BeginTransformWrite();");
          sw.ExitBlock();
          sw.WriteLine($"var {txOkVar} = false;");
          sw.EnterBlock("try");
          HandleSteps_(sw, transformStep.Children, writerName, selfAccessor, childCtx);
          sw.EnterBlock($"if ({txVar} != null)");
          sw.WriteLine(
              $"{writerName}.EndTransformWrite((_raw, _out) => {txVar}.Encode(_raw, _out));");
          sw.ExitBlock();
          sw.WriteLine($"{txOkVar} = true;");
          sw.ExitBlock();
          sw.EnterBlock("finally");
          sw.EnterBlock($"if ({txVar} != null && !{txOkVar})");
          sw.WriteLine($"{writerName}.AbortTransformWrite();");
          sw.ExitBlock();
          sw.ExitBlock();
          sw.ExitBlock();
        } else if (tx.DiConstructor is { HasDiConstructor: true } diCtor) {
          var txVar = $"_tx{depthSuffix}";
          sw.EnterBlock();
          sw.WriteLine($"{writerName}.BeginTransformWrite();");
          sw.WriteLine($"var {txOkVar} = false;");
          sw.EnterBlock("try");
          HandleSteps_(sw, transformStep.Children, writerName, selfAccessor, childCtx);
          ProvideCodegen.WriteDiConstructorLocals(sw, diCtor, writerName, "_txDi_", depthSuffix);
          sw.WriteLine(
              $"var {txVar} = {SharedCodegenHelpers.FormatDiConstructorCall(tx.TransformQualifiedName, diCtor.Params, "_txDi_", depthSuffix)};");
          sw.WriteLine(
              $"{writerName}.EndTransformWrite((_raw, _out) => {txVar}.Encode(_raw, _out));");
          sw.WriteLine($"{txOkVar} = true;");
          sw.ExitBlock();
          sw.EnterBlock("finally");
          sw.EnterBlock($"if (!{txOkVar})");
          sw.WriteLine($"{writerName}.AbortTransformWrite();");
          sw.ExitBlock();
          sw.ExitBlock();
          sw.ExitBlock();
        } else {
          sw.EnterBlock();
          sw.WriteLine($"{writerName}.BeginTransformWrite();");
          sw.WriteLine($"var {txOkVar} = false;");
          sw.EnterBlock("try");
          HandleSteps_(sw, transformStep.Children, writerName, selfAccessor, childCtx);
          var txTargetExpr = SharedCodegenHelpers.FormatStatelessInstantiation(
              tx.InstantiationKind,
              tx.SingletonFieldName,
              tx.TransformQualifiedName);
          sw.WriteLine(
              $"{writerName}.EndTransformWrite(static (_raw, _out) => {txTargetExpr}.Encode(_raw, _out));");
          sw.WriteLine($"{txOkVar} = true;");
          sw.ExitBlock();
          sw.EnterBlock("finally");
          sw.EnterBlock($"if (!{txOkVar})");
          sw.WriteLine($"{writerName}.AbortTransformWrite();");
          sw.ExitBlock();
          sw.ExitBlock();
          sw.ExitBlock();
        }
        break;
      }
      case ValidateMemberBinaryStep validateStep: {
        ValidationCodegen.EmitMemberValidations(
            sw,
            validateStep.Member,
            $"{selfAccessor}.");
        HandleSteps_(sw, validateStep.Children, writerName, selfAccessor, ctx);
        break;
      }
      case MemberBinaryStep memberBinaryStep: {
        if (memberBinaryStep.Member is ISchemaValueMember valueMember) {
          WriteValueMember_(
              sw,
              valueMember,
              writerName,
              selfAccessor,
              ctx.ConstantFixupValues.TryGetValue(valueMember.Name, out var cf)
                  ? cf
                  : null,
              trackElementPositions: ctx.TargetedElementMembers.Contains(valueMember.Name));
        } else if (memberBinaryStep.Member is ISchemaMethodMember {
                       IsWriteLogic: true
                   }) {
          sw.WriteLine(
              $"{selfAccessor}.{memberBinaryStep.Member.Name.EscapeKeyword()}({writerName});");
        }
        break;
      }
      case ProvideBinaryStep provideBinaryStep: {
        ProvideCodegen.WriteProvideStep(sw, provideBinaryStep, writerName, selfAccessor);
        break;
      }
      default: throw new ArgumentOutOfRangeException(nameof(step));
    }
  }

  private static void WriteValueMember_(
      ISourceWriter sw,
      ISchemaValueMember member,
      string writerName,
      string selfAccessor,
      long? constantFixupValue = null,
      bool trackElementPositions = false) {
    if (member.IsSkipped || member.IsPosition) {
      return;
    }

    var memberType = member.MemberType;
    if (memberType is IGenericMemberType genericMemberType) {
      memberType = genericMemberType.ConstraintType;
    }

    switch (memberType) {
      case IPrimitiveMemberType: {
        PrimitiveCodegen.EmitWriteMember(
            sw,
            member,
            writerName,
            selfAccessor,
            constantFixupValue);
        break;
      }
      case IStringType: {
        StringCodegen.EmitWriteMember(sw, member, writerName, selfAccessor);
        break;
      }
      case IContainerMemberType containerMemberType: {
        ContainerCodegen.EmitWriteMember(
            sw,
            containerMemberType,
            member,
            writerName,
            selfAccessor);
        break;
      }
      case IUnionMemberType unionMemberType: {
        UnionCodegen.EmitWriteMember(
            sw,
            unionMemberType,
            member,
            writerName,
            selfAccessor);
        break;
      }
      case IKnownStructMemberType knownStructMemberType: {
        KnownStructCodegen.EmitWriteMember(
            sw,
            knownStructMemberType,
            member,
            writerName,
            selfAccessor);
        break;
      }
      case ITupleMemberType tupleMemberType: {
        TupleCodegen.EmitWriteMember(
            sw,
            tupleMemberType,
            member,
            writerName,
            selfAccessor);
        break;
      }
      case ISequenceMemberType: {
        SequenceCodegen.EmitWriteArray(
            sw,
            member,
            writerName,
            selfAccessor,
            trackElementPositions);
        break;
      }
      case IConverterMemberType converterMemberType: {
        if (converterMemberType.IsConverterValid) {
          var memberName = member.Name.EscapeKeyword();
          if (converterMemberType.DiConstructor is { HasDiConstructor: true } diCtor) {
            sw.EnterBlock();
            ProvideCodegen.WriteDiConstructorLocals(sw, diCtor, writerName, "_convDi_");
            var convCall = SharedCodegenHelpers.FormatDiConstructorCall(
                converterMemberType.ConverterQualifiedName,
                diCtor.Params,
                "_convDi_");
            sw.WriteLine($"var _conv = {convCall};");
            sw.WriteLine($"_conv.Write({writerName}, {selfAccessor}.{memberName});");
            sw.ExitBlock();
          } else {
            var convTargetExpr = SharedCodegenHelpers.FormatStatelessInstantiation(
                converterMemberType.InstantiationKind,
                converterMemberType.SingletonFieldName,
                converterMemberType.ConverterQualifiedName);
            sw.WriteLine(
                $"{convTargetExpr}.Write({writerName}, {selfAccessor}.{memberName});");
          }
        }
        break;
      }
      default: {
        throw new NotImplementedException();
      }
    }
  }
}