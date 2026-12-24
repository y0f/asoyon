using System;
using System.Collections.Generic;
using Asoyon.Core;

namespace Asoyon.Tests.Sim
{
    public sealed class SimWorld
    {
        // More than this many events inside a millisecond is a loop, in the kernel or in the simulator: the run fails instead of hanging.
        public const int INSTANT_EVENTS = 20000;
        public const double INSTANT = 0.001;

        public readonly SimProfile Profile;
        public readonly int Seed;
        public readonly SimRng Rng;
        public readonly SimRng FaultRng;
        public readonly SimRng ClockRng;
        public readonly SimRng FrameRng;
        public readonly SimNetwork Net;
        public readonly List<SimClient> Clients = new List<SimClient>();
        public readonly Dictionary<string, SimMedia> Media = new Dictionary<string, SimMedia>();
        public readonly int[] CfgI = SimBag.DefaultCfgI();
        public readonly double[] CfgD = SimBag.DefaultCfgD();
        public readonly int[] CfgTiers = new int[2 * AsoK.ACT_COUNT];
        public SimMedia DefaultMedia = new SimMedia();
        public Func<int, ISimKernel> NewKernel = id => new CoreKernel();
        public Func<int, int, bool> TransferRule;
        public Action<SimClient> AfterStep;
        // For a tool that follows a failing scenario: it sees every world a test builds and can wrap its kernels.
        public static Action<SimWorld> Created;
        public int Mutation;
        public int JoinFlags;
        public double Now;
        public long Events;

        private readonly SimQueue queue = new SimQueue();
        private int nextId = 1;
        private double instantStart;
        private int instantEvents;

        public SimWorld(SimProfile profile = null, int seed = 1)
        {
            Profile = profile ?? SimProfile.Ordered();
            Seed = seed;
            Rng = new SimRng(seed);
            FaultRng = new SimRng(seed * 31 + 7);
            ClockRng = new SimRng(seed * 131 + 3);
            FrameRng = new SimRng(seed * 191 + 11);
            Net = new SimNetwork(this);
            if (Created != null) Created(this);
        }

        public void At(double time, Action act)
        {
            queue.Add(time < Now ? Now : time, act);
        }

        public void Run(double seconds)
        {
            double end = Now + seconds;
            while (queue.Count > 0 && queue.NextTime <= end)
            {
                double time;
                Action act = queue.Pop(out time);
                if (time > Now) Now = time;
                Events++;
                if (Now - instantStart > INSTANT)
                {
                    instantStart = Now;
                    instantEvents = 0;
                }
                if (++instantEvents > INSTANT_EVENTS) throw new InvalidOperationException("more than " + INSTANT_EVENTS + " events in one instant");
                act();
            }
            Now = end;
        }

        public bool RunUntil(Func<bool> done, double limit, double step = 0.1)
        {
            double end = Now + limit;
            while (!done())
            {
                if (Now >= end) return false;
                Run(step);
            }
            return true;
        }

        public SimClient Join(int playerFlags = 0)
        {
            SimClient c = new SimClient(this, nextId++, NewKernel(nextId - 1));
            c.PlayerFlags = playerFlags | JoinFlags;
            c.ClockOffset = Rng.Range(-Profile.ClockOffsetMax, Profile.ClockOffsetMax);
            c.Drift = Rng.Range(-Profile.DriftMax, Profile.DriftMax);
            c.SettledAt = Now + Rng.Range(Profile.SettleMin, Profile.SettleMax);
            Clients.Add(c);
            Net.Joined(c);
            c.Start();
            NotifyOthers(c);
            return c;
        }

        public SimClient[] JoinMany(int count)
        {
            SimClient[] joined = new SimClient[count];
            for (int i = 0; i < count; i++) joined[i] = Join();
            return joined;
        }

        public void Leave(SimClient c)
        {
            if (c.Left) return;
            c.Left = true;
            NotifyOthers(c);
            if (Net.TrueOwner == c.Id) Net.OwnerLeft();
        }

        public void Suspend(SimClient c)
        {
            if (!c.Awake) return;
            c.Sleep();
            NotifyOthers(c);
        }

        public void Wake(SimClient c)
        {
            if (!c.Suspended || c.Left) return;
            c.StaleViewUntil = Now + Rng.Range(0.0, Profile.StaleOwnerViewMax);
            At(c.StaleViewUntil, () => Net.SyncView(c));
            c.WakeUp();
            Net.Roused(c);
            Net.Redeliver(c);
            NotifyOthers(c);
        }

        public void Freeze(SimClient c, double seconds)
        {
            if (!c.Awake) return;
            c.Freeze();
            At(Now + seconds, () =>
            {
                c.Thaw();
                Net.Roused(c);
            });
        }

        public void Heal()
        {
            foreach (SimClient c in Clients) Wake(c);
        }

        public SimClient Find(int id)
        {
            foreach (SimClient c in Clients)
            {
                if (c.Id == id && !c.Left) return c;
            }
            return null;
        }

        public int Present()
        {
            int n = 0;
            foreach (SimClient c in Clients) if (!c.Left) n++;
            return n;
        }

        public List<SimClient> AwakeClients()
        {
            return Clients.FindAll(c => c.Awake);
        }

        public List<SimClient> ActingAuthorities()
        {
            return Clients.FindAll(c => c.Awake && c.Acting);
        }

        public SimClient Authority()
        {
            List<SimClient> acting = ActingAuthorities();
            return acting.Count == 1 ? acting[0] : null;
        }

        public SimClient Master()
        {
            foreach (SimClient c in Clients)
            {
                if (!c.Left) return c;
            }
            return null;
        }

        public void Roster(SimClient viewer, out int[] ids, out int[] flags)
        {
            List<SimClient> present = Clients.FindAll(c => !c.Left);
            ids = new int[present.Count];
            flags = new int[present.Count];
            for (int i = 0; i < present.Count; i++)
            {
                SimClient c = present[i];
                ids[i] = c.Id;
                flags[i] = FlagsOf(c) | (c.Suspended && c.MarksSuspended && c != viewer ? AsoK.RF_SUSPENDED : 0);
            }
        }

        public int CallerFlags(int playerId)
        {
            SimClient c = Find(playerId);
            return c == null ? 0 : FlagsOf(c);
        }

        public bool TransferAllowed(SimClient requester, SimClient owner)
        {
            if (TransferRule != null) return TransferRule(requester.Id, owner == null ? -1 : owner.Id);
            bool gone = owner == null || owner.Left || (owner.Suspended && owner.MarksSuspended);
            return AsoLiveness.AllowTransfer(requester.Id, requester.Id, CfgI[AsoK.CI_TRANSFER_RULE], gone);
        }

        public SimMedia MediaFor(SimClient c, string url)
        {
            SimMedia media;
            if (c.Backend.Overrides.TryGetValue(url, out media)) return media;
            return Media.TryGetValue(url, out media) ? media : DefaultMedia;
        }

        public void Stepped(SimClient c)
        {
            if (AfterStep != null) AfterStep(c);
        }

        private int FlagsOf(SimClient c)
        {
            return c.PlayerFlags | (c == Master() ? AsoK.RF_MASTER : 0);
        }

        private void NotifyOthers(SimClient about)
        {
            foreach (SimClient c in Clients)
            {
                if (c.Left || c == about) continue;
                SimClient target = c;
                At(Now + Rng.Range(0.02, 0.2), target.NotifyRoster);
            }
        }
    }
}
