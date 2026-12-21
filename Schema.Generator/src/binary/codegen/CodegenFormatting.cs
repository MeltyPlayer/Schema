using System;
using System.Linq;

using schema.binary.attributes;
using schema.util.symbols;


namespace schema.binary.codegen;

internal static class CodegenFormatting {
  public static string GetTargetPrefix(string selfAccessor)
    => selfAccessor is "_m_" or "_soa_" ? selfAccessor : $"{selfAccessor}.";

  public static string GetSelfAccessorFromTargetPrefix(string targetPrefix)
    => targetPrefix is "_m_" or "_soa_"
        ? targetPrefix
        : targetPrefix.EndsWith(".", StringComparison.Ordinal)
            ? targetPrefix.Substring(0, targetPrefix.Length - 1)
            : targetPrefix;

  public static string FormatMemberAccess(
      string rawMemberPath,
      string targetPrefix = "this.") {
    if (targetPrefix == "this.") {
      return $"this.{FormatEscapedMemberPath(rawMemberPath)}";
    }

    var dotIndex = rawMemberPath.IndexOf('.');
    if (targetPrefix == "_soa_") {
      if (dotIndex < 0) {
        return $"_soa_{rawMemberPath.TrimStart('@')}[_i]";
      }

      var soaFirst = $"_soa_{rawMemberPath.Substring(0, dotIndex).TrimStart('@')}[_i]";
      var soaRest = FormatEscapedMemberPath(rawMemberPath.Substring(dotIndex + 1));
      return $"{soaFirst}.{soaRest}";
    }

    if (dotIndex < 0) {
      return $"{targetPrefix}{rawMemberPath.TrimStart('@')}";
    }

    var first = $"{targetPrefix}{rawMemberPath.Substring(0, dotIndex).TrimStart('@')}";
    var rest = FormatEscapedMemberPath(rawMemberPath.Substring(dotIndex + 1));
    return $"{first}.{rest}";
  }

  public static string FormatIfCondition(
      IIfAttribute ifAttribute,
      string targetPrefix = "this.") {
    var target =
        FormatMemberAccess(ifAttribute.OtherMember!.Name, targetPrefix);
    return ifAttribute.ConditionKind switch {
        IfConditionKind.BooleanTrue  => target,
        IfConditionKind.BooleanFalse => $"!{target}",
        IfConditionKind.FlagSet =>
            $"({target} & {ifAttribute.CompareLiteral}) != 0",
        IfConditionKind.FlagNotSet =>
            $"({target} & {ifAttribute.CompareLiteral}) == 0",
        IfConditionKind.Compare => FormatCompareCondition_(
            target,
            ifAttribute),
        _ => target,
    };
  }

  private static string FormatCompareCondition_(
      string target,
      IIfAttribute ifAttribute) {
    var opText = ifAttribute.CompareOp switch {
        IfCompare.Equal          => "==",
        IfCompare.NotEqual       => "!=",
        IfCompare.Less           => "<",
        IfCompare.LessOrEqual    => "<=",
        IfCompare.Greater        => ">",
        IfCompare.GreaterOrEqual => ">=",
        _                        => "==",
    };

    var literal = ifAttribute.CompareLiteral!;
    if (ifAttribute.EnumUnderlyingTypeName is { Length: > 0 } underlying &&
        ifAttribute.CompareOp is not (IfCompare.Equal or IfCompare.NotEqual)) {
      var nullableSuffix = ifAttribute.OtherMember!.IsNullable ? "?" : "";
      return $"(({underlying}{nullableSuffix}) {target}) {opText} (({underlying}) {literal})";
    }

    return $"{target} {opText} {literal}";
  }

  public static string FormatEscapedMemberPath(string path)
    => string.Join(".", path.Split('.').Select(p => p.EscapeKeyword()));

  public static string FormatStringLiteral(string text)
    => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(
        text,
        quote: true);

  public static string FormatCharLiteral(char value)
    => Microsoft.CodeAnalysis.CSharp.SymbolDisplay.FormatLiteral(
        value,
        quote: true);

  public static bool IsUnsignedInteger(IntegerType intType)
    => intType is IntegerType.Byte
        or IntegerType.UInt16
        or IntegerType.UInt24
        or IntegerType.UInt32
        or IntegerType.UInt64;

  public static string FormatNullSentinelLiteral(
      IntegerType intType,
      long nullValue) {
    if (nullValue < 0 && IsUnsignedInteger(intType)) {
      var typeName = SchemaGeneratorUtil.GetTypeName(intType.AsNumberType());
      return $"unchecked(({typeName}) ({nullValue}L))";
    }

    return $"{nullValue}";
  }

  public static (string EncodingArg, string EncodingArgWithComma) GetEncodingArgs(
      TextEncoding encodingType) {
    var encodingArg = encodingType != TextEncoding.Ascii
        ? $"TextEncoding.{encodingType}"
        : "";
    var withComma = encodingArg.Length > 0 ? $"{encodingArg}, " : "";
    return (encodingArg, withComma);
  }

  public static string FormatUntilCondition(
      UntilModel until,
      string itemVarName) {
    if (until.IsPredicate) {
      var predTarget = until.IsPredicateStatic
          ? until.PredicateName!
          : $"this.{until.PredicateName}";
      var argPrefix = until.IsPredicateByIn ? "in " : "";
      return $"{predTarget}({argPrefix}{itemVarName})";
    }

    var sentinel = until.SentinelLiteral!;
    if (sentinel.EndsWith(".NaN", StringComparison.Ordinal)) {
      var nanMethod = sentinel.StartsWith("double.", StringComparison.Ordinal)
          ? "double.IsNaN"
          : "float.IsNaN";
      return $"{nanMethod}({itemVarName})";
    }

    return $"{itemVarName} == {sentinel}";
  }

  public static string GetInnerWriterName(string writerName, string rootWriterName)
    => writerName == rootWriterName ? "_bw" : $"_{writerName}";

  public static string FormatSequenceElementAccess(
      string sequenceExpr,
      SequenceType sequenceType,
      string indexExpr)
    => sequenceType is SequenceType.MEMORY or SequenceType.READ_ONLY_MEMORY
        ? $"{sequenceExpr}.Span[{indexExpr}]"
        : $"{sequenceExpr}[{indexExpr}]";

  public static string GetStringLengthAccessor(
      IMemberReference member,
      string selfPrefix = "") {
    var memberName = $"{selfPrefix}{FormatEscapedMemberPath(member.Name)}";
    return member.IsNullable
        ? $"{memberName}?.Length ?? 0"
        : $"{memberName}.Length";
  }

  public static string GetStringByteCountAccessor(
      IMemberReference member,
      string writerName,
      string selfPrefix = "") {
    var memberName = $"{selfPrefix}{FormatEscapedMemberPath(member.Name)}";
    if (member.StringEncoding == TextEncoding.Ascii) {
      return member.IsNullable
          ? $"{memberName}?.Length ?? 0"
          : $"{memberName}.Length";
    }

    var encodingExpr =
        $"TextEncoding.{member.StringEncoding}.GetEncoding({writerName}.Endianness)";
    return member.IsNullable
        ? $"({memberName} == null ? 0 : {encodingExpr}.GetByteCount({memberName}))"
        : $"{encodingExpr}.GetByteCount({memberName})";
  }

  public static string GetSequenceLengthAccessor(
      IMemberReference member,
      string selfPrefix = "") {
    var lengthName = member.SequenceLengthName;
    var memberName = $"{selfPrefix}{FormatEscapedMemberPath(member.Name)}";
    return member.IsNullable
        ? $"{memberName}?.{lengthName} ?? 0"
        : $"{memberName}.{lengthName}";
  }

  public static string GetSequenceByteLengthAccessor(
      IMemberReference member,
      string selfPrefix = "") {
    var elemBytes = member.FixedElementByteSize ?? 1;
    var lengthExpr = GetSequenceLengthAccessor(member, selfPrefix);
    if (elemBytes <= 1) {
      return lengthExpr;
    }

    return $"(({lengthExpr}) * {elemBytes})";
  }

  public static bool TryGetPow2Shift(uint value, out int shift) {
    if (value <= 1 || (value & (value - 1)) != 0) {
      shift = 0;
      return false;
    }

    shift = 0;
    while ((value & 1) == 0) {
      value >>= 1;
      shift++;
    }
    return true;
  }

  public static string FormatScaledBytes(
      string rawExpr,
      uint bytesPerUnit,
      bool needsLongCast = false) {
    if (bytesPerUnit <= 1) {
      return needsLongCast ? $"(long) ({rawExpr})" : rawExpr;
    }

    if (TryGetPow2Shift(bytesPerUnit, out var shift)) {
      return $"(((long) ({rawExpr})) << {shift})";
    }

    return $"(((long) ({rawExpr})) * {bytesPerUnit}L)";
  }

  public static string FormatEndiannessArg(
      EndiannessModel endianness,
      string selfAccessor = "this")
    => endianness.Kind switch {
        EndiannessBindingKind.STATIC =>
            SchemaGeneratorUtil.GetEndiannessName(endianness.StaticEndianness),
        EndiannessBindingKind.DYNAMIC_MEMBER => FormatDynamicEndiannessArg_(
            endianness,
            selfAccessor),
        _ => throw new ArgumentOutOfRangeException(nameof(endianness)),
    };

  private static string FormatDynamicEndiannessArg_(
      EndiannessModel endianness,
      string selfAccessor) {
    var memberAccess = selfAccessor == "_m_"
        ? FormatMemberAccess(endianness.DynamicMemberPath!, "_m_")
        : $"{selfAccessor}.{FormatEscapedMemberPath(endianness.DynamicMemberPath!)}";
    return endianness.DynamicValueKind switch {
        DynamicEndiannessValueKind.ENDIANNESS_ENUM => memberAccess,
        DynamicEndiannessValueKind.BOOL_IS_BIG_ENDIAN =>
            $"({memberAccess} ? Endianness.BigEndian : Endianness.LittleEndian)",
        DynamicEndiannessValueKind.BOM_UINT16 =>
            $"({memberAccess} == 0x{endianness.BigEndianBom:X4} ? Endianness.BigEndian : Endianness.LittleEndian)",
        _ => memberAccess,
    };
  }

  public static string? FormatIndexedOffsetTerm(
      IOffset offset,
      string targetPrefix) {
    if (offset.IndexChain is not { } indexChain || offset.StrideBytes == 0) {
      return null;
    }

    var idxExpr = FormatDynamicFrameOffsetExpr(
        indexChain,
        null,
        offset.IndexIsUInt64,
        targetPrefix);
    return $"({idxExpr} * {offset.StrideBytes}L)";
  }

  public static string? FormatPointerOriginExpr(
      long constOrigin,
      IChain<IAccessChainNode>? originMemberChain,
      string selfAccessor) {
    if (originMemberChain != null) {
      var targetPrefix = GetTargetPrefix(selfAccessor);
      var access = FormatMemberAccess(originMemberChain.RawPath, targetPrefix);
      return $"unchecked((long) ({access}))";
    }

    return constOrigin != 0 ? $"{constOrigin}L" : null;
  }

  public static string FormatNullIfZeroResolvedCondition(
      string rawOffsetExpr,
      ulong addressMask,
      string? pointerOriginExpr,
      bool isNotZero) {
    var maskedExpr = addressMask != 0
        ? $"((long) (unchecked((ulong) ({rawOffsetExpr})) & 0x{addressMask:X}UL))"
        : $"(long) ({rawOffsetExpr})";
    var resolvedExpr = pointerOriginExpr != null
        ? $"({maskedExpr} - ({pointerOriginExpr}))"
        : maskedExpr;
    return isNotZero ? $"{resolvedExpr} != 0" : $"{resolvedExpr} == 0";
  }

  public static string FormatPointerTargetPositionExpr(
      string rawOffsetExpr,
      IntegerType? offsetMemberType,
      uint bytesPerUnit,
      ulong addressMask,
      string? pointerOriginExpr,
      long offsetBias,
      bool fromEnd,
      bool selfRelative,
      string? selfBasePosExpr,
      string? explicitBaseMemberExpr,
      string readerName,
      bool wrapAdditionInParens = true,
      string? indexedOffsetTerm = null) {
    if (addressMask != 0 ||
        pointerOriginExpr != null ||
        offsetBias != 0 ||
        fromEnd ||
        indexedOffsetTerm != null) {
      return FormatExtendedPointerTargetPositionExpr(
          rawOffsetExpr,
          bytesPerUnit,
          addressMask,
          pointerOriginExpr,
          offsetBias,
          fromEnd,
          selfRelative,
          selfBasePosExpr,
          explicitBaseMemberExpr,
          readerName,
          indexedOffsetTerm);
    }

    var scaledOffsetExpr = bytesPerUnit > 1
        ? FormatScaledBytes(rawOffsetExpr, bytesPerUnit)
        : rawOffsetExpr;
    if (offsetMemberType == IntegerType.UInt64 &&
        bytesPerUnit <= 1 &&
        (selfRelative || explicitBaseMemberExpr != null)) {
      scaledOffsetExpr = $"(long) {scaledOffsetExpr}";
    }

    string targetPositionExpr;
    if (selfRelative) {
      var core = $"{selfBasePosExpr} + {scaledOffsetExpr}";
      targetPositionExpr = wrapAdditionInParens ? $"({core})" : core;
    } else if (explicitBaseMemberExpr != null) {
      var core = $"{explicitBaseMemberExpr} + {scaledOffsetExpr}";
      targetPositionExpr = wrapAdditionInParens ? $"({core})" : core;
    } else {
      targetPositionExpr = scaledOffsetExpr;
    }

    if (offsetMemberType == IntegerType.UInt64 &&
        bytesPerUnit <= 1 &&
        !selfRelative &&
        explicitBaseMemberExpr == null) {
      targetPositionExpr = wrapAdditionInParens
          ? $"(long) {targetPositionExpr}"
          : $"(long) ({targetPositionExpr})";
    }

    return targetPositionExpr;
  }

  public static string FormatExtendedPointerTargetPositionExpr(
      string rawOffsetExpr,
      uint bytesPerUnit,
      ulong addressMask,
      string? pointerOriginExpr,
      long offsetBias,
      bool fromEnd,
      bool selfRelative,
      string? selfBasePosExpr,
      string? explicitBaseMemberExpr,
      string readerName,
      string? indexedOffsetTerm = null) {
    var expr = addressMask != 0
        ? $"((long) (unchecked((ulong) ({rawOffsetExpr})) & 0x{addressMask:X}UL))"
        : $"(long) ({rawOffsetExpr})";
    if (bytesPerUnit > 1) {
      expr = FormatScaledBytes(expr, bytesPerUnit);
    }
    if (pointerOriginExpr != null) {
      expr = $"({expr} - ({pointerOriginExpr}))";
    }
    if (offsetBias != 0) {
      expr = $"({expr} + ({offsetBias}L))";
    }
    string baseExpr;
    if (fromEnd) {
      baseExpr = $"({readerName}.Length - ({expr}))";
    } else if (selfRelative) {
      baseExpr = $"({selfBasePosExpr} + ({expr}))";
    } else if (explicitBaseMemberExpr != null) {
      baseExpr = $"({explicitBaseMemberExpr} + ({expr}))";
    } else {
      baseExpr = expr;
    }

    return indexedOffsetTerm != null
        ? $"({baseExpr} + {indexedOffsetTerm})"
        : baseExpr;
  }

  public static string FormatResolvedAddressExpr(
      string rawOffsetExpr,
      bool isConstOffset,
      uint bytesPerUnit,
      ulong addressMask,
      string? pointerOriginExpr,
      long offsetBias,
      string? targetAddressTypeQualifiedName,
      string? indexedOffsetTerm = null) {
    var hasMath = addressMask != 0 ||
                  pointerOriginExpr != null ||
                  bytesPerUnit > 1 ||
                  offsetBias != 0 ||
                  indexedOffsetTerm != null;
    if (!hasMath) {
      if (isConstOffset && targetAddressTypeQualifiedName != null) {
        return $"unchecked(({targetAddressTypeQualifiedName}) ({rawOffsetExpr}))";
      }
      return rawOffsetExpr;
    }

    var expr = addressMask != 0
        ? $"(unchecked((ulong) ({rawOffsetExpr})) & 0x{addressMask:X}UL)"
        : rawOffsetExpr;
    if (bytesPerUnit > 1 || pointerOriginExpr != null || offsetBias != 0 || indexedOffsetTerm != null) {
      expr = $"(long) ({expr})";
      if (bytesPerUnit > 1) {
        expr = FormatScaledBytes(expr, bytesPerUnit);
      }
      if (pointerOriginExpr != null) {
        expr = $"({expr} - ({pointerOriginExpr}))";
      }
      if (offsetBias != 0) {
        expr = $"({expr} + ({offsetBias}L))";
      }
      if (indexedOffsetTerm != null) {
        expr = $"({expr} + {indexedOffsetTerm})";
      }
    }

    return targetAddressTypeQualifiedName != null
        ? $"unchecked(({targetAddressTypeQualifiedName}) ({expr}))"
        : expr;
  }

  /// <summary>Formats optional <c>bytesPerUnit</c> / <c>includedHeaderBytes</c> named arguments.</summary>
  public static string FormatSizeExtraArgs(
      uint bytesPerUnit,
      int includedHeaderBytes) {
    var extraArgs = "";
    if (bytesPerUnit != 1) {
      extraArgs += $", bytesPerUnit: {bytesPerUnit}";
    }
    if (includedHeaderBytes != 0) {
      extraArgs += $", includedHeaderBytes: {includedHeaderBytes}";
    }
    return extraArgs;
  }

  /// <summary>Formats a <c>WritePointerTo*</c> call statement for member, element, or label targets.</summary>
  public static string FormatDynamicFrameOffsetExpr(
      IChain<IAccessChainNode>? chain,
      long? constValue,
      bool isUInt64,
      string targetPrefix) {
    if (chain == null) {
      return $"{constValue ?? 0L}L";
    }

    var rawExpr = FormatMemberAccess(chain.RawPath, targetPrefix);
    return isUInt64 ? $"checked((long)({rawExpr}))" : $"(long)({rawExpr})";
  }

  public static string FormatSchemaKeyArgument(SchemaKeyModel key)
    => key.Kind switch {
        SchemaKeyKind.STRING => FormatStringLiteral(key.StringValue!),
        SchemaKeyKind.ENUM => key.FormatEnumExpression(),
        _ => throw new System.InvalidOperationException("SchemaKeyModel cannot be formatted when empty."),
    };

  public static string FormatSchemaKeyAsSchemaKeyExpr(SchemaKeyModel key)
    => $"SchemaKey.From({FormatSchemaKeyArgument(key)})";

  public static string FormatWritePointerToCall(
      string writerName,
      IntegerType writeIntType,
      bool isLabelTarget,
      string targetOrLabelExpr,
      int targetHops,
      bool selfRelative,
      IChain<IAccessChainNode>? baseChain,
      SchemaKeyModel baseDeferred,
      SchemaKeyModel baseLabel,
      uint bytesPerUnit,
      long offsetBias,
      string? pointerOriginExpr,
      string? targetElementIndexExpr = null) {
    var extraArgs = "";
    if (bytesPerUnit != 1) {
      extraArgs += $", bytesPerUnit: {bytesPerUnit}";
    }
    if (offsetBias != 0) {
      extraArgs += $", offsetBias: {offsetBias}";
    }
    if (pointerOriginExpr != null) {
      extraArgs += $", pointerOrigin: {pointerOriginExpr}";
    }
    if (targetElementIndexExpr != null) {
      extraArgs += $", targetElementIndex: {targetElementIndexExpr}";
    }

    var kind = isLabelTarget ? "Label" : "Member";
    if (isLabelTarget) {
      if (selfRelative) {
        return $"{writerName}.WritePointerToLabelRelativeToSelf(IntegerType.{writeIntType}, {targetOrLabelExpr}{extraArgs});";
      }
      if (baseChain != null) {
        return $"{writerName}.WritePointerToLabelRelativeToMember(IntegerType.{writeIntType}, {targetOrLabelExpr}, {FormatStringLiteral(baseChain.Path)}, {baseChain.ParentScopeHops}{extraArgs});";
      }
      if (!baseDeferred.IsEmpty) {
        return $"{writerName}.WritePointerToLabelRelativeToDeferred(IntegerType.{writeIntType}, {targetOrLabelExpr}, {FormatSchemaKeyArgument(baseDeferred)}{extraArgs});";
      }
      if (!baseLabel.IsEmpty) {
        return $"{writerName}.WritePointerToLabelRelativeToLabel(IntegerType.{writeIntType}, {targetOrLabelExpr}, {FormatSchemaKeyArgument(baseLabel)}{extraArgs});";
      }
      return $"{writerName}.WritePointerToLabel(IntegerType.{writeIntType}, {targetOrLabelExpr}{extraArgs});";
    }

    var pathLiteral = FormatStringLiteral(targetOrLabelExpr);
    var hopsArg = targetHops > 0 ? $", {targetHops}" : "";
    if (selfRelative) {
      return $"{writerName}.WritePointerTo{kind}RelativeToSelf(IntegerType.{writeIntType}, {pathLiteral}{hopsArg}{extraArgs});";
    }
    if (baseChain != null) {
      return $"{writerName}.WritePointerTo{kind}RelativeToMember(IntegerType.{writeIntType}, {pathLiteral}, {targetHops}, {FormatStringLiteral(baseChain.Path)}, {baseChain.ParentScopeHops}{extraArgs});";
    }
    if (!baseDeferred.IsEmpty) {
      return $"{writerName}.WritePointerTo{kind}RelativeToDeferred(IntegerType.{writeIntType}, {pathLiteral}, {targetHops}, {FormatSchemaKeyArgument(baseDeferred)}{extraArgs});";
    }
    if (!baseLabel.IsEmpty) {
      return $"{writerName}.WritePointerTo{kind}RelativeToLabel(IntegerType.{writeIntType}, {pathLiteral}, {targetHops}, {FormatSchemaKeyArgument(baseLabel)}{extraArgs});";
    }
    return $"{writerName}.WritePointerTo{kind}RelativeToScope(IntegerType.{writeIntType}, {pathLiteral}{hopsArg}{extraArgs});";
  }

  public static string FormatWriteKeyedPointerToCall(
      string writerName,
      IntegerType writeIntType,
      BoundKeyedPointer keyedPtr,
      string selfAccessor) {
    var isDeferred = keyedPtr.TargetKind == KeyedPointerTargetKind.DEFERRED;
    var kind = isDeferred ? "Deferred" : "Label";
    var isOrNull = keyedPtr.NullValue.HasValue;
    var orNullSuffix = isOrNull ? "OrNull" : "";
    var targetSchemaKeyExpr = FormatSchemaKeyAsSchemaKeyExpr(keyedPtr.TargetKey);
    var originExpr = FormatPointerOriginExpr(
        keyedPtr.PointerOrigin,
        keyedPtr.PointerOriginMemberChain,
        selfAccessor);

    var extraArgs = "";
    if (isOrNull) {
      if (isDeferred && keyedPtr.NullWhenEmpty) {
        extraArgs += ", nullWhenEmpty: true";
      }
      if (keyedPtr.NullValue!.Value != 0) {
        extraArgs += $", nullValue: {keyedPtr.NullValue.Value}";
      }
    }
    if (keyedPtr.BytesPerUnit != 1) {
      extraArgs += $", bytesPerUnit: {keyedPtr.BytesPerUnit}";
    }
    if (keyedPtr.OffsetBias != 0) {
      extraArgs += $", offsetBias: {keyedPtr.OffsetBias}";
    }
    if (originExpr != null) {
      extraArgs += $", pointerOrigin: {originExpr}";
    }

    if (keyedPtr.SelfRelative) {
      return $"{writerName}.WritePointerTo{kind}{orNullSuffix}RelativeToSelf(IntegerType.{writeIntType}, {targetSchemaKeyExpr}{extraArgs});";
    }
    if (keyedPtr.AccessChainToBaseMember is { } baseChain) {
      return $"{writerName}.WritePointerTo{kind}{orNullSuffix}RelativeToMember(IntegerType.{writeIntType}, {targetSchemaKeyExpr}, {FormatStringLiteral(baseChain.Path)}, {baseChain.ParentScopeHops}{extraArgs});";
    }
    if (!keyedPtr.BaseDeferred.IsEmpty) {
      return $"{writerName}.WritePointerTo{kind}{orNullSuffix}RelativeToDeferred(IntegerType.{writeIntType}, {targetSchemaKeyExpr}, {FormatSchemaKeyAsSchemaKeyExpr(keyedPtr.BaseDeferred)}{extraArgs});";
    }
    if (!keyedPtr.BaseLabel.IsEmpty) {
      return $"{writerName}.WritePointerTo{kind}{orNullSuffix}RelativeToLabel(IntegerType.{writeIntType}, {targetSchemaKeyExpr}, {FormatSchemaKeyAsSchemaKeyExpr(keyedPtr.BaseLabel)}{extraArgs});";
    }
    return $"{writerName}.WritePointerTo{kind}{orNullSuffix}(IntegerType.{writeIntType}, {targetSchemaKeyExpr}{extraArgs});";
  }
}

