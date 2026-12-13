using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.parser;
using schema.binary.text;
using schema.util.generators;
using schema.util.symbols;

namespace schema.binary.attributes;

internal static class ChunkLoopParser {
  public static ChunkLoopModel? Parse(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      IReadOnlyList<(ISchemaMember Member, IBetterSymbol BetterSymbol, ITypeInfo? TypeInfo, BoundMemberAttributes? BoundAttributes)> membersWithSymbols,
      bool hasNonContiguousChunkMembers) {
    var containerSymbol = containerBetterSymbol.TypedSymbol;
    var chunkLoopAttrData =
        containerSymbol.GetAttributeData<ChunkLoopAttribute>().FirstOrDefault();
    var chunkLoopAttr = containerBetterSymbol.GetAttribute<ChunkLoopAttribute>();
    if (chunkLoopAttr == null || chunkLoopAttrData == null) {
      return null;
    }

    ITypeSymbol? tagTypeSymbol = null;
    if (chunkLoopAttrData.ConstructorArguments.Length > 0 &&
        chunkLoopAttrData.ConstructorArguments[0].Value is ITypeSymbol ctorTypeSym) {
      tagTypeSymbol = ctorTypeSym.AsNonNullable();
    }

    var tagIntType = chunkLoopAttr.TagIntegerType;
    SwitchTagKind tagKind;
    if (tagTypeSymbol?.SpecialType == SpecialType.System_String ||
        (tagTypeSymbol == null && tagIntType == IntegerType.Undefined && chunkLoopAttr.TagCharCount > 0)) {
      tagKind = SwitchTagKind.STRING;
    } else if (tagTypeSymbol?.IsEnum(out var enumUnderlying) == true) {
      tagKind = SwitchTagKind.ENUM;
      tagIntType = enumUnderlying;
    } else {
      tagKind = SwitchTagKind.INTEGER;
    }

    var hasInvalidTagType =
        tagKind == SwitchTagKind.INTEGER && tagIntType == IntegerType.Undefined;

    var tagQualifiedName = tagTypeSymbol != null
        ? containerSymbol.GetQualifiedNameFromCurrentSymbol(tagTypeSymbol)
        : tagKind == SwitchTagKind.STRING
            ? "string"
            : SchemaGeneratorUtil.GetTypeName(tagIntType.AsNumberType());

    string? endTagLiteral = null;
    var hasInvalidEndTag = false;
    var endTagArg = chunkLoopAttrData.NamedArguments
                                     .FirstOrDefault(na => na.Key == nameof(ChunkLoopAttribute.EndTag))
                                     .Value;
    if (!endTagArg.IsNull && endTagArg.Value != null) {
      var endStatus = UnionParser.ValidateTagConstant(
          endTagArg,
          tagTypeSymbol,
          tagKind,
          tagIntType);
      if (endStatus != UnionTagValidationStatus.VALID) {
        hasInvalidEndTag = true;
      } else {
        endTagLiteral = UnionParser.FormatTagLiteral(
            endTagArg,
            tagTypeSymbol,
            tagKind,
            tagIntType,
            containerSymbol);
      }
    }

    var chunkEntries = new List<ChunkMemberEntry>();
    foreach (var (member, memberSym, memberTypeInfo, _) in membersWithSymbols) {
      if (member is not ISchemaValueMember { IsChunkMember: true } valueMember ||
          memberTypeInfo == null) {
        continue;
      }

      var chunkAttrData =
          memberSym.Symbol.GetAttributeData<ChunkAttribute>().FirstOrDefault();
      if (chunkAttrData == null || chunkAttrData.ConstructorArguments.Length != 1) {
        continue;
      }

      var tagConstant = chunkAttrData.ConstructorArguments[0];
      var tagStatus = UnionParser.ValidateTagConstant(
          tagConstant,
          tagTypeSymbol,
          tagKind,
          tagIntType);
      var tagLiteral = UnionParser.FormatTagLiteral(
          tagConstant,
          tagTypeSymbol,
          tagKind,
          tagIntType,
          containerSymbol);

      var isRepeatableList = false;
      ITypeSymbol elementTypeSymbol;
      IMemberType chunkValueType;
      if (valueMember.MemberType is ISequenceMemberType seqType &&
          memberTypeInfo is ISequenceTypeInfo seqInfo) {
        isRepeatableList = seqType.SequenceType == SequenceType.MUTABLE_LIST;
        elementTypeSymbol = seqInfo.ElementTypeInfo.TypeSymbol;
        chunkValueType = seqType.ElementType;
      } else {
        elementTypeSymbol = memberTypeInfo.TypeSymbol;
        chunkValueType = valueMember.MemberType;
      }

      var parsedTarget = UnionParser.ParseTargetType_(
          elementTypeSymbol,
          elementTypeSymbol.AsNonNullable(),
          declaredIsObject: true,
          memberSym,
          containerSymbol);
      var isSupportedMemberType =
          (valueMember.MemberType is not ISequenceMemberType || isRepeatableList) &&
          parsedTarget.IsValid &&
          !valueMember.IsSkipped;

      var effectiveValueType =
          chunkValueType is IStringType { LengthSourceType: not StringCountType.Unspecified }
              or IIntegerMemberType { UseAltFormat: true }
              or IKnownStructMemberType { IsColumnMajor: true }
              ? chunkValueType
              : parsedTarget.InlineMemberType ?? chunkValueType;
      chunkEntries.Add(new ChunkMemberEntry(
          MemberName: valueMember.Name,
          TagLiteral: tagLiteral,
          IsRepeatableList: isRepeatableList,
          IsNullable: valueMember.MemberType.IsNullable,
          IsReadOnly: valueMember.MemberType.IsReadOnly,
          ChunkValueType: effectiveValueType,
          NonNullableElementQualifiedName: parsedTarget.QualifiedName,
          IsElementChild: parsedTarget.IsChild,
          IsElementStruct: parsedTarget.IsStruct,
          IsTagValid: tagStatus == UnionTagValidationStatus.VALID,
          IsSupportedMemberType: isSupportedMemberType));
    }

    return new ChunkLoopModel(
        TagKind: tagKind,
        TagIntegerType: tagIntType,
        TagQualifiedName: tagQualifiedName,
        TagCharCount: chunkLoopAttr.TagCharCount,
        SizeType: chunkLoopAttr.SizeType,
        IncludedHeaderBytes: chunkLoopAttr.IncludedHeaderBytes,
        EndTagLiteral: endTagLiteral,
        EndTagIncludesSize: chunkLoopAttr.EndTagIncludesSize,
        PaddingAlign: chunkLoopAttr.PaddingAlign,
        HasInvalidTagType: hasInvalidTagType,
        HasInvalidEndTag: hasInvalidEndTag,
        HasNonContiguousChunkMembers: hasNonContiguousChunkMembers,
        Chunks: chunkEntries.ToEquatableArray());
  }
}
