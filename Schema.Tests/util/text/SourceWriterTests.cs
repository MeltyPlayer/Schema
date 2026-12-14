using System.IO;

using NUnit.Framework;

using schema.util.text;


namespace schema.util.text;

internal class SourceWriterTests {
  [Test]
  public void TestIgnoresBracesInsideLiterals() {
    using var stringWriter = new StringWriter();
    using var sw = new SourceWriter(stringWriter);

    sw.EnterBlock("public void Foo()");
    sw.WriteLine("var a = \"}{{{\";");
    sw.WriteLine("var b = '}';");
    sw.WriteLine("var c = @\"a\"\"}{{{\";");
    sw.ExitBlock();

    var text = stringWriter.ToString().Replace("\r\n", "\n");
    Assert.That(
        text,
        Is.EqualTo(
            """
            public void Foo() {
              var a = "}{{{";
              var b = '}';
              var c = @"a""}{{{";
            }

            """.Replace("\r\n", "\n")));
  }

  [Test]
  public void TestExitBlockSuffixAndMultiLineLiterals() {
    using var stringWriter = new StringWriter();
    using var sw = new SourceWriter(stringWriter);

    sw.EnterBlock("Call(() =>");
    sw.WriteLine("var s = \"{\";");
    sw.WriteLine("var multi = @\"line1 {\nline2 }\";");
    sw.ExitBlock(");");

    var text = stringWriter.ToString().Replace("\r\n", "\n");
    Assert.That(
        text,
        Is.EqualTo(
            """
            Call(() => {
              var s = "{";
              var multi = @"line1 {
              line2 }";
            });

            """.Replace("\r\n", "\n")));
  }
}

