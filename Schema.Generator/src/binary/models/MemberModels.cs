using schema.binary.attributes;
using schema.util.generators;


namespace schema.binary;

public interface ISchemaMember {
  string Name { get; }
  EquatableArray<EmitDeferredModel> EmitDeferredBefore { get; }
  EquatableArray<SchemaKeyModel> MarkLabels { get; }
}

public interface ISchemaMethodMember : ISchemaMember {
  bool IsReadLogic { get; }
  bool IsWriteLogic { get; }
}

public interface ISchemaProvideMember : ISchemaMember {
  EquatableArray<ProvideModel> Provides { get; }
  bool ProvideRequiresNullCheck { get; }
}

public interface ISchemaValueMember : ISchemaMember {
  IMemberType MemberType { get; }
  bool IsSkipped { get; }
  BoundAlignStart? AlignStart { get; }
  AlignEndModel? AlignEnd { get; }
  uint? PadStart { get; }
  byte PadStartFillByte { get; }
  uint? PadEnd { get; }
  byte PadEndFillByte { get; }
  SkipToPositionModel? SkipToPosition { get; }
  FixedSizeModel? FixedSize { get; }
  IIfAttribute? If { get; }
  IOffset? Offset { get; }
  IScopedSizeAttribute? ScopedSize { get; }
  SchemaKeyModel DeferredKey { get; }
  bool IsPosition { get; }
  bool CaptureReadPosition { get; }
  bool IsShared { get; }
  EndiannessModel? Endianness { get; }
  EquatableArray<ProvideModel> Provides { get; }
  bool ProvideRequiresNullCheck { get; }
  EquatableArray<FixedExpectationModel> Expectations { get; }
  bool IsNotEof { get; }
  uint? MinRemainingBytes { get; }
  bool IsChunkMember { get; }
  TransformModel? Transform { get; }
  ValidateRangeModel? ValidateRange { get; }
  EquatableArray<AssertMethodModel> AssertMethods { get; }
  string MemberTypeQualifiedName { get; }
}

public enum StatelessInstantiationKind {
  NEW_INSTANCE = 0,
  DEFAULT_STRUCT = 1,
  STATIC_SINGLETON = 2,
}

public enum DiConstructorError {
  NONE = 0,
  NO_VALID_CONSTRUCTOR = 1,
  AMBIGUOUS_DI_CONSTRUCTORS = 2,
  UNANNOTATED_PARAMS_IN_DI_CONSTRUCTOR = 3,
}

public sealed record DiConstructorParamModel(
    string ParameterName,
    string QualifiedTypeName,
    bool IsNullable,
    bool IsValueType,
    SchemaKeyModel Key = default,
    bool HasInvalidKey = false,
    bool HasDuplicateKey = false,
    bool TargetsMarkerType = false,
    string RawTypeDisplayName = "",
    string UnwrappedTypeKey = "");

public sealed record DiConstructorModel(
    bool HasDiConstructor,
    bool IsAccessible,
    EquatableArray<DiConstructorParamModel> Params,
    DiConstructorError Error = DiConstructorError.NONE) {
  public bool IsValid
    => this.Error == DiConstructorError.NONE && this.IsAccessible;
}

public enum TransformKind {
  STATIC_TYPE = 0,
  SELECTOR_METHOD = 1,
}

public sealed record TransformModel(
    string TransformQualifiedName,
    bool IsValid,
    StatelessInstantiationKind InstantiationKind = StatelessInstantiationKind.NEW_INSTANCE,
    string? SingletonFieldName = null,
    TransformKind Kind = TransformKind.STATIC_TYPE,
    DiConstructorModel? DiConstructor = null,
    string? SelectorMethodName = null,
    bool IsSelectorStatic = false,
    bool HasConflictingAttributes = false,
    bool SelectorMethodMissing = false,
    bool SelectorInvalidSignature = false,
    bool SelectorRequiresStaticInReadNew = false);

public sealed record ValidateRangeModel(
    string MinLiteral,
    string MaxLiteral,
    bool IsValid);

public sealed record AssertMethodModel(
    string MethodName,
    bool TakesValue,
    bool IsStatic,
    bool IsValid);

public sealed record SchemaMethodMember(
    string Name,
    bool IsReadLogic = true,
    bool IsWriteLogic = false,
    EquatableArray<EmitDeferredModel> EmitDeferredBefore = default,
    EquatableArray<SchemaKeyModel> MarkLabels = default) : ISchemaMethodMember;

public sealed record SchemaProvideMember(
    string Name,
    EquatableArray<ProvideModel> Provides,
    bool ProvideRequiresNullCheck,
    EquatableArray<EmitDeferredModel> EmitDeferredBefore = default,
    EquatableArray<SchemaKeyModel> MarkLabels = default) : ISchemaProvideMember;

public sealed record SchemaValueMember(
    string Name,
    IMemberType MemberType,
    bool IsSkipped,
    BoundAlignStart? AlignStart,
    AlignEndModel? AlignEnd,
    uint? PadStart,
    uint? PadEnd,
    IIfAttribute? If,
    IOffset? Offset,
    IScopedSizeAttribute? ScopedSize,
    SchemaKeyModel DeferredKey,
    bool IsPosition,
    bool CaptureReadPosition,
    bool IsShared,
    EndiannessModel? Endianness,
    EquatableArray<ProvideModel> Provides,
    bool ProvideRequiresNullCheck,
    byte PadStartFillByte = 0,
    byte PadEndFillByte = 0,
    EquatableArray<FixedExpectationModel> Expectations = default,
    EquatableArray<EmitDeferredModel> EmitDeferredBefore = default,
    EquatableArray<SchemaKeyModel> MarkLabels = default,
    bool IsNotEof = false,
    uint? MinRemainingBytes = null,
    bool IsChunkMember = false,
    TransformModel? Transform = null,
    ValidateRangeModel? ValidateRange = null,
    EquatableArray<AssertMethodModel> AssertMethods = default,
    string MemberTypeQualifiedName = "",
    SkipToPositionModel? SkipToPosition = null,
    FixedSizeModel? FixedSize = null) : ISchemaValueMember {
  /// <summary>Creates a synthetic un-decorated member wrapper for an inner sequence target.</summary>
  public static SchemaValueMember CreateSyntheticSequence(
      string name,
      ISequenceMemberType memberType)
    => new(
        Name: name,
        MemberType: memberType,
        IsSkipped: false,
        AlignStart: null,
        AlignEnd: null,
        PadStart: null,
        PadEnd: null,
        If: null,
        Offset: null,
        ScopedSize: null,
        DeferredKey: default,
        IsPosition: false,
        CaptureReadPosition: false,
        IsShared: false,
        Endianness: null,
        Provides: default,
        ProvideRequiresNullCheck: false);
}
