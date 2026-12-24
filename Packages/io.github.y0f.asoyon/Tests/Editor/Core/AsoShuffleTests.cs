using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoShuffleTests
    {
        private static readonly int[] Seeds = { 0, 1, -1, 255, 256, 0x1234, 0x00FFFF00, 0x7FFFFFFF, int.MinValue, AsoNum.GOLDEN, 0x5A5A5A5A, -123456789 };

        private static int[] Order(int n, int seed)
        {
            int[] order = new int[n];
            int x = AsoShuffle.First(n, seed);
            for (int i = 0; i < n; i++)
            {
                Assert.GreaterOrEqual(x, 0, "n " + n + " seed " + seed + " step " + i);
                Assert.Less(x, n, "n " + n + " seed " + seed + " step " + i);
                order[i] = x;
                x = AsoShuffle.Next(n, x, true, seed, false);
            }
            Assert.AreEqual(AsoK.SHUFFLE_END, x, "n " + n + " seed " + seed + " does not close after n tracks");
            return order;
        }

        private static void AssertPermutation(int n, int seed)
        {
            bool[] seen = new bool[n];
            foreach (int x in Order(n, seed))
            {
                Assert.IsFalse(seen[x], "n " + n + " seed " + seed + " repeats " + x);
                seen[x] = true;
            }
        }

        [TestCase(5, -1, false, 0)]
        [TestCase(5, 0, false, 1)]
        [TestCase(5, 3, false, 4)]
        [TestCase(5, 4, false, AsoK.SHUFFLE_END)]
        [TestCase(5, 4, true, 0)]
        [TestCase(1, 0, false, AsoK.SHUFFLE_END)]
        [TestCase(1, 0, true, 0)]
        [TestCase(5, 9, false, AsoK.SHUFFLE_END)]
        [TestCase(5, 9, true, 0)]
        [TestCase(5, int.MaxValue, false, AsoK.SHUFFLE_END)]
        [TestCase(5, int.MaxValue, true, 0)]
        [TestCase(5, -7, false, 0)]
        [TestCase(5, int.MinValue, true, 0)]
        [TestCase(0, 0, true, AsoK.SHUFFLE_END)]
        [TestCase(-3, 0, true, AsoK.SHUFFLE_END)]
        public void InOrderStepsToTheNextTrack(int n, int current, bool repeatAll, int expected)
        {
            Assert.AreEqual(expected, AsoShuffle.Next(n, current, false, 0x1234, repeatAll));
        }

        [Test]
        public void InOrderIgnoresTheSeed()
        {
            foreach (int seed in Seeds) Assert.AreEqual(3, AsoShuffle.Next(8, 2, false, seed, false));
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(int.MinValue)]
        public void AnEmptyListHasNoFirstAndNoNext(int n)
        {
            Assert.AreEqual(-1, AsoShuffle.First(n, 99));
            Assert.AreEqual(AsoK.SHUFFLE_END, AsoShuffle.Next(n, 0, true, 99, true));
            Assert.AreEqual(AsoK.SHUFFLE_END, AsoShuffle.Next(n, 0, true, 99, false));
        }

        [Test]
        public void ShuffleVisitsEveryTrackOnceForEverySize()
        {
            for (int n = 1; n <= 260; n++)
            {
                foreach (int seed in Seeds) AssertPermutation(n, seed);
            }
        }

        [TestCase(1023)]
        [TestCase(1024)]
        [TestCase(1025)]
        [TestCase(5000)]
        [TestCase(65537)]
        [TestCase(100003)]
        public void ShuffleVisitsEveryTrackOnceWhenTheProductOverflows(int n)
        {
            AssertPermutation(n, 0x7FFFFFFF);
            AssertPermutation(n, -1);
            AssertPermutation(n, 0x00ABCDEF);
        }

        [Test]
        public void TheCycleEndsWithReseedUnderRepeatAll()
        {
            foreach (int seed in Seeds)
            {
                for (int n = 1; n <= 40; n++)
                {
                    int[] order = Order(n, seed);
                    Assert.AreEqual(AsoK.SHUFFLE_RESEED, AsoShuffle.Next(n, order[n - 1], true, seed, true));
                    for (int i = 0; i < n - 1; i++) Assert.AreEqual(order[i + 1], AsoShuffle.Next(n, order[i], true, seed, true));
                }
            }
        }

        [Test]
        public void ASingleTrackClosesItsCycleAtOnce()
        {
            Assert.AreEqual(0, AsoShuffle.First(1, 77));
            Assert.AreEqual(AsoK.SHUFFLE_END, AsoShuffle.Next(1, 0, true, 77, false));
            Assert.AreEqual(AsoK.SHUFFLE_RESEED, AsoShuffle.Next(1, 0, true, 77, true));
        }

        [TestCase(-1)]
        [TestCase(-50)]
        [TestCase(10)]
        [TestCase(int.MaxValue)]
        [TestCase(int.MinValue)]
        public void ShuffleFromOutsideTheListStartsTheOrder(int current)
        {
            foreach (int seed in Seeds)
            {
                Assert.AreEqual(AsoShuffle.First(10, seed), AsoShuffle.Next(10, current, true, seed, false));
                Assert.AreEqual(AsoShuffle.First(10, seed), AsoShuffle.Next(10, current, true, seed, true));
            }
        }

        [Test]
        public void FirstIsTheSeedWalkedIntoTheList()
        {
            Assert.AreEqual(5, AsoShuffle.First(8, 5));
            Assert.AreEqual(5, AsoShuffle.First(8, 0x105));
            Assert.AreEqual(3, AsoShuffle.First(6, 3));
            for (int seed = 0; seed < 64; seed++)
            {
                int first = AsoShuffle.First(6, seed);
                if ((seed & 7) < 6) Assert.AreEqual(seed & 7, first);
                Assert.Less(first, 6);
            }
        }

        [Test]
        public void TheOrderDependsOnTheSeed()
        {
            int distinct = 0;
            int[] reference = Order(32, 1);
            for (int seed = 2; seed < 40; seed++)
            {
                int[] order = Order(32, seed * 7919);
                for (int i = 0; i < 32; i++)
                {
                    if (order[i] == reference[i]) continue;
                    distinct++;
                    break;
                }
            }
            Assert.Greater(distinct, 30);
        }

        [Test]
        public void AnyAuthorityContinuesTheSameOrder()
        {
            int[] order = Order(50, 0x0BADF00D);
            for (int i = 0; i < 49; i++) Assert.AreEqual(order[i + 1], AsoShuffle.Next(50, order[i], true, 0x0BADF00D, false));
        }

        [Test]
        public void ReseedingWithMixGivesAnotherValidOrder()
        {
            int seed = 42;
            for (int round = 0; round < 20; round++)
            {
                AssertPermutation(17, seed);
                seed = AsoNum.Mix(seed);
            }
        }

        [TestCase(int.MaxValue)]
        [TestCase(AsoK.SHUFFLE_N_MAX)]
        [TestCase(AsoK.SHUFFLE_N_MAX + 1)]
        public void AListBeyondTheIdRangeStaysInRange(int n)
        {
            foreach (int seed in Seeds)
            {
                int first = AsoShuffle.First(n, seed);
                Assert.GreaterOrEqual(first, 0);
                Assert.Less(first, AsoK.SHUFFLE_N_MAX);
                int next = AsoShuffle.Next(n, first, true, seed, true);
                Assert.GreaterOrEqual(next, AsoK.SHUFFLE_RESEED);
                Assert.Less(next, AsoK.SHUFFLE_N_MAX);
            }
        }

        [Test]
        public void ResultCodesAreNotIndices()
        {
            Assert.Less(AsoK.SHUFFLE_END, 0);
            Assert.Less(AsoK.SHUFFLE_RESEED, 0);
            Assert.AreNotEqual(AsoK.SHUFFLE_END, AsoK.SHUFFLE_RESEED);
        }
    }
}
