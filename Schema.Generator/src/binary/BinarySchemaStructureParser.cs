using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.binary.parser.asserts;
using schema.binary.validators;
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
  EquatableArray<ISchemaMember> Members { get; }
  bool LocalPositions { get; }
  Endianness? Endianness { get; }
  AlignEndModel? AlignEnd { get; }
  EquatableArray<string> EmitSections { get; }
  EquatableArray<ProvideModel> ContainerProvides { get; }
  EquatableArray<InjectMemberModel> InjectedMembers { get; }

  bool HasAnyProvides { get; }

  IBinarySchemaContainer WithTrackedMembers(
      IReadOnlyCollection<string> trackedMemberNames);

  IBinarySchemaContainer WithExtraDiagnostics(
      IEnumerable<DiagnosticModel> diagnostics);
}

public readonly record struct SectionModel(
    string Name,
    uint Align);

public readonly record struct AlignEndModel(
    AlignSourceType Method,
    uint ConstAlign);

public readonly record struct ProvideModel(string? ExportedTypeQualifiedName);

public readonly record struct InjectMemberModel(
    string Name,
    string QualifiedTypeName,
    bool IsNullable,
    bool IsReadOnly);

public readonly record struct FixedPointModel(
    int SignBits,
    int IntegerBits,
    int FractionBits,
    SchemaIntegerType IntegerType);

public interface ISchemaMember {
  string Name { get; }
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
  uint? PadStart { get; }
  IIfAttribute? If { get; }
  IOffset? Offset { get; }
  IScopedSizeAttribute? ScopedSize { get; }
  string? SectionName { get; }
  bool IsPosition { get; }
  bool CaptureReadPosition { get; }
  bool IsShared { get; }
  Endianness? Endianness { get; }
  bool TrackStartAndEnd { get; }
  EquatableArray<ProvideModel> Provides { get; }
  bool ProvideRequiresNullCheck { get; }
}

public interface IMemberType {
  bool IsReadOnly { get; }
  bool IsNullable { get; }
}

public interface IPrimitiveMemberType : IMemberType {
  SchemaPrimitiveType PrimitiveType { get; }
  bool UseAltFormat { get; }
  SchemaNumberType AltFormat { get; }
  string EnumQualifiedName { get; }
}

public interface IIntegerMemberType : IPrimitiveMemberType {
  bool SizeOfStream { get; }
  EquatableArray<IMemberReference> LengthOfStringMembers { get; }
  EquatableArray<IMemberReference> LengthOfSequenceMembers { get; }
  IChain<IAccessChainNode>? AccessChainToSizeOf { get; }
  IPointerToAttribute? PointerToAttribute { get; }
}

public interface IFloatMemberType : IPrimitiveMemberType {
  FixedPointModel? FixedPoint { get; }
}

public interface IContainerMemberType : IMemberType {
  bool IsChild { get; }
  bool IsStruct { get; }
  bool IsIndexed { get; }
  string NonNullableQualifiedName { get; }
  int? StaticSizeInBytes { get; }
  bool UsesInternalMemberPositions { get; }
}

public enum KnownStruct {
  VECTOR2,
  VECTOR3,
  VECTOR4,
  MATRIX4X4,
  MATRIX3X2,
  QUATERNION,
}

public sealed record UnionCaseModel(
    string TagLiteral,
    bool IsNullCase,
    string NonNullableTargetQualifiedName,
    bool IsTargetChild,
    bool IsTargetStruct,
    bool IsTargetValid);

public interface IUnionMemberType : IMemberType {
  IChain<IAccessChainNode> AccessChainToTag { get; }
  bool IsTagReadOnly { get; }
  bool IsTagNullable { get; }
  EquatableArray<UnionCaseModel> Cases { get; }
}

public interface IKnownStructMemberType : IMemberType {
  KnownStruct KnownStruct { get; }
  string NonNullableQualifiedName { get; }
}

public interface IGenericMemberType : IMemberType {
  IMemberType? ConstraintType { get; }
  string NonNullableQualifiedName { get; }
}

public interface IOffset {
  string? OffsetMemberName { get; }
  long? ConstOffset { get; }
  long? NullValue { get; }
  IChain<IAccessChainNode>? BaseChain { get; }
  bool SelfRelative { get; }
}

public interface IStringType : IMemberType {
  // TODO: Support char format?
  /// <summary>
  ///   Whether the string has a set length. This is required for non-null
  ///   terminated strings.
  ///
  ///   If this is set on a null-terminated string, this will function as
  ///   the max length (minus one, since the null-terminator is included).
  /// </summary>
  StringLengthType LengthSourceType { get; }

  StringEncodingType EncodingType { get; }
  bool IsNullTerminated { get; }
  SchemaIntegerType ImmediateLengthType { get; }
  IMemberReference? LengthMember { get; }
  int ConstLength { get; }
}

public enum SequenceType {
  MUTABLE_ARRAY,
  IMMUTABLE_ARRAY,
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
        SequenceType.IMMUTABLE_ARRAY               => true,
        SequenceType.MUTABLE_LIST                  => false,
        SequenceType.READ_ONLY_LIST                => true,
        SequenceType.MUTABLE_SEQUENCE              => false,
        SequenceType.CONST_LENGTH_MUTABLE_SEQUENCE => true,
        SequenceType.READ_ONLY_SEQUENCE            => true,
    };

  public static bool IsReadOnly(this SequenceType sequenceType)
    => sequenceType switch {
        SequenceType.MUTABLE_ARRAY                 => false,
        SequenceType.IMMUTABLE_ARRAY               => true,
        SequenceType.MUTABLE_LIST                  => false,
        SequenceType.READ_ONLY_LIST                => true,
        SequenceType.MUTABLE_SEQUENCE              => false,
        SequenceType.CONST_LENGTH_MUTABLE_SEQUENCE => false,
        SequenceType.READ_ONLY_SEQUENCE            => true,
    };

  public static bool IsArray(this SequenceType sequenceType)
    => sequenceType is SequenceType.MUTABLE_ARRAY
                       or SequenceType.IMMUTABLE_ARRAY;

  public static bool IsISequence(this SequenceType sequenceType)
    => sequenceType is SequenceType.MUTABLE_SEQUENCE
                       or SequenceType.CONST_LENGTH_MUTABLE_SEQUENCE
                       or SequenceType.READ_ONLY_SEQUENCE;
}

public sealed record PointersToElementsModel(
    SchemaIntegerType PointerType,
    long? NullValue,
    bool IsReadOnly,
    IChain<IAccessChainNode>? BaseChain,
    string? BaseSection,
    bool SelfRelative);

public interface ISequenceMemberType : IMemberType {
  SequenceType SequenceType { get; }
  bool IsLengthConst { get; }
  string LengthName { get; }
  string NonNullableQualifiedName { get; }
  string ElementQualifiedName { get; }
  string ElementNonNullableQualifiedName { get; }

  SequenceLengthType LengthSourceType { get; }
  SchemaIntegerType ImmediateLengthType { get; }
  IMemberReference? LengthMember { get; }
  uint ConstLength { get; }

  IMemberType ElementType { get; }
  PointersToElementsModel? PointersToElements { get; }
}

public sealed record SchemaMethodMember(
    string Name,
    bool IsReadLogic = true,
    bool IsWriteLogic = false) : ISchemaMethodMember;

public sealed record SchemaProvideMember(
    string Name,
    EquatableArray<ProvideModel> Provides,
    bool ProvideRequiresNullCheck) : ISchemaProvideMember;

public sealed record SchemaValueMember(
    string Name,
    IMemberType MemberType,
    bool IsSkipped,
    BoundAlignStart? AlignStart,
    uint? PadStart,
    IIfAttribute? If,
    IOffset? Offset,
    IScopedSizeAttribute? ScopedSize,
    string? SectionName,
    bool IsPosition,
    bool CaptureReadPosition,
    bool IsShared,
    Endianness? Endianness,
    bool TrackStartAndEnd,
    EquatableArray<ProvideModel> Provides,
    bool ProvideRequiresNullCheck) : ISchemaValueMember;

public sealed record OffsetModel(
    string? OffsetMemberName,
    long? ConstOffset,
    long? NullValue,
    IChain<IAccessChainNode>? BaseChain,
    bool SelfRelative) : IOffset;

public sealed record IntegerMemberType(
    SchemaPrimitiveType PrimitiveType,
    bool IsReadOnly,
    bool IsNullable,
    bool UseAltFormat,
    SchemaNumberType AltFormat,
    string EnumQualifiedName,
    bool SizeOfStream,
    EquatableArray<IMemberReference> LengthOfStringMembers,
    EquatableArray<IMemberReference> LengthOfSequenceMembers,
    IChain<IAccessChainNode>? AccessChainToSizeOf,
    IPointerToAttribute? PointerToAttribute) : IIntegerMemberType;

public sealed record FloatMemberType(
    SchemaPrimitiveType PrimitiveType,
    bool IsReadOnly,
    bool IsNullable,
    bool UseAltFormat,
    SchemaNumberType AltFormat,
    string EnumQualifiedName,
    FixedPointModel? FixedPoint) : IFloatMemberType;

public sealed record ContainerMemberType(
    bool IsReadOnly,
    bool IsNullable,
    bool IsChild,
    bool IsStruct,
    bool IsIndexed,
    string NonNullableQualifiedName,
    int? StaticSizeInBytes,
    bool UsesInternalMemberPositions) : IContainerMemberType;

public sealed record UnionMemberType(
    bool IsReadOnly,
    bool IsNullable,
    IChain<IAccessChainNode> AccessChainToTag,
    bool IsTagReadOnly,
    bool IsTagNullable,
    EquatableArray<UnionCaseModel> Cases) : IUnionMemberType;

public sealed record KnownStructMemberType(
    bool IsReadOnly,
    bool IsNullable,
    KnownStruct KnownStruct,
    string NonNullableQualifiedName) : IKnownStructMemberType;

public sealed record GenericMemberType(
    bool IsReadOnly,
    bool IsNullable,
    IMemberType? ConstraintType,
    string NonNullableQualifiedName) : IGenericMemberType;

public sealed record StringType(
    bool IsReadOnly,
    bool IsNullable,
    StringEncodingType EncodingType,
    bool IsNullTerminated,
    StringLengthType LengthSourceType,
    SchemaIntegerType ImmediateLengthType,
    IMemberReference? LengthMember,
    int ConstLength) : IStringType;

public sealed record SequenceMemberType(
    bool IsReadOnly,
    bool IsNullable,
    SequenceType SequenceType,
    bool IsLengthConst,
    string LengthName,
    string NonNullableQualifiedName,
    string ElementQualifiedName,
    string ElementNonNullableQualifiedName,
    SequenceLengthType LengthSourceType,
    SchemaIntegerType ImmediateLengthType,
    IMemberReference? LengthMember,
    uint ConstLength,
    IMemberType ElementType,
    PointersToElementsModel? PointersToElements) : ISequenceMemberType;

public sealed record BinarySchemaContainer(
    EquatableArray<DiagnosticModel> DiagnosticModels,
    TypeDeclarationModel Type,
    bool NeedsRead,
    bool NeedsWrite,
    EquatableArray<ISchemaMember> Members,
    bool LocalPositions,
    Endianness? Endianness,
    AlignEndModel? AlignEnd,
    EquatableArray<string> EmitSections,
    EquatableArray<ProvideModel> ContainerProvides,
    EquatableArray<InjectMemberModel> InjectedMembers) : IBinarySchemaContainer {
  public bool HasAnyProvides
    => this.ContainerProvides.Count > 0 ||
       this.Members.Any(
           m => m is ISchemaValueMember { Provides.Count: > 0 } or
                ISchemaProvideMember { Provides.Count: > 0 });
  public IReadOnlyList<Diagnostic> Diagnostics
    => this.DiagnosticModels.Select(d => d.ToDiagnostic()).ToArray();

  public IBinarySchemaContainer WithTrackedMembers(
      IReadOnlyCollection<string> trackedMemberNames) {
    if (trackedMemberNames.Count == 0) {
      return this;
    }

    var changed = false;
    var updatedMembers = new List<ISchemaMember>(this.Members.Count);
    foreach (var member in this.Members) {
      if (member is SchemaValueMember valueMember &&
          !valueMember.TrackStartAndEnd &&
          trackedMemberNames.Contains(valueMember.Name)) {
        updatedMembers.Add(valueMember with { TrackStartAndEnd = true });
        changed = true;
      } else {
        updatedMembers.Add(member);
      }
    }

    return changed
        ? this with { Members = updatedMembers.ToEquatableArray() }
        : this;
  }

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
}

public class BinarySchemaContainerParser : IBinarySchemaContainerParser {
  public static BinarySchemaContainerParser Instance { get; } = new();

  public IBinarySchemaContainer StubContainer(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol) {
    var containerSymbol = containerBetterSymbol.TypedSymbol;
    GetReadWriteNeeds_(containerSymbol, out var needsRead, out var needsWrite);
    return new BinarySchemaContainer(
        DiagnosticModels: containerBetterSymbol.DiagnosticModels
                                               .ToEquatableArray(),
        Type: TypeDeclarationModel.FromSymbol(containerSymbol),
        NeedsRead: needsRead,
        NeedsWrite: needsWrite,
        Members: EquatableArray<ISchemaMember>.Empty,
        LocalPositions: false,
        Endianness: null,
        AlignEnd: null,
        EmitSections: EquatableArray<string>.Empty,
        ContainerProvides: EquatableArray<ProvideModel>.Empty,
        InjectedMembers: EquatableArray<InjectMemberModel>.Empty);
  }

  public IBinarySchemaContainer ParseContainer(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol) {
    var containerSymbol = containerBetterSymbol.TypedSymbol;
    GetReadWriteNeeds_(containerSymbol, out var needsRead, out var needsWrite);

    if (containerSymbol.IsChild(out var parentSymbol)) {
      if (!parentSymbol.IsInterface() &&
          !parentSymbol.IsAbstractClass() &&
          !parentSymbol.IsAtLeastAsBinaryConvertibleAs(containerSymbol)) {
        containerBetterSymbol.ReportDiagnostic(
            Rules.ParentBinaryConvertabilityMustSatisfyChild);
      }
    }

    var localPositions =
        containerSymbol.HasAttribute<LocalPositionsAttribute>();
    var containerEndianness =
        new EndiannessParser().GetEndianness(containerBetterSymbol);
    var alignEndAttribute = containerBetterSymbol.GetAttribute<AlignEndAttribute>();
    AlignEndModel? alignEnd = alignEndAttribute != null
        ? new AlignEndModel(alignEndAttribute.Method, alignEndAttribute.ConstAlign)
        : null;
    var emitSections = containerBetterSymbol
                       .GetAttributes<WEmitSectionAtEndAttribute>()
                       .Select(a => a.Name)
                       .ToEquatableArray();

    var containerProvides = ParseProvideModels_(containerSymbol);
    var typeInfoParser = new TypeInfoParser();
    var parsedMembers =
        typeInfoParser.ParseMembers(containerSymbol).ToArray();

    var membersWithSymbols =
        new List<(ISchemaMember Member, IBetterSymbol BetterSymbol, ITypeInfo? TypeInfo)>();
    var injectedMembers = new List<InjectMemberModel>();
    foreach (var parsedMember in parsedMembers) {
      var (parseStatus, memberSymbol, _, memberTypeInfo) = parsedMember;
      if (parseStatus ==
          TypeInfoParser.ParseStatus
                        .NOT_A_FIELD_OR_PROPERTY_OR_METHOD) {
        continue;
      }

      if (memberSymbol is IPropertySymbol { IsIndexer: true }) {
        continue;
      }

      var memberBetterSymbol = containerBetterSymbol.GetMember(memberSymbol);

      {
        var methodSymbol = memberSymbol as IMethodSymbol;
        var isMethod = methodSymbol != null;
        var hasRunAtReadTimeAttribute =
            memberBetterSymbol.HasAttribute<ReadLogicAttribute>();
        var hasRunAtWriteTimeAttribute =
            memberBetterSymbol.HasAttribute<WriteLogicAttribute>();
        if (isMethod &&
            (hasRunAtReadTimeAttribute || hasRunAtWriteTimeAttribute)) {
          membersWithSymbols.Add((
              new SchemaMethodMember(
                  methodSymbol!.Name,
                  IsReadLogic: hasRunAtReadTimeAttribute &&
                               methodSymbol.Parameters.Length == 1 &&
                               methodSymbol.Parameters[0].Type.IsType<IBinaryReader>(),
                  IsWriteLogic: hasRunAtWriteTimeAttribute &&
                                methodSymbol.Parameters.Length == 1 &&
                                methodSymbol.Parameters[0].Type.IsType<IBinaryWriter>()),
              memberBetterSymbol,
              null));
        }

        if (isMethod) {
          continue;
        }
      }

      var hasInject = memberBetterSymbol.HasAttribute<InjectAttribute>();
      if (hasInject) {
        injectedMembers.Add(
            ParseInjectMember_(containerSymbol, memberSymbol, parsedMember.Item3));
        continue;
      }

      var memberProvides = ParseProvideModels_(memberSymbol);
      var provideRequiresNullCheck =
          CanTypeSymbolBeNull_(parsedMember.Item3);

      var isSkipped =
          memberBetterSymbol.HasAttribute<IgnoreAttribute>() ||
          (memberSymbol.Name == nameof(IChildOf<IBinaryConvertible>.Parent) &&
           parentSymbol != null) ||
          (containerSymbol.IsIndexed() &&
           memberSymbol.Name == nameof(IIndexed.Index));

      var field =
          !isSkipped
              ? this.ParseNonSkippedField_(
                  containerBetterSymbol,
                  containerSymbol,
                  memberBetterSymbol,
                  parsedMember,
                  memberProvides,
                  provideRequiresNullCheck)
              : this.ParseSkippedField_(
                  containerSymbol,
                  memberBetterSymbol,
                  parsedMember,
                  memberProvides,
                  provideRequiresNullCheck);

      if (field != null) {
        membersWithSymbols.Add((field, memberBetterSymbol, memberTypeInfo));
      }
    }

    var trackedMembersByContainerKey = new Dictionary<string, HashSet<string>>();
    var selfRelativeOffsetMemberNames = new HashSet<string>(System.StringComparer.Ordinal);
    {
      var sizeOfMemberDependencyFixer =
          new WSizeOfMemberDependencyFixer();
      foreach (var (member, _, _) in membersWithSymbols) {
        if (member is ISchemaValueMember valueMember) {
          if (valueMember.Offset is {
                  SelfRelative: true,
                  OffsetMemberName: { } selfOffsetName
              } &&
              !selfOffsetName.Contains('.')) {
            selfRelativeOffsetMemberNames.Add(selfOffsetName);
          }

          if (valueMember.MemberType is IIntegerMemberType integerMemberType) {
            if (integerMemberType.AccessChainToSizeOf != null) {
              sizeOfMemberDependencyFixer.CollectDependencies(
                  trackedMembersByContainerKey,
                  integerMemberType.AccessChainToSizeOf);
            }

            if (integerMemberType.PointerToAttribute != null) {
              sizeOfMemberDependencyFixer.CollectDependencies(
                  trackedMembersByContainerKey,
                  integerMemberType.PointerToAttribute.AccessChainToOtherMember);
              if (integerMemberType.PointerToAttribute.AccessChainToBaseMember != null) {
                sizeOfMemberDependencyFixer.CollectDependencies(
                    trackedMembersByContainerKey,
                    integerMemberType.PointerToAttribute.AccessChainToBaseMember);
              }
            }
          } else if (valueMember.MemberType is ISequenceMemberType {
                         PointersToElements: { BaseChain: { } ptrsBaseChain }
                     }) {
            sizeOfMemberDependencyFixer.CollectDependencies(
                trackedMembersByContainerKey,
                ptrsBaseChain);
          }
        }
      }
    }

    if (selfRelativeOffsetMemberNames.Count > 0) {
      for (var i = 0; i < membersWithSymbols.Count; ++i) {
        var entry = membersWithSymbols[i];
        if (entry.Member is SchemaValueMember valueMember &&
            selfRelativeOffsetMemberNames.Contains(valueMember.Name)) {
          membersWithSymbols[i] = (
              valueMember with { CaptureReadPosition = true },
              entry.BetterSymbol,
              entry.TypeInfo);
        }
      }
    }

    foreach (var validator in ValidatorManager.AllContainerValidators) {
      validator.Validate(containerBetterSymbol);
    }

    foreach (var (member, memberSymbol, memberTypeInfo) in membersWithSymbols) {
      if (memberSymbol.HasAttribute<IgnoreAttribute>()) {
        continue;
      }

      switch (member) {
        case ISchemaValueMember valueMember: {
          foreach (var validator in ValidatorManager.AllValueMemberValidators) {
            validator.Validate(memberSymbol, memberTypeInfo, valueMember);
          }
          break;
        }
        case ISchemaMethodMember methodMember: {
          foreach (var validator in ValidatorManager.AllMethodMemberValidators) {
            validator.Validate(memberSymbol, methodMember);
          }
          break;
        }
      }
    }

    var typeModel = TypeDeclarationModel.FromSymbol(containerSymbol);
    var members = membersWithSymbols.Select(pair => pair.Member).ToEquatableArray();

    var schemaContainer = new BinarySchemaContainer(
        DiagnosticModels: containerBetterSymbol.DiagnosticModels
                                               .ToEquatableArray(),
        Type: typeModel,
        NeedsRead: needsRead,
        NeedsWrite: needsWrite,
        Members: members,
        LocalPositions: localPositions,
        Endianness: containerEndianness,
        AlignEnd: alignEnd,
        EmitSections: emitSections,
        ContainerProvides: containerProvides,
        InjectedMembers: injectedMembers.ToEquatableArray());

    if (trackedMembersByContainerKey.TryGetValue(
            typeModel.FullTypeKey,
            out var localTrackedMembers)) {
      return schemaContainer.WithTrackedMembers(localTrackedMembers);
    }

    return schemaContainer;
  }

  private static void GetReadWriteNeeds_(
      INamedTypeSymbol containerSymbol,
      out bool needsRead,
      out bool needsWrite) {
    needsRead = containerSymbol.Implements<IBinaryDeserializable>() &&
                containerSymbol.MemberNames.All(member => member != "Read");
    needsWrite = containerSymbol.Implements<IBinarySerializable>() &&
                 containerSymbol.MemberNames.All(member => member != "Write");
  }

  private static EquatableArray<ProvideModel> ParseProvideModels_(ISymbol symbol) {
    var list = new List<ProvideModel>();
    foreach (var exportedType in ProvideValidator.GetProvideExportedTypes_(symbol)) {
      list.Add(new ProvideModel(
          exportedType?.WithNullableAnnotation(NullableAnnotation.None)
                      .ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat)));
    }
    return list.ToEquatableArray();
  }

  private static bool CanTypeSymbolBeNull_(ITypeSymbol typeSymbol)
    => typeSymbol.IsReferenceType ||
       typeSymbol.NullableAnnotation == NullableAnnotation.Annotated ||
       typeSymbol is INamedTypeSymbol {
           OriginalDefinition.SpecialType: SpecialType.System_Nullable_T
       };

  private static InjectMemberModel ParseInjectMember_(
      INamedTypeSymbol containerSymbol,
      ISymbol memberSymbol,
      ITypeSymbol memberTypeSymbol) {
    var isReadOnly = memberSymbol switch {
        IFieldSymbol field => field.IsReadOnly,
        IPropertySymbol prop => prop.SetMethod is null or { IsInitOnly: true },
        _ => true,
    };

    var isNullable = false;
    var unwrapped = memberTypeSymbol.WithNullableAnnotation(NullableAnnotation.None);
    if (memberTypeSymbol is INamedTypeSymbol {
            OriginalDefinition.SpecialType: SpecialType.System_Nullable_T,
            TypeArguments.Length: 1
        } nullableValue) {
      unwrapped = nullableValue.TypeArguments[0];
      isNullable = true;
    } else if (memberTypeSymbol.NullableAnnotation == NullableAnnotation.Annotated) {
      isNullable = true;
    }

    var qualifiedTypeName =
        unwrapped is INamedTypeSymbol namedTarget
            ? containerSymbol.GetQualifiedNameFromCurrentSymbol(namedTarget)
            : unwrapped.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    return new InjectMemberModel(
        Name: memberSymbol.Name,
        QualifiedTypeName: qualifiedTypeName,
        IsNullable: isNullable,
        IsReadOnly: isReadOnly);
  }

  private ISchemaValueMember? ParseNonSkippedField_(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      INamedTypeSymbol containerTypeSymbol,
      IBetterSymbol memberBetterSymbol,
      (TypeInfoParser.ParseStatus, ISymbol, ITypeSymbol, ITypeInfo?)
          parsedMember,
      EquatableArray<ProvideModel> memberProvides,
      bool provideRequiresNullCheck
  ) {
    var (parseStatus, memberSymbol, _, memberTypeInfo) = parsedMember;

    if (parseStatus == TypeInfoParser.ParseStatus.NOT_IMPLEMENTED) {
      memberBetterSymbol.ReportDiagnostic(Rules.NotSupported);
      return null;
    }

    var hasSwitchOn = memberBetterSymbol.HasAttribute<SwitchOnAttribute>();

    // Makes sure the member is serializable
    if (!hasSwitchOn &&
        memberTypeInfo is IContainerTypeInfo containerTypeInfo &&
        !MemberReferenceUtil.IsKnownStruct(containerTypeInfo.TypeSymbol,
                                           out _)) {
      if (!memberTypeInfo.TypeSymbol.IsAtLeastAsBinaryConvertibleAs(
              containerTypeSymbol)) {
        memberBetterSymbol.ReportDiagnostic(
            Rules.ContainerMemberBinaryConvertabilityNeedsToSatisfyParent);
        return null;
      }
    }

    var memberEndianness =
        new EndiannessParser().GetEndianness(memberBetterSymbol);

    // Gets the type of the current member
    IMemberType memberType;
    if (hasSwitchOn &&
        UnionParser.TryParseUnionMember(
            memberBetterSymbol,
            containerBetterSymbol,
            memberTypeInfo!,
            memberTypeInfo!.IsReadOnly,
            memberTypeInfo.IsNullable,
            out var unionMemberType) &&
        unionMemberType != null) {
      memberType = unionMemberType;
    } else {
      memberType =
          MemberReferenceUtil.WrapTypeInfoWithMemberType(
              memberTypeInfo!,
              containerTypeSymbol,
              containerBetterSymbol.SymbolCache);
    }

    var attributeParsers = new IAttributeParser[] {
        new FixedPointParser(),
        new SequenceLengthParser(),
        new WLengthOfSequenceParser(),
        new WLengthOfStringParser(),
        new WPointerToParser(),
        new WSizeOfMemberParser(),
    };

    foreach (var attributeParser in attributeParsers) {
      memberType = attributeParser.ParseIntoMemberType(
          memberBetterSymbol,
          memberTypeInfo!,
          memberType);
    }

    // Get attributes
    var alignStart =
        memberBetterSymbol
            .GetBoundAttribute<AlignStartAttribute, BoundAlignStart>();
    var padStart = memberBetterSymbol.GetAttribute<PadStartAttribute>()?.Count;

    {
      var sizeOfStreamAttribute =
          memberBetterSymbol.GetAttribute<WSizeOfStreamAttribute>();
      if (sizeOfStreamAttribute != null &&
          memberTypeInfo is IIntegerTypeInfo &&
          memberType is IntegerMemberType integerMemberType) {
        memberType = integerMemberType with { SizeOfStream = true };
      }
    }

    var isPosition = false;
    {
      var positionAttribute =
          memberBetterSymbol
              .GetAttribute<RPositionAttribute>();
      if (positionAttribute != null) {
        isPosition = true;
        if (memberTypeInfo is not IIntegerTypeInfo {
                IntegerType: SchemaIntegerType.INT64
            }) {
          memberBetterSymbol.ReportDiagnostic(Rules.NotSupported);
        }
      }
    }

    var ifAttribute =
        memberBetterSymbol
            .GetBoundAttribute<IfAttribute, IIfAttribute>() ??
        memberBetterSymbol
            .GetBoundAttribute<RIfAttribute, IIfAttribute>();

    IOffset? offset = null;
    {
      var atPositionAttribute =
          (IAtPositionAttribute?) memberBetterSymbol
              .GetAttribute<RAtPositionAttribute>() ??
          memberBetterSymbol.GetAttribute<RAtPositionOrNullAttribute>();

      if (atPositionAttribute != null) {
        IChain<IAccessChainNode>? baseChain = null;
        if (!string.IsNullOrWhiteSpace(atPositionAttribute.Base)) {
          baseChain = AccessChainUtil.GetAccessChainForRelativeMember(
              memberBetterSymbol,
              containerBetterSymbol,
              atPositionAttribute.Base!,
              memberSymbol.Name,
              assertOrder: true,
              assertAllUseSchema: false);
        }

        if (atPositionAttribute.OffsetName is { } offsetName) {
          SymbolTypeUtil.GetMemberRelativeToAnother(
              memberBetterSymbol,
              containerBetterSymbol,
              offsetName,
              memberSymbol.Name,
              true,
              out _,
              out _,
              out _);

          offset = new OffsetModel(offsetName,
                                   null,
                                   atPositionAttribute.NullValue,
                                   baseChain,
                                   atPositionAttribute.SelfRelative);
        } else if (atPositionAttribute.ConstOffset is { } constOffset) {
          offset = new OffsetModel(null,
                                   constOffset,
                                   atPositionAttribute.NullValue,
                                   baseChain,
                                   atPositionAttribute.SelfRelative);
        }
      }
    }

    var scopedSizeAttribute =
        memberBetterSymbol
            .GetBoundAttribute<ScopedSizeAttribute,
                IScopedSizeAttribute>() ??
        memberBetterSymbol
            .GetBoundAttribute<RScopedSizeAttribute,
                IScopedSizeAttribute>();
    var sectionName =
        memberBetterSymbol.GetAttribute<WAddToSectionAttribute>()?.Name;

    new SupportedElementTypeAsserter()
        .AssertElementTypesAreSupported(memberBetterSymbol,
                                        containerTypeSymbol,
                                        memberTypeInfo!,
                                        memberType);

    {
      var (targetMemberType, targetTypeInfo) =
          memberType is SequenceMemberType sequenceMember &&
          memberTypeInfo is ISequenceTypeInfo seqTypeInfo
              ? (sequenceMember.ElementType, seqTypeInfo.ElementTypeInfo)
              : (memberType, memberTypeInfo!);

      var targetPrimitiveType = SchemaPrimitiveType.UNDEFINED;
      if (targetMemberType is IPrimitiveMemberType primitiveType) {
        targetPrimitiveType = primitiveType.PrimitiveType;
      }

      var formatNumberType = SchemaNumberType.UNDEFINED;
      var formatIntegerType = SchemaIntegerType.UNDEFINED;

      if (targetTypeInfo.TypeSymbol.IsEnum(out var underlyingType)) {
        formatIntegerType = underlyingType;
      }

      {
        var numberFormatAttribute =
            memberBetterSymbol.GetAttribute<NumberFormatAttribute>();
        if (numberFormatAttribute != null) {
          formatNumberType = numberFormatAttribute.NumberType;

          var canPrimitiveTypeBeReadAsNumber =
              targetPrimitiveType.CanBeReadAsNumber();
          if (!(targetMemberType is IPrimitiveMemberType &&
                canPrimitiveTypeBeReadAsNumber)) {
            memberBetterSymbol.ReportDiagnostic(
                Rules.UnexpectedAttribute);
          }
        }
      }

      {
        var integerFormatAttribute =
            memberBetterSymbol.GetAttribute<IntegerFormatAttribute>();
        if (integerFormatAttribute != null) {
          formatIntegerType = integerFormatAttribute.IntegerType;

          var canPrimitiveTypeBeReadAsInteger =
              targetPrimitiveType.CanBeReadAsInteger();
          if (!(targetMemberType is IntegerMemberType or FloatMemberType &&
                canPrimitiveTypeBeReadAsInteger)) {
            memberBetterSymbol.ReportDiagnostic(Rules.UnexpectedAttribute);
          }
        }
      }

      if (formatNumberType == SchemaNumberType.UNDEFINED &&
          formatIntegerType != SchemaIntegerType.UNDEFINED) {
        formatNumberType = formatIntegerType.AsNumberType();
      }

      if (formatNumberType != SchemaNumberType.UNDEFINED) {
        targetMemberType = targetMemberType switch {
            IntegerMemberType intMember => intMember with {
                UseAltFormat = true,
                AltFormat = formatNumberType,
            },
            FloatMemberType floatMember => floatMember with {
                UseAltFormat = true,
                AltFormat = formatNumberType,
            },
            _ => targetMemberType,
        };
      }

      // Checks if the member is a child of the current type
      if (targetMemberType is ContainerMemberType containerMemberType &&
          targetTypeInfo.TypeSymbol.IsChild(
              out var expectedParentTypeSymbol)) {
        if (containerTypeSymbol.Implements(expectedParentTypeSymbol)) {
          targetMemberType = containerMemberType with { IsChild = true };
        } else {
          memberBetterSymbol.ReportDiagnostic(
              Rules.ChildTypeCanOnlyBeContainedInParent);
        }
      }

      if (memberType is SequenceMemberType outerSequence) {
        memberType = outerSequence with { ElementType = targetMemberType };
      } else {
        memberType = targetMemberType;
      }
    }

    {
      var stringLengthAttribute =
          memberBetterSymbol
              .GetBoundAttribute<StringLengthAttribute,
                  IStringLengthAttribute>() ??
          memberBetterSymbol
              .GetBoundAttribute<RStringLengthAttribute,
                  IStringLengthAttribute>();
      var isNullTerminated = memberBetterSymbol
          .HasAttribute<NullTerminatedAttribute>();
      var hasStringLengthAttribute =
          stringLengthAttribute != null || isNullTerminated;

      var encodingTypeAttribute =
          memberBetterSymbol.GetAttribute<StringEncodingAttribute>();

      var pointersToElementsAttr =
          (IPointersToElementsAttribute?) memberBetterSymbol
              .GetAttribute<PointersToElementsAttribute>() ??
          (IPointersToElementsAttribute?) memberBetterSymbol
              .GetAttribute<PointersToElementsOrNullAttribute>() ??
          (IPointersToElementsAttribute?) memberBetterSymbol
              .GetAttribute<RPointersToElementsAttribute>() ??
          memberBetterSymbol.GetAttribute<RPointersToElementsOrNullAttribute>();
      if (pointersToElementsAttr != null &&
          memberType is SequenceMemberType sequenceForPtr) {
        var isReadOnlyPtrs =
            memberBetterSymbol
                .HasAttribute<RPointersToElementsAttribute>() ||
            memberBetterSymbol
                .HasAttribute<RPointersToElementsOrNullAttribute>();

        IChain<IAccessChainNode>? baseChain = null;
        if (!string.IsNullOrWhiteSpace(pointersToElementsAttr.Base)) {
          baseChain = AccessChainUtil.GetAccessChainForRelativeMember(
              memberBetterSymbol,
              containerBetterSymbol,
              pointersToElementsAttr.Base!,
              memberSymbol.Name,
              assertOrder: true,
              assertAllUseSchema: !isReadOnlyPtrs &&
                                  containerTypeSymbol.Implements<IBinarySerializable>());
        }

        var baseSection = string.IsNullOrWhiteSpace(pointersToElementsAttr.BaseSection)
            ? null
            : pointersToElementsAttr.BaseSection;

        memberType = sequenceForPtr with {
            PointersToElements = new PointersToElementsModel(
                pointersToElementsAttr.PointerType,
                pointersToElementsAttr.NullValue,
                IsReadOnly: isReadOnlyPtrs,
                BaseChain: baseChain,
                BaseSection: baseSection,
                SelfRelative: pointersToElementsAttr.SelfRelative)
        };
      }

      if (hasStringLengthAttribute || encodingTypeAttribute != null) {
        StringType? updatedStringType = memberType switch {
            StringType s => s,
            SequenceMemberType {
                PointersToElements: not null,
                ElementType: StringType es,
            } => es,
            _ => null,
        };
        if (updatedStringType != null) {
          var lengthSourceType =
              stringLengthAttribute?.Method ??
              StringLengthType.NULL_TERMINATED;
          updatedStringType = updatedStringType with {
              EncodingType = encodingTypeAttribute?.EncodingType ??
                             StringEncodingType.ASCII,
              IsNullTerminated = isNullTerminated,
              LengthSourceType = lengthSourceType,
              ConstLength =
              lengthSourceType == StringLengthType.CONST
                  ? stringLengthAttribute!.ConstLength
                  : updatedStringType.ConstLength,
              ImmediateLengthType =
              lengthSourceType == StringLengthType.IMMEDIATE_VALUE
                  ? stringLengthAttribute!.ImmediateLengthType
                  : updatedStringType.ImmediateLengthType,
              LengthMember =
              lengthSourceType == StringLengthType.OTHER_MEMBER
                  ? stringLengthAttribute!.OtherMember
                  : updatedStringType.LengthMember,
          };

          if (memberType is StringType) {
            memberType = updatedStringType;
          } else if (memberType is SequenceMemberType seqForStr) {
            memberType = seqForStr with { ElementType = updatedStringType };
          }
        }
      }
    }

    var isShared = memberBetterSymbol.HasAttribute<SharedAttribute>();

    return new SchemaValueMember(
        Name: memberSymbol.Name,
        MemberType: memberType,
        IsSkipped: false,
        AlignStart: alignStart,
        PadStart: padStart,
        If: ifAttribute,
        Offset: offset,
        ScopedSize: scopedSizeAttribute,
        SectionName: sectionName,
        IsPosition: isPosition,
        CaptureReadPosition: false,
        IsShared: isShared,
        Endianness: memberEndianness,
        TrackStartAndEnd: false,
        Provides: memberProvides,
        ProvideRequiresNullCheck: provideRequiresNullCheck);
  }

  private ISchemaMember? ParseSkippedField_(
      INamedTypeSymbol containerTypeSymbol,
      IBetterSymbol memberBetterSymbol,
      (TypeInfoParser.ParseStatus, ISymbol, ITypeSymbol, ITypeInfo?)
          parsedMember,
      EquatableArray<ProvideModel> memberProvides,
      bool provideRequiresNullCheck
  ) {
    var (parseStatus, memberSymbol, _, memberTypeInfo) = parsedMember;
    if (parseStatus == TypeInfoParser.ParseStatus.NOT_IMPLEMENTED) {
      return memberProvides.Count > 0
          ? new SchemaProvideMember(
                memberSymbol.Name,
                memberProvides,
                provideRequiresNullCheck)
          : null;
    }

    var memberType =
        MemberReferenceUtil.WrapTypeInfoWithMemberType(
            memberTypeInfo!,
            containerTypeSymbol,
            memberBetterSymbol.SymbolCache);

    return new SchemaValueMember(
        Name: memberSymbol.Name,
        MemberType: memberType,
        IsSkipped: true,
        AlignStart: null,
        PadStart: null,
        If: null,
        Offset: null,
        ScopedSize: null,
        SectionName: null,
        IsPosition: false,
        CaptureReadPosition: false,
        IsShared: false,
        Endianness: null,
        TrackStartAndEnd: false,
        Provides: memberProvides,
        ProvideRequiresNullCheck: provideRequiresNullCheck);
  }
}