using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoSubCueTests
    {
        // 0: [1000,3000)  1: [2000,6000)  2: [10000,12000)  3: [12000,13000)  4: [20000,21000)  5: [20000,25000)  6: [20000,22000)  7: [30000,30001)
        private static readonly int[] Starts = { 1000, 2000, 10000, 12000, 20000, 20000, 20000, 30000 };
        private static readonly int[] Ends = { 3000, 6000, 12000, 13000, 21000, 25000, 22000, 30001 };

        private static readonly int[] Hints = { int.MinValue, -2, -1, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 100, int.MaxValue };

        private static int Reference(int[] starts, int[] ends, int count, int t)
        {
            for (int i = 0; i < count; i++)
            {
                if (starts[i] <= t && t < ends[i]) return i;
            }
            return -1;
        }

        [TestCase(int.MinValue, -1)]
        [TestCase(-1, -1)]
        [TestCase(0, -1)]
        [TestCase(999, -1)]
        [TestCase(1000, 0)]
        [TestCase(1999, 0)]
        [TestCase(2000, 0)]
        [TestCase(2999, 0)]
        [TestCase(3000, 1)]
        [TestCase(5999, 1)]
        [TestCase(6000, -1)]
        [TestCase(9999, -1)]
        [TestCase(10000, 2)]
        [TestCase(11999, 2)]
        [TestCase(12000, 3)]
        [TestCase(12999, 3)]
        [TestCase(13000, -1)]
        [TestCase(19999, -1)]
        [TestCase(20000, 4)]
        [TestCase(21999, 5)]
        [TestCase(22000, 5)]
        [TestCase(24999, 5)]
        [TestCase(25000, -1)]
        [TestCase(29999, -1)]
        [TestCase(30000, 7)]
        [TestCase(30001, -1)]
        [TestCase(int.MaxValue, -1)]
        public void FindOnATrackWithGapsAndOverlaps(int t, int expected)
        {
            Assert.AreEqual(expected, Reference(Starts, Ends, Starts.Length, t), "the table disagrees with the reference");
            foreach (int hint in Hints)
            {
                Assert.AreEqual(expected, AsoSubCue.Find(Starts, Ends, Starts.Length, t, hint), "hint " + hint);
            }
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(int.MinValue)]
        public void FindWithoutCuesIsMinusOne(int count)
        {
            foreach (int hint in Hints)
            {
                Assert.AreEqual(-1, AsoSubCue.Find(Starts, Ends, count, 1500, hint));
            }
            Assert.AreEqual(-1, AsoSubCue.Find(new int[0], new int[0], 0, 0, 0));
        }

        [Test]
        public void StartIsInclusiveAndEndIsExclusive()
        {
            int[] starts = { 100 };
            int[] ends = { 200 };
            Assert.AreEqual(-1, AsoSubCue.Find(starts, ends, 1, 99, -1));
            Assert.AreEqual(0, AsoSubCue.Find(starts, ends, 1, 100, -1));
            Assert.AreEqual(0, AsoSubCue.Find(starts, ends, 1, 199, 0));
            Assert.AreEqual(-1, AsoSubCue.Find(starts, ends, 1, 200, 0));
        }

        [Test]
        public void CuesPastCountAreNotSeen()
        {
            Assert.AreEqual(-1, AsoSubCue.Find(Starts, Ends, 2, 10500, 2));
            Assert.AreEqual(-1, AsoSubCue.Find(Starts, Ends, 2, 10500, 1));
            Assert.AreEqual(1, AsoSubCue.Find(Starts, Ends, 2, 5000, 7));
            Assert.AreEqual(2, AsoSubCue.Find(Starts, Ends, 3, 10500, 2));
        }

        // The rule R7 uses for the stacked second cue.
        private static int Second(int[] starts, int[] ends, int count, int t, int first)
        {
            if (first < 0) return -1;
            for (int j = first + 1; j < count && starts[j] <= t; j++)
            {
                if (t < ends[j]) return j;
            }
            return -1;
        }

        [TestCase(-1, -1, -1)]
        [TestCase(0, 0, -1)]
        [TestCase(1500, 0, 1)]
        [TestCase(2500, 0, -1)]
        [TestCase(3500, 0, 2)]
        [TestCase(4000, 0, -1)]
        [TestCase(5000, 0, -1)]
        [TestCase(9999, 0, -1)]
        [TestCase(10000, -1, -1)]
        public void LongCueOverShortOnes(int t, int first, int second)
        {
            int[] starts = { 0, 1000, 3000 };
            int[] ends = { 10000, 2000, 4000 };
            Assert.AreEqual(first, Reference(starts, ends, 3, t), "the table disagrees with the reference");
            foreach (int hint in Hints)
            {
                Assert.AreEqual(first, AsoSubCue.Find(starts, ends, 3, t, hint), "hint " + hint);
            }
            Assert.AreEqual(second, Second(starts, ends, 3, t, first));
        }

        [Test]
        public void TheSecondOfTwoStackedCuesIsTheNextActiveIndex()
        {
            Assert.AreEqual(0, AsoSubCue.Find(Starts, Ends, Starts.Length, 2500, -1));
            Assert.AreEqual(1, Second(Starts, Ends, Starts.Length, 2500, 0));
            Assert.AreEqual(4, AsoSubCue.Find(Starts, Ends, Starts.Length, 20500, -1));
            Assert.AreEqual(5, Second(Starts, Ends, Starts.Length, 20500, 4));
            Assert.AreEqual(5, AsoSubCue.Find(Starts, Ends, Starts.Length, 21500, -1));
            Assert.AreEqual(6, Second(Starts, Ends, Starts.Length, 21500, 5));
        }

        [Test]
        public void LongCueIsFoundBehindAsManyLaterStartsAsTheLookback()
        {
            int n = AsoSubCue.LOOKBACK + 2;
            int[] starts = new int[n];
            int[] ends = new int[n];
            ends[0] = 1000000;
            for (int i = 1; i < n; i++)
            {
                starts[i] = i * 1000;
                ends[i] = i * 1000 + 500;
            }
            foreach (int hint in Hints)
            {
                Assert.AreEqual(0, AsoSubCue.Find(starts, ends, n - 1, (n - 2) * 1000 + 700, hint), "hint " + hint);
                Assert.AreEqual(-1, AsoSubCue.Find(starts, ends, n, (n - 1) * 1000 + 700, hint), "past the lookback, hint " + hint);
            }
        }

        [Test]
        public void NegativeTimesFromAnOffsetAreHandled()
        {
            int[] starts = { -5000, 0, 4000 };
            int[] ends = { -1000, 2000, 5000 };
            Assert.AreEqual(0, AsoSubCue.Find(starts, ends, 3, -3000, -1));
            Assert.AreEqual(-1, AsoSubCue.Find(starts, ends, 3, -500, 0));
            Assert.AreEqual(1, AsoSubCue.Find(starts, ends, 3, 0, 0));
        }

        [Test]
        public void EveryHintGivesTheAnswerOfALinearScan()
        {
            int x = 20261223;
            for (int round = 0; round < 40; round++)
            {
                int count = round % 13 + 1;
                int[] starts = new int[count + 2];
                int[] ends = new int[count + 2];
                int t0 = 0;
                for (int i = 0; i < count; i++)
                {
                    x = AsoNum.Mix(x);
                    t0 += (x & 0x7FFFFFFF) % 4 * 100;
                    x = AsoNum.Mix(x);
                    starts[i] = t0;
                    ends[i] = t0 + 1 + (x & 0x7FFFFFFF) % 400;
                }
                starts[count] = 0;
                ends[count] = int.MaxValue;
                for (int t = -100; t <= t0 + 1000; t += 50)
                {
                    int expected = Reference(starts, ends, count, t);
                    for (int hint = -2; hint <= count + 1; hint++)
                    {
                        Assert.AreEqual(expected, AsoSubCue.Find(starts, ends, count, t, hint), "round " + round + " t " + t + " hint " + hint);
                    }
                }
            }
        }

        [Test]
        public void PlaybackWithTheLastResultAsHintMatchesALinearScan()
        {
            int hint = -1;
            for (int t = 0; t <= 31000; t += 100)
            {
                int found = AsoSubCue.Find(Starts, Ends, Starts.Length, t, hint);
                Assert.AreEqual(Reference(Starts, Ends, Starts.Length, t), found, "t " + t);
                hint = found;
            }
            for (int t = 31000; t >= 0; t -= 700)
            {
                int found = AsoSubCue.Find(Starts, Ends, Starts.Length, t, hint);
                Assert.AreEqual(Reference(Starts, Ends, Starts.Length, t), found, "t " + t);
                hint = found;
            }
        }

        [Test]
        public void FindOnAParsedTrack()
        {
            const string text = "00:00:10,000 --> 00:00:12,000\nc\n\n00:00:01,000 --> 00:00:03,000\na\n\n00:00:02,000 --> 00:00:06,000\nb\n";
            int[] starts = new int[8];
            int[] ends = new int[8];
            string[] texts = new string[8];
            int[] state = AsoSubParse.Begin(text);
            while (!AsoSubParse.Step(state, text, 2, starts, ends, texts)) { }
            int count = AsoSubParse.Count(state);
            Assert.AreEqual(3, count);
            Assert.AreEqual(-1, AsoSubCue.Find(starts, ends, count, 500, -1));
            Assert.AreEqual(0, AsoSubCue.Find(starts, ends, count, 2500, -1));
            Assert.AreEqual(1, AsoSubCue.Find(starts, ends, count, 4000, 0));
            Assert.AreEqual(-1, AsoSubCue.Find(starts, ends, count, 8000, 1));
            Assert.AreEqual(2, AsoSubCue.Find(starts, ends, count, 11000, -1));
        }
    }
}
