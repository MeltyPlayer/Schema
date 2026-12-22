using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util;
using schema.util.symbols;

namespace schema.binary.validators;

public sealed class TupleValidator : IValueMemberValidator {
  public static readonly Rule TUPLE_UNSUPPORTED_ELEMENT_TYPE_RULE = new(
      "Tuple contains unsupported element type",
      "Member '{0}' uses a tuple containing an unsupported element type (must be a non-bool primitive, enum, KnownStruct, nested tuple, or [BinarySchema]/IBinary type).");

  public static readonly Rule TUPLE_ELEMENT_BOOL_NOT_SUPPORTED_RULE = new(
      "Tuple elements cannot be bool",
      "Member '{0}' uses a tuple containing a 'bool' element. Tuple elements cannot carry [IntegerFormat], so use an integer type or a [BinarySchema] type instead.");

  public static readonly Rule TUPLE_ELEMENT_REQUIRES_ATTRIBUTES_RULE = new(
      "Tuple elements cannot be strings, sequences, or generics",
      "Member '{0}' uses a tuple containing a string, sequence, or generic type parameter, which requires per-member attributes that cannot be placed on tuple elements.");

  public static readonly Rule TUPLE_ELEMENT_CANNOT_BE_NULLABLE_RULE = new(
      "Tuple elements cannot be nullable",
      "Member '{0}' uses a tuple containing a nullable element, which is not supported because conditionals or sentinels cannot be attached to tuple elements.");

  public static readonly Rule TUPLE_ELEMENT_CONTAINER_REQUIRES_UNSUPPORTED_WIRING_RULE = new(
      "Tuple element container uses unsupported wiring",
      "Member '{0}' uses a tuple containing a container type that uses IChildOf, IIndexed, [ProvideToContext], or [InjectFromContext], which is not supported inside tuples.");

  public static readonly Rule READ_ONLY_TUPLE_CONTAINING_CLASS_NOT_SUPPORTED_RULE = new(
      "Read-only tuple cannot contain reference-type container",
      "Member '{0}' is a read-only tuple (or read-only sequence of tuples) containing a reference-type container, which cannot be mutated in place or asserted by value.");

  public static readonly Rule TUPLE_FIELD_CANNOT_BE_REFERENCED_BY_ATTRIBUTE_RULE = new(
      "Schema attribute path cannot traverse into tuple elements",
      "Member '{0}' references a field inside a tuple via a dotted member path, which is not supported because tuple elements are not individually tracked Schema members.");

  public void Validate(
      IBetterSymbol memberSymbol,
      ITypeInfo? typeInfo,
      ISchemaValueMember valueMember,
      BoundMemberAttributes boundAttributes) {
    ValidateAttributePathsDoNotTraverseTuple_(memberSymbol);

    var unwrappedInfo = typeInfo is ISequenceTypeInfo seqInfo
        ? (seqInfo.SequenceType.IsISequence() ? null : seqInfo.ElementTypeInfo)
        : typeInfo;
    if (unwrappedInfo is not ITupleTypeInfo tupleTypeInfo) {
      return;
    }

    ValidateTupleElements_(memberSymbol, tupleTypeInfo);

    var unwrappedMemberType = valueMember.MemberType is ISequenceMemberType seqType
        ? seqType.ElementType
        : valueMember.MemberType;
    if (unwrappedMemberType is ITupleMemberType { IsReadOnly: true } roTuple &&
        ContainsReferenceContainer_(roTuple)) {
      var isReadOnlyAssertionTarget = valueMember.MemberType is not ISequenceMemberType seq ||
                                       (seq.LengthSourceType == SequenceCountType.ReadOnly &&
                                        seq.SequenceType is SequenceType.IMMUTABLE_ARRAY
                                                         or SequenceType.READ_ONLY_MEMORY);
      if (isReadOnlyAssertionTarget) {
        memberSymbol.Report(READ_ONLY_TUPLE_CONTAINING_CLASS_NOT_SUPPORTED_RULE);
      }
    }
  }

  private static void ValidateTupleElements_(
      IBetterSymbol memberSymbol,
      ITupleTypeInfo tupleTypeInfo) {
    foreach (var elem in tupleTypeInfo.Elements) {
      if (elem.TypeInfo == null) {
        memberSymbol.Report(TUPLE_UNSUPPORTED_ELEMENT_TYPE_RULE);
        continue;
      }

      if (elem.TypeInfo.IsNullable) {
        memberSymbol.Report(TUPLE_ELEMENT_CANNOT_BE_NULLABLE_RULE);
        continue;
      }

      switch (elem.TypeInfo.Kind) {
        case SchemaTypeKind.BOOL:
          memberSymbol.Report(TUPLE_ELEMENT_BOOL_NOT_SUPPORTED_RULE);
          break;
        case SchemaTypeKind.STRING:
        case SchemaTypeKind.SEQUENCE:
        case SchemaTypeKind.GENERIC:
          memberSymbol.Report(TUPLE_ELEMENT_REQUIRES_ATTRIBUTES_RULE);
          break;
        case SchemaTypeKind.TUPLE:
          if (elem.TypeInfo is ITupleTypeInfo nested) {
            ValidateTupleElements_(memberSymbol, nested);
          }
          break;
        case SchemaTypeKind.CONTAINER:
          var sym = elem.TypeInfo.TypeSymbol.AsNonNullable();
          if (MemberReferenceUtil.IsKnownStruct(sym, out _)) {
            break;
          }

          if (!sym.IsBinarySerializable() && !sym.IsBinaryDeserializable()) {
            memberSymbol.Report(TUPLE_UNSUPPORTED_ELEMENT_TYPE_RULE);
            break;
          }

          if (sym.IsChild(out _) ||
              sym.IsIndexed() ||
              ProvideValidator.GetProvideExportedTypes_(sym).Any() ||
              HasInjectFromContextMember_(sym)) {
            memberSymbol.Report(TUPLE_ELEMENT_CONTAINER_REQUIRES_UNSUPPORTED_WIRING_RULE);
          }
          break;
      }
    }
  }

  private static bool HasInjectFromContextMember_(ITypeSymbol symbol)
    => symbol is INamedTypeSymbol named &&
       (named.GetInstanceMembers().Any(m => m.HasAttribute<InjectFromContextAttribute>()) ||
        attributes.DiConstructorParser.HasAnyInjectParameter(named));

  private static bool ContainsReferenceContainer_(ITupleMemberType tupleType) {
    foreach (var elem in tupleType.Elements) {
      if (elem.MemberType is IContainerMemberType { IsStruct: false }) {
        return true;
      }
      if (elem.MemberType is ITupleMemberType nested &&
          ContainsReferenceContainer_(nested)) {
        return true;
      }
    }
    return false;
  }

  private static void ValidateAttributePathsDoNotTraverseTuple_(IBetterSymbol memberSymbol) {
    var containingType = memberSymbol.GetContainingType();
    if (containingType == null) {
      return;
    }

    foreach (var attrData in memberSymbol.Symbol.GetAttributes()) {
      if (!SchemaAttributeCatalog.IsSchemaAttribute(attrData.AttributeClass)) {
        continue;
      }

      if (CheckPathArgsTraverseTuple_(containingType, attrData)) {
        memberSymbol.Report(TUPLE_FIELD_CANNOT_BE_REFERENCED_BY_ATTRIBUTE_RULE);
        return;
      }
    }
  }

  private static bool CheckPathArgsTraverseTuple_(
      IBetterSymbol<INamedTypeSymbol> containingType,
      AttributeData attrData) {
    for (var i = 0; i < attrData.ConstructorArguments.Length; ++i) {
      var arg = attrData.ConstructorArguments[i];
      if (arg.Kind != TypedConstantKind.Array &&
          AttributeUtil.GetStringMemberPathArgument(
              attrData,
              i,
              containingType.Symbol) is { } s &&
          PathTraversesTuple_(containingType, s)) {
        return true;
      }
    }

    foreach (var named in attrData.NamedArguments) {
      if (named.Value.Kind != TypedConstantKind.Array &&
          AttributeUtil.GetNamedStringMemberPathArgument(
              attrData,
              named.Key,
              containingType.Symbol) is { } s &&
          PathTraversesTuple_(containingType, s)) {
        return true;
      }
    }

    return false;
  }

  private static bool PathTraversesTuple_(
      IBetterSymbol<INamedTypeSymbol> containingType,
      string path) {
    var dotIdx = path.IndexOf('.');
    if (dotIdx <= 0) {
      return false;
    }

    var firstSeg = path.Substring(0, dotIdx);
    if (!containingType.TryGetMember(firstSeg, out var segMember)) {
      return false;
    }

    TypeInfoParser.Instance.ParseMember(
        segMember.Symbol,
        out _,
        out var segTypeInfo);
    return segTypeInfo is ITupleTypeInfo;
  }
}
