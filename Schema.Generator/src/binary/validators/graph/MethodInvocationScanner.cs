using System.Collections.Generic;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

using schema.util.symbols;


namespace schema.binary.validators;

/// <summary>Scans method bodies for manual queue, position scope, and provide/inject calls.</summary>
internal static class MethodInvocationScanner {
  public static void ScanMethodInvocations(
      IMethodSymbol methodSymbol,
      int methodOrdinal,
      Compilation compilation,
      ref bool hasPositionOriginBoundary,
      List<SchemaKeyModel> usedDeferred,
      List<SchemaKeyModel> emitDeferred,
      List<DeferredSectionEntry> usedDeferredEntries,
      List<DeferredSectionEntry> emitDeferredEntries,
      List<MarkedLabelEntry> markedLabels,
      List<LabelPointerEntry> labelPointers,
      HashSet<string> containerProvidedKeys,
      List<RequiredInjectEntry> requiredInjects) {
    foreach (var syntaxRef in methodSymbol.DeclaringSyntaxReferences) {
      var syntax = syntaxRef.GetSyntax();
      if (!compilation.SyntaxTrees.Contains(syntax.SyntaxTree)) {
        continue;
      }

      var semanticModel = compilation.GetSemanticModel(syntax.SyntaxTree);
      foreach (var invocation in syntax.DescendantNodes().OfType<InvocationExpressionSyntax>()) {
        if (!CouldBeTrackedInvocation_(invocation)) {
          continue;
        }

        var invokedMethod = semanticModel.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
        if (invokedMethod == null ||
            !IsReaderWriterOrProvidedType_(invokedMethod.ContainingType)) {
          continue;
        }

        switch (invokedMethod.Name) {
          case nameof(IBasePositionScopeStack.PushBasePositionScope): {
            hasPositionOriginBoundary = true;
            break;
          }
          case nameof(IBinaryWriter.DeferTo): {
            if (invocation.ArgumentList.Arguments.Count >= 1 &&
                SchemaKeyParser.TryParseInvocationArgument(
                    invocation.ArgumentList.Arguments[0].Expression,
                    semanticModel,
                    out var secKey)) {
              AddUniqueKey_(usedDeferred, secKey);
              usedDeferredEntries.Add(new DeferredSectionEntry(secKey, methodOrdinal, RequiresEmitAfter: true));
            }
            break;
          }
          case nameof(IBinaryWriter.PopAndEmitDeferredScope): {
            if (invocation.ArgumentList.Arguments.Count >= 1 &&
                SchemaKeyParser.TryParseInvocationArgument(
                    invocation.ArgumentList.Arguments[0].Expression,
                    semanticModel,
                    out var secKey)) {
              AddUniqueKey_(emitDeferred, secKey);
              emitDeferredEntries.Add(new DeferredSectionEntry(secKey, int.MaxValue));
            }
            break;
          }
          case nameof(IBinaryWriter.MarkLabel): {
            if (invocation.ArgumentList.Arguments.Count >= 1 &&
                SchemaKeyParser.TryParseInvocationArgument(
                    invocation.ArgumentList.Arguments[0].Expression,
                    semanticModel,
                    out var lblKey)) {
              markedLabels.Add(new MarkedLabelEntry(
                  lblKey,
                  methodSymbol.Name,
                  isConditional: false,
                  methodOrdinal,
                  schema.util.diagnostics.LocationModel.FromLocation(invocation.GetLocation())));
            }
            break;
          }
          case nameof(IBinaryWriter.WritePointerToDeferred):
          case nameof(IBinaryWriter.WritePointerToDeferredOrNull):
          case nameof(IBinaryWriter.WritePointerToDeferredRelativeToSelf):
          case nameof(IBinaryWriter.WritePointerToDeferredOrNullRelativeToSelf):
          case nameof(IBinaryWriter.WritePointerToDeferredRelativeToMember):
          case nameof(IBinaryWriter.WritePointerToDeferredOrNullRelativeToMember): {
            var args = invocation.ArgumentList.Arguments;
            if (args.Count >= 2 &&
                SchemaKeyParser.TryParseInvocationArgument(args[1].Expression, semanticModel, out var defKey)) {
              AddUniqueKey_(usedDeferred, defKey);
              usedDeferredEntries.Add(new DeferredSectionEntry(defKey, methodOrdinal, RequiresEmitAfter: false));
            }
            break;
          }
          case nameof(IBinaryWriter.WritePointerToDeferredRelativeToDeferred):
          case nameof(IBinaryWriter.WritePointerToDeferredOrNullRelativeToDeferred): {
            var args = invocation.ArgumentList.Arguments;
            if (args.Count >= 2 &&
                SchemaKeyParser.TryParseInvocationArgument(args[1].Expression, semanticModel, out var defKey)) {
              AddUniqueKey_(usedDeferred, defKey);
              usedDeferredEntries.Add(new DeferredSectionEntry(defKey, methodOrdinal, RequiresEmitAfter: false));
            }
            if (args.Count >= 3 &&
                SchemaKeyParser.TryParseInvocationArgument(args[2].Expression, semanticModel, out var baseDefKey)) {
              AddUniqueKey_(usedDeferred, baseDefKey);
              usedDeferredEntries.Add(new DeferredSectionEntry(baseDefKey, methodOrdinal, RequiresEmitAfter: false));
            }
            break;
          }
          case nameof(IBinaryWriter.WritePointerToDeferredRelativeToLabel):
          case nameof(IBinaryWriter.WritePointerToDeferredOrNullRelativeToLabel): {
            var args = invocation.ArgumentList.Arguments;
            if (args.Count >= 2 &&
                SchemaKeyParser.TryParseInvocationArgument(args[1].Expression, semanticModel, out var defKey)) {
              AddUniqueKey_(usedDeferred, defKey);
              usedDeferredEntries.Add(new DeferredSectionEntry(defKey, methodOrdinal, RequiresEmitAfter: false));
            }
            if (args.Count >= 3 &&
                SchemaKeyParser.TryParseInvocationArgument(args[2].Expression, semanticModel, out var baseLblKey)) {
              labelPointers.Add(new LabelPointerEntry(
                  baseLblKey,
                  methodSymbol.Name,
                  isNullable: false,
                  isBaseLabel: true,
                  methodOrdinal,
                  schema.util.diagnostics.LocationModel.FromLocation(invocation.GetLocation())));
            }
            break;
          }
          case nameof(IBinaryWriter.WritePointerToMemberRelativeToDeferred): {
            var args = invocation.ArgumentList.Arguments;
            if (args.Count >= 4 &&
                SchemaKeyParser.TryParseInvocationArgument(args[3].Expression, semanticModel, out var baseDefKey)) {
              AddUniqueKey_(usedDeferred, baseDefKey);
              usedDeferredEntries.Add(new DeferredSectionEntry(baseDefKey, methodOrdinal, RequiresEmitAfter: false));
            }
            break;
          }
          case nameof(IBinaryWriter.WritePointerToMemberRelativeToLabel): {
            var args = invocation.ArgumentList.Arguments;
            if (args.Count >= 4 &&
                SchemaKeyParser.TryParseInvocationArgument(args[3].Expression, semanticModel, out var baseLblKey)) {
              labelPointers.Add(new LabelPointerEntry(
                  baseLblKey,
                  methodSymbol.Name,
                  isNullable: false,
                  isBaseLabel: true,
                  methodOrdinal,
                  schema.util.diagnostics.LocationModel.FromLocation(invocation.GetLocation())));
            }
            break;
          }
          case nameof(IBinaryWriter.WritePointerToLabel):
          case nameof(IBinaryWriter.WritePointerToLabelOrNull):
          case nameof(IBinaryWriter.WritePointerToLabelRelativeToSelf):
          case nameof(IBinaryWriter.WritePointerToLabelOrNullRelativeToSelf):
          case nameof(IBinaryWriter.WritePointerToLabelRelativeToMember):
          case nameof(IBinaryWriter.WritePointerToLabelOrNullRelativeToMember): {
            var args = invocation.ArgumentList.Arguments;
            if (args.Count >= 2 &&
                SchemaKeyParser.TryParseInvocationArgument(args[1].Expression, semanticModel, out var lblKey)) {
              var isNullPtr = invokedMethod.Name.Contains("OrNull");
              labelPointers.Add(new LabelPointerEntry(
                  lblKey,
                  methodSymbol.Name,
                  isNullable: isNullPtr,
                  isBaseLabel: false,
                  methodOrdinal,
                  schema.util.diagnostics.LocationModel.FromLocation(invocation.GetLocation())));
            }
            break;
          }
          case nameof(IBinaryWriter.WritePointerToLabelRelativeToDeferred):
          case nameof(IBinaryWriter.WritePointerToLabelOrNullRelativeToDeferred): {
            var args = invocation.ArgumentList.Arguments;
            if (args.Count >= 2 &&
                SchemaKeyParser.TryParseInvocationArgument(args[1].Expression, semanticModel, out var lblKey)) {
              var isNullPtr = invokedMethod.Name.Contains("OrNull");
              labelPointers.Add(new LabelPointerEntry(
                  lblKey,
                  methodSymbol.Name,
                  isNullable: isNullPtr,
                  isBaseLabel: false,
                  methodOrdinal,
                  schema.util.diagnostics.LocationModel.FromLocation(invocation.GetLocation())));
            }
            if (args.Count >= 3 &&
                SchemaKeyParser.TryParseInvocationArgument(args[2].Expression, semanticModel, out var baseDefKey)) {
              AddUniqueKey_(usedDeferred, baseDefKey);
              usedDeferredEntries.Add(new DeferredSectionEntry(baseDefKey, methodOrdinal, RequiresEmitAfter: false));
            }
            break;
          }
          case nameof(IBinaryWriter.WritePointerToLabelRelativeToLabel):
          case nameof(IBinaryWriter.WritePointerToLabelOrNullRelativeToLabel): {
            var args = invocation.ArgumentList.Arguments;
            if (args.Count >= 2 &&
                SchemaKeyParser.TryParseInvocationArgument(args[1].Expression, semanticModel, out var lblKey)) {
              var isNullPtr = invokedMethod.Name.Contains("OrNull");
              labelPointers.Add(new LabelPointerEntry(
                  lblKey,
                  methodSymbol.Name,
                  isNullable: isNullPtr,
                  isBaseLabel: false,
                  methodOrdinal,
                  schema.util.diagnostics.LocationModel.FromLocation(invocation.GetLocation())));
            }
            if (args.Count >= 3 &&
                SchemaKeyParser.TryParseInvocationArgument(args[2].Expression, semanticModel, out var baseLblKey)) {
              labelPointers.Add(new LabelPointerEntry(
                  baseLblKey,
                  methodSymbol.Name,
                  isNullable: false,
                  isBaseLabel: true,
                  methodOrdinal,
                  schema.util.diagnostics.LocationModel.FromLocation(invocation.GetLocation())));
            }
            break;
          }
          case nameof(IProvidedStack.PushProvided): {
            var args = invocation.ArgumentList.Arguments;
            if (args.Count >= 1) {
              ITypeSymbol? provideType = null;
              if (args.Count >= 2 &&
                  args[1].Expression is TypeOfExpressionSyntax typeOfExpr) {
                provideType = semanticModel.GetTypeInfo(typeOfExpr.Type).Type;
              }
              provideType ??= semanticModel.GetTypeInfo(args[0].Expression).Type;
              if (provideType != null) {
                SchemaTypeGraphExtractor.CollectExportedKeys(
                    provideType,
                    containerProvidedKeys);
              }
            }
            break;
          }
          case nameof(IProvidedStack.PushProvidedKeyed): {
            var args = invocation.ArgumentList.Arguments;
            if (args.Count >= 3 &&
                SchemaKeyParser.TryParseInvocationArgument(
                    args[2].Expression,
                    semanticModel,
                    out var key)) {
              ITypeSymbol? provideType = null;
              if (args[1].Expression is TypeOfExpressionSyntax typeOfExpr) {
                provideType = semanticModel.GetTypeInfo(typeOfExpr.Type).Type;
              }
              provideType ??= semanticModel.GetTypeInfo(args[0].Expression).Type;
              if (provideType != null) {
                SchemaTypeGraphExtractor.CollectExportedKeys(
                    provideType,
                    containerProvidedKeys,
                    key: key);
              }
            }
            break;
          }
          case nameof(IProvidedStack.GetProvided): {
            var args = invocation.ArgumentList.Arguments;
            if (invokedMethod.TypeArguments.Length >= 1) {
              var reqType = invokedMethod.TypeArguments[0].WithNullableAnnotation(
                  NullableAnnotation.None);
              if (args.Count == 0 && invokedMethod.TypeArguments.Length == 1) {
                requiredInjects.Add(new RequiredInjectEntry(
                    reqType.GetFullyQualifiedKey(),
                    methodSymbol.Name,
                    reqType.Name,
                    AllowSelfProvide: true,
                    MemberOrdinal: methodOrdinal));
              } else if (args.Count == 1 &&
                         SchemaKeyParser.TryParseInvocationArgument(
                             args[0].Expression,
                             semanticModel,
                             out var injectKey)) {
                requiredInjects.Add(new RequiredInjectEntry(
                    SchemaKeyParser.FormatPartitionedProvideKey(
                        reqType.GetFullyQualifiedKey(),
                        injectKey),
                    methodSymbol.Name,
                    $"{reqType.Name} [Key={injectKey.FormatForDisplay()}]",
                    AllowSelfProvide: true,
                    MemberOrdinal: methodOrdinal));
              }
            }
            break;
          }
        }
      }
    }
  }

  private static void AddUniqueKey_(
      List<SchemaKeyModel> list,
      SchemaKeyModel key) {
    var canonical = key.CanonicalKey;
    foreach (var existing in list) {
      if (existing.CanonicalKey == canonical) {
        return;
      }
    }
    list.Add(key);
  }

  private static bool CouldBeTrackedInvocation_(InvocationExpressionSyntax invocation) {
    var methodName = invocation.Expression switch {
        MemberAccessExpressionSyntax mae => mae.Name.Identifier.ValueText,
        MemberBindingExpressionSyntax mbe => mbe.Name.Identifier.ValueText,
        IdentifierNameSyntax ins => ins.Identifier.ValueText,
        GenericNameSyntax gns => gns.Identifier.ValueText,
        _ => null,
    };

    return methodName is nameof(IBasePositionScopeStack.PushBasePositionScope)
                      or nameof(IBinaryWriter.DeferTo)
                      or nameof(IBinaryWriter.PopAndEmitDeferredScope)
                      or nameof(IBinaryWriter.MarkLabel)
                      or nameof(IBinaryWriter.WritePointerToLabel)
                      or nameof(IBinaryWriter.WritePointerToLabelOrNull)
                      or nameof(IBinaryWriter.WritePointerToLabelRelativeToSelf)
                      or nameof(IBinaryWriter.WritePointerToLabelOrNullRelativeToSelf)
                      or nameof(IBinaryWriter.WritePointerToLabelRelativeToMember)
                      or nameof(IBinaryWriter.WritePointerToLabelOrNullRelativeToMember)
                      or nameof(IBinaryWriter.WritePointerToLabelRelativeToDeferred)
                      or nameof(IBinaryWriter.WritePointerToLabelOrNullRelativeToDeferred)
                      or nameof(IBinaryWriter.WritePointerToLabelRelativeToLabel)
                      or nameof(IBinaryWriter.WritePointerToLabelOrNullRelativeToLabel)
                      or nameof(IBinaryWriter.WritePointerToDeferred)
                      or nameof(IBinaryWriter.WritePointerToDeferredOrNull)
                      or nameof(IBinaryWriter.WritePointerToDeferredRelativeToSelf)
                      or nameof(IBinaryWriter.WritePointerToDeferredOrNullRelativeToSelf)
                      or nameof(IBinaryWriter.WritePointerToDeferredRelativeToMember)
                      or nameof(IBinaryWriter.WritePointerToDeferredOrNullRelativeToMember)
                      or nameof(IBinaryWriter.WritePointerToDeferredRelativeToDeferred)
                      or nameof(IBinaryWriter.WritePointerToDeferredOrNullRelativeToDeferred)
                      or nameof(IBinaryWriter.WritePointerToDeferredRelativeToLabel)
                      or nameof(IBinaryWriter.WritePointerToDeferredOrNullRelativeToLabel)
                      or nameof(IBinaryWriter.WritePointerToMemberRelativeToDeferred)
                      or nameof(IBinaryWriter.WritePointerToMemberRelativeToLabel)
                      or nameof(IProvidedStack.PushProvided)
                      or nameof(IProvidedStack.PushProvidedKeyed)
                      or nameof(IProvidedStack.GetProvided);
  }

  private static bool IsReaderWriterOrProvidedType_(INamedTypeSymbol? type)
    => type != null &&
       (type.IsType<IBinaryReader>() ||
        type.IsType<IBinaryWriter>() ||
        type.IsType<ITopLevelBinaryWriter>() ||
        type.IsType<IBasePositionScopeStack>() ||
        type.IsType<IProvidedStack>() ||
        type.Name is "SchemaBinaryReader" or "SchemaBinaryWriter");
}
