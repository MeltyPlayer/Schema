using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.util.diagnostics;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary;

public interface IBinarySchemaContainerParser {
  IBinarySchemaContainer StubContainer(
      IBetterSymbol<INamedTypeSymbol> containerSymbol);

  IBinarySchemaContainer ParseContainer(
      IBetterSymbol<INamedTypeSymbol> containerSymbol);
}

public interface IBinarySchemaContainer {
  EquatableArray<DiagnosticModel> DiagnosticModels { get; }
  IReadOnlyList<Diagnostic> Diagnostics { get; }
  TypeDeclarationModel Type { get; }
  bool NeedsRead { get; }
  bool NeedsWrite { get; }
  bool IsPubliclyAccessible { get; }
  bool IsValueType { get; }
  bool IsAbstract { get; }
  bool IsGeneric { get; }
  bool HasBaseBinarySchema { get; }
  bool HasBaseCustomOrIneligibleSchema { get; }
  bool BaseHidesSpanRead { get; }
  bool BaseHidesSpanWrite { get; }
  bool HasTrackMemberScopesAttribute { get; }
  bool HasExternalMemberTrackingReference { get; }
  EquatableArray<string> ExternallyTrackedElementMembers { get; }
  EquatableArray<ISchemaMember> Members { get; }
  bool HasBasePositionScope { get; }
  EndiannessModel? Endianness { get; }
  AlignEndModel? AlignEnd { get; }
  uint? PadEnd { get; }
  byte PadEndFillByte { get; }
  FixedSizeModel? FixedSize { get; }
  EquatableArray<EmitDeferredModel> EmitDeferred { get; }
  EquatableArray<ProvideModel> ContainerProvides { get; }
  EquatableArray<InjectMemberModel> InjectedMembers { get; }
  EquatableArray<FixedExpectationModel> ContainerExpectations { get; }
  string? ChildOfParentTypeName { get; }
  ChunksModel? Chunks { get; }
  TransformModel? Transform { get; }
  EquatableArray<AssertMethodModel> AssertMethods { get; }
  ReadNewModel? ReadNewModel { get; }
  SwitchTagMemberModel? SwitchTagMember { get; }
  bool HasGenerateStructOfArraysAttribute { get; }
  bool IsStructOfArraysTarget { get; }
  DiConstructorModel? DiConstructor { get; }

  bool HasAnyProvides { get; }

  IBinarySchemaContainer WithExtraDiagnostics(
      IEnumerable<DiagnosticModel> diagnostics);

  IBinarySchemaContainer WithExternalMemberTracking(
      bool hasExternalMemberTrackingReference,
      EquatableArray<string> externallyTrackedElementMembers = default);

  IBinarySchemaContainer WithStructOfArraysTarget(bool isStructOfArraysTarget);
}

public sealed record ReadNewConstructorParamModel(
    string ParameterName,
    string MemberName,
    bool IsInjected,
    DiConstructorParamModel? DiParam = null);

public sealed record ReadNewModel(
    bool UsesReadNewConstruction,
    bool NeedsExplicitInterfaceReadStub,
    bool NeedsStaticReadNewWrapper,
    EquatableArray<ReadNewConstructorParamModel> ConstructorParams,
    EquatableArray<string> InitializerMemberNames,
    bool HasMissingConstructor = false,
    bool HasSelfProvideError = false,
    bool HasChildParentCycleError = false,
    bool HasNonStaticMethodError = false,
    bool HasReadLogicError = false,
    bool HasReadOnlyFixedArrayError = false,
    bool NeedsInstanceRead = true);

public sealed record FixedSizeModel(
    uint? ConstSizeBytes,
    IChain<IAccessChainNode>? DynamicSizeChain,
    string? DynamicSizeRawName,
    byte FillByte = 0,
    uint AlignEnd = 0,
    bool DynamicSizeIsUInt64 = false,
    bool IsInvalidDynamicTarget = false,
    bool IsWriteComputedTarget = false,
    bool IsReadNewParentError = false,
    bool IsInvalidAlignEnd = false) {
  public bool IsDynamic
    => this.DynamicSizeChain != null || this.DynamicSizeRawName != null;
}

public sealed record SkipToPositionModel(
    long? ConstBytePosition,
    IChain<IAccessChainNode>? DynamicBytePositionChain,
    string? DynamicBytePositionRawName,
    byte FillByte = 0,
    bool DynamicBytePositionIsUInt64 = false,
    bool IsInvalidDynamicTarget = false,
    bool IsWriteComputedTarget = false,
    bool IsReadNewParentError = false) {
  public bool IsDynamic
    => this.DynamicBytePositionChain != null ||
       this.DynamicBytePositionRawName != null;
}

public readonly record struct EmitDeferredModel(
    SchemaKeyModel DeferredKey,
    uint Align = 0);

public readonly record struct SectionModel(
    string Name,
    uint Align);

public readonly record struct AlignEndModel(
    AlignSourceType Method,
    uint ConstAlign,
    IMemberReference? OtherMember = null,
    byte FillByte = 0);

public readonly record struct ProvideModel(
    string? ExportedTypeQualifiedName,
    SchemaKeyModel Key = default);

public readonly record struct InjectMemberModel(
    string Name,
    string QualifiedTypeName,
    bool IsNullable,
    bool IsReadOnly,
    bool IsValueType = false,
    bool CanAssignInReadNew = false,
    SchemaKeyModel Key = default);

public readonly record struct SwitchTagMemberModel(
    string Name,
    string QualifiedTypeName,
    bool IsNullable,
    bool HasPropertyOrField,
    bool IsWritableMember,
    bool IsInitOnly,
    bool CanAssignInReadNew,
    bool HasMultipleSwitchTags = false,
    bool HasConflictingBinaryAttributes = false,
    bool HasReadOnlyError = false);

public readonly record struct FixedPointModel(
    int SignBits,
    int IntegerBits,
    int FractionBits,
    IntegerType IntegerType);

public enum FixedExpectationKind {
  MAGIC_STRING,
  BYTES,
}

public sealed record FixedExpectationModel(
    FixedExpectationKind Kind,
    string? MagicValue = null,
    TextEncoding MagicEncoding = TextEncoding.Ascii,
    bool MagicNullTerminated = false,
    EquatableArray<byte> ExpectedBytes = default,
    Endianness? StaticEndianness = null,
    bool MagicReverseBytes = false);

public sealed record ChunkMemberEntry(
    string MemberName,
    string TagLiteral,
    bool IsRepeatableList,
    bool IsNullable,
    bool IsReadOnly,
    IMemberType ChunkValueType,
    string NonNullableElementQualifiedName,
    bool IsElementChild,
    bool IsElementStruct,
    bool IsTagValid,
    bool IsSupportedMemberType,
    string MemberAccessibility = "public",
    string DeclaredPropertyTypeQualifiedName = "",
    bool IsDefault = false,
    bool IsRawByteArray = false,
    bool IsChunkEntryByteArray = false,
    bool HasNonPartialOrSetterInOrderedMode = false,
    bool HasNonNullableSingletonInOrderedMode = false,
    bool HasNonReadOnlyListInOrderedMode = false,
    bool HasChunksNameCollision = false,
    bool HasIncompatibleValueBase = false,
    bool HasCombinedCaseAndDefault = false,
    bool HasDefaultWithoutSizeType = false,
    bool HasChunkEntryOnChunkCase = false,
    bool HasInvalidChunkEntryTagType = false,
    bool HasDisallowedByteArrayWithoutSize = false);

public sealed record ChunksModel(
    SwitchTagKind TagKind,
    IntegerType TagIntegerType,
    string TagQualifiedName,
    uint TagCharCount,
    IntegerType SizeType,
    int IncludedHeaderBytes,
    string? EndTagLiteral,
    bool EndTagIncludesSize,
    uint Align,
    bool HasInvalidTagType = false,
    bool HasInvalidEndTag = false,
    bool HasNonContiguousChunkMembers = false,
    EquatableArray<ChunkMemberEntry> Chunks = default,
    bool ImplementsIChunks = false,
    bool HasExplicitGenericIChunks = false,
    string ValueBaseQualifiedName = "object",
    bool HasDuplicateIChunksInterfaces = false,
    bool HasIChunksTagMismatch = false,
    bool HasInvalidValueType = false,
    bool HasValueTypeMismatchWithExplicitInterface = false,
    bool HasInaccessibleValueType = false,
    bool HasEndTagCollisionWithChunkCase = false,
    bool HasMultipleChunkDefaults = false,
    bool ReverseBytes = false,
    bool HasInvalidReverseBytes = false);

public sealed record BinarySchemaContainer(
    EquatableArray<DiagnosticModel> DiagnosticModels,
    TypeDeclarationModel Type,
    bool NeedsRead,
    bool NeedsWrite,
    EquatableArray<ISchemaMember> Members,
    bool HasBasePositionScope,
    EndiannessModel? Endianness,
    AlignEndModel? AlignEnd,
    uint? PadEnd,
    EquatableArray<EmitDeferredModel> EmitDeferred,
    EquatableArray<ProvideModel> ContainerProvides,
    EquatableArray<InjectMemberModel> InjectedMembers,
    byte PadEndFillByte = 0,
    EquatableArray<FixedExpectationModel> ContainerExpectations = default,
    bool IsPubliclyAccessible = true,
    bool IsValueType = false,
    bool IsAbstract = false,
    bool IsGeneric = false,
    bool HasBaseBinarySchema = false,
    bool HasBaseCustomOrIneligibleSchema = false,
    bool BaseHidesSpanRead = false,
    bool BaseHidesSpanWrite = false,
    bool HasTrackMemberScopesAttribute = false,
    bool HasExternalMemberTrackingReference = false,
    EquatableArray<string> ExternallyTrackedElementMembers = default,
    string? ChildOfParentTypeName = null,
    ChunksModel? Chunks = null,
    TransformModel? Transform = null,
    EquatableArray<AssertMethodModel> AssertMethods = default,
    ReadNewModel? ReadNewModel = null,
    FixedSizeModel? FixedSize = null,
    SwitchTagMemberModel? SwitchTagMember = null,
    bool HasGenerateStructOfArraysAttribute = false,
    bool IsStructOfArraysTarget = false,
    DiConstructorModel? DiConstructor = null) : IBinarySchemaContainer {
  public bool HasAnyProvides
    => this.ContainerProvides.Count > 0 ||
       this.Members.Any(
           m => m is ISchemaValueMember { Provides.Count: > 0 } or
                ISchemaProvideMember { Provides.Count: > 0 });
  public IReadOnlyList<Diagnostic> Diagnostics
    => this.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray();

  public IBinarySchemaContainer WithExtraDiagnostics(
      IEnumerable<DiagnosticModel> diagnostics) {
    var extras = diagnostics.ToArray();
    if (extras.Length == 0) {
      return this;
    }

    return this with {
        DiagnosticModels =
        this.DiagnosticModels.Concat(extras).ToEquatableArray()
    };
  }

  public IBinarySchemaContainer WithExternalMemberTracking(
      bool hasExternalMemberTrackingReference,
      EquatableArray<string> externallyTrackedElementMembers = default)
    => this.HasExternalMemberTrackingReference == hasExternalMemberTrackingReference &&
       this.ExternallyTrackedElementMembers.Equals(externallyTrackedElementMembers)
        ? this
        : this with {
            HasExternalMemberTrackingReference =
                hasExternalMemberTrackingReference,
            ExternallyTrackedElementMembers =
                externallyTrackedElementMembers,
        };

  public IBinarySchemaContainer WithStructOfArraysTarget(
      bool isStructOfArraysTarget)
    => this.IsStructOfArraysTarget == isStructOfArraysTarget
        ? this
        : this with { IsStructOfArraysTarget = isStructOfArraysTarget };
}
