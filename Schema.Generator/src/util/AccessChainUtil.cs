using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

using Microsoft.CodeAnalysis;

using schema.binary.attributes;
using schema.binary.parser;
using schema.util.asserts;
using schema.util.data;
using schema.util.diagnostics;
using schema.util.generators;
using schema.util.symbols;


namespace schema.binary;

public interface IChain<out T> {
  T Root { get; }
  T Target { get; }

  IReadOnlyList<T> RootToTarget { get; }
  int ParentScopeHops { get; }
  string Path { get; }
  string RawPath { get; }
}

public interface IAccessChainNode {
  string ContainerTypeKey { get; }
  string MemberName { get; }
  bool IsNullable { get; }
  bool IsOrderValid { get; }
}

internal static class AccessChainUtil {
  public static bool TryGetAccessChainForRelativeMember(
      IDiagnosticReporter diagnosticReporter,
      IBetterSymbol<INamedTypeSymbol> containerSymbol,
      string otherMemberPath,
      string thisMemberName,
      bool assertOrder,
      bool assertAllUseSchema,
      out IChain<IAccessChainNode> chain)
    => TryGetAccessChainForRelativeMember(
        diagnosticReporter,
        containerSymbol,
        otherMemberPath,
        thisMemberName,
        assertOrder,
        assertAllUseSchema,
        out chain,
        out _,
        out _,
        out _);

  public static bool TryGetAccessChainForRelativeMember(
      IDiagnosticReporter diagnosticReporter,
      IBetterSymbol<INamedTypeSymbol> containerSymbol,
      string otherMemberPath,
      string thisMemberName,
      bool assertOrder,
      bool assertAllUseSchema,
      out IChain<IAccessChainNode> chain,
      out IBetterSymbol targetMemberSymbol,
      out ITypeSymbol targetMemberTypeSymbol,
      out ITypeInfo targetMemberTypeInfo) {
    var nodes = new List<IAccessChainNode>();
    var nodeDetails = new List<(string MemberName,
                                bool IsOrderValid,
                                bool HasBinarySchema,
                                bool IsSkipped,
                                LocationModel Location,
                                string? MissingTrackScopesContainerName)>();
    var upDownStack = new UpDownStack<string>();
    if (!TryGetAccessChainForRelativeMemberImpl_(
            diagnosticReporter,
            containerSymbol,
            containerSymbol.TypedSymbol.ContainingAssembly,
            otherMemberPath,
            thisMemberName,
            assertOrder,
            upDownStack,
            nodes,
            nodeDetails,
            true,
            null!,
            out var path,
            out targetMemberSymbol,
            out targetMemberTypeSymbol,
            out targetMemberTypeInfo)) {
      chain = null!;
      return false;
    }

    var parentScopeHops = upDownStack.Count(n => n is IUpStackNode<string>);

    if (assertOrder) {
      var rootDetail = nodeDetails[0];
      foreach (var detail in nodeDetails) {
        if (!detail.IsOrderValid && !detail.IsSkipped) {
          diagnosticReporter.ReportDiagnosticModel(
              DiagnosticModel.Create(
                  Rules.DependentMustComeAfterSource,
                  rootDetail.Location,
                  rootDetail.MemberName));
        }
      }
    }

    if (assertAllUseSchema) {
      var rootDetail = nodeDetails[0];
      foreach (var detail in nodeDetails) {
        if (!detail.HasBinarySchema) {
          diagnosticReporter.ReportDiagnosticModel(
              DiagnosticModel.Create(
                  Rules.AllMembersInChainMustUseSchema,
                  detail.Location,
                  detail.MemberName));
        } else if (detail.MissingTrackScopesContainerName is { } missingTrackName) {
          diagnosticReporter.ReportDiagnosticModel(
              DiagnosticModel.Create(
                  Rules.ExternalContainerRequiresTrackMemberScopes,
                  rootDetail.Location,
                  missingTrackName));
        }
      }
    }

    chain = new AccessChain(
        nodes.ToEquatableArray(),
        parentScopeHops,
        path,
        otherMemberPath);
    return true;
  }

  private static bool TryGetMemberInContainer_(
      IDiagnosticReporter? diagnosticReporter,
      IBetterSymbol<ITypeSymbol> containerSymbol,
      ISymbol diagnosticAnchor,
      string memberName,
      out IBetterSymbol memberSymbol,
      out ITypeSymbol memberTypeSymbol,
      out ITypeInfo memberTypeInfo
  ) {
    if (!containerSymbol.TryGetMember(memberName, out memberSymbol)) {
      diagnosticReporter?.ReportDiagnosticModel(
          DiagnosticModel.Create(
              Rules.SymbolException,
              diagnosticAnchor.Locations.FirstOrDefault(),
              $"Expected to find member \"{memberName}\" in container {containerSymbol.Name}",
              ""));
      memberTypeSymbol = null!;
      memberTypeInfo = null!;
      return false;
    }

    if (!TypeInfoParser.Instance.ParseMember(memberSymbol.Symbol,
                                             out memberTypeSymbol,
                                             out memberTypeInfo)
                                             .Equals(TypeInfoParser.ParseStatus.SUCCESS) ||
        memberTypeSymbol == null ||
        memberTypeInfo == null) {
      diagnosticReporter?.ReportDiagnosticModel(
          DiagnosticModel.Create(
              Rules.SymbolException,
              diagnosticAnchor.Locations.FirstOrDefault(),
              $"Member \"{memberName}\" in container {containerSymbol.Name} has an unsupported member kind or type.",
              ""));
      memberTypeSymbol = null!;
      memberTypeInfo = null!;
      return false;
    }

    return true;
  }

  private static bool TryGetAccessChainForRelativeMemberImpl_(
      IDiagnosticReporter? diagnosticReporter,
      IBetterSymbol<INamedTypeSymbol> containerSymbol,
      IAssemblySymbol? rootAssembly,
      string otherMemberPath,
      string thisMemberName,
      bool assertOrder,
      IUpDownStack<string> upDownStack,
      List<IAccessChainNode> nodes,
      List<(string MemberName, bool IsOrderValid, bool HasBinarySchema, bool IsSkipped, LocationModel Location, string? MissingTrackScopesContainerName)> nodeDetails,
      bool isRoot,
      string prevMemberName,
      out string totalPathText,
      out IBetterSymbol targetMemberSymbol,
      out ITypeSymbol targetMemberTypeSymbol,
      out ITypeInfo targetMemberTypeInfo
  ) {
    var containerKey = containerSymbol.TypedSymbol.GetFullyQualifiedKey();
    var containerHasBinarySchema =
        containerSymbol.Symbol.HasAttribute<BinarySchemaAttribute>();
    var isExternalWithoutTrackScopes =
        !isRoot &&
        containerHasBinarySchema &&
        rootAssembly != null &&
        !SymbolEqualityComparer.Default.Equals(
            containerSymbol.TypedSymbol.ContainingAssembly,
            rootAssembly) &&
        !containerSymbol.Symbol.HasAttribute<TrackMemberScopesAttribute>() &&
        !containerSymbol.TypedSymbol.OriginalDefinition
                        .HasAttribute<TrackMemberScopesAttribute>();
    var missingTrackContainerName = isExternalWithoutTrackScopes
        ? containerSymbol.Name
        : null;

    ISymbol errorAnchor = containerSymbol.Symbol;
    if (isRoot) {
      if (!string.IsNullOrEmpty(thisMemberName)) {
        if (!AccessChainUtil.TryGetMemberInContainer_(
                diagnosticReporter,
                containerSymbol,
                containerSymbol.Symbol,
                thisMemberName,
                out var rootSymbol,
                out _,
                out var rootTypeInfo)) {
          totalPathText = "";
          targetMemberSymbol = null!;
          targetMemberTypeSymbol = null!;
          targetMemberTypeInfo = null!;
          return false;
        }

        errorAnchor = rootSymbol.Symbol;
        nodes.Add(new AccessChainNode(
            containerKey,
            rootSymbol.Name,
            rootTypeInfo?.IsNullable ?? false,
            true));
        nodeDetails.Add((
            rootSymbol.Name,
            true,
            containerHasBinarySchema,
            IsMemberSkipped_(containerSymbol.TypedSymbol, rootSymbol.Symbol),
            LocationModel.FromLocation(rootSymbol.Symbol.Locations.FirstOrDefault()),
            null));
      }

      prevMemberName = thisMemberName;
    }

    // Gets next child in chain.
    var periodIndex = otherMemberPath.IndexOf('.');
    var steppingIntoNewContainer = periodIndex != -1;
    var currentMemberName = steppingIntoNewContainer
        ? otherMemberPath.Substring(0, periodIndex)
        : otherMemberPath;

    if (!AccessChainUtil.TryGetMemberInContainer_(
            diagnosticReporter,
            containerSymbol,
            errorAnchor,
            currentMemberName,
            out var memberSymbol,
            out var memberTypeSymbol,
            out var memberTypeInfo)) {
      totalPathText = "";
      targetMemberSymbol = null!;
      targetMemberTypeSymbol = null!;
      targetMemberTypeInfo = null!;
      return false;
    }

    if (steppingIntoNewContainer && memberTypeInfo is ITupleTypeInfo) {
      totalPathText = "";
      targetMemberSymbol = null!;
      targetMemberTypeSymbol = null!;
      targetMemberTypeInfo = null!;
      return false;
    }

    var comesAfter = true;
    // Asserts that we're not referencing something that comes before the
    // current member.
    if (assertOrder &&
        upDownStack.Count == 0 &&
        !string.IsNullOrEmpty(thisMemberName)) {
      var members = containerSymbol.TypedSymbol.GetInstanceMembers();
      var membersAndIndices =
          members.Select((member, index) => (member, index)).ToArray();
      var indexOfThisMember = membersAndIndices
                              .Last(memberAndIndex =>
                                        memberAndIndex.member.Name ==
                                        thisMemberName)
                              .index;
      var indexOfOtherMember = membersAndIndices
                               .Last(memberAndIndex =>
                                         memberAndIndex.member.Name ==
                                         currentMemberName)
                               .index;

      if (indexOfThisMember < indexOfOtherMember) {
        comesAfter = false;
      }
    }

    nodes.Add(new AccessChainNode(
        containerKey,
        memberSymbol.Name,
        memberTypeInfo?.IsNullable ?? false,
        comesAfter));
    nodeDetails.Add((
        memberSymbol.Name,
        comesAfter,
        containerHasBinarySchema,
        IsMemberSkipped_(containerSymbol.TypedSymbol, memberSymbol.Symbol),
        LocationModel.FromLocation(memberSymbol.Symbol.Locations.FirstOrDefault()),
        missingTrackContainerName));

    // Ensures we didn't ultimately reach the same member as this.
    if (assertOrder &&
        upDownStack.Count == 0 &&
        currentMemberName == thisMemberName &&
        !steppingIntoNewContainer) {
      diagnosticReporter?.ReportDiagnosticModel(
          DiagnosticModel.Create(
              Rules.SymbolException,
              memberSymbol.Symbol.Locations.FirstOrDefault(),
              $"Expected to find '{currentMemberName}' relative to '{thisMemberName}' in '{containerSymbol.Name}', but they're the same!",
              ""));
      totalPathText = "";
      targetMemberSymbol = null!;
      targetMemberTypeSymbol = null!;
      targetMemberTypeInfo = null!;
      return false;
    }

    if (currentMemberName == nameof(IChildOf<IBinaryConvertible>.Parent) &&
        containerSymbol.TypedSymbol.IsChild(out _)) {
      upDownStack.PushUpFrom(prevMemberName);
    } else {
      upDownStack.PushDownTo(currentMemberName);
    }

    // Steps down into next chain or returns.
    if (steppingIntoNewContainer) {
      if (memberTypeSymbol is not INamedTypeSymbol nextContainerSymbol) {
        diagnosticReporter?.ReportDiagnosticModel(
            DiagnosticModel.Create(
                Rules.SymbolException,
                memberSymbol.Symbol.Locations.FirstOrDefault(),
                $"Expected member '{currentMemberName}' in container '{containerSymbol.Name}' to be a named type to traverse '{otherMemberPath}'.",
                ""));
        totalPathText = "";
        targetMemberSymbol = null!;
        targetMemberTypeSymbol = null!;
        targetMemberTypeInfo = null!;
        return false;
      }

      var subMemberPath = otherMemberPath.Substring(periodIndex + 1);
      return TryGetAccessChainForRelativeMemberImpl_(
          diagnosticReporter,
          containerSymbol.SymbolCache.FromType(
              nextContainerSymbol,
              diagnosticReporter!),
          rootAssembly,
          subMemberPath,
          thisMemberName,
          assertOrder,
          upDownStack,
          nodes,
          nodeDetails,
          false,
          currentMemberName,
          out totalPathText,
          out targetMemberSymbol,
          out targetMemberTypeSymbol,
          out targetMemberTypeInfo);
    }

    targetMemberSymbol = memberSymbol;
    targetMemberTypeSymbol = memberTypeSymbol;
    targetMemberTypeInfo = memberTypeInfo;

    // Gathers the path to the node
    var totalPath = new StringBuilder();
    foreach (var node in upDownStack.Reverse()) {
      if (node is IDownStackNode<string> downStackNode) {
        if (totalPath.Length > 0) {
          totalPath.Append(".");
        }

        totalPath.Append(downStackNode.ToValue);
      }
    }

    totalPathText = totalPath.ToString();
    return true;
  }

  private static bool IsMemberSkipped_(
      INamedTypeSymbol ownerType,
      ISymbol symbol)
    => symbol.IsSkippedSchemaMember(ownerType);

  public sealed record AccessChain(
      EquatableArray<IAccessChainNode> RootToTargetNodes,
      int ParentScopeHops,
      string Path,
      string RawPath) : IChain<IAccessChainNode> {
    public IAccessChainNode Root => this.RootToTargetNodes[0];
    public IAccessChainNode Target
      => this.RootToTargetNodes[this.RootToTargetNodes.Count - 1];
    public IReadOnlyList<IAccessChainNode> RootToTarget
      => this.RootToTargetNodes;
  }

  public sealed record AccessChainNode(
      string ContainerTypeKey,
      string MemberName,
      bool IsNullable,
      bool IsOrderValid) : IAccessChainNode;
}
