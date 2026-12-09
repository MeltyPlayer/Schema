using NUnit.Framework;


namespace schema.autoInterface;

internal class DefaultValueTests {
  [Test]
  [TestCase("null")]
  [TestCase("false")]
  [TestCase("true")]
  public void TestSupportsDefaultBools(string boolValue) {
    InterfaceGeneratorTestUtil.AssertGenerated(
        $$"""
          using schema.autoInterface;

          namespace foo.bar;
          
          [GenerateInterface]
          public partial class Wrapper {
            [Const]
            public void Foo(bool? value = {{boolValue}});
          }
          """,
        $$"""
          namespace foo.bar;
          
          public partial class Wrapper : IWrapper;
          
          #nullable enable
          public interface IWrapper {
            public void Foo(bool? value = {{boolValue}});
          }

          """);
  }

  [Test]
  [TestCase("null")]
  [TestCase("0")]
  [TestCase("-123")]
  [TestCase("123")]
  public void TestSupportsDefaultInts(string intValue) {
    InterfaceGeneratorTestUtil.AssertGenerated(
        $$"""
          using schema.autoInterface;

          namespace foo.bar;
          
          [GenerateInterface]
          public partial class Wrapper {
            [Const]
            public void Foo(int? value = {{intValue}});
          }
          """,
        $$"""
          namespace foo.bar;
        
          public partial class Wrapper : IWrapper;
          
          #nullable enable
          public interface IWrapper {
            public void Foo(int? value = {{intValue}});
          }

          """);
  }

  [Test]
  [TestCase("null", "null")]
  [TestCase("SomeType.FOO", "(other.SomeType) 123")]
  public void
      TestSupportsDefaultEnums(string enumValue, string readonlyValue) {
    InterfaceGeneratorTestUtil.AssertGenerated(
        $$"""
          using schema.autoInterface;
          using foo.bar.other;

          namespace foo.bar.other {
            public enum SomeType {
              MINUS_ONE = -1,
              FOO = 123,
            }
          }

          namespace foo.bar {
            [GenerateInterface]
            public partial class Wrapper {
              [Const]
              public void Foo(SomeType? value = {{enumValue}});
            }
          }
          """,
        $$"""
          namespace foo.bar;
          
          public partial class Wrapper : IWrapper;
          
          #nullable enable
          public interface IWrapper {
            public void Foo(other.SomeType? value = {{readonlyValue}});
          }

          """);
  }

  [Test]
  [TestCase("SomeType.MINUS_ONE", "(other.SomeType) (-1)")]
  public void TestSupportsNegativeDefaultEnums(string enumValue,
                                               string readonlyValue)
    => TestSupportsDefaultEnums(enumValue, readonlyValue);

  [Test]
  public void TestSupportsEscapedCharsStringsFloatsDecimalsAndDefaultStruct() {
    InterfaceGeneratorTestUtil.AssertGenerated(
        """
        using System.Threading;
        using schema.autoInterface;

        namespace foo.bar;

        [GenerateInterface]
        public partial class Wrapper {
          [Const]
          public void Foo(
              char quote = '\'',
              char newline = '\n',
              string escaped = "a\"b\\c\nd",
              float single = 1.5f,
              float nan = float.NaN,
              float posInf = float.PositiveInfinity,
              double negInf = double.NegativeInfinity,
              decimal dec = 1.25m,
              CancellationToken token = default);
        }
        """,
        """
        namespace foo.bar;

        public partial class Wrapper : IWrapper;

        #nullable enable
        public interface IWrapper {
          public void Foo(char quote = '\'', char newline = '\n', string escaped = "a\"b\\c\nd", float single = 1.5f, float nan = float.NaN, float posInf = float.PositiveInfinity, double negInf = double.NegativeInfinity, System.Decimal dec = 1.25m, System.Threading.CancellationToken token = default);
        }

        """);
  }
}