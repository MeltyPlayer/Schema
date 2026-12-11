using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.util.symbols;


namespace schema.binary.parser;

internal readonly record struct MemberDecorators(
    BoundAlignStart? AlignStart,
    AlignEndModel? AlignEnd,
    uint? PadStart,
    uint? PadEnd,
    IIfAttribute? If,
    IOffset? Offset,
    IScopedSizeAttribute? ScopedSize,
    string? QueueName,
    bool IsPosition,
    bool IsShared,
    Endianness? Endianness);

internal static class MemberDecoratorParser {
  public static MemberDecorators Parse(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      IBetterSymbol memberBetterSymbol,
      ITypeInfo memberTypeInfo,
      BoundMemberAttributes boundAttributes) {
    var alignStart = boundAttributes.GetAlignStart();
    var alignEnd = boundAttributes.GetAlignEnd();
    var padStart = memberBetterSymbol.GetAttribute<PadStartAttribute>()?.Count;
    var padEnd = memberBetterSymbol.GetAttribute<PadEndAttribute>()?.Count;

    var isPosition = false;
    if (memberBetterSymbol.GetAttribute<RPositionAttribute>() != null) {
      isPosition = true;
      if (memberTypeInfo is not IIntegerTypeInfo {
              IntegerType: SchemaIntegerType.Int64
          }) {
        memberBetterSymbol.ReportDiagnostic(Rules.NotSupported);
      }
    }

    var ifAttribute = boundAttributes.GetIf();
    var offset = ParseOffset_(
        containerBetterSymbol,
        memberBetterSymbol);
    var scopedSizeAttribute = boundAttributes.GetScopedSize();
    var queueName =
        memberBetterSymbol.GetAttribute<WDeferWithinAttribute>()?.Name;
    var isShared = memberBetterSymbol.HasAttribute<SharedReferenceAttribute>();
    var endianness =
        new EndiannessParser().GetEndianness(memberBetterSymbol);

    return new MemberDecorators(
        AlignStart: alignStart,
        AlignEnd: alignEnd,
        PadStart: padStart,
        PadEnd: padEnd,
        If: ifAttribute,
        Offset: offset,
        ScopedSize: scopedSizeAttribute,
        QueueName: queueName,
        IsPosition: isPosition,
        IsShared: isShared,
        Endianness: endianness);
  }

  private static IOffset? ParseOffset_(
      IBetterSymbol<INamedTypeSymbol> containerBetterSymbol,
      IBetterSymbol memberBetterSymbol) {
    var atPositionAttribute =
        (IAtPointerAttribute?) memberBetterSymbol
            .GetAttribute<RAtPointerAttribute>() ??
        memberBetterSymbol.GetAttribute<RAtPointerOrNullAttribute>();
    if (atPositionAttribute == null) {
      return null;
    }

    IChain<IAccessChainNode>? baseChain = null;
    if (!string.IsNullOrWhiteSpace(atPositionAttribute.Base)) {
      AccessChainUtil.TryGetAccessChainForRelativeMember(
          memberBetterSymbol,
          containerBetterSymbol,
          atPositionAttribute.Base!,
          memberBetterSymbol.Name,
          assertOrder: true,
          assertAllUseSchema: false,
          out baseChain);
    }

    if (atPositionAttribute.OffsetName is { } offsetName) {
      SymbolTypeUtil.TryGetMemberRelativeToAnother(
          memberBetterSymbol,
          containerBetterSymbol,
          offsetName,
          memberBetterSymbol.Name,
          true,
          out _,
          out _,
          out var offsetTypeInfo);

      return new OffsetModel(
          offsetName,
          null,
          atPositionAttribute.NullValue,
          baseChain,
          atPositionAttribute.SelfRelative,
          (offsetTypeInfo as IIntegerTypeInfo)?.IntegerType);
    }

    if (atPositionAttribute.ConstOffset is { } constOffset) {
      return new OffsetModel(
          null,
          constOffset,
          atPositionAttribute.NullValue,
          baseChain,
          atPositionAttribute.SelfRelative);
    }

    return null;
  }
}
