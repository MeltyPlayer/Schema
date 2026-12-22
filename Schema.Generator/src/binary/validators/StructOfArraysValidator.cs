using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.diagnostics;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class StructOfArraysValidator : IValueMemberValidator {
  public static readonly Rule SOA_REQUIRES_SEQUENCE_RULE = new(
      $"[{nameof(StructOfArraysAttribute)}] requires a supported sequence",
      $"Member '{{0}}' uses [{nameof(StructOfArraysAttribute)}] on a non-sequence, custom ISequence, or multi-dimensional array.");

  public static readonly Rule SOA_INCOMPATIBLE_SEQUENCE_MODIFIER_RULE = new(
      $"[{nameof(StructOfArraysAttribute)}] is incompatible with other sequence layout attributes",
      $"Member '{{0}}' cannot combine [{nameof(StructOfArraysAttribute)}] with [SwitchOnElements], [RPointersToElements*]/[PointersToElements*], [UntilSentinel]/[UntilPredicate], [RScopedToNextOffset], [RNextOffset], [ElementAlignStart]/[ElementAlignEnd], or read-only IReadOnlyList<T> length.");

  public static readonly Rule SOA_NULLABLE_ELEMENT_NOT_SUPPORTED_RULE = new(
      $"[{nameof(StructOfArraysAttribute)}] does not support nullable elements",
      $"Member '{{0}}' cannot use [{nameof(StructOfArraysAttribute)}] with nullable element type.");

  public static readonly Rule SOA_ELEMENT_UNSUPPORTED_RULE = new(
      $"[{nameof(StructOfArraysAttribute)}] element type is unsupported",
      $"Member '{{0}}' uses [{nameof(StructOfArraysAttribute)}] with an unsupported element type (must be a non-abstract, non-[BitFieldSchema] [BinarySchema] type without unsupported per-element features, or a numeric Vector/Quaternion/Matrix known struct).");

  public static readonly Rule SOA_EXTERNAL_TYPE_REQUIRES_OPT_IN_RULE = new(
      $"External [{nameof(StructOfArraysAttribute)}] element requires [{nameof(GenerateStructOfArraysAttribute)}]",
      $"Member '{{0}}' uses [{nameof(StructOfArraysAttribute)}] with an external [BinarySchema] element type that lacks [{nameof(GenerateStructOfArraysAttribute)}] and cannot be constructed/assigned publicly.");

  public static readonly Rule SOA_VARIABLE_LENGTH_REQUIRES_KNOWN_STRIDE_RULE = new(
      $"[{nameof(StructOfArraysAttribute)}] with [RUntilEof] or [RSequenceByteCount] requires fixed uniform stride",
      $"Member '{{0}}' uses [{nameof(StructOfArraysAttribute)}] with [RUntilEof] or byte length, which requires an element type with a fixed byte size and no per-plane alignment, padding, or conditionals.");

  public static readonly Rule GENERATE_SOA_ELEMENT_UNSUPPORTED_RULE = new(
      $"[{nameof(GenerateStructOfArraysAttribute)}] type contains unsupported members or attributes",
      $"Type '{{0}}' uses [{nameof(GenerateStructOfArraysAttribute)}], which does not support hand-written Read/Write, [RLogic]/[WLogic], [FixedSize], [Chunks], [ScopedSize], [StreamTransform], pointers/deferred sections, dynamic endianness, or private inherited base fields.");

  [ThreadStatic]
  private static Dictionary<INamedTypeSymbol, IBinarySchemaContainer>? activeContainers_;

  public static void ValidateContainer(
      IBetterSymbol<INamedTypeSymbol> containerSymbol,
      IBinarySchemaContainer container,
      List<(ISchemaMember Member, IBetterSymbol BetterSymbol, ITypeInfo? TypeInfo, BoundMemberAttributes? BoundAttributes)> membersWithSymbols) {
    var active = activeContainers_ ??= new Dictionary<INamedTypeSymbol, IBinarySchemaContainer>(
        SymbolEqualityComparer.Default);
    var added = !active.ContainsKey(containerSymbol.TypedSymbol);
    if (added) {
      active[containerSymbol.TypedSymbol] = container;
    }

    try {
      if (containerSymbol.HasAttribute<GenerateStructOfArraysAttribute>()) {
        var visited = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
        if (!IsContainerSoaEligible_(
                containerSymbol.TypedSymbol,
                containerSymbol.SymbolCache,
                visited,
                out _)) {
          containerSymbol.ReportDiagnosticModel(
              DiagnosticModel.Create(
                  GENERATE_SOA_ELEMENT_UNSUPPORTED_RULE.DiagnosticDescriptor,
                  containerSymbol.Symbol.Locations.FirstOrDefault() ?? Location.None,
                  containerSymbol.Name));
        }
      }

      foreach (var (member, memberSymbol, typeInfo, _) in membersWithSymbols) {
        if (member is not ISchemaValueMember {
                IsSkipped: false,
                MemberType: ISequenceMemberType {
                    IsStructOfArrays: true,
                    ArrayRank: <= 1
                } seqType
            } ||
            seqType.SequenceType.IsISequence()) {
          continue;
        }

        ValidateSoaContainersRecursive_(
            memberSymbol,
            seqType.ElementType,
            (typeInfo as ISequenceTypeInfo)?.ElementTypeInfo,
            isInsideTuple: false);
      }
    } finally {
      if (added) {
        active.Remove(containerSymbol.TypedSymbol);
      }
    }
  }

  public void Validate(
      IBetterSymbol memberSymbol,
      ITypeInfo? typeInfo,
      ISchemaValueMember valueMember,
      BoundMemberAttributes boundAttributes) {
    if (!memberSymbol.HasAttribute<StructOfArraysAttribute>()) {
      return;
    }

    if (valueMember.MemberType is not ISequenceMemberType seqType ||
        seqType.SequenceType.IsISequence() ||
        seqType.ArrayRank > 1) {
      memberSymbol.Report(SOA_REQUIRES_SEQUENCE_RULE);
      return;
    }

    var isReadOnlyListUnsupported =
        seqType.SequenceType == SequenceType.READ_ONLY_LIST &&
        seqType.LengthSourceType == SequenceCountType.ReadOnly;
    if (seqType.SwitchOnElements != null ||
        seqType.PointersToElements != null ||
        seqType.Until != null ||
        seqType.ScopedToNextOffset != null ||
        seqType.NextOffset != null ||
        seqType.ElementAlignStart != null ||
        seqType.ElementAlignEnd != null ||
        isReadOnlyListUnsupported) {
      memberSymbol.Report(SOA_INCOMPATIBLE_SEQUENCE_MODIFIER_RULE);
    }

    if (seqType.ElementType.IsNullable) {
      memberSymbol.Report(SOA_NULLABLE_ELEMENT_NOT_SUPPORTED_RULE);
    }

    if (seqType.ElementType is IKnownStructMemberType ks) {
      if (ks.KnownStruct == KnownStruct.GUID) {
        memberSymbol.Report(SOA_ELEMENT_UNSUPPORTED_RULE);
      }

      if ((seqType.LengthSourceType == SequenceCountType.UntilEndOfStream || seqType.IsByteLength) &&
          ks.DynamicFormatNumberChain != null) {
        memberSymbol.Report(SOA_VARIABLE_LENGTH_REQUIRES_KNOWN_STRIDE_RULE);
      }
      return;
    }

    if (seqType.ElementType is ITupleMemberType tupleElem) {
      if (HasUnsupportedSoaTupleElement_(tupleElem)) {
        memberSymbol.Report(SOA_ELEMENT_UNSUPPORTED_RULE);
        return;
      }

      if ((seqType.LengthSourceType == SequenceCountType.UntilEndOfStream || seqType.IsByteLength) &&
          !tupleElem.HasUniformSoaStride) {
        memberSymbol.Report(SOA_VARIABLE_LENGTH_REQUIRES_KNOWN_STRIDE_RULE);
      }
      return;
    }

    if (seqType.ElementType is not IContainerMemberType containerElem ||
        containerElem.BitFieldBackingType != null) {
      memberSymbol.Report(SOA_ELEMENT_UNSUPPORTED_RULE);
      return;
    }

    var elemNamed =
        (typeInfo as ISequenceTypeInfo)?.ElementTypeInfo.TypeSymbol.AsNonNullable() as INamedTypeSymbol;
    if (elemNamed == null || !elemNamed.HasAttribute<BinarySchemaAttribute>()) {
      memberSymbol.Report(SOA_ELEMENT_UNSUPPORTED_RULE);
      return;
    }

    if ((seqType.LengthSourceType == SequenceCountType.UntilEndOfStream || seqType.IsByteLength) &&
        !containerElem.HasUniformSoaStride) {
      memberSymbol.Report(SOA_VARIABLE_LENGTH_REQUIRES_KNOWN_STRIDE_RULE);
    }
  }

  internal static bool IsContainerSoaEligible_(
      INamedTypeSymbol elemNamed,
      BetterSymbolCache symbolCache,
      HashSet<INamedTypeSymbol> visited,
      out bool isExternalWithoutHelpers) {
    isExternalWithoutHelpers = false;

    if (elemNamed.IsAbstract ||
        elemNamed.TypeKind == TypeKind.Interface ||
        elemNamed.HasAttribute<BitFieldSchemaAttribute>() ||
        !elemNamed.HasAttribute<BinarySchemaAttribute>()) {
      return false;
    }

    if (!visited.Add(elemNamed)) {
      return true;
    }

    if (elemNamed.MemberNames.Any(m => m is "Read" or "Write")) {
      return false;
    }

    var elemContainer =
        activeContainers_ != null && activeContainers_.TryGetValue(elemNamed, out var inFlight)
            ? inFlight
            : symbolCache.GetOrParseContainer(elemNamed, BinarySchemaContainerParser.Instance);

    if (elemContainer.FixedSize != null ||
        elemContainer.AlignEnd is { Method: AlignSourceType.OtherMember } ||
        elemContainer.Chunks != null ||
        elemContainer.Transform != null ||
        elemContainer.HasBasePositionScope ||
        elemContainer.ContainerExpectations.Count > 0 ||
        elemContainer.ContainerProvides.Count > 0 ||
        elemContainer.InjectedMembers.Count > 0 ||
        elemContainer.SwitchTagMember != null ||
        elemContainer.Endianness is {
            Kind: EndiannessBindingKind.BOM or EndiannessBindingKind.DYNAMIC_MEMBER
        }) {
      return false;
    }

    var isExternal = elemNamed.Locations.All(l => !l.IsInSource);
    var hasGenerateAttr = elemNamed.HasAttribute<GenerateStructOfArraysAttribute>();
    if (isExternal && !hasGenerateAttr) {
      // External types without [GenerateStructOfArrays] require public non-ReadNew assignability.
      if (elemContainer.ReadNewModel is { UsesReadNewConstruction: true }) {
        isExternalWithoutHelpers = true;
        return false;
      }

      foreach (var rawMember in elemNamed.GetInstanceMembers()) {
        if (rawMember is not (IFieldSymbol or IPropertySymbol) ||
            rawMember.HasAttribute<IgnoreAttribute>() ||
            rawMember.IsSkippedSchemaMember(elemNamed)) {
          continue;
        }
        var accessible = rawMember switch {
            IFieldSymbol f => f.DeclaredAccessibility == Accessibility.Public && !f.IsReadOnly,
            IPropertySymbol p => p.DeclaredAccessibility == Accessibility.Public &&
                                 p.GetMethod?.DeclaredAccessibility == Accessibility.Public &&
                                 p.SetMethod is {
                                     DeclaredAccessibility: Accessibility.Public,
                                     IsInitOnly: false
                                 },
            _ => false,
        };
        if (!accessible) {
          isExternalWithoutHelpers = true;
          return false;
        }
      }
    }

    foreach (var member in elemContainer.Members) {
      if (member is ISchemaMethodMember) {
        return false;
      }

      if (member is not ISchemaValueMember { IsSkipped: false } vm) {
        continue;
      }

      if (vm.AlignStart is { Method: AlignSourceType.OtherMember } ||
          vm.AlignEnd is { Method: AlignSourceType.OtherMember } ||
          vm.Provides.Count > 0 ||
          vm.SkipToPosition != null ||
          vm.FixedSize != null ||
          vm.ScopedSize != null ||
          vm.Transform != null ||
          !vm.DeferredKey.IsEmpty ||
          vm.EmitDeferredBefore.Count > 0 ||
          vm.Offset != null ||
          vm.IsShared ||
          vm.Endianness is {
              Kind: EndiannessBindingKind.BOM or EndiannessBindingKind.DYNAMIC_MEMBER
          }) {
        return false;
      }

      if (vm.MemberType is IIntegerMemberType intType &&
          (intType.PointerToAttribute != null ||
           intType.SizeOfStream ||
           intType.SizeOfBasePositionScope ||
           intType.Checksum != null ||
           intType.AccessChainToSizeOf != null)) {
        return false;
      }

      if (vm.MemberType is ISequenceMemberType {
              ScopedToNextOffset: not null
          } or ISequenceMemberType {
              PointersToElements: not null
          } or ISequenceMemberType {
              SwitchOnElements: not null
          }) {
        return false;
      }

      if (vm.MemberType is ISequenceMemberType { IsStructOfArrays: true } nestedSoa &&
          vm.MemberType is ISequenceMemberType nestedSeq) {
        // Also validate nested SoA sequence's element container with cycle guard.
        if (nestedSeq.ElementType is IContainerMemberType) {
          var nestedRaw = elemNamed.GetMembers(vm.Name).FirstOrDefault();
          ITypeSymbol? nestedMemberType = nestedRaw switch {
              IFieldSymbol nf => nf.Type,
              IPropertySymbol np => np.Type,
              _ => null,
          };
          if (nestedMemberType != null &&
              nestedMemberType.IsSequence(out var nElem, out _) &&
              nElem.AsNonNullable() is INamedTypeSymbol nestedNamed &&
              !IsContainerSoaEligible_(nestedNamed, symbolCache, visited, out _)) {
            return false;
          }
        }
      }
    }

    // Disallow inherited private schema members from a base class (inaccessible inside derived helper).
    if (elemContainer.HasBaseBinarySchema) {
      for (var baseSym = elemNamed.BaseType;
           baseSym != null && baseSym.SpecialType != SpecialType.System_Object;
           baseSym = baseSym.BaseType) {
        foreach (var rawMember in baseSym.GetMembers()) {
          if (rawMember is not (IFieldSymbol or IPropertySymbol) ||
              rawMember.IsStatic ||
              rawMember.HasAttribute<IgnoreAttribute>() ||
              rawMember.IsSkippedSchemaMember(baseSym)) {
            continue;
          }
          if (rawMember.DeclaredAccessibility == Accessibility.Private) {
            return false;
          }
        }
      }
    }

    return true;
  }

  private static void ValidateSoaContainersRecursive_(
      IBetterSymbol memberSymbol,
      IMemberType elemMemberType,
      ITypeInfo? elemTypeInfo,
      bool isInsideTuple) {
    if (elemMemberType is ITupleMemberType tupleElem &&
        elemTypeInfo is ITupleTypeInfo tupleInfo) {
      for (var i = 0; i < tupleElem.Elements.Count; ++i) {
        var el = tupleElem.Elements[i];
        var elInfo = i < tupleInfo.Elements.Length ? tupleInfo.Elements[i].TypeInfo : null;
        if (el.MemberType != null) {
          ValidateSoaContainersRecursive_(memberSymbol, el.MemberType, elInfo, isInsideTuple: true);
        }
      }
      return;
    }

    if (elemMemberType is not IContainerMemberType { BitFieldBackingType: null }) {
      return;
    }

    if (elemTypeInfo?.TypeSymbol.AsNonNullable() is not INamedTypeSymbol elemNamed ||
        !elemNamed.HasAttribute<BinarySchemaAttribute>()) {
      if (isInsideTuple) {
        memberSymbol.Report(SOA_ELEMENT_UNSUPPORTED_RULE);
      }
      return;
    }

    var visited = new HashSet<INamedTypeSymbol>(SymbolEqualityComparer.Default);
    if (!IsContainerSoaEligible_(
            elemNamed,
            memberSymbol.SymbolCache,
            visited,
            out var isExternalWithoutHelpers)) {
      if (isExternalWithoutHelpers) {
        memberSymbol.Report(SOA_EXTERNAL_TYPE_REQUIRES_OPT_IN_RULE);
      } else {
        memberSymbol.Report(SOA_ELEMENT_UNSUPPORTED_RULE);
      }
    }
  }

  private static bool HasUnsupportedSoaTupleElement_(ITupleMemberType tupleElem) {
    if (tupleElem.HasUnsupportedElement) {
      return true;
    }

    foreach (var el in tupleElem.Elements) {
      switch (el.MemberType) {
        case IKnownStructMemberType { KnownStruct: KnownStruct.GUID }:
          return true;
        case IContainerMemberType { BitFieldBackingType: not null }:
          return true;
        case ITupleMemberType nested when HasUnsupportedSoaTupleElement_(nested):
          return true;
      }
    }
    return false;
  }
}
