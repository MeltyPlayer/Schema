using Microsoft.CodeAnalysis;


namespace schema.binary;

public static partial class Rules {
  public static readonly DiagnosticDescriptor DependentMustComeAfterSource
      = Rules.CreateDiagnosticDescriptor(
          "Field must come after what it is dependent on",
          "Field '{0}' is dependent on another field, and therefore must come after it.");

  public static readonly DiagnosticDescriptor SourceMustBePrivate
      = Rules.CreateDiagnosticDescriptor(
          "Source must be private",
          "Source field '{0}' must be private or have a private setter, because it should never be used outside of read time.");

  public static readonly DiagnosticDescriptor AllMembersInChainMustUseSchema
      = Rules.CreateDiagnosticDescriptor(
          "All members in chain must use schema",
          "All members in chain must use schema.");

  public static readonly DiagnosticDescriptor
      ExternalContainerRequiresTrackMemberScopes =
          Rules.CreateDiagnosticDescriptor(
              "External container requires [TrackMemberScopes]",
              "External container type '{0}' must be annotated with [TrackMemberScopes] to target nested members across assemblies.");
}