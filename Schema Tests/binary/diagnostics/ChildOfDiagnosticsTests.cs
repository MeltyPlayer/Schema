using System;

using NUnit.Framework;


namespace schema.binary;

internal class ChildOfDiagnosticsTests {
  [Test]
  [TestCase(typeof(IBinaryDeserializable), typeof(IBinaryDeserializable))]
  [TestCase(typeof(IBinarySerializable), typeof(IBinarySerializable))]
  [TestCase(typeof(IBinaryDeserializable), typeof(IBinaryConvertible))]
  [TestCase(typeof(IBinarySerializable), typeof(IBinaryConvertible))]
  public void TestSatisfyingBinaryConvertibility(
      Type childInterface,
      Type parentInterface) {
    var structure = BinarySchemaTestUtil.ParseFirst($$"""

                                                      using schema.binary;
                                                      using schema.binary.attributes;

                                                      namespace foo.bar {
                                                        [BinarySchema]
                                                        public partial class Child : IChildOf<Parent>, {{childInterface.Name}} {
                                                          public Parent Parent { get; set; }
                                                        }
                                                      
                                                        [BinarySchema]
                                                        public partial class Parent : {{parentInterface.Name}} {
                                                          public Child Child { get; set; }
                                                        }
                                                      }
                                                      """);

    BinarySchemaTestUtil.AssertDiagnostics(structure.Diagnostics);
  }

  [Test]
  [TestCase(typeof(IBinarySerializable), typeof(IBinaryDeserializable))]
  [TestCase(typeof(IBinaryDeserializable), typeof(IBinarySerializable))]
  [TestCase(typeof(IBinaryConvertible), typeof(IBinarySerializable))]
  [TestCase(typeof(IBinaryConvertible), typeof(IBinaryDeserializable))]
  public void TestNonSatisfyingBinaryConvertibility(
      Type childInterface,
      Type parentInterface) {
    var structure = BinarySchemaTestUtil.ParseFirst($$"""

                                                      using schema.binary;
                                                      using schema.binary.attributes;

                                                      namespace foo.bar {
                                                        [BinarySchema]
                                                        public partial class Child : IChildOf<Parent>, {{childInterface.Name}} {
                                                          public Parent Parent { get; set; }
                                                        }
                                                      
                                                        [BinarySchema]
                                                        public partial class Parent : {{parentInterface.Name}} {
                                                          public Child Child { get; set; }
                                                        }
                                                      }
                                                      """);

    BinarySchemaTestUtil.AssertDiagnostics(
        structure.Diagnostics,
        Rules.ParentBinaryConvertabilityMustSatisfyChild);
  }

  [Test]
  public void TestInterfaceAndBaseParentTypesAllowed() {
    var containers = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public interface IHasBaseCount : IBinary {
          byte BaseCount { get; }
        }

        public interface IHasCount : IHasBaseCount { }

        public abstract class AbstractParent : IBinaryConvertible, IHasCount {
          public byte BaseCount { get; private set; }
        }

        public interface ICasePayload : IBinaryConvertible;

        [BinarySchema]
        public sealed partial class SharedChild : IChildOf<IHasCount>, IBinaryConvertible {
          public IHasCount Parent { get; set; }

          [RSequenceLength(nameof(Parent) + "." + nameof(IHasCount.BaseCount))]
          public byte[] Values { get; set; }
        }

        [BinarySchema]
        public sealed partial class UnionSharedChild : IChildOf<IHasCount>, ICasePayload {
          public IHasCount Parent { get; set; }
          public byte Value { get; set; }
        }

        [BinarySchema]
        public sealed partial class ParentOne : AbstractParent {
          public SharedChild Child { get; } = new();

          public byte Tag { get; private set; }

          [SwitchOn(nameof(Tag))]
          [UnionCase((byte) 1, typeof(UnionSharedChild))]
          public ICasePayload Payload { get; set; }
        }

        [BinarySchema]
        public sealed partial class ParentTwo : IBinaryConvertible, IHasCount {
          public byte BaseCount { get; private set; }
          public SharedChild Child { get; } = new();
        }
        """);

    foreach (var container in containers) {
      Assert.IsEmpty(container.Diagnostics);
    }
  }

  [Test]
  public void TestUnrelatedParentTypeFails() {
    var containers = BinarySchemaTestUtil.ParseAll(
        """
        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        public interface IExpectedParent : IBinary {
          byte Count { get; }
        }

        [BinarySchema]
        public sealed partial class Child : IChildOf<IExpectedParent>, IBinaryConvertible {
          public IExpectedParent Parent { get; set; }
          public byte Value { get; set; }
        }

        [BinarySchema]
        public sealed partial class UnrelatedParent : IBinaryConvertible {
          public Child Child { get; } = new();
        }
        """);

    var unrelated = containers[1];
    BinarySchemaTestUtil.AssertDiagnostics(
        unrelated.Diagnostics,
        Rules.ChildTypeCanOnlyBeContainedInParent);
  }
}