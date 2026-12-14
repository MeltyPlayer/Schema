using System.Collections.Immutable;
using System.IO;
using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

using NUnit.Framework;

using schema.binary;
using schema.util.diagnostics;
using schema.util.text;

namespace schema.util.generators;

internal class EquatableModelTests {
  [Test]
  public void TestEquatableArrayStructuralEqualityAndDefault() {
    var a = new[] { "x", "y" }.ToEquatableArray();
    var b = ImmutableArray.Create("x", "y").ToEquatableArray();
    var c = new[] { "x", "z" }.ToEquatableArray();

    Assert.AreEqual(a, b);
    Assert.AreEqual(a.GetHashCode(), b.GetHashCode());
    Assert.AreNotEqual(a, c);
    Assert.AreEqual(default(EquatableArray<string>), EquatableArray<string>.Empty);
    Assert.IsTrue(default(EquatableArray<string>).IsEmpty);
  }

  [Test]
  public void TestLocationAndDiagnosticModelValueEquality() {
    var tree1 = CSharpSyntaxTree.ParseText("class Foo { int Bar; }",
                                           path: "Foo.cs");
    var tree2 = CSharpSyntaxTree.ParseText("class Foo { int Bar; }",
                                           path: "Foo.cs");
    var loc1 = tree1.GetRoot().DescendantNodes().GetEnumerator();
    loc1.MoveNext();
    loc1.MoveNext();
    var spanLoc1 = loc1.Current.GetLocation();

    var loc2 = tree2.GetRoot().DescendantNodes().GetEnumerator();
    loc2.MoveNext();
    loc2.MoveNext();
    var spanLoc2 = loc2.Current.GetLocation();

    var model1 = DiagnosticModel.Create(Rules.NotSupported, spanLoc1, "Bar");
    var model2 = DiagnosticModel.Create(Rules.NotSupported, spanLoc2, "Bar");

    Assert.AreEqual(model1, model2);
    Assert.AreEqual(model1.GetHashCode(), model2.GetHashCode());

    var diag = model1.ToDiagnostic();
    Assert.AreEqual(Rules.NotSupported.Id, diag.Id);
    Assert.AreEqual("Foo.cs", diag.Location.GetLineSpan().Path);
  }

  [Test]
  public void TestTypeDeclarationModelMatchesSymbolWriterOutput() {
    var tree = CSharpSyntaxTree.ParseText(
        """
        namespace outer.inner;

        public partial class Outer<T> {
          private sealed partial class Nested<U> { }
        }
        """);
    var compilation = BinarySchemaTestUtil.Compilation.Clone()
                                          .AddSyntaxTrees(tree);
    var outer = compilation.GetTypeByMetadataName("outer.inner.Outer`1")!;
    var nested = outer.GetTypeMembers("Nested", 1)[0];

    var model = TypeDeclarationModel.FromSymbol(nested);

    Assert.AreEqual("outer.inner.Outer_1.Nested_1", model.UniqueGeneratorName);

    var symbolSb = new StringBuilder();
    using (var sw = new SourceWriter(new StringWriter(symbolSb))) {
      sw.WriteNamespaceAndParentTypeBlocks(
          nested,
          () => sw.WriteLine("int X;"));
    }

    var modelSb = new StringBuilder();
    using (var sw = new SourceWriter(new StringWriter(modelSb))) {
      sw.WriteNamespaceAndParentTypeBlocks(
          model,
          () => sw.WriteLine("int X;"));
    }

    Assert.AreEqual(symbolSb.ToString(), modelSb.ToString());
  }
}

