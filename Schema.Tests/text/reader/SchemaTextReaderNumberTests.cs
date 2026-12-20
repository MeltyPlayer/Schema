using System;
using System.IO;
using System.Text;

using NUnit.Framework;

using schema.util.asserts;


namespace schema.text.reader;

internal class SchemaTextReaderNumberTests {
  private void ReadAndAssert_<T>(
      SchemaTextReader tr,
      T expectedValue,
      Func<T> readHandler,
      Action<T> assertValue) where T : notnull, IEquatable<T> {
    Asserts.Equal(expectedValue, readHandler());
    tr.Position = 0;

    assertValue(expectedValue);
  }

  [Test]
  [TestCase(" 0", 0)]
  [TestCase("0", 0)]
  [TestCase("255", 255)]
  public void TestReadAndAssertByte(string inputText, byte expectedValue) {
    using var tr = new SchemaTextReader(inputText);
    this.ReadAndAssert_(tr, expectedValue, tr.ReadByte, tr.AssertByte);
  }

  [Test]
  [TestCase(" 0x00", 0)]
  [TestCase("0x00", 0)]
  [TestCase("0xFF", 255)]
  [TestCase("0xff", 255)]
  [TestCase("0Xff", 255)]
  [TestCase("ff", 255)]
  public void TestReadAndAssertHexByte(string inputText, byte expectedValue) {
    using var tr = new SchemaTextReader(inputText);
    this.ReadAndAssert_(tr, expectedValue, tr.ReadHexByte, tr.AssertHexByte);
  }

  [Test]
  [TestCase("0", 0)]
  [TestCase("127", 127)]
  [TestCase("-128", -128)]
  public void TestReadAndAssertSByte(string inputText, sbyte expectedValue) {
    using var tr = new SchemaTextReader(inputText);
    this.ReadAndAssert_(tr, expectedValue, tr.ReadSByte, tr.AssertSByte);
  }

  [Test]
  [TestCase("0x00", 0)]
  public void
      TestReadAndAssertHexSByte(string inputText, sbyte expectedValue) {
    using var tr = new SchemaTextReader(inputText);
    this.ReadAndAssert_(tr,
                        expectedValue,
                        tr.ReadHexSByte,
                        tr.AssertHexSByte);
  }

  [Test]
  [TestCase("0", 0)]
  [TestCase("12345", 12345)]
  public void TestReadAndAssertInt16(string inputText, short expectedValue) {
    using var tr = new SchemaTextReader(inputText);
    this.ReadAndAssert_(tr, expectedValue, tr.ReadInt16, tr.AssertInt16);
  }

  [Test]
  [TestCase("0", (ushort) 0)]
  [TestCase("12345", (ushort) 12345)]
  public void
      TestReadAndAssertUInt16(string inputText, ushort expectedValue) {
    using var tr = new SchemaTextReader(inputText);
    this.ReadAndAssert_(tr, expectedValue, tr.ReadUInt16, tr.AssertUInt16);
  }

  [Test]
  [TestCase("0", 0)]
  [TestCase("1234567", 1234567)]
  public void TestReadAndAssertInt32(string inputText, int expectedValue) {
    using var tr = new SchemaTextReader(inputText);
    this.ReadAndAssert_(tr, expectedValue, tr.ReadInt32, tr.AssertInt32);
  }

  [Test]
  [TestCase("0", (uint) 0)]
  [TestCase("1234567", (uint) 1234567)]
  public void TestReadAndAssertUInt32(string inputText, uint expectedValue) {
    using var tr = new SchemaTextReader(inputText);
    this.ReadAndAssert_(tr, expectedValue, tr.ReadUInt32, tr.AssertUInt32);
  }

  [Test]
  [TestCase("0", 0)]
  [TestCase("123456789", 123456789)]
  public void TestReadAndAssertInt64(string inputText, long expectedValue) {
    using var tr = new SchemaTextReader(inputText);
    this.ReadAndAssert_(tr, expectedValue, tr.ReadInt64, tr.AssertInt64);
  }

  [Test]
  [TestCase("0", (ulong) 0)]
  [TestCase("123456789", (ulong) 123456789)]
  public void TestReadAndAssertUInt64(string inputText, ulong expectedValue) {
    using var tr = new SchemaTextReader(inputText);
    this.ReadAndAssert_(tr, expectedValue, tr.ReadUInt64, tr.AssertUInt64);
  }

  [Test]
  [TestCase(" 0", 0)]
  [TestCase("1", 1)]
  [TestCase("0.01", 0.01f)]
  [TestCase("-0.01", -0.01f)]
  [TestCase("1.5e+2", 150f)]
  [TestCase("-2.5E-2", -0.025f)]
  public void TestReadAndAssertSingle(string inputText, float expectedValue) {
    using var tr = new SchemaTextReader(inputText);
    this.ReadAndAssert_(tr, expectedValue, tr.ReadSingle, tr.AssertSingle);
  }

  [Test]
  [TestCase("0", 0)]
  [TestCase("1", 1)]
  [TestCase("0.01", 0.01)]
  [TestCase("-0.01", -0.01)]
  [TestCase("1.25e+3", 1250)]
  public void
      TestReadAndAssertDouble(string inputText, double expectedValue) {
    using var tr = new SchemaTextReader(inputText);
    this.ReadAndAssert_(tr, expectedValue, tr.ReadDouble, tr.AssertDouble);
  }

  [Test]
  [TestCase("21000000000000000000")]
  [TestCase("18446744073709551616")]
  public void TestReadUInt64OverflowThrows(string overflowText) {
    using var tr = new SchemaTextReader(overflowText);
    Assert.Throws<Asserts.AssertionException>(() => tr.ReadUInt64());
  }

  [Test]
  public void TestSignedHexLongMinValueAndRangeBoundsEnforcement() {
    using (var tr = new SchemaTextReader("-0x10 +0X7F -0x8000000000000000")) {
      Assert.AreEqual(-0x10, tr.ReadHexInt32());
      Assert.AreEqual(0x7F, tr.ReadHexSByte());
      Assert.AreEqual(long.MinValue, tr.ReadHexInt64());
    }

    Assert.AreEqual(
        long.MinValue,
        SchemaTextReader.ParseHexLongWithinRange("-0x8000000000000000", long.MinValue, long.MaxValue));
    Assert.Throws<Asserts.AssertionException>(
        () => SchemaTextReader.ParseLongWithinRange("5", 10, 20));
    Assert.Throws<Asserts.AssertionException>(
        () => SchemaTextReader.ParseLongWithinRange("-5", -20, -10));
    Assert.Throws<Asserts.AssertionException>(
        () => SchemaTextReader.ParseHexLongWithinRange("0x5", 10, 20));
    Assert.Throws<Asserts.AssertionException>(
        () => SchemaTextReader.ParseHexLongWithinRange("-0x5", -20, -10));
  }

  [Test]
  public void TestReadNumberAtChunkBoundaryBeforeTerminatorRefill() {
    var payload = new string('a', 8190) + "8 " + new string('b', 8190) + "1x";
    using var ms = new MemoryStream(Encoding.UTF8.GetBytes(payload));
    using var tr = new SchemaTextReader(ms);
    tr.ReadString(8190);
    Assert.AreEqual(8, tr.ReadInt32());
    Assert.AreEqual("b", tr.ReadString(1));
  }

  [Test]
  public void TestReadAndAssertHex16Through64AndMismatchThrows() {
    using var tr = new SchemaTextReader("-0x1234 0xABCD -0x123456 0x89ABCDEF -0x123456789A 0xFEDCBA9876543210");
    Assert.AreEqual((short) -0x1234, tr.ReadHexInt16());
    Assert.AreEqual((ushort) 0xABCD, tr.ReadHexUInt16());
    Assert.AreEqual(-0x123456, tr.ReadHexInt32());
    Assert.AreEqual(0x89ABCDEFu, tr.ReadHexUInt32());
    Assert.AreEqual(-0x123456789AL, tr.ReadHexInt64());
    Assert.AreEqual(0xFEDCBA9876543210UL, tr.ReadHexUInt64());
    Assert.IsTrue(tr.Eof);

    tr.Position = 0;
    tr.AssertHexInt16(-0x1234);
    tr.AssertHexUInt16(0xABCD);
    tr.AssertHexInt32(-0x123456);
    tr.AssertHexUInt32(0x89ABCDEFu);
    tr.AssertHexInt64(-0x123456789AL);
    tr.AssertHexUInt64(0xFEDCBA9876543210UL);

    tr.Position = 0;
    Assert.Throws<Asserts.AssertionException>(() => tr.AssertHexInt16(0x1111));
    tr.Position = 0;
    Assert.Throws<Asserts.AssertionException>(() => tr.AssertHexUInt16(0x1111));
    tr.Position = 0;
    Assert.Throws<Asserts.AssertionException>(() => tr.AssertHexUInt64(0x1111));
  }
}