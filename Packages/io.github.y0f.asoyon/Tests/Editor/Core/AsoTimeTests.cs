using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoTimeTests
    {
        private const double Half = 2147483.648;
        private const double Wrap = 4294967.296;

        // now, then, expected: computed by hand around the int32 millisecond wrap.
        public static readonly double[][] Cases =
        {
            new[] { 0.0, 0.0, 0.0 },
            new[] { 10.0, 4.0, 6.0 },
            new[] { 4.0, 10.0, -6.0 },
            new[] { -5.0, -8.0, 3.0 },
            new[] { -100.0, 100.0, -200.0 },
            new[] { Half - 1.0, -Half + 1.0, -2.0 },
            new[] { -Half + 1.0, Half - 1.0, 2.0 },
            new[] { -Half + 0.5, Half - 0.25, 0.75 },
            new[] { Half - 0.25, -Half + 0.5, -0.75 },
            new[] { -2147000.0, 2147000.0, Wrap - 4294000.0 },
            new[] { 2147000.0, -2147000.0, 4294000.0 - Wrap },
            new[] { Half, 0.0, Half },
            new[] { 0.0, Half, -Half },
            new[] { Half + 0.001, 0.0, 0.001 - Half },
            new[] { 0.0, Half + 0.001, Half - 0.001 },
            new[] { 1000000.0, -1000000.0, 2000000.0 },
            new[] { -1000000.0, 1000000.0, -2000000.0 },
        };

        [Test]
        public void ModelDeltaMatchesTheTable()
        {
            foreach (double[] c in Cases) Assert.AreEqual(c[2], AsoTime.ModelDelta(c[0], c[1]), 1e-6, c[0] + " - " + c[1]);
        }

        [Test]
        public void DeltaIsTheModelOutsideUdon()
        {
            foreach (double[] c in Cases) Assert.AreEqual(AsoTime.ModelDelta(c[0], c[1]), AsoTime.Delta(c[0], c[1]));
        }

        [Test]
        public void ModelDeltaIsAntisymmetricAwayFromTheHalfWrap()
        {
            foreach (double[] c in Cases)
            {
                if (System.Math.Abs(System.Math.Abs(c[2]) - Half) < 1.0) continue;
                Assert.AreEqual(-AsoTime.ModelDelta(c[0], c[1]), AsoTime.ModelDelta(c[1], c[0]), 1e-6);
            }
        }

        [Test]
        public void ElapsedTimeSurvivesTheWrap()
        {
            double then = Half - 30.0;
            for (double dt = 0.0; dt <= 120.0; dt += 7.5)
            {
                double now = then + dt;
                if (now > Half) now -= Wrap;
                Assert.AreEqual(dt, AsoTime.Delta(now, then), 1e-6);
            }
        }

        [Test]
        public void ANonFiniteClockDoesNotThrow()
        {
            Assert.IsNaN(AsoTime.ModelDelta(double.NaN, 1.0));
            Assert.IsTrue(double.IsInfinity(AsoTime.ModelDelta(double.PositiveInfinity, 1.0)));
        }
    }
}
