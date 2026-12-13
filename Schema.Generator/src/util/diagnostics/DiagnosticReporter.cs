using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;

using schema.binary;


namespace schema.util.diagnostics;

internal class DiagnosticReporter : IDiagnosticReporter {
  private readonly ISymbol symbol_;
  private readonly List<DiagnosticModel> diagnosticModels_;

  public DiagnosticReporter(ISymbol symbol)
      : this(symbol, []) { }

  private DiagnosticReporter(ISymbol symbol,
                             List<DiagnosticModel> diagnosticModels) {
    this.symbol_ = symbol;
    this.diagnosticModels_ = diagnosticModels;
  }

  public IDiagnosticReporter GetSubReporter(ISymbol childSymbol)
    => new DiagnosticReporter(childSymbol, this.diagnosticModels_);

  public void ReportDiagnostic(DiagnosticDescriptor diagnosticDescriptor)
    => this.ReportDiagnostic(this.symbol_, diagnosticDescriptor);

  public void ReportDiagnostic(ISymbol symbol,
                               DiagnosticDescriptor diagnosticDescriptor)
    => this.ReportDiagnosticImpl_(
        DiagnosticModel.ForSymbol(diagnosticDescriptor, symbol));

  public void Report(Rule rule)
    => this.ReportDiagnostic(rule.DiagnosticDescriptor);

  public void Report(ISymbol symbol, Rule rule)
    => this.ReportDiagnostic(symbol, rule.DiagnosticDescriptor);

  public void ReportException(Exception exception)
    => this.ReportDiagnosticImpl_(
        DiagnosticModel.ForException(this.symbol_, exception));

  public void ReportDiagnosticModel(DiagnosticModel model)
    => this.ReportDiagnosticImpl_(model);

  private void ReportDiagnosticImpl_(DiagnosticModel diagnosticModel)
    => this.diagnosticModels_.Add(diagnosticModel);

  public IReadOnlyList<DiagnosticModel> DiagnosticModels
    => this.diagnosticModels_;

  public IReadOnlyList<Diagnostic> Diagnostics
    => this.diagnosticModels_.Select(d => d.ToDiagnostic()).ToArray();
}

internal sealed class NullDiagnosticReporter : IDiagnosticReporter {
  public static readonly NullDiagnosticReporter INSTANCE = new();

  public IDiagnosticReporter GetSubReporter(ISymbol childSymbol) => this;
  public void ReportDiagnostic(DiagnosticDescriptor diagnosticDescriptor) { }
  public void ReportDiagnostic(ISymbol symbol, DiagnosticDescriptor diagnosticDescriptor) { }
  public void Report(Rule rule) { }
  public void Report(ISymbol symbol, Rule rule) { }
  public void ReportException(Exception exception) { }
  public void ReportDiagnosticModel(DiagnosticModel model) { }
  public IReadOnlyList<DiagnosticModel> DiagnosticModels => [];
  public IReadOnlyList<Diagnostic> Diagnostics => [];
}
