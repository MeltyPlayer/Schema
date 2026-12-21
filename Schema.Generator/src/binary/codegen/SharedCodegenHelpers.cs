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
    string FormatVar(string memberName) {
      var clean = memberName.TrimStart('@');
      return isIndexedSoa ? $"_soa_{clean}[_i]" : $"_m_{clean}";
    }

    var ctorArgs = string.Join(
        ", ",
        readNew.ConstructorParams.Select(p => FormatVar(p.MemberName)));
    var createExpr = $"new {container.Type.FullTypeKey}({ctorArgs})";
    if (readNew.InitializerMemberNames.Count == 0) {
      sw.WriteLine($"{prefix}{createExpr}{blockSuffix ?? ";"}");
      return;
    }

    sw.EnterBlock($"{prefix}{createExpr}");
    foreach (var initName in readNew.InitializerMemberNames) {
      sw.WriteLine($"{initName.EscapeKeyword()} = {FormatVar(initName)},");
    }
    sw.ExitBlock(blockSuffix ?? ";");
  }
}

