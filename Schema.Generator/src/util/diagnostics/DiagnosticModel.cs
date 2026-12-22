using System;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

using schema.binary;
using schema.util.generators;

namespace schema.util.diagnostics;

/// <summary>
/// Value-equatable representation of a source <see cref="Location"/> that does not pin a <see cref="SyntaxTree"/>.
/// </summary>
public readonly record struct LocationModel(
    string FilePath,
    TextSpan TextSpan,
    LinePositionSpan LineSpan) {
  public static readonly LocationModel None = new("", default, default);

  public static LocationModel FromLocation(Location? location) {
    if (location is not { IsInSource: true, SourceTree: { } tree }) {
      return None;
    }

    return new LocationModel(tree.FilePath,
                             location.SourceSpan,
                             location.GetLineSpan().Span);
  }

  public Location ToLocation()
    => string.IsNullOrEmpty(this.FilePath)
        ? Location.None
        : Location.Create(this.FilePath, this.TextSpan, this.LineSpan);
}

/// <summary>
/// Value-equatable diagnostic payload for incremental generator pipelines.
/// </summary>
public sealed record DiagnosticModel(
    DiagnosticDescriptor Descriptor,
    LocationModel Location,
    EquatableArray<string> MessageArgs) {
  public static DiagnosticModel Create(
      DiagnosticDescriptor descriptor,
      LocationModel location,
      params string[] messageArgs)
    => new(descriptor,
           location,
           messageArgs.ToEquatableArray());

  public static DiagnosticModel Create(
      DiagnosticDescriptor descriptor,
      Location? location,
      params string[] messageArgs)
    => new(descriptor,
           LocationModel.FromLocation(location),
           messageArgs.ToEquatableArray());

  public static DiagnosticModel ForSymbol(
      DiagnosticDescriptor descriptor,
      ISymbol symbol,
      params string[] messageArgs)
    => Create(descriptor,
              symbol.Locations.FirstOrDefault(),
              messageArgs.Length > 0 ? messageArgs : [symbol.Name]);

  public static DiagnosticModel ForException(
      ISymbol symbol,
      Exception exception)
    => Create(
        Rules.SymbolException,
        symbol.Locations.FirstOrDefault(),
        exception.Message,
        exception.StackTrace?.Replace("\r\n", "").Replace("\n", "") ?? "");

  public Diagnostic ToDiagnostic()
    => Diagnostic.Create(
        this.Descriptor,
        this.Location.ToLocation(),
        this.MessageArgs.Count == 0
            ? Array.Empty<object?>()
            : this.MessageArgs.ToArray<object?>());
}
