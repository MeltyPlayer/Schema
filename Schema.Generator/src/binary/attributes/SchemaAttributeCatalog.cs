using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.validators;
using schema.util.symbols;


namespace schema.binary.attributes;

internal readonly record struct RwRoleSpec(
    RwRoleKind Role,
    string DisplayName,
    bool HasTargetPath = true,
    bool TrackTargetScopes = false,
    string? SecondaryPathProperty = null,
    int TargetPathArgIndex = 0);

/// <summary>
///   Centralized attribute metadata catalog used across validators, graph extraction,
///   and Span fast-path classification to prevent rule drift.
/// </summary>
internal static class SchemaAttributeCatalog {
  private const string ABSTRACTIONS_ASSEMBLY_NAME_ = "Schema.Abstractions";
  private const string ATTRIBUTES_NAMESPACE_ = "schema.binary.attributes";

  private static readonly HashSet<string> BITFIELD_ONLY_ATTRS_ = [
      nameof(BitsAttribute),
      nameof(PadBitsAttribute),
  ];

  private static readonly HashSet<string> BITFIELD_ALLOWED_CONTAINER_ATTRS_ = [
      nameof(BitFieldSchemaAttribute),
      nameof(EndiannessAttribute),
      nameof(BomEndiannessAttribute),
  ];

  private static readonly HashSet<string> BITFIELD_ALLOWED_MEMBER_ATTRS_ = [
      nameof(BitsAttribute),
      nameof(PadBitsAttribute),
      nameof(FixedPointAttribute),
      nameof(IgnoreAttribute),
  ];

  private static readonly HashSet<string> BASE_DEFERRED_ATTR_NAMES_ = [
      nameof(WDeferToAttribute),
      nameof(WPointerToAttribute),
      nameof(WPointerToOrNullAttribute),
      nameof(WPointerToLabelAttribute),
      nameof(WPointerToLabelOrNullAttribute),
      nameof(WPointerToDeferredAttribute),
      nameof(WPointerToDeferredOrNullAttribute),
      nameof(PointersToElementsAttribute),
      nameof(PointersToElementsOrNullAttribute),
  ];

  private static readonly HashSet<string> TARGET_DEFERRED_ATTR_NAMES_ = [
      nameof(WDeferToAttribute),
      nameof(WPointerToDeferredAttribute),
      nameof(WPointerToDeferredOrNullAttribute),
  ];

  private static readonly HashSet<string> SPAN_DISQUALIFIED_CONTAINER_ATTRS_ = [
      nameof(ChunksAttribute),
      nameof(BasePositionScopeAttribute),
      nameof(BomEndiannessAttribute),
      nameof(StreamTransformAttribute),
      nameof(SelectStreamTransformAttribute),
      nameof(ProvideToContextAttribute),
      nameof(ScopedSizeAttribute),
      nameof(WEmitDeferredAtEndAttribute),
      nameof(AssertAttribute),
  ];

  private static readonly HashSet<string> SPAN_ALWAYS_DISQUALIFIED_MEMBER_ATTRS_ = [
      nameof(RAtPointerAttribute),
      nameof(RAtPointerOrNullAttribute),
      nameof(PointersToElementsAttribute),
      nameof(PointersToElementsOrNullAttribute),
      nameof(RPointersToElementsAttribute),
      nameof(RPointersToElementsOrNullAttribute),
      nameof(WDeferToAttribute),
      nameof(WEmitDeferredAtAttribute),
      nameof(ElementAlignStartAttribute),
      nameof(ElementAlignEndAttribute),
      nameof(ScopedSizeAttribute),
      nameof(RScopedSizeAttribute),
      nameof(RScopedToNextOffsetAttribute),
      nameof(RNextOffsetAttribute),
      nameof(StreamTransformAttribute),
      nameof(SelectStreamTransformAttribute),
      nameof(ProvideToContextAttribute),
      nameof(InjectFromContextAttribute),
      nameof(SharedReferenceAttribute),
      nameof(BinaryConverterAttribute),
      nameof(SwitchOnAttribute),
      nameof(SwitchOnElementsAttribute),
      nameof(SwitchTagAttribute),
      nameof(ChunkCaseAttribute),
      nameof(ChunkDefaultAttribute),
      nameof(ValidateRangeAttribute),
      nameof(AssertAttribute),
      nameof(BomEndiannessAttribute),
      nameof(RLogicAttribute),
      nameof(WLogicAttribute),
      nameof(NumberFormatAttribute),
      nameof(IntegerFormatAttribute),
      nameof(FixedPointAttribute),
      nameof(UntilSentinelAttribute),
      nameof(UntilPredicateAttribute),
      nameof(TerminatedByAttribute),
      nameof(ColumnMajorAttribute),
      nameof(RCharCountAttribute),
      nameof(WCharCountOfAttribute),
      nameof(WStringByteCountOfAttribute),
      nameof(StringByteCountAttribute),
      nameof(RStringByteCountAttribute),
      nameof(InnerRElementCountAttribute),
      nameof(InnerRSequenceByteCountAttribute),
      nameof(StructOfArraysAttribute),
  ];

  private static readonly HashSet<string> SPAN_WRITE_ONLY_DISQUALIFIED_MEMBER_ATTRS_ = [
      nameof(WPointerToAttribute),
      nameof(WPointerToOrNullAttribute),
      nameof(WPointerToLabelAttribute),
      nameof(WPointerToLabelOrNullAttribute),
      nameof(WPointerToDeferredAttribute),
      nameof(WPointerToDeferredOrNullAttribute),
      nameof(WMarkLabelAttribute),
      nameof(WSizeOfMemberAttribute),
      nameof(WSizeOfStreamAttribute),
      nameof(WSizeOfBasePositionScopeAttribute),
      nameof(WChecksumAttribute),
  ];

  private static readonly Dictionary<string, RwRoleSpec> RW_ROLE_SPECS_ = new() {
      [nameof(RElementCountAttribute)] = new(RwRoleKind.R_SEQUENCE_LENGTH, "RElementCount"),
      [nameof(InnerRElementCountAttribute)] = new(RwRoleKind.R_INNER_SEQUENCE_LENGTH, "InnerRElementCount"),
      [nameof(WElementCountOfAttribute)] = new(RwRoleKind.W_LENGTH_OF_SEQUENCE, "WElementCountOf"),
      [nameof(RSequenceByteCountAttribute)] = new(RwRoleKind.R_BYTE_LENGTH, "RSequenceByteCount"),
      [nameof(InnerRSequenceByteCountAttribute)] = new(RwRoleKind.R_INNER_BYTE_LENGTH, "InnerRSequenceByteCount"),
      [nameof(WSequenceByteCountOfAttribute)] = new(RwRoleKind.W_BYTE_LENGTH_OF, "WSequenceByteCountOf"),
      [nameof(RCharCountAttribute)] = new(RwRoleKind.R_STRING_LENGTH, "RCharCount"),
      [nameof(WCharCountOfAttribute)] = new(RwRoleKind.W_LENGTH_OF_STRING, "WCharCountOf"),
      [nameof(RStringByteCountAttribute)] = new(RwRoleKind.R_STRING_BYTE_LENGTH, "RStringByteCount"),
      [nameof(WStringByteCountOfAttribute)] = new(RwRoleKind.W_STRING_BYTE_COUNT_OF, "WStringByteCountOf"),
      [nameof(RAtPointerAttribute)] = new(RwRoleKind.R_AT_POSITION, "RAtPointer"),
      [nameof(WPointerToAttribute)] = new(
          RwRoleKind.W_POINTER_TO,
          "WPointerTo",
          TrackTargetScopes: true,
          SecondaryPathProperty: nameof(IWPointerToAttribute.Base)),
      [nameof(RAtPointerOrNullAttribute)] = new(RwRoleKind.R_AT_POSITION_OR_NULL, "RAtPointerOrNull"),
      [nameof(WPointerToOrNullAttribute)] = new(
          RwRoleKind.W_POINTER_TO_OR_NULL,
          "WPointerToOrNull",
          TrackTargetScopes: true,
          SecondaryPathProperty: nameof(IWPointerToAttribute.Base)),
      [nameof(WPointerToLabelAttribute)] = new(
          RwRoleKind.W_POINTER_TO_LABEL,
          "WPointerToLabel",
          HasTargetPath: false,
          SecondaryPathProperty: nameof(IWKeyedPointerAttribute.Base)),
      [nameof(WPointerToLabelOrNullAttribute)] = new(
          RwRoleKind.W_POINTER_TO_LABEL_OR_NULL,
          "WPointerToLabelOrNull",
          HasTargetPath: false,
          SecondaryPathProperty: nameof(IWKeyedPointerAttribute.Base)),
      [nameof(WPointerToDeferredAttribute)] = new(
          RwRoleKind.W_POINTER_TO_DEFERRED,
          "WPointerToDeferred",
          HasTargetPath: false,
          SecondaryPathProperty: nameof(IWKeyedPointerAttribute.Base)),
      [nameof(WPointerToDeferredOrNullAttribute)] = new(
          RwRoleKind.W_POINTER_TO_DEFERRED_OR_NULL,
          "WPointerToDeferredOrNull",
          HasTargetPath: false,
          SecondaryPathProperty: nameof(IWKeyedPointerAttribute.Base)),
      [nameof(RScopedSizeAttribute)] = new(RwRoleKind.R_SCOPED_SIZE, "RScopedSize"),
      [nameof(WSizeOfMemberAttribute)] = new(
          RwRoleKind.W_SIZE_OF_MEMBER,
          "WSizeOfMember",
          TrackTargetScopes: true),
      [nameof(RPointersToElementsAttribute)] = new(
          RwRoleKind.R_POINTERS_TO_ELEMENTS,
          "RPointersToElements",
          HasTargetPath: false),
      [nameof(RPointersToElementsOrNullAttribute)] = new(
          RwRoleKind.R_POINTERS_TO_ELEMENTS_OR_NULL,
          "RPointersToElementsOrNull",
          HasTargetPath: false),
      [nameof(RIfAttribute)] = new(RwRoleKind.R_IF, "RIf"),
      [nameof(RIfNotAttribute)] = new(RwRoleKind.R_IF_NOT, "RIfNot"),
      [nameof(RIfFlagAttribute)] = new(RwRoleKind.R_IF_FLAG, "RIfFlag"),
      [nameof(RIfNotFlagAttribute)] = new(RwRoleKind.R_IF_NOT_FLAG, "RIfNotFlag"),
      [nameof(WHasValueAttribute)] = new(RwRoleKind.W_HAS_VALUE, "WHasValue"),
      [nameof(WIsNullAttribute)] = new(RwRoleKind.W_IS_NULL, "WIsNull"),
      [nameof(WHasValueFlagAttribute)] = new(
          RwRoleKind.W_HAS_VALUE_FLAG,
          "WHasValueFlag",
          TargetPathArgIndex: 1),
      [nameof(WIsNullFlagAttribute)] = new(
          RwRoleKind.W_IS_NULL_FLAG,
          "WIsNullFlag",
          TargetPathArgIndex: 1),
  };

  public static bool IsSchemaAttribute(INamedTypeSymbol? attrClass)
    => attrClass?.ContainingAssembly?.Name == ABSTRACTIONS_ASSEMBLY_NAME_ &&
       attrClass.GetFullyQualifiedNamespace().StartsWith(ATTRIBUTES_NAMESPACE_);

  public static bool IsBitFieldOnlyAttribute(INamedTypeSymbol attrClass)
    => IsSchemaAttribute(attrClass) && BITFIELD_ONLY_ATTRS_.Contains(attrClass.Name);

  public static bool IsAllowedOnBitFieldType(INamedTypeSymbol attrClass) {
    for (var cur = attrClass; cur != null; cur = cur.BaseType) {
      if (IsSchemaAttribute(cur) &&
          BITFIELD_ALLOWED_CONTAINER_ATTRS_.Contains(cur.Name)) {
        return true;
      }
    }
    return false;
  }

  public static bool IsAllowedOnBitFieldMember(INamedTypeSymbol attrClass)
    => IsSchemaAttribute(attrClass) &&
       BITFIELD_ALLOWED_MEMBER_ATTRS_.Contains(attrClass.Name);

  public static bool TryGetRwRoleSpec(
      INamedTypeSymbol attrClass,
      out RwRoleSpec spec) {
    if (IsSchemaAttribute(attrClass) &&
        RW_ROLE_SPECS_.TryGetValue(attrClass.Name, out spec)) {
      return true;
    }

    spec = default;
    return false;
  }

  public static bool TryGetDeferredReference(
      AttributeData attrData,
      out SchemaKeyModel deferredKey,
      out bool isDeferTarget) {
    deferredKey = SchemaKeyModel.None;
    isDeferTarget = false;
    var attrClass = attrData.AttributeClass;
    if (attrClass == null ||
        !IsSchemaAttribute(attrClass) ||
        !BASE_DEFERRED_ATTR_NAMES_.Contains(attrClass.Name)) {
      return false;
    }

    if (TARGET_DEFERRED_ATTR_NAMES_.Contains(attrClass.Name)) {
      SchemaKeyParser.TryParseDeferredAttribute(attrData, out deferredKey);
      isDeferTarget = attrClass.Name == nameof(WDeferToAttribute);
      if (isDeferTarget) {
        return true;
      }

      // WPointerToDeferred* can ALSO specify BaseDeferred. If caller only wants one, we return target here;
      // use TryParseBaseDeferredNamedArg separately if needed.
      return true;
    }

    SchemaKeyParser.TryParseBaseDeferredNamedArg(attrData, out _, out deferredKey, out _);
    return true;
  }

  public static bool IsSpanNestedContainerAttributeDisqualified(AttributeData attr) {
    var attrClass = attr.AttributeClass;
    if (attrClass == null) {
      return false;
    }

    var name = attrClass.Name;
    if (SPAN_DISQUALIFIED_CONTAINER_ATTRS_.Contains(name)) {
      return true;
    }

    return name == nameof(EndiannessAttribute) &&
           attr.ConstructorArguments.Any(a => a.Value is string);
  }

  public static bool IsSpanNestedMemberAttributeDisqualified(
      AttributeData attr,
      bool forRead) {
    var attrClass = attr.AttributeClass;
    if (attrClass == null) {
      return false;
    }

    var name = attrClass.Name;
    if (SPAN_ALWAYS_DISQUALIFIED_MEMBER_ATTRS_.Contains(name)) {
      return true;
    }

    return !forRead && SPAN_WRITE_ONLY_DISQUALIFIED_MEMBER_ATTRS_.Contains(name);
  }
}

