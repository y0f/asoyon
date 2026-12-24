using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;

namespace Asoyon.Tests.Sim
{
    // One failing run: what is needed to repeat it (SimProperty.Run) and everything it broke.
    public sealed class SimFailure
    {
        public string Profile;
        public int Seed;
        public List<SimViolation> Violations;

        public string Describe(int invariant)
        {
            SimViolation v = Violations.Find(x => Matches(x, invariant));
            return v == null ? null : "seed " + Seed + ", profile " + Profile + ": " + v;
        }

        // A run that shows nothing (invariant 0) is a failure of every class.
        public bool Breaks(int invariant)
        {
            return Violations.Exists(x => Matches(x, invariant));
        }

        private static bool Matches(SimViolation v, int invariant)
        {
            return invariant == 0 || v.Invariant == invariant || v.Invariant == 0;
        }
    }

    // Runs seeds on several threads. A run shares nothing with another, and results are read back in seed order, so the report is the same
    // for every number of threads.
    public static class SimSweep
    {
        public const int MAX_THREADS = 12;
        public const int REPORTED = 10;
        private const int BLOCK = 96;

        public static int Threads()
        {
            int threads;
            string text = Environment.GetEnvironmentVariable("ASO_SIM_THREADS");
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out threads) && threads > 0
                ? threads : Math.Max(1, Math.Min(MAX_THREADS, Environment.ProcessorCount));
        }

        public static List<SimFailure> Failures(string profile, int from, int to, int threads = 0)
        {
            List<SimViolation>[] runs = new List<SimViolation>[Math.Max(to - from + 1, 0)];
            Each(runs.Length, threads, i =>
            {
                List<SimViolation> found = SimProperty.Run(SimProfile.ByName(profile), from + i);
                if (found.Count > 0) runs[i] = found;
            });
            List<SimFailure> failures = new List<SimFailure>();
            for (int i = 0; i < runs.Length; i++)
            {
                if (runs[i] != null) failures.Add(new SimFailure { Profile = profile, Seed = from + i, Violations = runs[i] });
            }
            return failures;
        }

        // The lowest seed that satisfies the test, 0 when none does. Whole blocks are run, so it does not depend on which thread is first.
        public static int First(int seeds, Func<int, bool> fails, int threads = 0)
        {
            for (int start = 1; start <= seeds; start += BLOCK)
            {
                int first = start;
                bool[] hit = new bool[Math.Min(BLOCK, seeds - start + 1)];
                Each(hit.Length, threads, i => hit[i] = fails(first + i));
                int at = Array.IndexOf(hit, true);
                if (at >= 0) return first + at;
            }
            return 0;
        }

        // The failures of one invariant (0: of any), the first ones in full. Null when there are none.
        public static string Report(List<SimFailure> failures, int invariant, int seeds)
        {
            List<string> lines = new List<string>();
            int count = 0;
            foreach (SimFailure f in failures)
            {
                if (!f.Breaks(invariant)) continue;
                count++;
                if (lines.Count < REPORTED) lines.Add(f.Describe(invariant));
            }
            return count == 0 ? null : count + " of " + seeds + " seeds fail\n" + string.Join("\n", lines.ToArray());
        }

        // Runs the body once for every index below the count.
        public static void Each(int count, int threads, Action<int> body)
        {
            if (threads <= 0) threads = Threads();
            int next = -1;
            Exception error = null;
            ThreadStart work = () =>
            {
                try
                {
                    int i;
                    while (error == null && (i = Interlocked.Increment(ref next)) < count) body(i);
                }
                catch (Exception e)
                {
                    Interlocked.CompareExchange(ref error, e, null);
                }
            };
            Thread[] others = new Thread[Math.Max(Math.Min(threads, count) - 1, 0)];
            for (int i = 0; i < others.Length; i++)
            {
                others[i] = new Thread(work) { IsBackground = true, CurrentCulture = CultureInfo.CurrentCulture };
                others[i].Start();
            }
            work();
            foreach (Thread t in others) t.Join();
            if (error != null) throw new InvalidOperationException("a seeded run failed outside the checks: " + error.Message, error);
        }
    }
}
