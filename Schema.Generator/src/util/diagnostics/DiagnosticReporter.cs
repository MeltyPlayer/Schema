using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

using schema.binary;


namespace schema.util.diagnostics;

internal class DiagnosticReporter : IDiagnosticReporter {
  private readonly ISymbol symbol_;
  private SyntaxNodeAnalysisContext? context_;
  private readonly List<DiagnosticModel> diagnosticModels_;
  private List<DiagnosticModel>? unreportedDiagnosticModels_;

  public DiagnosticReporter(ISymbol symbol,
                            SyntaxNodeAnalysisContext? context = null)
      : this(symbol, context, []) { }

  private DiagnosticReporter(ISymbol symbol,
                             SyntaxNodeAnalysisContext? context,
                             List<DiagnosticModel> diagnosticModels) {
    this.symbol_ = symbol;
    this.context_ = context;
    this.diagnosticModels_ = diagnosticModels;
    this.unreportedDiagnosticModels_ =
        context == null ? [] : null;
  }

  public void WithContext(SyntaxNodeAnalysisContext context) {
    this.context_ = context;

    if (this.unreportedDiagnosticModels_ != null) {
      foreach (var diagnosticModel in this.unreportedDiagnosticModels_) {
        this.context_.Value.ReportDiagnostic(diagnosticModel.ToDiagnostic());
      }

      this.unreportedDiagnosticModels_.Clear();
      this.unreportedDiagnosticModels_ = null;
    }
  }

  public IDiagnosticReporter GetSubReporter(ISymbol childSymbol)
    => new DiagnosticReporter(childSymbol,
                              this.context_,
                              this.diagnosticModels_);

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

  private void ReportDiagnosticImpl_(DiagnosticModel diagnosticModel) {
    this.diagnosticModels_.Add(diagnosticModel);
    if (this.context_ != null) {
      this.context_?.ReportDiagnostic(diagnosticModel.ToDiagnostic());
    } else {
      this.unreportedDiagnosticModels_.Add(diagnosticModel);
    }
  }

  public IReadOnlyList<DiagnosticModel> DiagnosticModels
    => this.diagnosticModels_;

  public IReadOnlyList<Diagnostic> Diagnostics
    => this.diagnosticModels_.Select(d => d.ToDiagnostic()).ToArray();
}
