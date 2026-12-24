using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoNumTests
    {
        public static readonly double[] IntSatIn =
        {
            double.NaN, double.PositiveInfinity, double.NegativeInfinity, double.MaxValue, double.MinValue, double.Epsilon,
            2147483648.0, 2147483647.0, 2147483647.5, 2147483646.9, -2147483648.0, -2147483648.5, -2147483649.0, -2147483647.9,
            4294967296.0, 1e300, -1e300, 0.0, -0.0, 0.9, -0.9, 1.5, -1.5, -1.0, 255.0, 256.0, 123456.789,
        };

        public static readonly int[] IntSatOut =
        {
            0, int.MaxValue, int.MinValue, int.MaxValue, int.MinValue, 0,
            int.MaxValue, int.MaxValue, int.MaxValue, 2147483646, int.MinValue, int.MinValue, int.MinValue, -2147483647,
            int.MaxValue, int.MaxValue, int.MinValue, 0, 0, 0, 0, 1, -1, -1, 255, 256, 123456,
        };

        public static readonly double[] FloatSatIn =
        {
            double.NaN, double.PositiveInfinity, double.NegativeInfinity, double.MaxValue, double.MinValue,
            1e39, -1e39, 3.4028234663852886e38, -3.4028234663852886e38, 3.4028235e38, 0.0, 0.5, -0.25, 1e-50, 16777217.0,
        };

        public static readonly float[] FloatSatOut =
        {
            0f, float.MaxValue, -float.MaxValue, float.MaxValue, -float.MaxValue,
            float.MaxValue, -float.MaxValue, float.MaxValue, -float.MaxValue, float.MaxValue, 0f, 0.5f, -0.25f, 0f, 16777216f,
        };

        public static readonly int[] MaskIn = { 0, 1, 255, 256, 257, 511, -1, -2, -256, -257, int.MaxValue, int.MinValue, 0x12345678 };
        public static readonly byte[] MaskOut = { 0, 1, 255, 0, 1, 255, 255, 254, 0, 255, 255, 0, 0x78 };

        public static readonly double[] FiniteIn =
        {
            0.0, -0.0, 1.0, -1.0, double.MaxValue, double.MinValue, double.Epsilon,
            double.NaN, double.PositiveInfinity, double.NegativeInfinity,
        };

        public static readonly bool[] FiniteOut = { true, true, true, true, true, true, true, false, false, false };

        public static readonly int[] MixIn = { 0, 1, -1, 2, int.MaxValue, int.MinValue, 256, AsoNum.GOLDEN, 0x12345678 };

        public static readonly string[] HashIn = { "", "a", "foobar", "https://example.com/video.mp4?t=90", "\u65e5\u672c\u8a9e", "\uffff\u0000\u00ff" };

        private static int ReferenceMix(int v)
        {
            uint x = unchecked((uint)v);
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            return x == 0 ? AsoNum.GOLDEN : unchecked((int)x);
        }

        private static int ReferenceFnv1a(string text, int count)
        {
            uint h = 2166136261;
            for (int i = 0; i < count; i++) h = unchecked((h ^ text[i]) * 16777619u);
            return unchecked((int)h);
        }

        [Test]
        public void Constants()
        {
            Assert.AreEqual(unchecked((int)0x811C9DC5), AsoNum.FNV_OFFSET);
            Assert.AreEqual(0x01000193, AsoNum.FNV_PRIME);
            Assert.AreEqual(unchecked((int)0x9E3779B1), AsoNum.GOLDEN);
        }

        [Test]
        public void ToIntSatTable()
        {
            Assert.AreEqual(IntSatIn.Length, IntSatOut.Length);
            for (int i = 0; i < IntSatIn.Length; i++)
            {
                Assert.AreEqual(IntSatOut[i], AsoNum.ToIntSat(IntSatIn[i]), "row " + i);
            }
        }

        [Test]
        public void ToFloatSatTable()
        {
            Assert.AreEqual(FloatSatIn.Length, FloatSatOut.Length);
            for (int i = 0; i < FloatSatIn.Length; i++)
            {
                float actual = AsoNum.ToFloatSat(FloatSatIn[i]);
                Assert.IsTrue(FloatSatOut[i].Equals(actual), "row " + i + ": " + actual.ToString("R", System.Globalization.CultureInfo.InvariantCulture));
            }
        }

        [Test]
        public void MaskByteTable()
        {
            Assert.AreEqual(MaskIn.Length, MaskOut.Length);
            for (int i = 0; i < MaskIn.Length; i++)
            {
                Assert.AreEqual(MaskOut[i], AsoNum.MaskByte(MaskIn[i]), "row " + i);
            }
        }

        [Test]
        public void IsFiniteTable()
        {
            Assert.AreEqual(FiniteIn.Length, FiniteOut.Length);
            for (int i = 0; i < FiniteIn.Length; i++)
            {
                Assert.AreEqual(FiniteOut[i], AsoNum.IsFinite(FiniteIn[i]), "row " + i);
            }
        }

        [Test]
        public void Fnv1aKnownVectors()
        {
            Assert.AreEqual(unchecked((int)0x811C9DC5), AsoNum.Fnv1a(new char[0], 0));
            Assert.AreEqual(unchecked((int)0xE40C292C), AsoNum.Fnv1a("a".ToCharArray(), 1));
            Assert.AreEqual(unchecked((int)0xBF9CF968), AsoNum.Fnv1a("foobar".ToCharArray(), 6));
            Assert.AreEqual(unchecked((int)0xA9F37ED7), AsoNum.Fnv1a("foobar".ToCharArray(), 3));
        }

        [Test]
        public void Fnv1aMatchesUnsignedReference()
        {
            foreach (string text in HashIn)
            {
                char[] chars = text.ToCharArray();
                for (int count = 0; count <= chars.Length; count++)
                {
                    Assert.AreEqual(ReferenceFnv1a(text, count), AsoNum.Fnv1a(chars, count), text + " " + count);
                }
            }
        }

        [Test]
        public void MixTable()
        {
            Assert.AreEqual(AsoNum.GOLDEN, AsoNum.Mix(0));
            Assert.AreEqual(270369, AsoNum.Mix(1));
            foreach (int v in MixIn)
            {
                Assert.AreEqual(ReferenceMix(v), AsoNum.Mix(v), "input " + v);
            }
        }

        [Test]
        public void MixNeverReturnsZeroAndFollowsTheReferenceSequence()
        {
            int v = 1;
            for (int i = 0; i < 100000; i++)
            {
                int next = AsoNum.Mix(v);
                Assert.AreNotEqual(0, next);
                Assert.AreEqual(ReferenceMix(v), next);
                v = next;
            }
        }

        [Test]
        public void NextRandomAdvancesTheBagState()
        {
            int[] bagI = new int[64];
            bagI[AsoK.I_RNG] = 1;
            Assert.AreEqual(270369, AsoNum.NextRandom(bagI));
            Assert.AreEqual(270369, bagI[AsoK.I_RNG]);

            bagI[AsoK.I_RNG] = 0;
            Assert.AreEqual(AsoNum.GOLDEN & 0x7FFFFFFF, AsoNum.NextRandom(bagI));
            Assert.AreEqual(AsoNum.GOLDEN, bagI[AsoK.I_RNG]);

            for (int i = 0; i < 10000; i++)
            {
                int state = bagI[AsoK.I_RNG];
                int r = AsoNum.NextRandom(bagI);
                Assert.GreaterOrEqual(r, 0);
                Assert.AreEqual(ReferenceMix(state) & 0x7FFFFFFF, r);
            }
        }

        [Test]
        public void Random01IsInTheHalfOpenUnitInterval()
        {
            int[] bagI = new int[64];
            bagI[AsoK.I_RNG] = 12345;
            double sum = 0.0;
            for (int i = 0; i < 20000; i++)
            {
                double r = AsoNum.Random01(bagI);
                Assert.GreaterOrEqual(r, 0.0);
                Assert.Less(r, 1.0);
                sum += r;
            }
            Assert.AreEqual(0.5, sum / 20000, 0.02);

            bagI[AsoK.I_RNG] = 1;
            Assert.AreEqual(270369 / 2147483648.0, AsoNum.Random01(bagI));
        }

        [Test]
        public void SeedTable()
        {
            Assert.AreEqual(0, AsoNum.Seed(0, 0.0));
            Assert.AreEqual(AsoNum.GOLDEN, AsoNum.Seed(1, 0.0));
            Assert.AreEqual(AsoNum.GOLDEN ^ 1500, AsoNum.Seed(1, 1.5));
            Assert.AreEqual(456789250, AsoNum.Seed(0, 123456789.25));
            Assert.AreEqual(unchecked(7 * AsoNum.GOLDEN) ^ 999999000, AsoNum.Seed(7, 999999.0));
            Assert.AreEqual(unchecked(3 * AsoNum.GOLDEN), AsoNum.Seed(3, double.NaN));
            Assert.AreEqual(unchecked(3 * AsoNum.GOLDEN), AsoNum.Seed(3, double.PositiveInfinity));
            Assert.AreEqual(unchecked(int.MaxValue * AsoNum.GOLDEN) ^ -2500, AsoNum.Seed(int.MaxValue, -2.5));
        }
    }
}
