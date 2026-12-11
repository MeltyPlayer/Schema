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
}

