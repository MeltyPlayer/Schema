using System.Collections.Generic;
using System.Linq;

using schema.binary.attributes;
using schema.binary.steps;

namespace schema.binary.codegen;

internal static class BinarySchemaRemarksFormatter {
  public static string FormatStepOffset(IStepOffset stepOffset)
    => stepOffset switch {
        RawMemberOffset memberOff => FormatEntry_(
            $"{SchemaRemarksFormatting.FormatOffset(memberOff.Offset)}: {memberOff.Member.Name}",
            DescribeMember_(
                memberOff.Member,
                memberOff.OverriddenEndianness,
                FormatConditions_(memberOff.Conditions),
                deferredQueueName: null)),
        RawControlOffset ctrlOff => FormatControlOffset_(ctrlOff),
        _ => stepOffset.ToString() ?? "",
    };

  public static string FormatOutOfLineEntry(RawOutOfLineEntry entry) {
    var locationText = FormatOutOfLineLocation_(entry.Offset, entry.QueueName);
    var (sizeText, detailsText) = DescribeMember_(
        entry.Member,
        entry.OverriddenEndianness,
        FormatConditions_(entry.Conditions),
        deferredQueueName: entry.QueueName);
    return FormatEntry_($"{entry.MemberName}: {locationText}", (sizeText, detailsText));
  }

  private static string FormatEntry_(
      string prefix,
      (string? sizeText, string? detailsText) info) {
    var inner = string.IsNullOrEmpty(info.detailsText)
        ? info.sizeText
        : string.IsNullOrEmpty(info.sizeText)
            ? info.detailsText
            : $"{info.sizeText}, {info.detailsText}";
    var suffix = string.IsNullOrEmpty(inner) ? "" : $" ({inner})";
    return $"{prefix}{suffix}";
  }

  private static string FormatControlOffset_(RawControlOffset ctrl) {
    var offsetPrefix = SchemaRemarksFormatting.FormatOffset(ctrl.Offset);
    switch (ctrl.Kind) {
      case RawControlOffsetKind.IF_IMMEDIATE: {
        var sizeText = ctrl.ByteCount is { } b
            ? SchemaRemarksFormatting.FormatByteCount(b)
            : "variable";
        var detailsText = $"{SchemaRemarksFormatting.FormatIntegerType(ctrl.IntType)} -> bool";
        return FormatEntry_($"{offsetPrefix}: If (Immediate)", (sizeText, detailsText));
      }
      case RawControlOffsetKind.ALIGN: {
        var alignArg = ctrl.Value is { } a ? a.ToString() : (ctrl.Name ?? "?");
        var detailParts = new List<string>();
        if (ctrl.ByteCount is { } pad) {
          detailParts.Add($"+{SchemaRemarksFormatting.FormatByteCount(pad)}");
          if (ctrl.FillByte != 0) {
            detailParts.Add($"fill 0x{ctrl.FillByte:X2}");
          }
          return FormatEntry_($"{offsetPrefix}: Align({alignArg})", (string.Join(", ", detailParts), null));
        }
        if (ctrl.FillByte != 0) {
          detailParts.Add($"fill 0x{ctrl.FillByte:X2}");
        }
        return FormatEntry_(
            $"{offsetPrefix}: Align({alignArg})",
            (null, detailParts.Count > 0 ? string.Join(", ", detailParts) : null));
      }
      case RawControlOffsetKind.PAD: {
        var sizeText = SchemaRemarksFormatting.FormatByteCount(ctrl.ByteCount ?? 0);
        var detailsText = ctrl.FillByte != 0 ? $"fill 0x{ctrl.FillByte:X2}" : null;
        return FormatEntry_($"{offsetPrefix}: [Pad]", (sizeText, detailsText));
      }
      case RawControlOffsetKind.EXPECTATION: {
        var exp = ctrl.Expectation!;
        string labelText;
        string? detailsText;
        if (exp.Kind == FixedExpectationKind.MAGIC_STRING) {
          labelText = $"Magic({CodegenFormatting.FormatStringLiteral(exp.MagicValue ?? "")})";
          detailsText =
              SchemaRemarksFormatting.FormatEncoding(exp.MagicEncoding) +
              (exp.MagicNullTerminated ? ", null-terminated" : "") +
              (exp.MagicReverseBytes ? ", reversed" : "");
        } else {
          labelText = "AssertBytes";
          detailsText = null;
        }
        var sizeText = ctrl.ByteCount is { } b
            ? SchemaRemarksFormatting.FormatByteCount(b)
            : "variable";
        return FormatEntry_($"{offsetPrefix}: {labelText}", (sizeText, detailsText));
      }
      case RawControlOffsetKind.CHUNKS:
        return FormatEntry_($"{offsetPrefix}: Chunks", ("variable", "chunk loop"));
      case RawControlOffsetKind.SKIP_TO_POSITION: {
        var arg = ctrl.Name ?? (ctrl.Value is { } v ? v.ToString() : "?");
        var sizeText = ctrl.ByteCount is { } b
            ? SchemaRemarksFormatting.FormatByteCount(b)
            : "dynamic";
        var detailsText = ctrl.FillByte != 0 ? $"fill 0x{ctrl.FillByte:X2}" : null;
        return FormatEntry_($"{offsetPrefix}: [SkipToPosition({arg})]", (sizeText, detailsText));
      }
      case RawControlOffsetKind.FIXED_SIZE: {
        var arg = ctrl.Name ?? (ctrl.Value is { } v ? v.ToString() : "?");
        var sizeText = ctrl.ByteCount is { } b
            ? SchemaRemarksFormatting.FormatByteCount(b)
            : "dynamic";
        var detailsText = ctrl.FillByte != 0 ? $"fill 0x{ctrl.FillByte:X2}" : null;
        return FormatEntry_($"{offsetPrefix}: [FixedSize({arg})]", (sizeText, detailsText));
      }
      case RawControlOffsetKind.EMIT_QUEUE:
        return $"{offsetPrefix}: [EmitQueue({ctrl.Name})]";
      case RawControlOffsetKind.BOM:
        return FormatEntry_(
            $"{offsetPrefix}: [BOM]",
            (SchemaRemarksFormatting.FormatByteCount(2), $"0x{ctrl.Value:X4}"));
      case RawControlOffsetKind.SCOPED_SIZE_IMMEDIATE: {
        var sizeText = ctrl.ByteCount is { } b
            ? SchemaRemarksFormatting.FormatByteCount(b)
            : "variable";
        return FormatEntry_(
            $"{offsetPrefix}: {ctrl.Name}.Size",
            (sizeText, SchemaRemarksFormatting.FormatIntegerType(ctrl.IntType)));
      }
      case RawControlOffsetKind.STRING_IMMEDIATE_LENGTH: {
        var sizeText = ctrl.ByteCount is { } b
            ? SchemaRemarksFormatting.FormatByteCount(b)
            : "variable";
        var suffix = ctrl.IsByteLength ? ", byte count" : "";
        return FormatEntry_(
            $"{offsetPrefix}: {ctrl.Name}.Length",
            (sizeText, $"{SchemaRemarksFormatting.FormatIntegerType(ctrl.IntType)}{suffix}"));
      }
      case RawControlOffsetKind.SEQUENCE_IMMEDIATE_LENGTH: {
        var sizeText = ctrl.ByteCount is { } b
            ? SchemaRemarksFormatting.FormatByteCount(b)
            : "variable";
        var suffix = ctrl.IsByteLength ? ", byte count" : "";
        var dynLen = ctrl.IsDynamicWidth
            ? "dynamic"
            : SchemaRemarksFormatting.FormatIntegerType(ctrl.IntType);
        return FormatEntry_($"{offsetPrefix}: {ctrl.Name}.Length", (sizeText, $"{dynLen}{suffix}"));
      }
      default:
        return $"{offsetPrefix}:";
    }
  }

  private static string? FormatConditions_(IReadOnlyList<RawIfCondition> conditions) {
    if (conditions.Count == 0) {
      return null;
    }

    var parts = new string[conditions.Count];
    for (var i = 0; i < conditions.Count; ++i) {
      var cond = conditions[i];
      parts[i] = cond.IsNotEof
          ? "!Eof"
          : cond.MinRemainingBytes is { } minRem
              ? $"remaining >= {minRem} B"
              : FormatIfConditionLabel_(cond.Attribute!);
    }
    return string.Join(" && ", parts);
  }

  private static string FormatOutOfLineLocation_(IOffset? offset, string? queueName) {
    if (offset != null) {
      var target = offset.ConstOffset != null
          ? $"0x{offset.ConstOffset.Value:X}"
          : offset.OffsetMemberName ?? "?";
      return $"@{target}";
    }

    if (queueName != null) {
      return $"deferred -> {queueName}";
    }

    return "@(out-of-line)";
  }

  private static (string sizeText, string? detailsText) DescribeMember_(
      ISchemaMember member,
      Endianness? overriddenEndianness,
      string? activeCondition,
      string? deferredQueueName) {
    if (member is not ISchemaValueMember valueMember) {
      return ("method", activeCondition != null ? $"if {activeCondition}" : null);
    }

    string sizeText;
    if (valueMember.IsPosition) {
      sizeText = "0 B";
    } else if (valueMember.MemberType is ISequenceMemberType {
                   PointersToElements: { } pointersToElements,
                   LengthSourceType: SequenceCountType.ConstLength,
               } ptrSeq &&
               SizeUtil.TryGetSize(pointersToElements.PointerType, out var ptrSize)) {
      if (!valueMember.DeferredKey.IsEmpty) {
        sizeText = SchemaRemarksFormatting.FormatByteCount(
            checked((int) ptrSeq.ConstLength) * ptrSize);
      } else if (pointersToElements.NullValue == null &&
                 !ptrSeq.ElementType.IsNullable &&
                 SizeUtil.TryGetSizeOfType(ptrSeq.ElementType, out var elemSize)) {
        sizeText = SchemaRemarksFormatting.FormatByteCount(
            checked((int) ptrSeq.ConstLength) * (ptrSize + elemSize));
      } else {
        sizeText = "variable";
      }
    } else if (SizeUtil.TryGetSizeOfType(valueMember.MemberType!, out var fixedBytes)) {
      sizeText = SchemaRemarksFormatting.FormatByteCount(fixedBytes);
    } else {
      sizeText = "variable";
    }

    var details = new List<string>();
    var wireFormat = valueMember.IsPosition ? "[RPosition]" : FormatType_(valueMember.MemberType);
    if (!string.IsNullOrEmpty(wireFormat)) {
      details.Add(wireFormat!);
    }

    if (overriddenEndianness is { } end) {
      details.Add(end == Endianness.BigEndian ? "[BE]" : "[LE]");
    }

    if (valueMember.Offset is { } off) {
      if (off.SelfRelative) {
        details.Add("self-relative");
      }
      if (off.BaseChain != null) {
        details.Add($"base {off.BaseChain.Path}");
      }
      if (off.IndexChain != null) {
        details.Add($"index {off.IndexRawName} * {off.StrideBytes}");
      }
    }

    var memberQueueDisplay = !valueMember.DeferredKey.IsEmpty
        ? valueMember.DeferredKey.FormatForDisplay()
        : null;
    var effectiveQueue = deferredQueueName ?? memberQueueDisplay;
    if (!string.IsNullOrWhiteSpace(effectiveQueue) &&
        !(valueMember.Offset == null && deferredQueueName != null &&
          valueMember.MemberType is not ISequenceMemberType { PointersToElements: not null })) {
      details.Add($"deferred -> {effectiveQueue}");
    } else if (valueMember.MemberType is ISequenceMemberType { PointersToElements: not null } &&
               !string.IsNullOrWhiteSpace(memberQueueDisplay)) {
      details.Add($"deferred -> {memberQueueDisplay}");
    }

    if (valueMember.MemberType is IIntegerMemberType intMember) {
      if (intMember.PointerToAttribute is { } ptrAttr) {
        details.Add($"pointer -> {ptrAttr.AccessChainToOtherMember.Path}");
      }
      if (intMember.SizeOfStream) {
        details.Add("size -> stream");
      }
      if (intMember.AccessChainToSizeOf is { } sizeChain) {
        details.Add($"size -> {sizeChain.Path}");
      }
      if (intMember.LengthOfSequenceMembers.Count > 0) {
        details.Add(
            $"count -> {string.Join(", ", intMember.LengthOfSequenceMembers.Select(m => m.Name))}");
      }
      if (intMember.ByteLengthOfSequenceMembers.Count > 0) {
        details.Add(
            $"byte count -> {string.Join(", ", intMember.ByteLengthOfSequenceMembers.Select(m => m.Name))}");
      }
      if (intMember.LengthOfStringMembers.Count > 0) {
        details.Add(
            $"char count -> {string.Join(", ", intMember.LengthOfStringMembers.Select(m => m.Name))}");
      }
      if (intMember.ByteLengthOfStringMembers.Count > 0) {
        details.Add(
            $"byte count -> {string.Join(", ", intMember.ByteLengthOfStringMembers.Select(m => m.Name))}");
      }
      if (intMember.HasValueTargets.Count > 0) {
        var hasVals = intMember.HasValueTargets.Where(t => !t.ExpectNull).Select(t => t.Member.Name).ToList();
        var isNulls = intMember.HasValueTargets.Where(t => t.ExpectNull).Select(t => t.Member.Name).ToList();
        if (hasVals.Count > 0) {
          details.Add($"hasValue -> {string.Join(", ", hasVals)}");
        }
        if (isNulls.Count > 0) {
          details.Add($"isNull -> {string.Join(", ", isNulls)}");
        }
      }
      if (intMember.HasValueFlags.Count > 0) {
        details.Add(
            $"flags -> {string.Join(", ", intMember.HasValueFlags.Select(f => f.Target.Name))}");
      }
    }

    if (valueMember.MemberType is IPrimitiveMemberType { NullIf: { } nullIf }) {
      details.Add($"nullIf {nullIf.WireSentinelLiteral}");
    }

    if (valueMember.Provides.Count > 0) {
      details.Add("provides");
    }

    if (!string.IsNullOrEmpty(activeCondition)) {
      details.Add($"if {activeCondition}");
    }

    return (sizeText, details.Count > 0 ? string.Join(", ", details) : null);
  }

  private static string? FormatType_(IMemberType? memberType) {
    switch (memberType) {
      case IFloatMemberType { FixedPoint: { } fp }:
        return $"Q{fp.SignBits}.{fp.IntegerBits}.{fp.FractionBits}";
      case IPrimitiveMemberType prim: {
        if (prim is IIntegerMemberType { BomBigEndian: { } bomVal }) {
          return $"BOM (0x{bomVal:X4})";
        }

        if (prim.DynamicFormatNumberChain is { } dynNumChain) {
          return $"{dynNumChain.Path} -> {FormatClrFriendly_(prim.PrimitiveType)}";
        }

        if (prim is IIntegerMemberType { DynamicFormatWidthChain: { } dynWidthChain }) {
          return $"{dynWidthChain.Path} -> {FormatClrFriendly_(prim.PrimitiveType)}";
        }

        if (prim.PrimitiveType == SchemaPrimitiveType.Boolean) {
          var wireTag = prim.UseAltFormat
              ? SchemaRemarksFormatting.FormatNumberType(prim.AltFormat)
              : "bool";
          return $"{wireTag} -> bool";
        }

        var wire = prim.UseAltFormat
            ? SchemaRemarksFormatting.FormatNumberType(prim.AltFormat)
            : SchemaRemarksFormatting.FormatPrimitiveType(prim.PrimitiveType);
        if (!string.IsNullOrEmpty(prim.EnumQualifiedName)) {
          return $"{wire} -> {SchemaRemarksFormatting.FormatShortTypeName(prim.EnumQualifiedName)}";
        }

        if (prim.UseAltFormat &&
            prim.AltFormat.AsPrimitiveType() != prim.PrimitiveType) {
          return $"{wire} -> {FormatClrFriendly_(prim.PrimitiveType)}";
        }

        return wire;
      }
      case IStringType strType: {
        var enc = SchemaRemarksFormatting.FormatEncoding(strType.EncodingType);
        var modeText = strType.LengthSourceType switch {
            StringCountType.NullTerminated => $"{enc}, null-terminated",
            StringCountType.TerminatedBy   => $"{enc}, terminated '{strType.Terminator}'",
            StringCountType.Const          => strType.IsByteLength
                ? $"{enc}, {strType.ConstLength} bytes"
                : $"{enc}, {strType.ConstLength} chars",
            _ => strType.IsByteLength ? $"{enc}, byte count" : enc,
        };
        return strType.PadChar != '\0'
            ? $"{modeText}, pad '{strType.PadChar}'"
            : modeText;
      }
      case ISequenceMemberType seq: {
        var elemKs = seq.ElementType as IKnownStructMemberType;
        var elemLabel = elemKs != null
            ? SchemaTypeSpec.GetKnownStruct(elemKs.KnownStruct).Name
            : FormatElementShort_(seq.ElementType, seq.ElementNonNullableQualifiedName);
        var suffix = seq.PointersToElements is { } ptrs
            ? $"[], pointers: {SchemaRemarksFormatting.FormatIntegerType(ptrs.PointerType)}"
            : seq.LengthSourceType == SequenceCountType.ConstLength
                ? $"[{seq.ConstLength}]"
                : "[]";
        var seqParts = new List<string> { $"{elemLabel}{suffix}" };
        if (elemKs?.DynamicFormatNumberChain is { } ksDynNumChain) {
          seqParts.Add(ksDynNumChain.Path);
        } else if (elemKs?.NumberFormat is { } seqNumFmt &&
                   seqNumFmt is not (NumberType.Undefined or NumberType.Single)) {
          seqParts.Add(SchemaRemarksFormatting.FormatNumberType(seqNumFmt));
        }
        if (elemKs is { IsColumnMajor: true }) {
          seqParts.Add("column-major");
        }
        if (seq.IsStructOfArrays) {
          seqParts.Add("SoA");
        }
        if (seq.NextOffset != null) {
          seqParts.Add("next-offset");
        }
        return string.Join(", ", seqParts);
      }
      case IKnownStructMemberType known: {
        var name = SchemaTypeSpec.GetKnownStruct(known.KnownStruct).Name;
        if (known.DynamicFormatNumberChain is { } dynKsNumChain) {
          name = $"{name} ({dynKsNumChain.Path})";
        } else if (known.NumberFormat is not (NumberType.Undefined or NumberType.Single)) {
          name = $"{name} ({SchemaRemarksFormatting.FormatNumberType(known.NumberFormat)})";
        }
        return known.IsColumnMajor ? $"{name}, column-major" : name;
      }
      case IContainerMemberType container: {
        var shortName = SchemaRemarksFormatting.FormatShortTypeName(
            container.NonNullableQualifiedName);
        if (container.IsChild) {
          return $"{shortName}, child";
        }
        if (container.IsIndexed) {
          return $"{shortName}, indexed";
        }
        return shortName;
      }
      case IUnionMemberType unionType:
        return $"switch on {unionType.AccessChainToTag.Path}";
      case IGenericMemberType gen:
        return FormatType_(gen.ConstraintType) ??
               SchemaRemarksFormatting.FormatShortTypeName(gen.NonNullableQualifiedName);
      case IConverterMemberType conv:
        return SchemaRemarksFormatting.FormatShortTypeName(conv.ValueQualifiedName);
      case ITupleMemberType tupleType: {
        var elemLabels = new List<string>(tupleType.Elements.Count);
        for (var i = 0; i < tupleType.Elements.Count; ++i) {
          var el = tupleType.Elements[i];
          var elType = el.MemberType != null
              ? FormatType_(el.MemberType) ??
                SchemaRemarksFormatting.FormatShortTypeName(el.NonNullableQualifiedName)
              : SchemaRemarksFormatting.FormatShortTypeName(el.NonNullableQualifiedName);
          var defaultName = $"Item{1 + i}";
          elemLabels.Add(!string.IsNullOrEmpty(el.Name) && el.Name != defaultName
              ? $"{elType} {el.Name}"
              : elType);
        }
        return $"({string.Join(", ", elemLabels)})";
      }
      default:
        return null;
    }
  }

  private static string FormatClrFriendly_(SchemaPrimitiveType primitiveType)
    => SchemaTypeSpec.TryGet(primitiveType, out var spec) && spec.CSharpType != null
        ? spec.CSharpType
        : SchemaRemarksFormatting.FormatPrimitiveType(primitiveType);

  private static string FormatElementShort_(
      IMemberType elemType,
      string fallbackQualifiedName)
    => FormatType_(elemType) ??
       SchemaRemarksFormatting.FormatShortTypeName(fallbackQualifiedName);

  private static string FormatIfConditionLabel_(IIfAttribute ifAttribute) {
    if (ifAttribute.SourceType == IfSourceType.ImmediateValue) {
      return "Immediate";
    }

    var name = ifAttribute.OtherMember?.Name ?? "?";
    return ifAttribute.ConditionKind switch {
        IfConditionKind.BooleanTrue  => name,
        IfConditionKind.BooleanFalse => $"!{name}",
        IfConditionKind.FlagSet      => $"({name} & {ifAttribute.CompareLiteral}) != 0",
        IfConditionKind.FlagNotSet   => $"({name} & {ifAttribute.CompareLiteral}) == 0",
        IfConditionKind.Compare =>
            $"{name} {FormatCompareOp_(ifAttribute.CompareOp)} {ifAttribute.CompareLiteral}",
        _ => name,
    };
  }

  private static string FormatCompareOp_(IfCompare op)
    => op switch {
        IfCompare.Equal          => "==",
        IfCompare.NotEqual       => "!=",
        IfCompare.Less           => "<",
        IfCompare.LessOrEqual    => "<=",
        IfCompare.Greater        => ">",
        IfCompare.GreaterOrEqual => ">=",
        _                        => "==",
    };
}
