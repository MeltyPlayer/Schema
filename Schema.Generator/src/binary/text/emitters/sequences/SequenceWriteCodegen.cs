using System;
using System.Linq;

using schema.binary.attributes;
using schema.util.symbols;
using schema.util.text;

namespace schema.binary.text.emitters;

internal static class SequenceWriteCodegen {
  public static void EmitWriteArray(
      ISourceWriter sw,
      SequenceTarget target,
      string writerName) {
    var sequenceMemberType = target.SequenceTypeInfo;
    var sequenceType = target.Kind;

    if (sequenceType.IsISequence()) {
      sw.WriteLine($"{target.Target}.Write({writerName});");
      return;
    }

    if (sequenceMemberType.SwitchOnElements is { } switchOnElements) {
      UnionCodegen.EmitSwitchOnElementsWriteSequence(
          sw,
          sequenceMemberType,
          target.Member,
          switchOnElements,
          target,
          writerName);
      return;
    }

    if (sequenceMemberType.PointersToElements is {
            IsReadOnly: false
        } pointersToElements) {
      PointersToElementsCodegen.EmitWriteArray(
          sw,
          sequenceMemberType,
          target.Member,
          pointersToElements,
          target,
          writerName);
      return;
    }

    if (sequenceMemberType.Until is { IncludeTerminator: true } inclusiveUntil) {
      var arrayLengthName = sequenceMemberType.LengthName;
      sw.EnterBlock();
      sw.WriteLine(
          $"Asserts.True({target.Target}.{arrayLengthName} > 0);");
      sw.WriteLine(
          $"var _last = {target.WriteIndexExpr($"{target.Target}.{arrayLengthName} - 1")};");
      var lastCondExpr =
          CodegenFormatting.FormatUntilCondition(inclusiveUntil, "_last");
      sw.WriteLine($"Asserts.True({lastCondExpr});");
      sw.ExitBlock();
    }

    WriteAllElements_(sw, target, writerName);

    if (sequenceMemberType.Until is { IncludeTerminator: false } exclusiveUntil) {
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignStart,
          writerName,
          target.SelfAccessor);
      if (!exclusiveUntil.IsPredicate) {
        if (target.ElementType is IPrimitiveMemberType primitiveElementType) {
          sw.WriteLine(
              $"{PrimitiveCodegen.GetWritePrimitiveOrFixedPointText(primitiveElementType, exclusiveUntil.SentinelLiteral!, writerName, target.SelfAccessor)};");
        } else {
          ElementCodegen.EmitWriteElementValue(
              sw,
              target.ElementType,
              writerName,
              exclusiveUntil.SentinelLiteral!,
              $"{target.Target}.{sequenceMemberType.LengthName}",
              selfAccessor: target.SelfAccessor);
        }
      } else {
        sw.EnterBlock();
        var termExpr = exclusiveUntil.IsTerminatorStatic
            ? exclusiveUntil.TerminatorName!
            : $"{target.SelfAccessor}.{exclusiveUntil.TerminatorName}";
        if (exclusiveUntil.IsTerminatorMethod) {
          termExpr += "()";
        }
        sw.WriteLine($"var _term = {termExpr};");
        ElementCodegen.EmitWriteElementValue(
            sw,
            target.ElementType,
            writerName,
            "_term",
            $"{target.Target}.{sequenceMemberType.LengthName}",
            selfAccessor: target.SelfAccessor);
        sw.ExitBlock();
      }
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignEnd,
          writerName,
          target.SelfAccessor);
    }
  }

  private static void WriteAllElements_(
      ISourceWriter sw,
      SequenceTarget target,
      string writerName) {
    if (TryToWriteManyIntoArrayAtOnce_(sw, target, writerName)) {
      return;
    }

    var sequenceMemberType = target.SequenceTypeInfo;
    var elementType = target.ElementType;
    if (target.Kind == SequenceType.MULTI_DIM_ARRAY) {
      EmitMultiDimWriteLoops_(sw, target, writerName);
      return;
    }

    if (elementType is ISequenceMemberType innerSeq) {
      if (innerSeq.LengthSourceType is not (SequenceCountType.Unspecified
                                         or SequenceCountType.ReadOnly)) {
        sw.EnterBlock($"foreach (var _row in {target.WriteEnumerableExpr})");
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignStart,
            writerName,
            target.SelfAccessor);
        var innerMember = new SchemaValueMember(
            Name: $"{target.Member.Name}_Inner",
            MemberType: innerSeq,
            IsSkipped: false,
            AlignStart: null,
            AlignEnd: null,
            PadStart: null,
            PadEnd: null,
            If: null,
            Offset: null,
            ScopedSize: null,
            QueueName: null,
            IsPosition: false,
            CaptureReadPosition: false,
            IsShared: false,
            Endianness: null,
            Provides: default,
            ProvideRequiresNullCheck: false);
        SequenceCodegen.EmitWriteImmediateLength(
            sw,
            innerMember,
            innerSeq,
            writerName,
            selfAccessor: target.SelfAccessor,
            explicitTargetAccessor: "_row");
        EmitWriteArray(
            sw,
            new SequenceTarget(
                innerMember,
                targetAccessor: "_row",
                selfAccessor: target.SelfAccessor),
            writerName);
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignEnd,
            writerName,
            target.SelfAccessor);
        sw.ExitBlock();
        return;
      }

      sw.EnterBlock($"foreach (var _row in {target.WriteEnumerableExpr})");
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignStart,
          writerName,
          target.SelfAccessor);
      if (innerSeq.SequenceType is SequenceType.MUTABLE_ARRAY
                                or SequenceType.MEMORY
                                or SequenceType.READ_ONLY_MEMORY &&
          SchemaGeneratorUtil.TryGetBulkSpanMethod(
              innerSeq.ElementType,
              out var innerPluralLabel,
              out var innerExtraArg,
              target.SelfAccessor)) {
        var rowTarget = SequenceTarget.GetRowSpanAccess(innerSeq, "_row");
        var commaExtra = innerExtraArg != null ? $", {innerExtraArg}" : "";
        sw.WriteLine(
            $"{writerName}.Write{innerPluralLabel}({rowTarget}{commaExtra});");
      } else {
        var rowSpanAccess = SequenceTarget.GetRowSpanAccess(innerSeq, "_row");
        sw.EnterBlock($"for (var _j = 0; _j < _row.{innerSeq.LengthName}; ++_j)");
        ElementCodegen.EmitWriteElementValue(
            sw,
            innerSeq.ElementType,
            writerName,
            $"{rowSpanAccess}[_j]",
            selfAccessor: target.SelfAccessor);
        sw.ExitBlock();
      }
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignEnd,
          writerName,
          target.SelfAccessor);
      sw.ExitBlock();
      return;
    }

    var writeTargetExpr = target.WriteEnumerableExpr;
    if (elementType is IPrimitiveMemberType primitiveElementType) {
      var arrayLengthName = sequenceMemberType.LengthName;
      sw.EnterBlock(
          $"for (var i = 0; i < {target.Target}.{arrayLengthName}; ++i)");
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignStart,
          writerName,
          target.SelfAccessor);
      sw.WriteLine(
          $"{PrimitiveCodegen.GetWritePrimitiveOrFixedPointText(primitiveElementType, $"{writeTargetExpr}[i]", writerName, target.SelfAccessor)};");
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignEnd,
          writerName,
          target.SelfAccessor);
      sw.ExitBlock();
      return;
    }

    if (elementType is IKnownStructMemberType knownStructElementType) {
      sw.EnterBlock($"foreach (var e in {writeTargetExpr})");
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignStart,
          writerName,
          target.SelfAccessor);
      sw.WriteLine(
          $"{KnownStructCodegen.GetWriteKnownStructText(knownStructElementType, "e", writerName, target.SelfAccessor)};");
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignEnd,
          writerName,
          target.SelfAccessor);
      sw.ExitBlock();
      return;
    }

    if (elementType is IStringType stringElementType) {
      sw.EnterBlock($"foreach (var e in {writeTargetExpr})");
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignStart,
          writerName,
          target.SelfAccessor);
      ElementCodegen.EmitWriteElementValue(
          sw,
          stringElementType,
          writerName,
          "e",
          stringDefaultUnspecifiedAsRaw: false);
      SequenceCodegen.EmitElementAlign(
          sw,
          sequenceMemberType.ElementAlignEnd,
          writerName,
          target.SelfAccessor);
      sw.ExitBlock();
      return;
    }

    if (elementType is IContainerMemberType containerElementType) {
      var isStruct = containerElementType.IsStruct;
      var isIndexed = containerElementType.IsIndexed;
      var isChild = containerElementType.IsChild;
      var isMemory = target.IsSpanMemory;

      if (!isIndexed && !(isStruct && isChild) && !isMemory) {
        sw.EnterBlock($"foreach (var e in {writeTargetExpr})");
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignStart,
            writerName,
            target.SelfAccessor);
        if (isChild) {
          sw.WriteLine($"e.Parent = {target.SelfAccessor};");
        }
        sw.WriteLine($"e.Write({writerName});");
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignEnd,
            writerName,
            target.SelfAccessor);
        sw.ExitBlock();
      } else {
        var arrayLengthName = sequenceMemberType.LengthName;
        sw.EnterBlock(
              $"for (var i = 0; i < {target.Target}.{arrayLengthName}; ++i)");
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignStart,
            writerName,
            target.SelfAccessor);
        sw.WriteLine($"var e = {writeTargetExpr}[i];");
        ElementCodegen.EmitWriteElementValue(
            sw,
            containerElementType,
            writerName,
            "e",
            indexExpr: "i",
            selfAccessor: target.SelfAccessor);
        SequenceCodegen.EmitElementAlign(
            sw,
            sequenceMemberType.ElementAlignEnd,
            writerName,
            target.SelfAccessor);
        sw.ExitBlock();
      }
      return;
    }

    throw new NotImplementedException();
  }

  private static void EmitMultiDimWriteLoops_(
      ISourceWriter sw,
      SequenceTarget target,
      string writerName) {
    var sequenceMemberType = target.SequenceTypeInfo;
    var rank = sequenceMemberType.ArrayRank;
    for (var d = 0; d < rank; ++d) {
      sw.EnterBlock($"for (var _d{d} = 0; _d{d} < {target.Target}.GetLength({d}); ++_d{d})");
    }

    SequenceCodegen.EmitElementAlign(
        sw,
        sequenceMemberType.ElementAlignStart,
        writerName,
        target.SelfAccessor);
    var indices = string.Join(", ", System.Linq.Enumerable.Range(0, rank).Select(d => $"_d{d}"));
    var elemExpr = $"{target.Target}[{indices}]";
    ElementCodegen.EmitWriteElementValue(
        sw,
        target.ElementType,
        writerName,
        elemExpr,
        stringDefaultUnspecifiedAsRaw: false,
        selfAccessor: target.SelfAccessor);
    SequenceCodegen.EmitElementAlign(
        sw,
        sequenceMemberType.ElementAlignEnd,
        writerName,
        target.SelfAccessor);

    for (var d = 0; d < rank; ++d) {
      sw.ExitBlock();
    }
  }

  private static bool TryToWriteManyIntoArrayAtOnce_(
      ISourceWriter sw,
      SequenceTarget target,
      string writerName) {
    if (target.HasExplicitTarget ||
        target.SequenceTypeInfo.ElementAlignStart != null ||
        target.SequenceTypeInfo.ElementAlignEnd != null) {
      return false;
    }

    if (!SchemaGeneratorUtil.TryToGetSequenceAsSpan(
            target.SequenceTypeInfo,
            target.Member,
            out var spanText,
            forWrite: true,
            selfAccessor: target.SelfAccessor)) {
      return false;
    }

    if (!SchemaGeneratorUtil.TryGetBulkSpanMethod(
            target.ElementType!,
            out var pluralLabel,
            out var extraFormatArg,
            target.SelfAccessor)) {
      if (target.ElementType is IContainerMemberType {
              BulkStructKind: not parser.BulkStructKind.NONE,
              IsNullable: false,
              IsChild: false,
              IsIndexed: false,
          } bulkElement &&
          target.Kind is SequenceType.MUTABLE_ARRAY
                      or SequenceType.IMMUTABLE_ARRAY
                      or SequenceType.MUTABLE_LIST
                      or SequenceType.MEMORY
                      or SequenceType.READ_ONLY_MEMORY) {
        var spanArg = target.Kind == SequenceType.MUTABLE_ARRAY
            ? $"{spanText}.AsSpan()"
            : spanText;
        if (bulkElement.BulkStructKind == parser.BulkStructKind.MIXED_WIDTH) {
          var loopTarget = target.Kind is SequenceType.MEMORY or SequenceType.READ_ONLY_MEMORY
              ? spanArg
              : target.Target;
          sw.EnterBlock($"if (!{writerName}.IsOppositeEndiannessOfSystem)");
          sw.WriteLine($"{writerName}.WriteUnmanagedStructs({spanArg}, 1);");
          sw.ExitBlock();
          sw.EnterBlock("else");
          sw.EnterBlock($"foreach (var e in {loopTarget})");
          sw.WriteLine($"e.Write({writerName});");
          sw.ExitBlock();
          sw.ExitBlock();
          return true;
        }

        if (bulkElement.BulkFixedEndianness is { } fixedEndian) {
          sw.WriteLine(
              $"{writerName}.WriteFixedEndianUnmanagedStructs({spanArg}, {bulkElement.BulkComponentStride}, {SchemaGeneratorUtil.GetEndiannessName(fixedEndian)});");
        } else {
          sw.WriteLine(
              $"{writerName}.WriteUnmanagedStructs({spanArg}, {bulkElement.BulkComponentStride});");
        }
        return true;
      }

      return false;
    }

    var commaExtra = extraFormatArg != null ? $", {extraFormatArg}" : "";
    sw.WriteLine(
        $"{writerName}.Write{pluralLabel}({spanText}{commaExtra});");
    return true;
  }
}

