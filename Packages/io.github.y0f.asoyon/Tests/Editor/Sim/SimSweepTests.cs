using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Asoyon.Tests.Sim
{
    public class SimSweepTests
    {
        private static SimFailure Failure(int seed, int invariant)
        {
            return new SimFailure
            {
                Profile = "ordered", Seed = seed,
                Violations = new List<SimViolation> { new SimViolation { Invariant = invariant, At = 1.5, Text = "broken" } }
            };
        }

        [Test]
        public void First_IsTheLowestSeedForEveryNumberOfThreads()
        {
            Func<int, bool> fails = seed => seed == 150 || seed == 101 || seed == 380;
            foreach (int threads in new[] { 1, 3, 12 }) Assert.AreEqual(101, SimSweep.First(400, fails, threads));
            Assert.AreEqual(0, SimSweep.First(100, fails, 4), "the budget ends before it");
            Assert.AreEqual(101, SimSweep.First(101, fails, 4), "the last seed of the budget counts");
            Assert.AreEqual(0, SimSweep.First(0, fails, 4));
        }

        [Test]
        public void Failures_RunsEverySeedAndAnswersInSeedOrder()
        {
            List<string> reports = new List<string>();
            foreach (int threads in new[] { 1, 8 })
            {
                List<string> found = new List<string>();
                SimSweep.Each(60, threads, i =>
                {
                    List<SimViolation> run = SimProperty.Run(SimProfile.Ordered(), i + 1, SimMutation.LIVENESS_TAKEOVER);
                    lock (found) found.Add((i + 1).ToString("000") + ": " + string.Join(" | ", run.ConvertAll(v => v.ToString()).ToArray()));
                });
                found.Sort(string.CompareOrdinal);
                Assert.AreEqual(60, found.Count);
                reports.Add(string.Join("\n", found.ToArray()));
            }
            Assert.AreEqual(reports[0], reports[1], "a run shares nothing with the runs beside it");
        }

        [Test]
        public void Report_NamesTheProfileAndTheSeedOfTheFirstFailures()
        {
            List<SimFailure> failures = new List<SimFailure>();
            for (int seed = 1; seed <= 15; seed++) failures.Add(Failure(seed, seed == 3 ? 4 : 2));
            string report = SimSweep.Report(failures, 2, 100);
            StringAssert.StartsWith("14 of 100 seeds fail\nseed 1, profile ordered: I2 at 1.500", report);
            Assert.AreEqual(1 + SimSweep.REPORTED, report.Split('\n').Length);
            StringAssert.DoesNotContain("seed 3,", report);
            StringAssert.StartsWith("1 of 100 seeds fail", SimSweep.Report(failures, 4, 100));
            Assert.IsNull(SimSweep.Report(failures, 7, 100));
            StringAssert.StartsWith("15 of", SimSweep.Report(failures, 0, 100));
        }

        [Test]
        public void Report_ARunThatShowsNothingFailsEveryInvariant()
        {
            List<SimFailure> failures = new List<SimFailure> { Failure(9, 0) };
            StringAssert.Contains("seed 9", SimSweep.Report(failures, 7, 100));
        }

        [TestCase(1)]
        [TestCase(6)]
        public void Each_AnErrorOutsideTheChecksReachesTheTest(int threads)
        {
            InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => SimSweep.Each(50, threads, i =>
            {
                if (i == 20) throw new FormatException("seed 20");
            }));
            StringAssert.Contains("seed 20", error.Message);
        }
    }
}
