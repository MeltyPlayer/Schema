using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.diagnostics;
using schema.util.symbols;


namespace schema.binary.validators;

public sealed class EndiannessValidator
    : IContainerValidator, IValueMemberValidator {
  public static readonly Rule CONFLICTING_ENDIANNESS_RULE
      = new(
          "Conflicting endianness attributes",
          "'{0}' specifies multiple conflicting endianness attributes ([BigEndian], [LittleEndian], [Endianness], [BomEndianness]).");

  public static readonly Rule DYNAMIC_ENDIANNESS_INVALID_TARGET_RULE
      = new(
          "[Endianness] dynamic member target must be non-nullable Endianness, bool, or ushort",
          "'{0}' specifies [Endianness(\"{1}\")], whose target member must exist and be non-nullable Endianness, bool, or ushort.");

  public static readonly Rule DYNAMIC_ENDIANNESS_SELF_ORDER_RULE
      = new(
          "Member [Endianness] target must be declared earlier",
          "Member '{0}' uses [Endianness(\"{1}\")], which must be declared before '{0}' or marked [Ignore]/[InjectFromContext].");

  public static readonly Rule BOM_INVALID_VALUE_RULE
      = new(
          "Invalid [BomEndianness] sentinel value",
          "'{0}' specifies a palindromic [BomEndianness] value (high byte equals low byte), which cannot distinguish big- and little-endian byte orders.");

  public static readonly Rule BOM_INVALID_MEMBER_TYPE_RULE
      = new(
          "[BomEndianness] member must be non-nullable Endianness or ushort",
          "Member '{0}' uses [BomEndianness], which requires a non-nullable Endianness or ushort property/field.");

  public static readonly Rule BOM_CANNOT_COMBINE_WITH_FORMAT_OR_WRITE_RULE
      = new(
          "[BomEndianness] cannot be combined with wire format or computed write attributes",
          "Member '{0}' cannot combine [BomEndianness] with [IntegerFormat], [NumberFormat], or computed write attributes.");

  public static readonly Rule BITFIELD_REQUIRES_STATIC_ENDIANNESS_RULE
      = new(
          "[BitFieldSchema] requires static endianness",
          "Type '{0}' uses [BitFieldSchema] and cannot use dynamic [Endianness(nameof(...))] or [BomEndianness].");

  public void Validate(IBetterSymbol<INamedTypeSymbol> containerSymbol) {
    var attrs = containerSymbol.GetAttributes<EndiannessAttribute>().ToArray();
    var hasBom = containerSymbol.HasAttribute<BomEndiannessAttribute>();

    if ((hasBom && attrs.Length > 0) ||
        HasConflictingStaticAttrs_(attrs)) {
      containerSymbol.Report(CONFLICTING_ENDIANNESS_RULE);
    }

    if (containerSymbol.GetAttribute<BomEndiannessAttribute>() is { } bomAttr &&
        IsPalindromicBom_(bomAttr.BigEndianBom)) {
      containerSymbol.Report(BOM_INVALID_VALUE_RULE);
    }

    foreach (var dynAttr in attrs.Where(a => a.IsDynamic)) {
      ValidateDynamicEndianness_(
          containerSymbol,
          containerSymbol,
          attachedMemberName: "",
          dynAttr,
          isContainer: true);
    }
  }

  public void Validate(IBetterSymbol memberSymbol,
                       ITypeInfo? memberTypeInfo,
                       ISchemaValueMember valueMember,
                       BoundMemberAttributes boundAttributes) {
    var attrs = memberSymbol.GetAttributes<EndiannessAttribute>().ToArray();
    if (HasConflictingStaticAttrs_(attrs)) {
      memberSymbol.Report(CONFLICTING_ENDIANNESS_RULE);
    }

    if (memberSymbol.GetAttribute<BomEndiannessAttribute>() is { } bomAttr) {
      if (IsPalindromicBom_(bomAttr.BigEndianBom)) {
        memberSymbol.Report(BOM_INVALID_VALUE_RULE);
      }

      var isValidBomMember =
          memberTypeInfo is { IsNullable: false } &&
          (memberTypeInfo.TypeSymbol.IsType<Endianness>() ||
           memberTypeInfo is IIntegerTypeInfo { IntegerType: IntegerType.UInt16 });
      if (!isValidBomMember) {
        memberSymbol.Report(BOM_INVALID_MEMBER_TYPE_RULE);
      }

      if (memberSymbol.HasAttribute<IntegerFormatAttribute>() ||
          memberSymbol.HasAttribute<NumberFormatAttribute>() ||
          memberSymbol.HasAttribute<WPointerToAttribute>() ||
          memberSymbol.HasAttribute<WPointerToOrNullAttribute>() ||
          memberSymbol.HasAttribute<WSizeOfMemberAttribute>() ||
          memberSymbol.HasAttribute<WSizeOfStreamAttribute>() ||
          memberSymbol.HasAttribute<WSizeOfBasePositionScopeAttribute>() ||
          memberSymbol.HasAttribute<WElementCountOfAttribute>() ||
          memberSymbol.HasAttribute<WSequenceByteCountOfAttribute>() ||
          memberSymbol.HasAttribute<WCharCountOfAttribute>() ||
          memberSymbol.HasAttribute<WStringByteCountOfAttribute>() ||
          memberSymbol.HasAttribute<WHasValueAttribute>() ||
          memberSymbol.HasAttribute<WIsNullAttribute>() ||
          memberSymbol.HasAttribute<WHasValueFlagAttribute>() ||
          memberSymbol.HasAttribute<WIsNullFlagAttribute>()) {
        memberSymbol.Report(BOM_CANNOT_COMBINE_WITH_FORMAT_OR_WRITE_RULE);
      }
    }

    var containerSymbol =
        memberSymbol.SymbolCache.FromType(memberSymbol.Symbol.ContainingType);
    foreach (var dynAttr in attrs.Where(a => a.IsDynamic)) {
      ValidateDynamicEndianness_(
          containerSymbol,
          memberSymbol,
          attachedMemberName: memberSymbol.Name,
          dynAttr,
          isContainer: false);
    }
  }

  private static bool HasConflictingStaticAttrs_(EndiannessAttribute[] attrs) {
    if (attrs.Length <= 1) {
      return false;
    }

    var hasDynamic = attrs.Any(a => a.IsDynamic);
    var hasStatic = attrs.Any(a => !a.IsDynamic);
    if (hasDynamic && hasStatic) {
      return true;
    }

    if (attrs.Count(a => a.IsDynamic) > 1 &&
        attrs.Where(a => a.IsDynamic).Select(a => a.MemberName).Distinct().Count() > 1) {
      return true;
    }

    return !hasDynamic && attrs.Select(a => a.Endianness).Distinct().Count() > 1;
  }

  private static bool IsPalindromicBom_(ushort bom)
    => (bom >> 8) == (bom & 0xFF);

  private static void ValidateDynamicEndianness_(
      IBetterSymbol<INamedTypeSymbol> containerSymbol,
      IBetterSymbol reporterSymbol,
      string attachedMemberName,
      EndiannessAttribute attr,
      bool isContainer) {
    if (string.IsNullOrWhiteSpace(attr.MemberName)) {
      ReportTwoArgs_(
          reporterSymbol,
          DYNAMIC_ENDIANNESS_INVALID_TARGET_RULE,
          reporterSymbol.Name,
          attr.MemberName ?? "");
      return;
    }

    if (!EndiannessParser.TryResolveDynamicTarget(
            NullDiagnosticReporter.INSTANCE,
            containerSymbol,
            attr.MemberName!,
            attachedMemberName,
            out var chain,
            out var targetSym,
            out var targetTypeSym,
            out _,
            out _,
            out _,
            out var isSelfSerialized)) {
      ReportTwoArgs_(
          reporterSymbol,
          DYNAMIC_ENDIANNESS_INVALID_TARGET_RULE,
          reporterSymbol.Name,
          attr.MemberName!);
      return;
    }

    if (targetTypeSym == null ||
        targetTypeSym.NullableAnnotation == NullableAnnotation.Annotated ||
        targetTypeSym.IsType(typeof(System.Nullable<>)) ||
        (targetSym != null &&
         targetSym.HasAttribute<IgnoreAttribute>() &&
         !targetSym.HasAttribute<InjectFromContextAttribute>() &&
         parser.ReadNewParser.AnalyzePreMemberParse(containerSymbol.TypedSymbol).UsesReadNewConstruction)) {
      ReportTwoArgs_(
          reporterSymbol,
          DYNAMIC_ENDIANNESS_INVALID_TARGET_RULE,
          reporterSymbol.Name,
          attr.MemberName!);
      return;
    }

    if (!isContainer && isSelfSerialized && targetSym != null) {
      var targetIdx = -1;
      var selfIdx = -1;
      var idx = 0;
      foreach (var m in containerSymbol.TypedSymbol.GetInstanceMembers()) {
        if (m.Name == targetSym.Name) {
          targetIdx = idx;
        }
        if (m.Name == attachedMemberName) {
          selfIdx = idx;
        }
        idx++;
      }

      if (targetIdx < 0 || selfIdx < 0 || targetIdx >= selfIdx) {
        ReportTwoArgs_(
            reporterSymbol,
            DYNAMIC_ENDIANNESS_SELF_ORDER_RULE,
            reporterSymbol.Name,
            attr.MemberName!);
      }
    }
  }

  private static void ReportTwoArgs_(
      IBetterSymbol reporter,
      Rule rule,
      string arg0,
      string arg1)
    => reporter.ReportDiagnosticModel(DiagnosticModel.Create(
        rule.DiagnosticDescriptor,
        reporter.Symbol.Locations.FirstOrDefault(),
        arg0,
        arg1));
}
