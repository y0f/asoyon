using System;
using Asoyon.Core;

namespace Asoyon.Tests.Sim
{
    public sealed class SimRng
    {
        private int state;

        public SimRng(int seed)
        {
            state = AsoNum.Mix(seed ^ AsoNum.GOLDEN);
        }

        public int Next()
        {
            state = AsoNum.Mix(state);
            return state & 0x7FFFFFFF;
        }

        public double Unit()
        {
            return Next() / 2147483648.0;
        }

        public double Range(double min, double max)
        {
            return min + (max - min) * Unit();
        }

        public int Int(int count)
        {
            return count <= 0 ? 0 : Next() % count;
        }

        public bool Chance(double probability)
        {
            return probability > 0.0 && Unit() < probability;
        }

        public SimRng Fork()
        {
            return new SimRng(Next());
        }
    }

    public static class SimClock
    {
        public const double PERIOD = 4294967.296;
        public const double HALF = 2147483.648;

        public static double Wrap(double seconds)
        {
            double t = (seconds + HALF) % PERIOD;
            if (t < 0.0) t += PERIOD;
            return t - HALF;
        }

        public static double StartBeforeWrap(double secondsBefore)
        {
            return HALF - secondsBefore;
        }
    }

    public sealed class SimQueue
    {
        private double[] times = new double[256];
        private long[] order = new long[256];
        private Action[] acts = new Action[256];
        private int count;
        private long next;

        public int Count { get { return count; } }
        public double NextTime { get { return times[0]; } }

        public void Add(double time, Action act)
        {
            if (count == times.Length)
            {
                Array.Resize(ref times, count * 2);
                Array.Resize(ref order, count * 2);
                Array.Resize(ref acts, count * 2);
            }
            int i = count++;
            long seq = next++;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (!Before(time, seq, times[parent], order[parent])) break;
                Move(parent, i);
                i = parent;
            }
            times[i] = time;
            order[i] = seq;
            acts[i] = act;
        }

        public Action Pop(out double time)
        {
            time = times[0];
            Action act = acts[0];
            count--;
            double t = times[count];
            long seq = order[count];
            Action last = acts[count];
            acts[count] = null;
            int i = 0;
            while (true)
            {
                int child = i * 2 + 1;
                if (child >= count) break;
                if (child + 1 < count && Before(times[child + 1], order[child + 1], times[child], order[child])) child++;
                if (!Before(times[child], order[child], t, seq)) break;
                Move(child, i);
                i = child;
            }
            if (count > 0)
            {
                times[i] = t;
                order[i] = seq;
                acts[i] = last;
            }
            return act;
        }

        private static bool Before(double ta, long sa, double tb, long sb)
        {
            return ta < tb || (ta == tb && sa < sb);
        }

        private void Move(int from, int to)
        {
            times[to] = times[from];
            order[to] = order[from];
            acts[to] = acts[from];
        }
    }
}
