using schema.binary.attributes;
using schema.util.generators;


namespace schema.binary;

public interface IMemberType {
  bool IsReadOnly { get; }
  bool IsNullable { get; }
}

public interface IPrimitiveMemberType : IMemberType {
  SchemaPrimitiveType PrimitiveType { get; }
  bool UseAltFormat { get; }
  NumberType AltFormat { get; }
  string EnumQualifiedName { get; }
  byte EnumUnderlyingByteSize { get; }
  bool EnumIsSigned { get; }
  IChain<IAccessChainNode>? DynamicFormatNumberChain { get; }
  bool HasInvalidDynamicFormatNumber { get; }
  NullIfModel? NullIf { get; }
}

public readonly record struct HasValueTarget(
    IMemberReference Member,
    bool ExpectNull);

public readonly record struct HasValueFlagEntry(
    IMemberReference Target,
    bool ExpectNull,
    string FlagLiteral,
    ulong FlagMask);

public sealed record NullIfModel(
    IfCompare CompareOp,
    string WireCompareLiteral,
    string WireSentinelLiteral,
    bool CompareIsNaN = false,
    bool IsBoolSentinel = false);

public interface IIntegerMemberType : IPrimitiveMemberType {
  bool SizeOfStream { get; }
  uint SizeOfStreamBytesPerUnit { get; }
  int SizeOfStreamIncludedHeaderBytes { get; }
  bool SizeOfBasePositionScope { get; }
  uint SizeOfBasePositionScopeBytesPerUnit { get; }
  int SizeOfBasePositionScopeIncludedHeaderBytes { get; }
  ushort? BomBigEndian { get; }
  EquatableArray<IMemberReference> LengthOfStringMembers { get; }
  EquatableArray<IMemberReference> ByteLengthOfStringMembers { get; }
  EquatableArray<IMemberReference> LengthOfSequenceMembers { get; }
  EquatableArray<IMemberReference> ByteLengthOfSequenceMembers { get; }
  EquatableArray<HasValueTarget> HasValueTargets { get; }
  EquatableArray<HasValueFlagEntry> HasValueFlags { get; }
  bool HasInvalidHasValueFlags { get; }
  IChain<IAccessChainNode>? AccessChainToSizeOf { get; }
  uint SizeOfMemberBytesPerUnit { get; }
  int SizeOfMemberIncludedHeaderBytes { get; }
  IPointerToAttribute? PointerToAttribute { get; }
  BoundKeyedPointer? KeyedPointer { get; }
  IChain<IAccessChainNode>? DynamicFormatWidthChain { get; }
  bool HasInvalidDynamicFormatWidth { get; }
  ChecksumModel? Checksum { get; }
}

public sealed record ChecksumModel(
    string ComputeMethodName,
    bool IsComputeStatic,
    bool ReturnsLong,
    IChain<IAccessChainNode> StartChain,
    IChain<IAccessChainNode>? EndChain = null,
    bool HasInvalidCompute = false,
    bool HasInvalidTarget = false);

public interface IFloatMemberType : IPrimitiveMemberType {
  FixedPointModel? FixedPoint { get; }
}

public interface IContainerMemberType : IMemberType {
  bool IsChild { get; }
  bool IsStruct { get; }
  bool IsIndexed { get; }
  string NonNullableQualifiedName { get; }
  int? StaticSizeInBytes { get; }
  bool ImplementsInstanceRead { get; }
  bool HasStaticReadNew { get; }
  parser.BulkStructKind BulkStructKind { get; }
  int BulkComponentStride { get; }
  Endianness? BulkFixedEndianness { get; }
  IntegerType? BitFieldBackingType { get; }
  bool IsSpanFastPathReadEligible { get; }
  bool IsSpanFastPathWriteEligible { get; }
  bool HasUniformSoaStride { get; }
  bool HasSoaHelpers { get; }
  IBinarySchemaContainer? ExternalSoaContainer { get; }
  DiConstructorModel? DiConstructor { get; }
  bool HasAccessibleParameterlessCtor { get; }
}

public enum KnownStruct {
  VECTOR2,
  VECTOR3,
  VECTOR4,
  MATRIX4X4,
  MATRIX3X2,
  QUATERNION,
  GUID,
}

public enum UnionTagValidationStatus {
  VALID,
  TYPE_MISMATCH,
  OUT_OF_RANGE,
  NULL_ON_NON_NULLABLE,
}

public enum SwitchTagKind {
  INTEGER,
  ENUM,
  STRING,
}

public sealed record SwitchOnElementsModel(
    SwitchTagKind TagKind,
    IntegerType TagIntegerType,
    string TagQualifiedName,
    uint TagCharCount,
    IntegerType SizeType,
    int IncludedHeaderBytes,
    string? EndTagLiteral,
    bool EndTagIncludesSize,
    EquatableArray<UnionCaseModel> Cases,
    UnionCaseModel? DefaultCase = null,
    bool HasInvalidEndTag = false,
    bool HasInvalidTagType = false,
    string TagDisplayName = "",
    EquatableArray<string> MissingCases = default,
    bool PeekTag = false,
    bool HasOverlappingTagRanges = false,
    bool HasPeekTagWithSizeType = false,
    bool HasPeekTagWithNullCase = false,
    bool HasRangeWithoutWritableTagOnWrite = false,
    bool PeekEndTag = false,
    bool ReverseBytes = false,
    bool HasPeekEndTagWithoutEndTag = false,
    bool HasPeekEndTagWithEndTagIncludesSize = false,
    bool HasInvalidReverseBytes = false);

public sealed record UnionCaseModel(
    string TagLiteral,
    bool IsNullCase,
    string NonNullableTargetQualifiedName,
    bool IsTargetChild,
    bool IsTargetStruct,
    bool IsTargetValid,
    int WriteOrderIndex = 0,
    UnionTagValidationStatus TagValidationStatus = UnionTagValidationStatus.VALID,
    IMemberType? InlineMemberType = null,
    bool ImplementsInstanceRead = true,
    bool HasStaticReadNew = false,
    EquatableArray<string> AdditionalTagLiterals = default,
    EquatableArray<UnionTagValidationStatus> AdditionalTagValidationStatuses = default,
    bool IsRange = false,
    string? RangeEndLiteral = null,
    string? RangeStartUnderlyingLiteral = null,
    string? RangeEndUnderlyingLiteral = null,
    bool IsRangeReversed = false,
    bool HasUnsupportedRangeTagType = false,
    bool HasEmptyTagList = false,
    string? SwitchTagMemberName = null,
    string? SwitchTagQualifiedTypeName = null,
    bool HasSwitchTag = false,
    bool IsSwitchTagWritableMember = false,
    bool HasSwitchTagTypeMismatch = false,
    bool NeedsSwitchTagCast = false,
    DiConstructorModel? DiConstructor = null,
    bool HasAccessibleParameterlessCtor = true);

public interface IUnionMemberType : IMemberType {
  IChain<IAccessChainNode> AccessChainToTag { get; }
  SwitchTagKind TagKind { get; }
  IntegerType TagIntegerType { get; }
  bool IsTagReadOnly { get; }
  bool IsTagNullable { get; }
  bool IsTagIgnored { get; }
  bool HasOverlappingTagRanges { get; }
  EquatableArray<UnionCaseModel> Cases { get; }
  UnionCaseModel? DefaultCase { get; }
  string TagDisplayName { get; }
  EquatableArray<string> MissingCases { get; }
}

public interface IKnownStructMemberType : IMemberType {
  KnownStruct KnownStruct { get; }
  string NonNullableQualifiedName { get; }
  bool IsColumnMajor { get; }
  NumberType NumberFormat { get; }
  IChain<IAccessChainNode>? DynamicFormatNumberChain { get; }
  bool HasInvalidDynamicFormatNumber { get; }
}

public interface IGenericMemberType : IMemberType {
  IMemberType? ConstraintType { get; }
  string NonNullableQualifiedName { get; }
}

public interface IStringType : IMemberType {
  /// <summary>
  ///   Whether the string has a set length. This is required for non-null
  ///   terminated strings.
  ///
  ///   If this is set on a null-terminated string, this will function as
  ///   the max length (minus one, since the null-terminator is included).
  /// </summary>
  StringCountType LengthSourceType { get; }

  TextEncoding EncodingType { get; }
  bool IsNullTerminated { get; }
  IntegerType ImmediateLengthType { get; }
  IMemberReference? LengthMember { get; }
  uint ConstLength { get; }
  char Terminator { get; }
  bool IsByteLength { get; }
  char PadChar { get; }
  bool TrimPadding { get; }
}

public enum SequenceType {
  MUTABLE_ARRAY,
  MULTI_DIM_ARRAY,
  IMMUTABLE_ARRAY,
  MEMORY,
  READ_ONLY_MEMORY,
  MUTABLE_LIST,
  READ_ONLY_LIST,
  MUTABLE_SEQUENCE,
  CONST_LENGTH_MUTABLE_SEQUENCE,
  READ_ONLY_SEQUENCE,
}

public static class SequenceTypeExtensions {
  public static bool IsConstLength(this SequenceType sequenceType)
    => sequenceType switch {
        SequenceType.MUTABLE_ARRAY                 => true,
        SequenceType.MULTI_DIM_ARRAY               => true,
        SequenceType.IMMUTABLE_ARRAY               => true,
        SequenceType.MEMORY                        => true,
        SequenceType.READ_ONLY_MEMORY              => true,
        SequenceType.MUTABLE_LIST                  => false,
        SequenceType.READ_ONLY_LIST                => true,
        SequenceType.MUTABLE_SEQUENCE              => false,
        SequenceType.CONST_LENGTH_MUTABLE_SEQUENCE => true,
        SequenceType.READ_ONLY_SEQUENCE            => true,
    };

  public static bool IsReadOnly(this SequenceType sequenceType)
    => sequenceType switch {
        SequenceType.MUTABLE_ARRAY                 => false,
        SequenceType.MULTI_DIM_ARRAY               => false,
        SequenceType.IMMUTABLE_ARRAY               => true,
        SequenceType.MEMORY                        => false,
        SequenceType.READ_ONLY_MEMORY              => true,
        SequenceType.MUTABLE_LIST                  => false,
        SequenceType.READ_ONLY_LIST                => true,
        SequenceType.MUTABLE_SEQUENCE              => false,
        SequenceType.CONST_LENGTH_MUTABLE_SEQUENCE => false,
        SequenceType.READ_ONLY_SEQUENCE            => true,
    };

  public static bool IsArray(this SequenceType sequenceType)
    => sequenceType is SequenceType.MUTABLE_ARRAY
                       or SequenceType.MULTI_DIM_ARRAY
                       or SequenceType.IMMUTABLE_ARRAY;

  public static bool IsISequence(this SequenceType sequenceType)
    => sequenceType is SequenceType.MUTABLE_SEQUENCE
                       or SequenceType.CONST_LENGTH_MUTABLE_SEQUENCE
                       or SequenceType.READ_ONLY_SEQUENCE;
}

public interface ISequenceMemberType : IMemberType {
  SequenceType SequenceType { get; }
  bool IsLengthConst { get; }
  string LengthName { get; }
  string NonNullableQualifiedName { get; }
  string ElementQualifiedName { get; }
  string ElementNonNullableQualifiedName { get; }

  SequenceCountType LengthSourceType { get; }
  IntegerType ImmediateLengthType { get; }
  IMemberReference? LengthMember { get; }
  uint ConstLength { get; }
  bool IsByteLength { get; }
  int ArrayRank { get; }

  IMemberType ElementType { get; }
  PointersToElementsModel? PointersToElements { get; }
  UntilModel? Until { get; }
  ScopedToNextOffsetModel? ScopedToNextOffset { get; }
  NextOffsetModel? NextOffset { get; }
  SwitchOnElementsModel? SwitchOnElements { get; }
  IChain<IAccessChainNode>? LengthWidthChain { get; }
  bool HasInvalidLengthWidth { get; }
  AlignEndModel? ElementAlignStart { get; }
  AlignEndModel? ElementAlignEnd { get; }
  bool IsStructOfArrays { get; }
}

public sealed record IntegerMemberType(
    SchemaPrimitiveType PrimitiveType,
    bool IsReadOnly,
    bool IsNullable,
    bool UseAltFormat,
    NumberType AltFormat,
    string EnumQualifiedName,
    bool SizeOfStream,
    EquatableArray<IMemberReference> LengthOfStringMembers,
    EquatableArray<IMemberReference> LengthOfSequenceMembers,
    IChain<IAccessChainNode>? AccessChainToSizeOf,
    IPointerToAttribute? PointerToAttribute,
    BoundKeyedPointer? KeyedPointer = null,
    EquatableArray<IMemberReference> ByteLengthOfSequenceMembers = default,
    EquatableArray<HasValueTarget> HasValueTargets = default,
    uint SizeOfStreamBytesPerUnit = 1,
    int SizeOfStreamIncludedHeaderBytes = 0,
    uint SizeOfMemberBytesPerUnit = 1,
    int SizeOfMemberIncludedHeaderBytes = 0,
    EquatableArray<IMemberReference> ByteLengthOfStringMembers = default,
    bool SizeOfBasePositionScope = false,
    uint SizeOfBasePositionScopeBytesPerUnit = 1,
    int SizeOfBasePositionScopeIncludedHeaderBytes = 0,
    ushort? BomBigEndian = null,
    IChain<IAccessChainNode>? DynamicFormatWidthChain = null,
    bool HasInvalidDynamicFormatWidth = false,
    IChain<IAccessChainNode>? DynamicFormatNumberChain = null,
    bool HasInvalidDynamicFormatNumber = false,
    ChecksumModel? Checksum = null,
    byte EnumUnderlyingByteSize = 0,
    bool EnumIsSigned = false,
    EquatableArray<HasValueFlagEntry> HasValueFlags = default,
    bool HasInvalidHasValueFlags = false,
    NullIfModel? NullIf = null) : IIntegerMemberType;

public sealed record FloatMemberType(
    SchemaPrimitiveType PrimitiveType,
    bool IsReadOnly,
    bool IsNullable,
    bool UseAltFormat,
    NumberType AltFormat,
    string EnumQualifiedName,
    FixedPointModel? FixedPoint,
    IChain<IAccessChainNode>? DynamicFormatNumberChain = null,
    bool HasInvalidDynamicFormatNumber = false,
    byte EnumUnderlyingByteSize = 0,
    bool EnumIsSigned = false,
    NullIfModel? NullIf = null) : IFloatMemberType;

public sealed record ContainerMemberType(
    bool IsReadOnly,
    bool IsNullable,
    bool IsChild,
    bool IsStruct,
    bool IsIndexed,
    string NonNullableQualifiedName,
    int? StaticSizeInBytes,
    bool ImplementsInstanceRead = true,
    bool HasStaticReadNew = false,
    parser.BulkStructKind BulkStructKind = parser.BulkStructKind.NONE,
    int BulkComponentStride = 0,
    Endianness? BulkFixedEndianness = null,
    IntegerType? BitFieldBackingType = null,
    bool IsSpanFastPathReadEligible = false,
    bool IsSpanFastPathWriteEligible = false,
    bool HasUniformSoaStride = false,
    bool HasSoaHelpers = true,
    IBinarySchemaContainer? ExternalSoaContainer = null,
    DiConstructorModel? DiConstructor = null,
    bool HasAccessibleParameterlessCtor = true) : IContainerMemberType;

public interface IConverterMemberType : IMemberType {
  string ValueQualifiedName { get; }
  string ConverterQualifiedName { get; }
  bool IsConverterValid { get; }
  StatelessInstantiationKind InstantiationKind { get; }
  string? SingletonFieldName { get; }
  DiConstructorModel? DiConstructor { get; }
}

public sealed record ConverterMemberType(
    bool IsReadOnly,
    bool IsNullable,
    string ValueQualifiedName,
    string ConverterQualifiedName,
    bool IsConverterValid,
    StatelessInstantiationKind InstantiationKind = StatelessInstantiationKind.NEW_INSTANCE,
    string? SingletonFieldName = null,
    DiConstructorModel? DiConstructor = null) : IConverterMemberType;

public sealed record UnionMemberType(
    bool IsReadOnly,
    bool IsNullable,
    IChain<IAccessChainNode> AccessChainToTag,
    SwitchTagKind TagKind,
    IntegerType TagIntegerType,
    bool IsTagReadOnly,
    bool IsTagNullable,
    EquatableArray<UnionCaseModel> Cases,
    UnionCaseModel? DefaultCase = null,
    string TagDisplayName = "",
    EquatableArray<string> MissingCases = default,
    bool IsTagIgnored = false,
    bool HasOverlappingTagRanges = false,
    bool HasInvalidTagType = false) : IUnionMemberType;

public sealed record KnownStructMemberType(
    bool IsReadOnly,
    bool IsNullable,
    KnownStruct KnownStruct,
    string NonNullableQualifiedName,
    bool IsColumnMajor = false,
    NumberType NumberFormat = NumberType.Undefined,
    IChain<IAccessChainNode>? DynamicFormatNumberChain = null,
    bool HasInvalidDynamicFormatNumber = false) : IKnownStructMemberType;

public sealed record GenericMemberType(
    bool IsReadOnly,
    bool IsNullable,
    IMemberType? ConstraintType,
    string NonNullableQualifiedName) : IGenericMemberType;

public sealed record StringType(
    bool IsReadOnly,
    bool IsNullable,
    TextEncoding EncodingType,
    bool IsNullTerminated,
    StringCountType LengthSourceType,
    IntegerType ImmediateLengthType,
    IMemberReference? LengthMember,
    uint ConstLength,
    char Terminator,
    bool IsByteLength = false,
    char PadChar = '\0',
    bool TrimPadding = true) : IStringType;

public sealed record SequenceMemberType(
    bool IsReadOnly,
    bool IsNullable,
    SequenceType SequenceType,
    bool IsLengthConst,
    string LengthName,
    string NonNullableQualifiedName,
    string ElementQualifiedName,
    string ElementNonNullableQualifiedName,
    SequenceCountType LengthSourceType,
    IntegerType ImmediateLengthType,
    IMemberReference? LengthMember,
    uint ConstLength,
    IMemberType ElementType,
    PointersToElementsModel? PointersToElements,
    UntilModel? Until,
    bool IsByteLength = false,
    int ArrayRank = 1,
    ScopedToNextOffsetModel? ScopedToNextOffset = null,
    SwitchOnElementsModel? SwitchOnElements = null,
    IChain<IAccessChainNode>? LengthWidthChain = null,
    bool HasInvalidLengthWidth = false,
    AlignEndModel? ElementAlignStart = null,
    AlignEndModel? ElementAlignEnd = null,
    bool IsStructOfArrays = false,
    NextOffsetModel? NextOffset = null) : ISequenceMemberType;

public enum FirstMemberOnlyStatus {
  OK,
  INCLUDE_TERMINATOR_CONFLICT,
  INVALID_CONTEXT,
  REQUIRES_BINARY_SCHEMA_ELEMENT,
  CONTAINER_UNSUPPORTED,
  MEMBER_UNSUPPORTED,
  DYNAMIC_ENDIANNESS,
}

public sealed record UntilModel(
    bool IsPredicate,
    string? PredicateName,
    bool IsPredicateStatic,
    bool IsPredicateByIn,
    string? SentinelLiteral,
    bool IncludeTerminator,
    string? TerminatorName,
    bool IsTerminatorStatic,
    bool IsTerminatorMethod,
    bool FirstMemberOnly = false,
    IMemberType? FirstMemberType = null,
    Endianness? FirstMemberEndianness = null,
    FirstMemberOnlyStatus FirstMemberStatus = FirstMemberOnlyStatus.OK);

public interface ITupleMemberType : IMemberType {
  string NonNullableQualifiedName { get; }
  EquatableArray<TupleElementModel> Elements { get; }
  bool HasUnsupportedElement { get; }
  bool HasUniformSoaStride { get; }
}

public sealed record TupleElementModel(
    string Name,
    string NonNullableQualifiedName,
    IMemberType? MemberType);

public sealed record TupleMemberType(
    bool IsReadOnly,
    bool IsNullable,
    string NonNullableQualifiedName,
    EquatableArray<TupleElementModel> Elements,
    bool HasUnsupportedElement = false,
    bool HasUniformSoaStride = true) : ITupleMemberType;
