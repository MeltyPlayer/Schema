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
      List<string> usedQueues,
      List<string> emitQueues,
      List<QueueSectionEntry> usedQueueEntries,
      List<QueueSectionEntry> emitQueueEntries,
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
          case nameof(IBinaryWriter.DeferToQueue): {
            if (invocation.ArgumentList.Arguments.Count >= 1 &&
                semanticModel.GetConstantValue(
                    invocation.ArgumentList.Arguments[0].Expression).Value is string secName &&
                !string.IsNullOrWhiteSpace(secName)) {
              if (!usedQueues.Contains(secName)) {
                usedQueues.Add(secName);
              }
              usedQueueEntries.Add(new QueueSectionEntry(secName, methodOrdinal));
            }
            break;
          }
          case nameof(IBinaryWriter.PopAndEmitQueueScope): {
            if (invocation.ArgumentList.Arguments.Count >= 1 &&
                semanticModel.GetConstantValue(
                    invocation.ArgumentList.Arguments[0].Expression).Value is string secName &&
                !string.IsNullOrWhiteSpace(secName)) {
              if (!emitQueues.Contains(secName)) {
                emitQueues.Add(secName);
              }
              emitQueueEntries.Add(new QueueSectionEntry(secName, int.MaxValue));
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
          case nameof(IProvidedStack.GetProvided): {
            if (invokedMethod.TypeArguments.Length == 1) {
              var reqType = invokedMethod.TypeArguments[0].WithNullableAnnotation(
                  NullableAnnotation.None);
              requiredInjects.Add(new RequiredInjectEntry(
                  reqType.GetFullyQualifiedKey(),
                  methodSymbol.Name,
                  reqType.Name,
                  AllowSelfProvide: true,
                  MemberOrdinal: methodOrdinal));
            }
            break;
          }
        }
      }
    }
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
                      or nameof(IBinaryWriter.DeferToQueue)
                      or nameof(IBinaryWriter.PopAndEmitQueueScope)
                      or nameof(IProvidedStack.PushProvided)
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
