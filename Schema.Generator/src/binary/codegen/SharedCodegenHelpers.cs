using System;
using System.Collections.Generic;
using System.Linq;

using schema.binary.parser;
using schema.binary.codegen.emitters;
using schema.util.symbols;
using schema.util.text;


namespace schema.binary.codegen;

internal readonly record struct MemberAccessContext(string SelfAccessor) {
  public bool IsLocal => this.SelfAccessor == "_m_";
  public string TargetPrefix => CodegenFormatting.GetTargetPrefix(this.SelfAccessor);

  public static MemberAccessContext FromTargetPrefix(string targetPrefix)
    => new(targetPrefix == "_m_" ? "_m_" : "this");

  public string FormatMember(string rawPath)
    => CodegenFormatting.FormatMemberAccess(rawPath, this.TargetPrefix);
}

internal static class SharedCodegenHelpers {
  public static string FormatStatelessInstantiation(
      StatelessInstantiationKind instantiationKind,
      string? singletonFieldName,
      string qualifiedTypeName)
    => instantiationKind switch {
        StatelessInstantiationKind.STATIC_SINGLETON => singletonFieldName!,
        StatelessInstantiationKind.DEFAULT_STRUCT   => $"default({qualifiedTypeName})",
        _                                           => $"new {qualifiedTypeName}()",
    };

  public static string FormatDiConstructorCall(
      string qualifiedTypeName,
      IReadOnlyList<DiConstructorParamModel> parameters,
      string varPrefix = "_di_",
      string depthSuffix = "") {
    var args = string.Join(
        ", ",
        parameters.Select(p => $"{varPrefix}{p.ParameterName.TrimStart('@')}{depthSuffix}"));
    return $"new {qualifiedTypeName}({args})";
  }

  public static void EmitClearMember(
      ISourceWriter sw,
      ISchemaValueMember member,
      string targetPrefix) {
    var targetExpr = CodegenFormatting.FormatMemberAccess(member.Name, targetPrefix);

    if (member.MemberType.IsNullable) {
      sw.WriteLine($"{targetExpr} = null;");
      return;
    }

    switch (member.MemberType) {
      case IPrimitiveMemberType:
      case IContainerMemberType or IKnownStructMemberType or IGenericMemberType or ITupleMemberType: {
        sw.WriteLine($"{targetExpr} = default;");
        break;
      }
      case IStringType stringType: {
        var defaultValue = stringType.IsNullable ? "null" : "\"\"";
        sw.WriteLine($"{targetExpr} = {defaultValue};");
        break;
      }
      case ISequenceMemberType clearSeqType: {
        if (clearSeqType.SequenceType == SequenceType.IMMUTABLE_ARRAY) {
          sw.WriteLine(
              $"{targetExpr} = System.Collections.Immutable.ImmutableArray<{clearSeqType.ElementQualifiedName}>.Empty;");
        } else if (clearSeqType.SequenceType == SequenceType.MEMORY) {
          sw.WriteLine(
              $"{targetExpr} = Memory<{clearSeqType.ElementQualifiedName}>.Empty;");
        } else if (clearSeqType.SequenceType == SequenceType.READ_ONLY_MEMORY) {
          sw.WriteLine(
              $"{targetExpr} = ReadOnlyMemory<{clearSeqType.ElementQualifiedName}>.Empty;");
        } else {
          SequenceCodegen.EmitResizeArray(
              sw,
              member,
              "0",
              targetPrefix != "this." ? targetExpr : null);
        }
        break;
      }
    }
  }

  public static void EmitReadNewLocalDeclarations(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      bool includeInjectedMembers) {
    if (includeInjectedMembers) {
      foreach (var inject in container.InjectedMembers) {
        if (!inject.CanAssignInReadNew) {
          continue;
        }
        var nullableSuffix = inject.IsNullable && !inject.QualifiedTypeName.EndsWith("?")
            ? "?"
            : "";
        sw.WriteLine(
            $"{inject.QualifiedTypeName}{nullableSuffix} _m_{inject.Name.TrimStart('@')} = default!;");
      }

      if (container.SwitchTagMember is {
              HasMultipleSwitchTags: false,
              CanAssignInReadNew: true
          } switchTag) {
        var nullableSuffix = switchTag.IsNullable && !switchTag.QualifiedTypeName.EndsWith("?")
            ? "?"
            : "";
        sw.WriteLine(
            $"{switchTag.QualifiedTypeName}{nullableSuffix} _m_{switchTag.Name.TrimStart('@')} = _switchTag;");
      }
    }

    foreach (var member in container.Members) {
      if (member is not ISchemaValueMember { IsSkipped: false } vm ||
          string.IsNullOrEmpty(vm.MemberTypeQualifiedName)) {
        continue;
      }
      if (vm.IsChunkMember &&
          BinarySchemaChunksGenerator.CanEmitInterfaceAndMembers(container.Chunks)) {
        continue;
      }
      if (vm.IsPosition && vm.MemberType.IsReadOnly) {
        sw.WriteLine($"long? _posAssert_{vm.Name.TrimStart('@')} = null;");
        continue;
      }

      var initExpr = vm.MemberType is ISequenceMemberType {
                         SequenceType: SequenceType.MUTABLE_LIST,
                         IsNullable: false,
                     } listSeq
          ? $"new {listSeq.NonNullableQualifiedName}()"
          : "default!";
      sw.WriteLine(
          $"{vm.MemberTypeQualifiedName} _m_{vm.Name.TrimStart('@')} = {initExpr};");
    }
  }

  public static void EmitReadNewObjectCreation(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      ReadNewModel readNew,
      string prefix,
      string? blockSuffix = null,
      bool isIndexedSoa = false) {
    string FormatVar(ReadNewConstructorParamModel p) {
      if (p.DiParam != null) {
        return $"_di_{p.ParameterName.TrimStart('@')}";
      }
      var clean = p.MemberName.TrimStart('@');
      return isIndexedSoa ? $"_soa_{clean}[_i]" : $"_m_{clean}";
    }

    var ctorArgs = string.Join(
        ", ",
        readNew.ConstructorParams.Select(FormatVar));
    var createExpr = $"new {container.Type.FullTypeKey}({ctorArgs})";
    if (readNew.InitializerMemberNames.Count == 0) {
      sw.WriteLine($"{prefix}{createExpr}{blockSuffix ?? ";"}");
      return;
    }

    sw.EnterBlock($"{prefix}{createExpr}");
    foreach (var initName in readNew.InitializerMemberNames) {
      sw.WriteLine($"{initName.EscapeKeyword()} = {(isIndexedSoa ? $"_soa_{initName.TrimStart('@')}[_i]" : $"_m_{initName.TrimStart('@')}")},");
    }
    sw.ExitBlock(blockSuffix ?? ";");
  }

  public static bool HasReadNewReadOnlyMutableSequences(
      IBinarySchemaContainer container,
      ReadNewModel readNew) {
    var ctorParamNames = new HashSet<string>(
        readNew.ConstructorParams.Select(p => p.MemberName),
        StringComparer.Ordinal);
    var initNames = new HashSet<string>(
        readNew.InitializerMemberNames,
        StringComparer.Ordinal);
    foreach (var member in container.Members) {
      if (member is ISchemaValueMember {
              IsSkipped: false,
              IsPosition: false,
              MemberType: ISequenceMemberType {
                  IsReadOnly: true,
                  SequenceType: SequenceType.MUTABLE_LIST or SequenceType.MUTABLE_ARRAY,
              }
          } vm &&
          !ctorParamNames.Contains(vm.Name) &&
          !initNames.Contains(vm.Name)) {
        return true;
      }
    }
    return false;
  }

  public static void EmitReadNewReadOnlySequenceCopies(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      ReadNewModel readNew,
      string resultVar) {
    var ctorParamNames = new HashSet<string>(
        readNew.ConstructorParams.Select(p => p.MemberName),
        StringComparer.Ordinal);
    var initNames = new HashSet<string>(
        readNew.InitializerMemberNames,
        StringComparer.Ordinal);
    foreach (var member in container.Members) {
      if (member is not ISchemaValueMember {
              IsSkipped: false,
              IsPosition: false,
              MemberType: ISequenceMemberType {
                  IsReadOnly: true,
                  SequenceType: SequenceType.MUTABLE_LIST or SequenceType.MUTABLE_ARRAY,
              } seq
          } vm ||
          ctorParamNames.Contains(vm.Name) ||
          initNames.Contains(vm.Name)) {
        continue;
      }

      var propAccess = $"{resultVar}.{vm.Name.EscapeKeyword()}";
      var localVar = $"_m_{vm.Name.TrimStart('@')}";
      if (seq.SequenceType == SequenceType.MUTABLE_LIST) {
        sw.WriteLine($"if ({localVar} != null && {propAccess} != null) {{ {propAccess}.Clear(); {propAccess}.AddRange({localVar}); }}");
      } else {
        sw.WriteLine($"if ({localVar} != null && {propAccess} != null) {{ System.Array.Copy({localVar}, {propAccess}, System.Math.Min({localVar}.Length, {propAccess}.Length)); }}");
      }
    }
  }

  public static void EmitReadNewSpanFastPathCheck(
      ISourceWriter sw,
      string readerName,
      bool wrapNet8Guard = true) {
    if (wrapNet8Guard) {
      sw.WriteLine("#if NET8_0_OR_GREATER");
    }
    sw.EnterBlock(
        $"if ({readerName} is ISchemaSpanReaderSource {{ CanUseSpanFastPath: true }} _srs && _srs.TryGetRemainingContiguousSpan(out var _span))");
    sw.WriteLine(
        "var _sr = new SchemaSpanReader(_span, _srs.Endianness, _srs.IsOppositeEndiannessOfSystem, _srs.Position);");
    sw.EnterBlock("if (TryReadFast(ref _sr, out var _fastVal))");
    sw.WriteLine("_srs.AdvanceContiguousSpan(_sr.Position);");
    sw.WriteLine("return _fastVal;");
    sw.ExitBlock();
    sw.ExitBlock();
    if (wrapNet8Guard) {
      sw.WriteLine("#endif");
    }
  }

  public static void EmitReadNewPositionAsserts(
      ISourceWriter sw,
      IBinarySchemaContainer container,
      string resultExpr) {
    foreach (var roPos in container.Members.OfType<ISchemaValueMember>()) {
      if (!roPos.IsSkipped && roPos.IsPosition && roPos.MemberType.IsReadOnly) {
        var cleanName = roPos.Name.TrimStart('@');
        sw.EnterBlock(
            $"if (_posAssert_{cleanName} is {{ }} _expectedPos_{cleanName})");
        sw.WriteLine(
            $"Asserts.Equal({resultExpr}.{roPos.Name.EscapeKeyword()}, _expectedPos_{cleanName});");
        sw.ExitBlock();
      }
    }
  }

  /// <summary>
  /// Emits a <c>TryOpenReaderAt</c> scope that swaps the active reader inside a
  /// <c>try/finally</c> block and restores/disposes cleanly on exit or null fallback.
  /// </summary>
  public static void EmitResolvedReaderScope(
      ISourceWriter sw,
      string readerVar,
      string resolverExpr,
      string resolvedAddrExpr,
      bool hasNullFallback,
      Action emitSuccessBody,
      Action? emitNullFallbackBody = null) {
    sw.WriteLine($"var _outerBr = {readerVar};");
    sw.WriteLine(
        $"var _resolved = {resolverExpr}.TryOpenReaderAt({resolvedAddrExpr}, out var _resolvedBr);");
    if (hasNullFallback) {
      sw.EnterBlock("if (_resolved && _resolvedBr != null)");
      sw.EnterBlock("try");
      sw.WriteLine($"{readerVar} = _resolvedBr;");
      emitSuccessBody();
      sw.ExitBlock();
      sw.EnterBlock("finally");
      sw.WriteLine($"{readerVar} = _outerBr;");
      sw.WriteLine("(_resolvedBr as IDisposable)?.Dispose();");
      sw.ExitBlock();
      sw.ExitBlock();
      sw.EnterBlock("else");
      sw.WriteLine("(_resolvedBr as IDisposable)?.Dispose();");
      emitNullFallbackBody?.Invoke();
      sw.ExitBlock();
    } else {
      sw.EnterBlock("try");
      sw.WriteLine("Asserts.True(_resolved && _resolvedBr != null);");
      sw.WriteLine($"{readerVar} = _resolvedBr!;");
      emitSuccessBody();
      sw.ExitBlock();
      sw.EnterBlock("finally");
      sw.WriteLine($"{readerVar} = _outerBr;");
      sw.WriteLine("(_resolvedBr as IDisposable)?.Dispose();");
      sw.ExitBlock();
    }
  }
}

