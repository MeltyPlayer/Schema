using System;
using System.Collections.Generic;
using System.Linq;

using schema.binary.attributes;
using schema.binary.dependencies;
using schema.binary.steps;
using schema.binary.codegen.emitters;
using schema.util.symbols;
using schema.util.text;


namespace schema.binary.codegen;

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
      IBinarySchemaContainer container)
    => this.WriteBody(sw, container, container.ToBinarySteps());

  internal void WriteBody(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      schema.util.generators.EquatableArray<IBinaryStep> steps,
      bool emitSpanFastRead = false) {
    if (container.ReadNewModel is { UsesReadNewConstruction: true }) {
      this.WriteReadNewBody(sw, container, steps, emitSpanFastRead);
      return;
    }

    sw.EnterBlock($"public void Read(IBinaryReader {READER})");
    ProvideCodegen.WriteInjectAssignments(sw, container, READER);
    ProvideCodegen.WriteProvideContainerBegin(sw, container, READER);
    EmitCapturedPositionDeclarations_(sw, steps);
    HandleSteps_(sw, steps, false, containerFixedSize: container.FixedSize);
    ValidationCodegen.EmitContainerValidations(sw, container);
    ProvideCodegen.WriteProvideContainerEnd(sw, container, READER);
    sw.ExitBlock();
  }

  internal void WriteMutableReadNewWrapper(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      bool emitSpanFastRead = false) {
    sw.EnterBlock(
        $"public static {container.Type.FullTypeKey} ReadNew(IBinaryReader {READER})");
    if (emitSpanFastRead) {
      EmitReadNewSpanFastPathCheck_(sw);
    }
    if (container.DiConstructor is { HasDiConstructor: true, IsValid: true } diCtor) {
      ProvideCodegen.WriteDiConstructorLocals(sw, diCtor, READER);
      sw.WriteLine(
          $"var _result = {SharedCodegenHelpers.FormatDiConstructorCall(container.Type.FullTypeKey, diCtor.Params)};");
    } else {
      sw.WriteLine($"var _result = new {container.Type.FullTypeKey}();");
    }
    sw.WriteLine($"_result.Read({READER});");
    sw.WriteLine("return _result;");
    sw.ExitBlock();
  }

  private static void EmitReadNewSpanFastPathCheck_(ISourceWriter sw)
    => SharedCodegenHelpers.EmitReadNewSpanFastPathCheck(sw, READER);

  internal void WriteReadNewBody(
      ISourceWriter sw,
      IBinarySchemaContainer container)
    => this.WriteReadNewBody(sw, container, container.ToBinarySteps());

  internal void WriteReadNewBody(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      schema.util.generators.EquatableArray<IBinaryStep> steps,
      bool emitSpanFastRead = false) {
    var readNew = container.ReadNewModel!;
    if (container.SwitchTagMember is {
            HasMultipleSwitchTags: false,
            HasReadOnlyError: false,
            CanAssignInReadNew: true
        } switchTag) {
      var nullableSuffix = switchTag.IsNullable && !switchTag.QualifiedTypeName.EndsWith("?")
          ? "?"
          : "";
      sw.WriteLine(
          $"public static {container.Type.FullTypeKey} ReadNew(IBinaryReader {READER}) => ReadNew({READER}, default!);");
      sw.WriteLine("");
      sw.EnterBlock(
          $"public static {container.Type.FullTypeKey} ReadNew(IBinaryReader {READER}, {switchTag.QualifiedTypeName}{nullableSuffix} _switchTag)");
    } else {
      sw.EnterBlock(
          $"public static {container.Type.FullTypeKey} ReadNew(IBinaryReader {READER})");
    }
    if (emitSpanFastRead) {
      EmitReadNewSpanFastPathCheck_(sw);
    }
    EmitReadNewLocalDeclarations_(sw, container);
    ProvideCodegen.WriteInjectAssignments(sw, container, READER, "_m_");
    foreach (var ctorParam in readNew.ConstructorParams) {
      if (ctorParam.DiParam is { } diParam) {
        ProvideCodegen.WriteDiParamLocal(sw, diParam, READER);
      }
    }
    ProvideCodegen.WriteProvideContainerBegin(sw, container, READER);
    EmitCapturedPositionDeclarations_(sw, steps);

    var ctorArgs = string.Join(
        ", ",
        readNew.ConstructorParams.Select(p => $"_m_{p.MemberName.TrimStart('@')}"));
    var hasContainerAsserts = false;
    foreach (var assertModel in container.AssertMethods) {
      if (assertModel.IsValid) {
        hasContainerAsserts = true;
        break;
      }
    }
    var hasProvides = container.HasAnyProvides;
    var hasOrderedChunks =
        BinarySchemaChunksGenerator.CanEmitInterfaceAndMembers(container.Chunks);
    var hasReadOnlyPositions = container.Members.OfType<ISchemaValueMember>().Any(
        vm => !vm.IsSkipped && vm.IsPosition && vm.MemberType.IsReadOnly);
    var hasReadOnlyMutableSeqs =
        SharedCodegenHelpers.HasReadNewReadOnlyMutableSequences(container, readNew);
    var needsResultVar =
        hasContainerAsserts ||
        hasProvides ||
        hasOrderedChunks ||
        hasReadOnlyPositions ||
        hasReadOnlyMutableSeqs;

    if (needsResultVar) {
      sw.WriteLine($"{container.Type.FullTypeKey} _result = default!;");
    }

    void EmitCreateResult(ISourceWriter writer, bool forceVar) {
      SharedCodegenHelpers.EmitReadNewObjectCreation(
          writer,
          container,
          readNew,
          forceVar ? "_result = " : "return ");
    }

    var constructedBeforeChunks = false;
    HandleSteps_(
        sw,
        steps,
        false,
        "_m_",
        hasOrderedChunks
            ? writer => {
                EmitCreateResult(writer, forceVar: true);
                constructedBeforeChunks = true;
              }
            : null,
        containerFixedSize: container.FixedSize);

    if (!constructedBeforeChunks) {
      EmitCreateResult(sw, forceVar: needsResultVar);
    }

    SharedCodegenHelpers.EmitReadNewReadOnlySequenceCopies(sw, container, readNew, "_result");
    SharedCodegenHelpers.EmitReadNewPositionAsserts(sw, container, "_result");

    ValidationCodegen.EmitContainerValidations(sw, container, "_result");
    if (needsResultVar || constructedBeforeChunks) {
      sw.WriteLine("return _result;");
    }
    ProvideCodegen.WriteProvideContainerEnd(sw, container, READER);
    sw.ExitBlock();

    if (readNew.NeedsExplicitInterfaceReadStub) {
      sw.WriteLine("");
      sw.WriteLine(
          $"void IBinaryDeserializable.Read(IBinaryReader {READER}) => throw new NotSupportedException(\"Use ReadNew(IBinaryReader) for immutable or init-only types.\");");
    }
  }

  private static void EmitReadNewLocalDeclarations_(
      ISourceWriter sw,
      IBinarySchemaContainer container)
    => SharedCodegenHelpers.EmitReadNewLocalDeclarations(
        sw,
        container,
        includeInjectedMembers: true);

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

  internal static void EmitSteps(
      ISourceWriter sw,
      IEnumerable<IBinaryStep> steps,
      bool inBlock,
      string targetPrefix = "this.")
    => HandleSteps_(sw, steps, inBlock, targetPrefix);

  private static void HandleSteps_(
      ISourceWriter sw,
      IEnumerable<IBinaryStep> steps,
      bool inBlock,
      string targetPrefix = "this.",
      Action<ISourceWriter>? onBeforeOrderedChunks = null,
      FixedSizeModel? containerFixedSize = null,
      int transformDepth = 0) {
    foreach (var step in steps) {
      HandleStep_(sw, step, inBlock, targetPrefix, onBeforeOrderedChunks, containerFixedSize, transformDepth);
    }
  }

  private static void HandleStep_(
      ISourceWriter sw,
      IBinaryStep step,
      bool inBlock,
      string targetPrefix = "this.",
      Action<ISourceWriter>? onBeforeOrderedChunks = null,
      FixedSizeModel? containerFixedSize = null,
      int transformDepth = 0) {
    switch (step) {
      case AlignStartBinaryStep alignStartBinaryStep: {
        var alignStart = alignStartBinaryStep.Attribute;
        var alignSelf = CodegenFormatting.GetSelfAccessorFromTargetPrefix(targetPrefix);
        var valueName = alignStart.Method switch {
            AlignSourceType.Const       => $"{alignStart.ConstAlign}",
            AlignSourceType.OtherMember => FormatAlignMember_(alignStart.OtherMember!, alignSelf),
        };
        var fillArg = alignStart.FillByte != 0 ? $", 0x{alignStart.FillByte:X2}" : "";
        sw.WriteLine($"{READER}.Align({valueName}{fillArg});");
        break;
      }
      case AlignEndBinaryStep alignEndBinaryStep: {
        var alignEnd = alignEndBinaryStep.Attribute;
        var alignSelf = CodegenFormatting.GetSelfAccessorFromTargetPrefix(targetPrefix);
        var valueName = alignEnd.Method switch {
            AlignSourceType.Const       => $"{alignEnd.ConstAlign}",
            AlignSourceType.OtherMember => FormatAlignMember_(alignEnd.OtherMember!, alignSelf),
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
      case CaptureContainerStartBinaryStep: {
        sw.WriteLine($"var _containerStartPos = {READER}.Position;");
        break;
      }
      case CaptureMemberStartBinaryStep captureMemberStep: {
        var cleanName = captureMemberStep.MemberName.TrimStart('@');
        sw.WriteLine($"var _memberStartPos_{cleanName} = {READER}.Position;");
        break;
      }
      case SkipToPositionBinaryStep skipStep: {
        var fillArg = skipStep.FillByte != 0 ? $", 0x{skipStep.FillByte:X2}" : "";
        var targetExpr = CodegenFormatting.FormatDynamicFrameOffsetExpr(
            skipStep.DynamicBytePositionChain,
            skipStep.ConstBytePosition,
            skipStep.DynamicBytePositionIsUInt64,
            targetPrefix);
        sw.WriteLine(
            $"{READER}.SkipToContainerOffset(_containerStartPos, {targetExpr}{fillArg});");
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
            targetPrefix);
        sw.WriteLine(
            $"{READER}.SkipToContainerOffset({startVar}, {sizeExpr}{fillArg});");
        if (fixedStep.AlignEnd > 0) {
          sw.WriteLine($"{READER}.Align({fixedStep.AlignEnd}{fillArg});");
        }
        break;
      }
      case FixedExpectationBinaryStep expStep: {
        PrimitiveCodegen.EmitReadExpectation(sw, expStep.Expectation, READER);
        break;
      }
      case AtPositionBinarySteps atPositionBinarySteps: {
        var offset = atPositionBinarySteps.Offset;
        if (offset.OffsetMemberIsSequence) {
          HandleSteps_(
              sw,
              atPositionBinarySteps.ValidOffsetChildren,
              inBlock,
              targetPrefix);
          break;
        }
        var nullValue = offset.NullValue;
        var offsetExpr = offset.OffsetMemberName is { } offsetMemberName
            ? CodegenFormatting.FormatMemberAccess(offsetMemberName, targetPrefix)
            : $"{offset.ConstOffset}";

        var selfAccessor = CodegenFormatting.GetSelfAccessorFromTargetPrefix(targetPrefix);
        var pointerOriginExpr = CodegenFormatting.FormatPointerOriginExpr(
            offset.PointerOrigin,
            offset.PointerOriginMemberChain,
            selfAccessor);

        var conditions = new List<string>();
        if (nullValue != null && offset.OffsetMemberName != null) {
          var nullValueExpr = offset.OffsetMemberType is { } offsetMemberType
              ? CodegenFormatting.FormatNullSentinelLiteral(
                  offsetMemberType,
                  nullValue.Value)
              : $"{nullValue.Value}";
          conditions.Add($"{offsetExpr} != {nullValueExpr}");
          if (offset.NullIfZeroResolved) {
            conditions.Add(CodegenFormatting.FormatNullIfZeroResolvedCondition(
                offsetExpr,
                offset.AddressMask,
                pointerOriginExpr,
                isNotZero: true));
          }
        }

        var indexedOffsetTerm =
            CodegenFormatting.FormatIndexedOffsetTerm(offset, targetPrefix);
        if (offset.ResolverChain is { } resolverChain) {
          var resolverExpr = CodegenFormatting.FormatMemberAccess(
              resolverChain.RawPath,
              targetPrefix);
          var resolvedAddrExpr = CodegenFormatting.FormatResolvedAddressExpr(
              offsetExpr,
              offset.OffsetMemberName == null,
              offset.BytesPerUnit,
              offset.AddressMask,
              pointerOriginExpr,
              offset.OffsetBias,
              offset.ResolverAddressTypeQualifiedName,
              indexedOffsetTerm);

          HandleMaybeIfBlock_(
              sw,
              conditions,
              enteredBlock => {
                if (!enteredBlock) {
                  sw.EnterBlock();
                }

                SharedCodegenHelpers.EmitResolvedReaderScope(
                    sw,
                    READER,
                    resolverExpr,
                    resolvedAddrExpr,
                    nullValue != null,
                    () => HandleSteps_(
                        sw,
                        atPositionBinarySteps.ValidOffsetChildren,
                        true,
                        targetPrefix),
                    nullValue != null
                        ? () => HandleSteps_(
                            sw,
                            atPositionBinarySteps.InvalidValidOffsetChildren,
                            true,
                            targetPrefix)
                        : null);

                if (!enteredBlock) {
                  sw.ExitBlock();
                }
              },
              () => {
                HandleSteps_(
                    sw,
                    atPositionBinarySteps.InvalidValidOffsetChildren,
                    inBlock,
                    targetPrefix);
              });
          break;
        }

        var selfBaseExpr = offset.SelfRelative
            ? offset.OffsetMemberName is { } selfOffName
                ? $"_pos_{selfOffName.TrimStart('@')}"
                : "tempLocation"
            : null;
        var explicitBaseExpr = offset.BaseChain is { } baseChain
            ? CodegenFormatting.FormatMemberAccess(baseChain.RawPath, targetPrefix)
            : null;
        var targetPositionExpr = CodegenFormatting.FormatPointerTargetPositionExpr(
            offsetExpr,
            offset.OffsetMemberType,
            offset.BytesPerUnit,
            offset.AddressMask,
            pointerOriginExpr,
            offset.OffsetBias,
            offset.FromEnd,
            offset.SelfRelative,
            selfBaseExpr,
            explicitBaseExpr,
            READER,
            indexedOffsetTerm: indexedOffsetTerm);

        HandleMaybeIfBlock_(
            sw,
            conditions,
            enteredBlock => {
              if (!enteredBlock) {
                sw.EnterBlock();
              }

              sw.WriteLine($"var tempLocation = {READER}.Position;")
                .WriteLine($"{READER}.Position = {targetPositionExpr};");

              HandleSteps_(
                  sw,
                  atPositionBinarySteps.ValidOffsetChildren,
                  true,
                  targetPrefix);

              sw.WriteLine($"{READER}.Position = tempLocation;");

              if (!enteredBlock) {
                sw.ExitBlock();
              }
            },
            () => {
              HandleSteps_(
                  sw,
                  atPositionBinarySteps.InvalidValidOffsetChildren,
                  inBlock,
                  targetPrefix);
            });
        break;
      }
      case IfBinarySteps ifBinarySteps: {
        if (ifBinarySteps.IsNotEof) {
          HandleMaybeIfBlock_(
              sw,
              [$"!{READER}.Eof"],
              enteredBlock => {
                HandleSteps_(sw, ifBinarySteps.TrueChildren, inBlock || enteredBlock, targetPrefix, containerFixedSize: containerFixedSize);
              },
              () => {
                HandleSteps_(sw, ifBinarySteps.FalseChildren, true, targetPrefix, containerFixedSize: containerFixedSize);
              });
          break;
        }

        if (ifBinarySteps.MinRemainingBytes is { } minRemainingBytes) {
          var remCond = containerFixedSize != null
              ? $"(System.Math.Min({READER}.Length, _containerStartPos + {CodegenFormatting.FormatDynamicFrameOffsetExpr(containerFixedSize.DynamicSizeChain, containerFixedSize.ConstSizeBytes, containerFixedSize.DynamicSizeIsUInt64, targetPrefix)}) - {READER}.Position) >= {minRemainingBytes}L"
              : $"({READER}.Length - {READER}.Position) >= {minRemainingBytes}L";
          HandleMaybeIfBlock_(
              sw,
              [remCond],
              enteredBlock => {
                HandleSteps_(sw, ifBinarySteps.TrueChildren, inBlock || enteredBlock, targetPrefix, containerFixedSize: containerFixedSize);
              },
              () => {
                HandleSteps_(sw, ifBinarySteps.FalseChildren, true, targetPrefix, containerFixedSize: containerFixedSize);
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
                HandleSteps_(sw, ifBinarySteps.TrueChildren, inBlock || enteredBlock, targetPrefix, containerFixedSize: containerFixedSize);
              },
              () => {
                HandleSteps_(sw, ifBinarySteps.FalseChildren, true, targetPrefix, containerFixedSize: containerFixedSize);
              });
          sw.ExitBlock();
        } else {
          HandleMaybeIfBlock_(
              sw,
              [CodegenFormatting.FormatIfCondition(ifAttribute, targetPrefix)],
              enteredBlock => {
                HandleSteps_(sw, ifBinarySteps.TrueChildren, inBlock || enteredBlock, targetPrefix, containerFixedSize: containerFixedSize);
              },
              () => {
                HandleSteps_(sw, ifBinarySteps.FalseChildren, true, targetPrefix, containerFixedSize: containerFixedSize);
              });
        }
        break;
      }
      case PositionScopeBinaryStep positionScopeBinaryStep: {
        sw.WriteLine($"{READER}.PushBasePositionScope();");
        HandleSteps_(sw, positionScopeBinaryStep.Children, inBlock, targetPrefix, onBeforeOrderedChunks, containerFixedSize);
        sw.WriteLine($"{READER}.PopBasePositionScope();");
        break;
      }
      case ChunksBinaryStep chunksStep: {
        var effectivePrefix = targetPrefix;
        if (onBeforeOrderedChunks != null &&
            BinarySchemaChunksGenerator.CanEmitInterfaceAndMembers(chunksStep.Chunks)) {
          onBeforeOrderedChunks(sw);
          effectivePrefix = "_result.";
        }
        UnionCodegen.EmitChunksRead(sw, chunksStep.Chunks, effectivePrefix);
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
          var endSelf = CodegenFormatting.GetSelfAccessorFromTargetPrefix(targetPrefix);
          sw.WriteLine(
              $"{READER}.PushContainerEndianness({CodegenFormatting.FormatEndiannessArg(endianness, endSelf)});");
        }
        HandleSteps_(sw, containerEndiannessBinaryStep.Children, inBlock, targetPrefix, onBeforeOrderedChunks, containerFixedSize);
        sw.WriteLine($"{READER}.PopEndianness();");
        break;
      }
      case MemberEndiannessBinaryStep memberEndiannessBinaryStep: {
        var endianness = memberEndiannessBinaryStep.Endianness;
        var endSelf = CodegenFormatting.GetSelfAccessorFromTargetPrefix(targetPrefix);
        sw.WriteLine(
            $"{READER}.PushMemberEndianness({CodegenFormatting.FormatEndiannessArg(endianness, endSelf)});");
        HandleSteps_(sw, memberEndiannessBinaryStep.Children, inBlock, targetPrefix, containerFixedSize: containerFixedSize);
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
            HandleSteps_(sw, scopedSizeBinaryStep.Children, true, targetPrefix);
            sw.ExitBlock();
            sw.EnterBlock("finally");
            sw.WriteLine($"{READER}.EndScopedRead();");
            sw.WriteLine($"{READER}.Position = _scopedEnd;");
            sw.ExitBlock();
            sw.ExitBlock();
            break;
          }
          case ScopedSizeType.OtherMember: {
            var rawExpr = CodegenFormatting.FormatMemberAccess(
                attr.OtherMember!.Name,
                targetPrefix);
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
            HandleSteps_(sw, scopedSizeBinaryStep.Children, true, targetPrefix);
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
            HandleSteps_(sw, scopedSizeBinaryStep.Children, true, targetPrefix);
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
      case DeferredBinaryStep deferredBinaryStep: {
        HandleSteps_(sw, deferredBinaryStep.Children, inBlock, targetPrefix);
        break;
      }
      case PushDeferredScopeBinaryStep or EmitDeferredBinaryStep or MarkLabelBinaryStep: {
        break;
      }
      case CapturePositionBinaryStep capStep: {
        if (!capStep.IsSequence) {
          sw.WriteLine(
              $"_pos_{capStep.MemberName.TrimStart('@')} = {READER}.Position;");
        }
        break;
      }
      case UnionTagSyncBinaryStep or AssignParentBinaryStep
          or WriteSequenceImmediateLengthBinaryStep: {
        break;
      }
      case TransformBinaryStep transformStep: {
        var tx = transformStep.Transform;
        var depthSuffix = transformDepth == 0 ? "" : $"_{transformDepth}";
        if (tx.Kind == TransformKind.SELECTOR_METHOD) {
          var selfAccessor = CodegenFormatting.GetSelfAccessorFromTargetPrefix(targetPrefix);
          var callTarget = tx.IsSelectorStatic
              ? tx.SelectorMethodName!
              : $"{selfAccessor}.{tx.SelectorMethodName}";
          var txVar = $"_tx{depthSuffix}";
          var activeVar = $"_txActive{depthSuffix}";
          sw.EnterBlock();
          sw.WriteLine($"var {txVar} = {callTarget}();");
          sw.WriteLine($"var {activeVar} = {txVar} != null;");
          sw.EnterBlock($"if ({activeVar})");
          sw.WriteLine(
              $"{READER}.BeginTransformRead((_raw, _out) => {txVar}!.Decode(_raw, _out));");
          sw.ExitBlock();
          sw.EnterBlock("try");
          HandleSteps_(sw, transformStep.Children, true, targetPrefix, onBeforeOrderedChunks, containerFixedSize, transformDepth + 1);
          sw.ExitBlock();
          sw.EnterBlock("finally");
          sw.EnterBlock($"if ({activeVar})");
          sw.WriteLine($"{READER}.EndTransformRead();");
          sw.ExitBlock();
          sw.ExitBlock();
          sw.ExitBlock();
        } else if (tx.DiConstructor is { HasDiConstructor: true } diCtor) {
          var txVar = $"_tx{depthSuffix}";
          sw.EnterBlock();
          ProvideCodegen.WriteDiConstructorLocals(sw, diCtor, READER, "_txDi_", depthSuffix);
          sw.WriteLine(
              $"var {txVar} = {SharedCodegenHelpers.FormatDiConstructorCall(tx.TransformQualifiedName, diCtor.Params, "_txDi_", depthSuffix)};");
          sw.WriteLine(
              $"{READER}.BeginTransformRead((_raw, _out) => {txVar}.Decode(_raw, _out));");
          sw.EnterBlock("try");
          HandleSteps_(sw, transformStep.Children, true, targetPrefix, onBeforeOrderedChunks, containerFixedSize, transformDepth + 1);
          sw.ExitBlock();
          sw.EnterBlock("finally");
          sw.WriteLine($"{READER}.EndTransformRead();");
          sw.ExitBlock();
          sw.ExitBlock();
        } else {
          var txTargetExpr = SharedCodegenHelpers.FormatStatelessInstantiation(
              tx.InstantiationKind,
              tx.SingletonFieldName,
              tx.TransformQualifiedName);
          sw.WriteLine(
              $"{READER}.BeginTransformRead(static (_raw, _out) => {txTargetExpr}.Decode(_raw, _out));");
          sw.EnterBlock("try");
          HandleSteps_(sw, transformStep.Children, true, targetPrefix, onBeforeOrderedChunks, containerFixedSize, transformDepth + 1);
          sw.ExitBlock();
          sw.EnterBlock("finally");
          sw.WriteLine($"{READER}.EndTransformRead();");
          sw.ExitBlock();
        }
        break;
      }
      case ValidateMemberBinaryStep validateStep: {
        HandleSteps_(sw, validateStep.Children, inBlock, targetPrefix, onBeforeOrderedChunks, containerFixedSize, transformDepth);
        ValidationCodegen.EmitMemberValidations(sw, validateStep.Member, targetPrefix);
        break;
      }
      case MemberTrackingBinaryStep or SharedMemberBinaryStep
          or SharedMemberBeginEndBinaryStep or NullableGuardBinaryStep: {
        HandleSteps_(sw, ((IGroupBinaryStep) step).Children, inBlock, targetPrefix, onBeforeOrderedChunks, containerFixedSize, transformDepth);
        break;
      }
      case MemberBinaryStep memberBinaryStep: {
        ReadMember_(sw, memberBinaryStep.Member, inBlock, targetPrefix);
        break;
      }
      case ProvideBinaryStep provideBinaryStep: {
        var provideSelf = CodegenFormatting.GetSelfAccessorFromTargetPrefix(targetPrefix);
        ProvideCodegen.WriteProvideStep(sw, provideBinaryStep, READER, provideSelf);
        break;
      }
      case ClearMemberBinaryStep clearMemberBinaryStep: {
        SharedCodegenHelpers.EmitClearMember(
            sw,
            clearMemberBinaryStep.Member,
            targetPrefix);
        break;
      }
      default: throw new ArgumentOutOfRangeException(nameof(step));
    }
  }

  private static void ReadMember_(
      ISourceWriter sw,
      ISchemaMember member,
      bool inBlock,
      string targetPrefix = "this.") {
    if (member is ISchemaValueMember valueMember) {
      ReadValueMember_(sw, valueMember, inBlock, targetPrefix);
    } else if (member is ISchemaMethodMember { IsReadLogic: true }) {
      sw.WriteLine($"this.{member.Name.EscapeKeyword()}({READER});");
    }
  }

  private static void ReadValueMember_(
      ISourceWriter sw,
      ISchemaValueMember member,
      bool inBlock,
      string targetPrefix = "this.") {
    var targetExpr = CodegenFormatting.FormatMemberAccess(member.Name, targetPrefix);
    if (member.IsPosition) {
      if (member.MemberType.IsReadOnly) {
        if (targetPrefix == "_m_") {
          sw.WriteLine($"_posAssert_{member.Name.TrimStart('@')} = {READER}.Position;");
        } else if (targetPrefix == "_soa_") {
          sw.WriteLine($"_posAssert_{member.Name.TrimStart('@')}[_i] = {READER}.Position;");
        } else {
          sw.WriteLine($"{READER}.AssertPosition({targetExpr});");
        }
      } else {
        sw.WriteLine($"{targetExpr} = {READER}.Position;");
      }
      return;
    }

    var memberType = member.MemberType;
    if (memberType is IGenericMemberType genericMemberType) {
      memberType = genericMemberType.ConstraintType;
    }

    switch (memberType) {
      case IPrimitiveMemberType: {
        PrimitiveCodegen.EmitReadMember(sw, member, targetPrefix);
        break;
      }
      case IStringType: {
        StringCodegen.EmitReadMember(sw, member, inBlock, targetPrefix);
        break;
      }
      case IContainerMemberType containerMemberType: {
        ContainerCodegen.EmitReadMember(
            sw,
            containerMemberType,
            member,
            targetPrefix,
            overrideQualifiedTypeName:
            (member.MemberType as IGenericMemberType)?.NonNullableQualifiedName);
        break;
      }
      case IUnionMemberType unionMemberType: {
        UnionCodegen.EmitReadMember(sw, unionMemberType, member, targetPrefix);
        break;
      }
      case IKnownStructMemberType knownStructMemberType: {
        KnownStructCodegen.EmitReadMember(sw, knownStructMemberType, member, targetPrefix);
        break;
      }
      case ITupleMemberType tupleMemberType: {
        TupleCodegen.EmitReadMember(sw, tupleMemberType, member, targetPrefix);
        break;
      }
      case ISequenceMemberType: {
        SequenceCodegen.EmitReadArray(
            sw,
            member,
            CodegenFormatting.GetSelfAccessorFromTargetPrefix(targetPrefix));
        break;
      }
      case IConverterMemberType converterMemberType: {
        if (converterMemberType.IsConverterValid) {
          if (converterMemberType.DiConstructor is { HasDiConstructor: true } diCtor) {
            sw.EnterBlock();
            ProvideCodegen.WriteDiConstructorLocals(sw, diCtor, READER, "_convDi_");
            var convCall = SharedCodegenHelpers.FormatDiConstructorCall(
                converterMemberType.ConverterQualifiedName,
                diCtor.Params,
                "_convDi_");
            sw.WriteLine($"var _conv = {convCall};");
            sw.WriteLine($"{targetExpr} = _conv.Read({READER});");
            sw.ExitBlock();
          } else {
            var convTargetExpr = SharedCodegenHelpers.FormatStatelessInstantiation(
                converterMemberType.InstantiationKind,
                converterMemberType.SingletonFieldName,
                converterMemberType.ConverterQualifiedName);
            sw.WriteLine(
                $"{targetExpr} = {convTargetExpr}.Read({READER});");
          }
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
    var access = selfAccessor is "_m_" or "_soa_"
        ? CodegenFormatting.FormatMemberAccess(otherMember.Name, selfAccessor)
        : $"{selfAccessor}.{CodegenFormatting.FormatEscapedMemberPath(otherMember.Name)}";
    return otherMember.PrimitiveType is SchemaPrimitiveType.Byte
                                     or SchemaPrimitiveType.UInt16
                                     or SchemaPrimitiveType.UInt32
        ? access
        : $"checked((uint) {access})";
  }
}