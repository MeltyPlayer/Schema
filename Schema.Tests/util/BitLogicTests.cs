using System;

using NUnit.Framework;


namespace schema.util;

public class BitLogicTests {
  [Test]
  [TestCase(0, ExpectedResult = (uint) 0)]
  [TestCase(1, ExpectedResult = (uint) 0b1)]
  [TestCase(2, ExpectedResult = (uint) 0b11)]
  [TestCase(3, ExpectedResult = (uint) 0b111)]
  [TestCase(4, ExpectedResult = (uint) 0b1111)]
  public uint TestCreateMask(int bits)
    => BitLogic.CreateMask(bits);

  [Test]
  [TestCase((uint) 0, ExpectedResult = (uint) 0)]
  [TestCase((uint) 1, ExpectedResult = (uint) 1)]
  [TestCase((uint) 8, ExpectedResult = (uint) 1)]
  [TestCase((uint) 9, ExpectedResult = (uint) 2)]
  [TestCase((uint) 16, ExpectedResult = (uint) 2)]
  [TestCase((uint) 17, ExpectedResult = (uint) 3)]
  public uint TestBytesNeededToContainBits(uint bits)
    => BitLogic.BytesNeededToContainBits(bits);

  [Test]
  [TestCase((uint) 0, ExpectedResult = 0.0f)]
  [TestCase((uint) 1, ExpectedResult = 0.000244140625f)]
  [TestCase((uint) 100, ExpectedResult = 0.0244140625f)]
  [TestCase(0xF0000000, ExpectedResult = -65536f)]
  [TestCase(uint.MaxValue, ExpectedResult = -0.000244140625f)]
  public float TestFixedPointToSingle_1_19_12(uint x)
    => BitLogic.ConvertFixedPointToSingle(x, 1, 19, 12);

  [Test]
  [TestCase((uint) 0, ExpectedResult = 0.0)]
  [TestCase((uint) 1, ExpectedResult = 0.000244140625)]
  [TestCase((uint) 100, ExpectedResult = 0.0244140625)]
  [TestCase(0xF0000000, ExpectedResult = -65536)]
  [TestCase(uint.MaxValue, ExpectedResult = -0.000244140625)]
  public double TestFixedPointToDouble_1_19_12(uint x)
    => BitLogic.ConvertFixedPointToDouble(x, 1, 19, 12);

  [Test]
  [TestCase(0.0f, ExpectedResult = (uint) 0)]
  [TestCase(0.000244140625f, ExpectedResult = (uint) 1)]
  [TestCase(0.0244140625f, ExpectedResult = (uint) 100)]
  [TestCase(-65536f, ExpectedResult = 0xF0000000)]
  [TestCase(-0.000244140625f, ExpectedResult = uint.MaxValue)]
  public uint TestSingleToFixedPoint_1_19_12(float x)
    => BitLogic.ConvertSingleToFixedPoint(x, 1, 19, 12);

  [Test]
  [TestCase(0.0, ExpectedResult = (uint) 0)]
  [TestCase(0.000244140625, ExpectedResult = (uint) 1)]
  [TestCase(0.0244140625, ExpectedResult = (uint) 100)]
  [TestCase(-65536, ExpectedResult = 0xF0000000)]
  [TestCase(-0.000244140625, ExpectedResult = uint.MaxValue)]
  public uint TestDoubleToFixedPoint_1_19_12(double x)
    => BitLogic.ConvertDoubleToFixedPoint(x, 1, 19, 12);

  [Test]
  [TestCase((uint) 0, ExpectedResult = 0.0f)]
  [TestCase((uint) 1, ExpectedResult = 0.00390625f)]
  [TestCase((uint) 100, ExpectedResult = 0.390625f)]
  [TestCase((uint) 0xF000, ExpectedResult = -16f)]
  [TestCase(uint.MaxValue, ExpectedResult = -0.00390625f)]
  public float TestFixedPointToSingle_1_7_8(uint x)
    => BitLogic.ConvertFixedPointToSingle(x, 1, 7, 8);

  [Test]
  [TestCase((uint) 0, ExpectedResult = 0.0)]
  [TestCase((uint) 1, ExpectedResult = 0.00390625d)]
  [TestCase((uint) 100, ExpectedResult = 0.390625d)]
  [TestCase((uint) 0xF000, ExpectedResult = -16)]
  [TestCase(uint.MaxValue, ExpectedResult = -0.00390625)]
  public double TestFixedPointToDouble_1_7_8(uint x)
    => BitLogic.ConvertFixedPointToDouble(x, 1, 7, 8);

  [Test]
  [TestCase(0.0f, ExpectedResult = (uint) 0)]
  [TestCase(0.00390625f, ExpectedResult = (uint) 1)]
  [TestCase(0.390625f, ExpectedResult = (uint) 100)]
  [TestCase(-16f, ExpectedResult = (uint) 0xF000)]
  [TestCase(-0.00390625f, ExpectedResult = ushort.MaxValue)]
  public uint TestSingleToFixedPoint_1_7_8(float x)
    => BitLogic.ConvertSingleToFixedPoint(x, 1, 7, 8);

  [Test]
  [TestCase(0.0, ExpectedResult = (uint) 0)]
  [TestCase(0.00390625d, ExpectedResult = (uint) 1)]
  [TestCase(0.390625d, ExpectedResult = (uint) 100)]
  [TestCase(-16, ExpectedResult = (uint) 0xF000)]
  [TestCase(-0.00390625, ExpectedResult = ushort.MaxValue)]
  public uint TestDoubleToFixedPoint_1_7_8(double x)
    => BitLogic.ConvertDoubleToFixedPoint(x, 1, 7, 8);

  [Test]
  public void TestNonPositiveMasksAndLargeUnsigned64BitFixedPoint() {
    Assert.AreEqual(0u, BitLogic.CreateMask(0));
    Assert.AreEqual(0u, BitLogic.CreateMask(-1));
    Assert.AreEqual(0UL, BitLogic.CreateMask64(0));
    Assert.AreEqual(0UL, BitLogic.CreateMask64(-5));

    // Unsigned 64-bit value above long.MaxValue (e.g. 2^63 + 4096).
    const double largeUnsigned = 9223372036854779904.0;
    var encoded = BitLogic.ConvertDoubleToFixedPoint64(largeUnsigned, 0, 64, 0);
    Assert.Greater(encoded, (ulong) long.MaxValue);
    Assert.AreEqual(largeUnsigned, BitLogic.ConvertFixedPointToDouble(encoded, 0, 64, 0), 1e6);
  }

  [Test]
  public void TestSNorm64UNorm64AndFixedPoint64BoundaryGuards() {
    // 64-bit SNorm +1.0 must saturate to long.MaxValue instead of overflowing to long.MinValue
    Assert.AreEqual(unchecked((ulong) long.MaxValue), BitLogic.ConvertDoubleToSNorm64(1.0, 64));
    Assert.AreEqual(unchecked((ulong) long.MaxValue), BitLogic.ConvertDoubleToSNorm64(2.5, 64));
    Assert.AreEqual(unchecked((ulong) -long.MaxValue), BitLogic.ConvertDoubleToSNorm64(-1.0, 64));
    Assert.AreEqual(0UL, BitLogic.ConvertDoubleToSNorm64(double.NaN, 64));

    // 1-bit SNorm
    Assert.AreEqual(0UL, BitLogic.ConvertDoubleToSNorm64(0.5, 1));
    Assert.AreEqual(1UL, BitLogic.ConvertDoubleToSNorm64(-0.5, 1));

    // Invalid bit widths
    Assert.Throws<ArgumentOutOfRangeException>(() => BitLogic.ConvertDoubleToSNorm64(0.0, 0));
    Assert.Throws<ArgumentOutOfRangeException>(() => BitLogic.ConvertDoubleToSNorm64(0.0, 65));
    Assert.Throws<ArgumentOutOfRangeException>(() => BitLogic.ConvertSNormToDouble(0UL, 0));
    Assert.Throws<ArgumentOutOfRangeException>(() => BitLogic.ConvertSNormToDouble(0UL, 65));

    // UNorm NaN & bit guards
    Assert.AreEqual(0UL, BitLogic.ConvertDoubleToUNorm64(double.NaN, 16));
    Assert.Throws<ArgumentOutOfRangeException>(() => BitLogic.ConvertDoubleToUNorm64(0.0, 0));
    Assert.Throws<ArgumentOutOfRangeException>(() => BitLogic.ConvertDoubleToUNorm64(0.0, 65));

    // Unsigned FixedPoint negative clamping and NaN -> 0
    Assert.AreEqual(0UL, BitLogic.ConvertDoubleToFixedPoint64(-1.5, 0, 16, 16));
    Assert.AreEqual(0UL, BitLogic.ConvertDoubleToFixedPoint64(double.NaN, 0, 16, 16));
    Assert.AreEqual(0UL, BitLogic.ConvertDoubleToFixedPoint64(double.NaN, 1, 15, 16));

    // Additional coverage for 64-bit Single fixed point & double UNorm
    Assert.AreEqual(
        BitLogic.ConvertDoubleToFixedPoint64(2.5, 1, 7, 8),
        BitLogic.ConvertSingleToFixedPoint64(2.5f, 1, 7, 8));
    Assert.AreEqual(1.0, BitLogic.ConvertUNormToDouble(255UL, 8), 1e-6);
    Assert.AreEqual(0.0, BitLogic.ConvertUNormToDouble(0UL, 8), 1e-6);
  }
}