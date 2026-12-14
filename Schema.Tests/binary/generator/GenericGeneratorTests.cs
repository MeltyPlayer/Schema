using NUnit.Framework;


namespace schema.binary.text;

internal class GenericGeneratorTests {
  [Test]
  public void Test1GenericArgumentClass() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class GenericWrapper<T> : IBinaryConvertible where T : IBinaryConvertible, new() {
          public T Data { get; } = new();
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Data (variable, IBinaryConvertible)<br/>
        /// </remarks>
        public partial class GenericWrapper<T>;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;
        
        public partial class GenericWrapper<T> {
          public void Read(IBinaryReader br) {
            this.Data.Read(br);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class GenericWrapper<T> {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Data");
              this.Data.Write(bw);
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void Test2GenericArgumentClass() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;

        namespace foo.bar;
        
        [BinarySchema]
        public partial class GenericWrapper<T1, T2> : IBinaryConvertible 
            where T1 : IBinaryConvertible, new(),
            where T2 : IBinaryConvertible, new(){
          public T1 Data1 { get; } = new();
          public T2 Data2 { get; } = new();
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Data1 (variable, IBinaryConvertible)<br/>
        ///     - (indeterminate): Data2 (variable, IBinaryConvertible)<br/>
        /// </remarks>
        public partial class GenericWrapper<T1, T2>;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;
        
        public partial class GenericWrapper<T1, T2> {
          public void Read(IBinaryReader br) {
            this.Data1.Read(br);
            this.Data2.Read(br);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class GenericWrapper<T1, T2> {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Data1");
              this.Data1.Write(bw);
              bw.MarkEndOfMember();
              bw.MarkStartOfMember("Data2");
              this.Data2.Write(bw);
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestGenericStructureArray() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;

        namespace foo.bar;

        [BinarySchema]
        public partial class GenericWrapper<T> : IBinaryConvertible where T : IBinaryConvertible, new() {
          public T[] Data { get; } = {};
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: Data (variable, IBinaryConvertible[])<br/>
        /// </remarks>
        public partial class GenericWrapper<T>;

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class GenericWrapper<T> {
          public void Read(IBinaryReader br) {
            foreach (var e in this.Data) {
              e.Read(br);
            }
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class GenericWrapper<T> {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("Data");
              foreach (var e in this.Data) {
                e.Write(bw);
              }
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestCanSkipInvalidGenerics() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        namespace foo.bar;

        [BinarySchema]
        public partial class GenericWrapper<T> : IBinaryConvertible {
          [Ignore]
          public T[] Data { get; } = {};
        }
        """,
        """
        namespace foo.bar;

        /// <remarks>
        ///   Size: 0x0 (0 bytes)<br/>
        ///<br/>
        ///   Offsets: (none)<br/>
        /// </remarks>
        public partial class GenericWrapper<T> {
          public const int SCHEMA_SIZE = 0x0;
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class GenericWrapper<T> {
          public void Read(IBinaryReader br) {
          }
        }

        """,
        """
        using System;
        using schema.binary;

        namespace foo.bar;

        public partial class GenericWrapper<T> {
          public void Write(IBinaryWriter bw) {
            bw.PushContainerScope();
            try {
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestSkipsSkippedFieldsThatFailedToParse() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;

        public interface IMagicSection<T> {
          T Data { get; }
        }

        public class MagicSectionStub<T> : IMagicSection<T>, IBinaryConvertible {
          public T Data { get; set; }
          public void Write(IBinaryWriter bw) { }
          public void Read(IBinaryReader br) { }
        }

        [BinarySchema]
        public partial class SwitchMagicStringUInt32SizedSection<T> : IMagicSection<T>
            where T : IBinaryConvertible {
          [Ignore]
          private readonly int magicLength_;
        
          [Ignore]
          private readonly Func<string, T> createTypeHandler_;
        
          private readonly MagicSectionStub<T> impl_ = new();
        
          [Ignore]
          public T Data => this.impl_.Data;
        }
        """,
        """
        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: impl_ (variable, MagicSectionStub&lt;T&gt;)<br/>
        /// </remarks>
        public partial class SwitchMagicStringUInt32SizedSection<T>;

        """,
        """
        using System;
        using schema.binary;

        public partial class SwitchMagicStringUInt32SizedSection<T> {
          public void Read(IBinaryReader br) {
            this.impl_.Read(br);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        public partial class SwitchMagicStringUInt32SizedSection<T> {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("impl_");
              this.impl_.Write(bw);
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }

  [Test]
  public void TestChildWithGenericParameter() {
    BinarySchemaTestUtil.AssertGenerated(
        """

        using schema.binary;
        using schema.binary.attributes;
        using schema.binary.types.data;
        
        public class A : IBinaryConvertible;
        
        [BinarySchema]
        public partial class Parent : IBinaryConvertible {
          private readonly SizedChunk32<A> impl_ = new();
        }

        """,
        """
        /// <remarks>
        ///   Size: variable (min 0x0 / 0 bytes)<br/>
        ///<br/>
        ///   Offsets:<br/>
        ///     - 0x00: impl_ (variable, SizedChunk32&lt;A&gt;)<br/>
        /// </remarks>
        public partial class Parent;

        """,
        """
        using System;
        using schema.binary;

        public partial class Parent {
          public void Read(IBinaryReader br) {
            this.impl_.Read(br);
          }
        }

        """,
        """
        using System;
        using schema.binary;

        public partial class Parent {
          public void Write(IBinaryWriter bw) {
            bw.PushTrackedContainerScope();
            try {
              bw.MarkStartOfMember("impl_");
              this.impl_.Write(bw);
              bw.MarkEndOfMember();
            }
            finally {
              bw.PopContainerScope();
            }
          }
        }

        """);
  }
}