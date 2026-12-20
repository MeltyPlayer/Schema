using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using NUnit.Framework;

using schema.binary.validators;


namespace schema.binary.generator;

public class ValidatorManagerTests {
  [Test]
  public void TestAllValidatorsAndRulesAreRegisteredWithoutMissingDescriptors() {
    var asm = typeof(ValidatorManager).Assembly;
    var concreteValidatorTypes =
        asm.GetTypes()
           .Where(t => !t.IsAbstract &&
                       !t.IsInterface &&
                       typeof(IValidator).IsAssignableFrom(t))
           .ToHashSet();

    var registeredValidatorTypes = ValidatorManager.AllValidatorTypes.ToHashSet();
    CollectionAssert.AreEquivalent(concreteValidatorTypes, registeredValidatorTypes);

    var expectedRuleFields =
        asm.GetTypes()
           .SelectMany(t => t.GetFields(
               BindingFlags.Static |
               BindingFlags.Public |
               BindingFlags.NonPublic))
           .Where(f => f.FieldType == typeof(Rule))
           .ToList();

    var registeredIds =
        ValidatorManager.AllDiagnosticDescriptors.Select(d => d.Id).ToHashSet();
    Assert.AreEqual(
        ValidatorManager.AllDiagnosticDescriptors.Length,
        registeredIds.Count,
        "Diagnostic descriptor IDs must be unique.");

    var expectedIds = new HashSet<string>();
    foreach (var field in expectedRuleFields) {
      var rule = (Rule?) field.GetValue(null);
      Assert.IsNotNull(rule, $"Rule field {field.DeclaringType?.Name}.{field.Name} was null.");
      Assert.IsNotNull(
          rule!.DiagnosticDescriptor,
          $"Rule field {field.DeclaringType?.Name}.{field.Name} was not registered in ValidatorManager.");
      expectedIds.Add(rule.DiagnosticDescriptor.Id);
      Assert.IsTrue(
          registeredIds.Contains(rule.DiagnosticDescriptor.Id),
          $"Descriptor {rule.DiagnosticDescriptor.Id} for {field.Name} missing from ValidatorManager.AllDiagnosticDescriptors.");
    }

    CollectionAssert.AreEquivalent(expectedIds, registeredIds);
  }
}

