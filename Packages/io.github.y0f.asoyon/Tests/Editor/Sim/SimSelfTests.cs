using System;
using System.Collections.Generic;
using Asoyon.Core;
using NUnit.Framework;
using VRC.SDKBase;

namespace Asoyon.Tests.Sim
{
    internal static class Probes
    {
        public const double EPS = 1e-6;

        public static SimProfile Fixed()
        {
            return new SimProfile
            {
                Name = "fixed", EventDelayMin = 0.1, EventDelayMax = 0.1, SyncDelayMin = 0.1, SyncDelayMax = 0.1, OwnerDelayMin = 0.1, OwnerDelayMax = 0.1,
                NoOwnerMin = 0.5, NoOwnerMax = 0.5, ClockOffsetMax = 0.0, ClockJitter = 0.0, DriftMax = 0.0, HitchChance = 0.0, SettleMin = 0.5, SettleMax = 0.5,
                SkipIntermediate = 1.0, StaleOwnerViewMax = 0.0, JoinStateDelayMax = 0.1
            };
        }

        public static SimWorld World(SimProfile profile = null, int seed = 1)
        {
            SimWorld world = new SimWorld(profile ?? Fixed(), seed);
            world.NewKernel = id => new ProbeKernel();
            world.TransferRule = (requester, owner) => true;
            SimScript.Catalog(world);
            return world;
        }

        public static void SetI(SimClient c, int index, int value)
        {
            ((int[])c.Bag[AsoK.BAG_I])[index] = value;
        }

        public static void SetD(SimClient c, int index, double value)
        {
            ((double[])c.Bag[AsoK.BAG_D])[index] = value;
        }

        public static void SetUrl(SimClient c, string main)
        {
            ((VRCUrl[])c.Bag[AsoK.BAG_U])[AsoK.U_MAIN] = new VRCUrl(main);
        }

        public static void OnUser(SimClient c, Action<ProbeKernel, ProbeEvent> act)
        {
            c.Probe.React = (k, e) => { if (e.Ev == AsoK.EV_USER) act(k, e); };
        }

        public static void Do(SimClient c, Action<ProbeKernel> act)
        {
            Action<ProbeKernel, ProbeEvent> before = c.Probe.React;
            c.Probe.React = (k, e) => { if (e.Ev == AsoK.EV_USER && e.I[0] == 99) act(k); };
            c.User(99);
            c.Probe.React = before;
        }

        public static ProbeEvent Last(SimClient c, int ev)
        {
            List<ProbeEvent> found = c.Probe.Of(ev);
            return found.Count == 0 ? null : found[found.Count - 1];
        }
    }

    public class SimClockTests
    {
        [Test]
        public void Rng_IsDeterministicPerSeed()
        {
            SimRng a = new SimRng(42), b = new SimRng(42), c = new SimRng(43);
            bool differs = false;
            for (int i = 0; i < 1000; i++)
            {
                int x = a.Next();
                Assert.AreEqual(x, b.Next());
                Assert.GreaterOrEqual(x, 0);
                if (x != c.Next()) differs = true;
            }
            Assert.IsTrue(differs);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(-1)]
        [TestCase(int.MinValue)]
        [TestCase(AsoNum.GOLDEN)]
        public void Rng_CoversItsRangeForEverySeed(int seed)
        {
            SimRng rng = new SimRng(seed);
            int[] buckets = new int[10];
            for (int i = 0; i < 5000; i++)
            {
                double u = rng.Unit();
                Assert.GreaterOrEqual(u, 0.0);
                Assert.Less(u, 1.0);
                buckets[rng.Int(10)]++;
                double r = rng.Range(2.0, 3.0);
                Assert.IsTrue(r >= 2.0 && r < 3.0);
            }
            foreach (int n in buckets) Assert.Greater(n, 300);
        }

        [Test]
        public void Rng_ChanceRespectsTheEnds()
        {
            SimRng rng = new SimRng(5);
            for (int i = 0; i < 200; i++)
            {
                Assert.IsFalse(rng.Chance(0.0));
                Assert.IsTrue(rng.Chance(1.0));
            }
            Assert.AreEqual(0, rng.Int(0));
        }

        [Test]
        public void Rng_ForkIsIndependentAndRepeatable()
        {
            SimRng a = new SimRng(9), b = new SimRng(9);
            SimRng fa = a.Fork(), fb = b.Fork();
            Assert.AreEqual(fa.Next(), fb.Next());
            Assert.AreEqual(a.Next(), b.Next());
        }

        [TestCase(0.0, 0.0)]
        [TestCase(1000.5, 1000.5)]
        [TestCase(2147483.647, 2147483.647)]
        [TestCase(2147483.648, -2147483.648)]
        [TestCase(2147484.648, -2147482.648)]
        [TestCase(-2147483.648, -2147483.648)]
        [TestCase(-2147483.649, 2147483.647)]
        [TestCase(4294967.296, 0.0)]
        [TestCase(-4294967.296, 0.0)]
        public void Wrap_FollowsTheInt32MillisecondModel(double seconds, double expected)
        {
            Assert.AreEqual(expected, SimClock.Wrap(seconds), 1e-6);
        }

        [Test]
        public void ServerClock_CrossesTheWrapDuringARun()
        {
            SimProfile profile = Probes.Fixed();
            profile.ServerStart = SimClock.StartBeforeWrap(5.0);
            SimWorld world = Probes.World(profile);
            SimClient c = world.Join();
            double before = c.NowServer();
            world.Run(10.0);
            double after = c.NowServer();
            Assert.Greater(before, 2147478.0);
            Assert.Less(after, -2147478.0);
            Assert.AreEqual(10.0, SimClock.Wrap(after - before), 1e-6);
        }

        [Test]
        public void ServerClock_OffsetAndJitterStayInsideTheProfile()
        {
            SimProfile profile = SimProfile.Ordered();
            SimWorld world = Probes.World(profile, 7);
            SimClient[] clients = world.JoinMany(8);
            bool anyOffset = false;
            for (int step = 0; step < 50; step++)
            {
                world.Run(0.37);
                foreach (SimClient c in clients)
                {
                    double error = c.NowServer() - (profile.ServerStart + world.Now);
                    Assert.LessOrEqual(Math.Abs(error), profile.ClockOffsetMax + profile.ClockJitter + 1e-9);
                    if (Math.Abs(error) > 0.001) anyOffset = true;
                }
            }
            Assert.IsTrue(anyOffset);
        }

        [Test]
        public void Queue_RunsInTimeOrderThenInsertionOrder()
        {
            SimQueue queue = new SimQueue();
            List<int> ran = new List<int>();
            SimRng rng = new SimRng(3);
            double[] times = new double[1000];
            for (int i = 0; i < times.Length; i++)
            {
                int id = i;
                times[i] = rng.Int(50);
                queue.Add(times[i], () => ran.Add(id));
            }
            double last = -1.0;
            while (queue.Count > 0)
            {
                double t;
                Assert.AreEqual(queue.NextTime, queue.NextTime);
                Action act = queue.Pop(out t);
                Assert.GreaterOrEqual(t, last);
                last = t;
                act();
            }
            Assert.AreEqual(times.Length, ran.Count);
            for (int i = 1; i < ran.Count; i++)
            {
                if (times[ran[i]] == times[ran[i - 1]]) Assert.Greater(ran[i], ran[i - 1]);
            }
        }

        [Test]
        public void World_NeverRunsAnEventInThePast()
        {
            SimWorld world = new SimWorld();
            List<double> seen = new List<double>();
            world.At(5.0, () => world.At(1.0, () => seen.Add(world.Now)));
            world.Run(10.0);
            Assert.AreEqual(new[] { 5.0 }, seen.ToArray());
            Assert.AreEqual(10.0, world.Now);
        }

        [Test]
        public void World_RunUntilStopsAtTheConditionOrTheLimit()
        {
            SimWorld world = new SimWorld();
            bool flag = false;
            world.At(3.0, () => flag = true);
            Assert.IsTrue(world.RunUntil(() => flag, 10.0));
            Assert.Less(world.Now, 3.2);
            Assert.IsFalse(world.RunUntil(() => false, 2.0));
        }
    }

    public class SimBagTests
    {
        [Test]
        public void Defaults_CoverEveryTimingConstant()
        {
            double[] cfgD = SimBag.DefaultCfgD();
            Assert.AreEqual(AsoK.CD_COUNT, cfgD.Length);
            for (int i = 0; i < cfgD.Length; i++) Assert.Greater(cfgD[i], 0.0, "cfgD[" + i + "]");
            Assert.AreEqual(AsoK.DEF_TICK_ACTIVE, cfgD[AsoK.CD_TICK_ACTIVE]);
            Assert.AreEqual(AsoK.DEF_QUEUE_SER_MIN, cfgD[AsoK.CD_QUEUE_SER_MIN]);
            Assert.AreEqual(AsoK.DEF_REANCHOR_AFTER, cfgD[AsoK.CD_REANCHOR_AFTER]);
            int[] cfgI = SimBag.DefaultCfgI();
            Assert.AreEqual(AsoK.CI_COUNT, cfgI.Length);
            Assert.AreEqual(AsoK.DEF_OUT_TICKS, cfgI[AsoK.CI_OUT_TICKS]);
            Assert.AreEqual(AsoK.DEF_MISS_LIMIT, cfgI[AsoK.CI_MISS_LIMIT]);
            Assert.AreEqual(AsoK.DEF_REQ_RETRIES, cfgI[AsoK.CI_REQ_RETRIES]);
            Assert.AreEqual(AsoK.DEF_DRIFT_SEEK_MAX, cfgI[AsoK.CI_DRIFT_SEEK_MAX]);
            Assert.AreEqual(24, cfgI[AsoK.CI_QUEUE_CAP]);
        }

        [Test]
        public void SyncedInts_BelongToExactlyOneObject()
        {
            int core = 0, queue = 0, history = 0;
            for (int i = 0; i < 32; i++)
            {
                int which = SimBag.ObjectOfInt(i);
                if (which == AsoK.SYNC_CORE) core++;
                if (which == AsoK.SYNC_QUEUE) queue++;
                if (which == AsoK.SYNC_HISTORY) history++;
            }
            Assert.AreEqual(17, core);
            Assert.AreEqual(4, queue);
            Assert.AreEqual(3, history);
            Assert.AreEqual(AsoK.SYNC_QUEUE, SimBag.ObjectOfInt(AsoK.I_QPLAYING_ID));
            Assert.AreEqual(AsoK.SYNC_HISTORY, SimBag.ObjectOfInt(AsoK.I_HLAST_MEDIA_ID));
            Assert.AreEqual(0, SimBag.ObjectOfInt(AsoK.I_LOCAL_ID));
        }

        [Test]
        public void Allocate_BuildsTheLayoutOfAppendixC2AndKeepsWhatExists()
        {
            object[] bag = new object[AsoK.BAG_COUNT];
            int[] own = new int[512];
            bag[AsoK.BAG_I] = own;
            SimBag.Allocate(bag);
            Assert.AreSame(own, bag[AsoK.BAG_I]);
            Assert.AreEqual(160, ((double[])bag[AsoK.BAG_D]).Length);
            Assert.AreEqual(32, ((int[])bag[AsoK.BAG_RX_I]).Length);
            Assert.AreEqual(20, ((object[])bag[AsoK.BAG_RX_ARR]).Length);
            Assert.AreEqual(AsoK.ROSTER_CAP * 32, ((int[])bag[AsoK.BAG_ROSTER_I]).Length);
            Assert.AreEqual(AsoK.INBOX_CAP * 9, ((int[])bag[AsoK.BAG_INBOX_I]).Length);
            Assert.AreEqual(AsoK.PENDING_CAP * 16, ((int[])bag[AsoK.BAG_PEND_I]).Length);
            for (int slot = AsoK.BAG_SUB_URL; slot <= AsoK.BAG_H_SUBLANG; slot++) Assert.IsNotNull(bag[slot], "slot " + slot);
            Assert.AreSame(VRCUrl.Empty, ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_ALT]);
        }

        [Test]
        public void Client_GetsItsOwnCopyOfTheConfiguration()
        {
            SimWorld world = Probes.World();
            world.CfgD[AsoK.CD_TICK_IDLE] = 3.0;
            world.Mutation = SimMutation.DEDUPE_TABLE;
            SimClient a = world.Join(), b = world.Join();
            Assert.AreEqual(3.0, a.Cfg(AsoK.CD_TICK_IDLE));
            Assert.AreNotSame(a.Bag[AsoK.BAG_CFG_D], b.Bag[AsoK.BAG_CFG_D]);
            Assert.AreEqual(2 * AsoK.ACT_COUNT, ((int[])a.Bag[AsoK.BAG_CFG_TIERS]).Length);
            Assert.AreEqual(SimMutation.DEDUPE_TABLE, a.I(SimBag.I_TEST_MUTATION));
            Assert.AreEqual(1, a.Probe.LocalId);
            Assert.AreNotEqual(a.Probe.Seed, b.Probe.Seed);
        }
    }

    public class SimClientTests
    {
        [Test]
        public void Start_PostsInitThenTheRoster()
        {
            SimWorld world = Probes.World();
            SimClient c = world.Join(AsoK.RF_INSTANCE_OWNER);
            List<ProbeEvent> taken = c.Probe.Taken;
            Assert.AreEqual(AsoK.EV_INIT, taken[0].Ev);
            Assert.AreEqual(AsoK.EV_ROSTER, taken[1].Ev);
            Assert.AreEqual(1, taken[1].I[0]);
            Assert.AreEqual(new[] { 1 }, (int[])taken[1].O[0]);
            Assert.AreEqual(new[] { AsoK.RF_MASTER | AsoK.RF_INSTANCE_OWNER }, (int[])taken[1].O[1]);
        }

        [Test]
        public void Tick_RunsAtTheIntervalTheKernelNames()
        {
            SimWorld world = Probes.World();
            SimClient c = world.Join();
            world.Run(20.5);
            List<ProbeEvent> ticks = c.Probe.Of(AsoK.EV_TIMER);
            Assert.AreEqual(10, ticks.Count);
            for (int i = 0; i < ticks.Count; i++)
            {
                Assert.AreEqual(AsoK.T_TICK, ticks[i].I[0]);
                Assert.AreEqual(2.0, ticks[i].D[0], 1e-6);
                Assert.AreEqual(100.0 + 2.0 * (i + 1), ticks[i].NowLocal, 1e-6);
            }
            c.Probe.Interval = 0.5f;
            world.Run(10.0);
            Assert.AreEqual(10 + 1 + 17, c.Probe.Count(AsoK.EV_TIMER));
        }

        [Test]
        public void Tick_OneChainSurvivesAShortenedWait()
        {
            SimWorld world = Probes.World();
            SimClient c = world.Join();
            bool shortened = false;
            c.Probe.React = (k, e) =>
            {
                if (e.Ev != AsoK.EV_TIMER || shortened) return;
                shortened = true;
                k.Emit(AsoK.CMD_TIMER, AsoK.T_TICK, 0, 0, 0.5);
            };
            world.Run(11.0);
            double[] expected = { 102.0, 102.5, 104.5, 106.5, 108.5, 110.5 };
            List<ProbeEvent> ticks = c.Probe.Of(AsoK.EV_TIMER);
            Assert.AreEqual(expected.Length, ticks.Count);
            for (int i = 0; i < expected.Length; i++) Assert.AreEqual(expected[i], ticks[i].NowLocal, 1e-6);
        }

        // Udon's delayed events run on frame time, which stands still in a long frame, and one that is armed early in a frame counts from the
        // frame before. A shell that measures the tick by the real clock drops the only event of its chain as too early.
        [TestCase(false)]
        [TestCase(true)]
        public void Tick_OnlyAShellThatMeasuresFrameTimeKeepsItsChain(bool byRealtime)
        {
            SimProfile profile = Probes.Fixed();
            profile.HitchChance = 0.05;
            profile.HitchMax = 0.2;
            SimWorld world = Probes.World(profile);
            SimChecker checker = new SimChecker(world);
            SimClient a = world.Join();
            a.TickByRealtime = byRealtime;
            a.Probe.Interval = 0.5f;
            world.Run(300.0);
            checker.Finish(true);
            Assert.AreEqual(byRealtime, checker.First(20) != null, checker.First(20));
            if (!byRealtime) Assert.Greater(a.Trace.Ticks, 500);
        }

        [Test]
        public void Timers_CanArriveEarlyByAFrame()
        {
            SimProfile profile = Probes.Fixed();
            profile.HitchChance = 0.5;
            profile.HitchMax = 0.2;
            SimWorld world = Probes.World(profile);
            SimClient a = world.Join();
            world.Run(1.0);
            double earliest = double.MaxValue;
            for (int i = 0; i < 100; i++)
            {
                int before = a.Probe.Count(AsoK.EV_TIMER);
                double armed = a.NowLocal;
                Probes.Do(a, k => k.Emit(AsoK.CMD_TIMER, AsoK.T_WRAP, 0, 0, 1.0));
                world.Run(1.5);
                ProbeEvent wrap = a.Probe.Taken.FindLast(e => e.Ev == AsoK.EV_TIMER && e.I[0] == AsoK.T_WRAP);
                Assert.Greater(a.Probe.Count(AsoK.EV_TIMER), before);
                earliest = System.Math.Min(earliest, wrap.NowLocal - armed);
            }
            Assert.Less(earliest, 0.95);
            Assert.GreaterOrEqual(earliest, 1.0 - profile.HitchMax - 1e-6);
        }

        [Test]
        public void World_ALoopInsideOneInstantFailsInsteadOfHanging()
        {
            SimWorld world = Probes.World();
            Action again = null;
            again = () => world.At(world.Now, again);
            world.At(1.0, again);
            Assert.Throws<InvalidOperationException>(() => world.Run(2.0));
        }

        [Test]
        public void Tick_FallsBackToTheIdleIntervalWhenTheKernelNamesNone()
        {
            SimWorld world = Probes.World();
            SimClient c = world.Join();
            c.Probe.Interval = 0f;
            world.Run(9.0);
            Assert.AreEqual(4, c.Probe.Count(AsoK.EV_TIMER));
        }

        [Test]
        public void Pump_TakesANestedPostInTheSameRun()
        {
            SimWorld world = Probes.World();
            SimClient c = world.Join();
            Probes.OnUser(c, (k, e) => k.Emit(AsoK.CMD_SEND_ACK, c.Id, 7, AsoK.RES_STALE));
            int before = c.Probe.Taken.Count;
            c.User(AsoK.USER_RESYNC);
            Assert.AreEqual(before + 2, c.Probe.Taken.Count);
            ProbeEvent ack = c.Probe.Taken[before + 1];
            Assert.AreEqual(AsoK.EV_ACK, ack.Ev);
            Assert.AreEqual(new[] { c.Id, 7, AsoK.RES_STALE }, new[] { ack.I[0], ack.I[1], ack.I[2] });
            Assert.AreEqual(c.Probe.Taken[before].NowLocal, ack.NowLocal);
            Assert.AreEqual(0, c.Trace.PumpContinuations);
        }

        [Test]
        public void Pump_StopsAtTheGuardAndContinuesNextFrame()
        {
            SimWorld world = Probes.World();
            SimClient c = world.Join();
            c.Probe.React = (k, e) => { if (e.Ev == AsoK.EV_USER || e.Ev == AsoK.EV_ACK) k.Emit(AsoK.CMD_SEND_ACK, c.Id, 1, 0); };
            int before = c.Probe.Taken.Count;
            c.User(AsoK.USER_RESYNC);
            Assert.AreEqual(before + AsoK.PUMP_MAX, c.Probe.Taken.Count);
            Assert.AreEqual(1, c.Trace.PumpContinuations);
            world.Run(SimClient.FRAME * 1.5);
            Assert.AreEqual(before + 2 * AsoK.PUMP_MAX, c.Probe.Taken.Count);
        }

        [Test]
        public void Guards_PostTheVerdictAheadOfEverythingWaiting()
        {
            SimWorld world = Probes.World();
            SimClient c = world.Join();
            Probes.OnUser(c, (k, e) =>
            {
                k.Emit(AsoK.CMD_SEND_ACK, c.Id, 1, 0);
                k.Emit(AsoK.CMD_RUN_GUARDS, 3);
            });
            int before = c.Probe.Taken.Count;
            c.User(AsoK.USER_RESYNC);
            Assert.AreEqual(AsoK.EV_VERDICT, c.Probe.Taken[before + 1].Ev);
            Assert.AreEqual(3, c.Probe.Taken[before + 1].I[0]);
            Assert.AreEqual(AsoK.RES_OK, c.Probe.Taken[before + 1].I[1]);
            Assert.AreEqual(AsoK.EV_ACK, c.Probe.Taken[before + 2].Ev);
            c.Guard = slot => AsoK.RES_HOOK;
            c.User(AsoK.USER_RESYNC);
            Assert.AreEqual(AsoK.RES_HOOK, Probes.Last(c, AsoK.EV_VERDICT).I[1]);
        }

        [Test]
        public void Sample_IsReadBeforeEveryStep()
        {
            SimWorld world = Probes.World();
            SimClient c = world.Join();
            Probes.SetUrl(c, SimScript.FILE_A);
            c.Probe.React = (k, e) => { if (e.Ev == AsoK.EV_BACKEND_READY) k.Emit(AsoK.CMD_BACKEND_PLAY); };
            Assert.AreEqual(0, c.Probe.Taken[0].SampleFlags & AsoK.SAMPLE_SETTLED);
            Probes.Do(c, k => k.Emit(AsoK.CMD_BACKEND_LOAD, 0, 5));
            world.Run(4.5);
            ProbeEvent ready = Probes.Last(c, AsoK.EV_BACKEND_READY);
            Assert.AreEqual(new[] { 5, 1280, 720, AsoK.BACKEND_UNITY }, new[] { ready.I[0], ready.I[1], ready.I[2], ready.I[3] });
            Assert.AreEqual(AsoK.SAMPLE_READY | AsoK.SAMPLE_SETTLED, ready.SampleFlags);
            ProbeEvent tick = Probes.Last(c, AsoK.EV_TIMER);
            Assert.AreEqual(AsoK.SAMPLE_READY | AsoK.SAMPLE_PLAYING | AsoK.SAMPLE_SETTLED, tick.SampleFlags);
            Assert.AreEqual(3.0, tick.SamplePos, 0.05);
            Assert.AreEqual(120.0, tick.SampleDur, 1e-6);
            c.Clogged = true;
            c.Backend.Select(AsoK.BACKEND_AVPRO);
            c.User(1);
            Assert.AreEqual(AsoK.SAMPLE_SETTLED | AsoK.SAMPLE_CLOGGED | AsoK.SAMPLE_SPEED_FIXED, Probes.Last(c, AsoK.EV_USER).SampleFlags);
        }

        [Test]
        public void Step_GetsTheOwnerThisClientSees()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join();
            world.Run(1.0);
            b.User(1);
            Assert.AreEqual(a.Id, Probes.Last(b, AsoK.EV_USER).OwnerId);
            world.Leave(a);
            b.User(1);
            Assert.AreEqual(-1, Probes.Last(b, AsoK.EV_USER).OwnerId);
            world.Run(1.0);
            b.User(1);
            Assert.AreEqual(b.Id, Probes.Last(b, AsoK.EV_USER).OwnerId);
        }

        [Test]
        public void Flood_FillsTheInboxAndCountsWhatWasRefused()
        {
            SimWorld world = Probes.World();
            SimClient c = world.Join();
            c.Flood(40, AsoK.EV_NET_BEAT, 9);
            Assert.AreEqual(40 - AsoK.INBOX_CAP, c.Trace.PostsRefused);
            Assert.AreEqual(AsoK.INBOX_CAP, c.Probe.MaxPending);
            Assert.AreEqual(AsoK.INBOX_CAP, c.Probe.Count(AsoK.EV_NET_BEAT));
        }

        [Test]
        public void Frozen_ExecutesNothingAndCatchesUpInOrder()
        {
            SimWorld world = Probes.World();
            SimClient a = world.Join(), b = world.Join();
            world.Run(1.0);
            int steps = b.Trace.Steps;
            world.Freeze(b, 5.0);
            Probes.Do(a, k =>
            {
                k.Emit(AsoK.CMD_SEND_BEAT, 0);
                k.Emit(AsoK.CMD_SEND_SYNC_PLEASE, 3);
            });
            b.User(1);
            Assert.AreEqual(-1, b.Seek(1.0));
            world.Run(4.9);
            Assert.AreEqual(steps, b.Trace.Steps);
            world.Run(0.2);
            List<ProbeEvent> taken = b.Probe.Taken.GetRange(steps, b.Probe.Taken.Count - steps);
            Assert.AreEqual(AsoK.EV_USER, taken[0].Ev);
            Assert.AreEqual(1, taken.FindAll(e => e.Ev == AsoK.EV_NET_BEAT).Count);
            foreach (ProbeEvent e in taken) Assert.GreaterOrEqual(e.NowLocal, b.NowLocal - 0.2 - Probes.EPS);
            // The tick had a second to go when the client froze. Frame time gained a third of it over the pause, and the tick waits for the rest.
            Assert.AreEqual(0, b.Probe.Count(AsoK.EV_TIMER));
            world.Run(0.6);
            Assert.AreEqual(1, b.Probe.Count(AsoK.EV_TIMER));
            Assert.AreEqual(b.JoinedAt + 107.0 - SimClient.FRAME_TIME_MAX, Probes.Last(b, AsoK.EV_TIMER).NowLocal, 1e-6);
        }

        [Test]
        public void Timers_FireAfterTheirDelayAndOneCanBeDropped()
        {
            SimWorld world = Probes.World();
            SimClient c = world.Join();
            c.Probe.StartsTick = false;
            double armedAt = c.NowLocal;
            Probes.Do(c, k =>
            {
                k.Emit(AsoK.CMD_TIMER, AsoK.T_HOLD, 0, 0, 1.5);
                k.Emit(AsoK.CMD_TIMER, AsoK.T_RETRY, 0, 0, 0.25);
            });
            world.Run(2.0);
            List<ProbeEvent> timers = c.Probe.Of(AsoK.EV_TIMER).FindAll(e => e.I[0] != AsoK.T_TICK);
            Assert.AreEqual(2, timers.Count);
            Assert.AreEqual(AsoK.T_RETRY, timers[0].I[0]);
            Assert.AreEqual(armedAt + 0.25, timers[0].NowLocal, 1e-6);
            Assert.AreEqual(AsoK.T_HOLD, timers[1].I[0]);
            Assert.AreEqual(armedAt + 1.5, timers[1].NowLocal, 1e-6);

            c.DropNext(AsoK.EV_TIMER, AsoK.T_WRAP);
            Probes.Do(c, k =>
            {
                k.Emit(AsoK.CMD_TIMER, AsoK.T_WRAP, 0, 0, 0.1);
                k.Emit(AsoK.CMD_TIMER, AsoK.T_WRAP, 0, 0, 0.2);
                k.Emit(AsoK.CMD_TIMER, AsoK.T_FLUSH, 0, 0, 0.1);
            });
            world.Run(1.0);
            Assert.AreEqual(1, c.Trace.DroppedLocal);
            Assert.AreEqual(1, c.Probe.Of(AsoK.EV_TIMER).FindAll(e => e.I[0] == AsoK.T_WRAP).Count);
            Assert.AreEqual(1, c.Probe.Of(AsoK.EV_TIMER).FindAll(e => e.I[0] == AsoK.T_FLUSH).Count);
        }

        [Test]
        public void LossyLocal_DropsOnlyTimersGrantsAndBackendCallbacks()
        {
            SimProfile profile = Probes.Fixed();
            profile.LocalLoss = 1.0;
            SimWorld world = Probes.World(profile);
            SimClient c = world.Join();
            c.User(1);
            c.Local(AsoK.EV_SLOT_GRANTED, 1);
            c.Local(AsoK.EV_BACKEND_END, 1);
            world.Run(5.0);
            Assert.AreEqual(1, c.Probe.Count(AsoK.EV_USER));
            Assert.AreEqual(0, c.Probe.Count(AsoK.EV_TIMER) + c.Probe.Count(AsoK.EV_SLOT_GRANTED) + c.Probe.Count(AsoK.EV_BACKEND_END));
            Assert.GreaterOrEqual(c.Trace.Ticks, 2, "the chain re-arms before it posts");
        }

        [Test]
        public void Requests_ReachTheKernelWithTheirArguments()
        {
            SimWorld world = Probes.World();
            SimClient c = world.Join();
            Assert.AreEqual(1, c.Seek(12.5));
            ProbeEvent seek = Probes.Last(c, AsoK.EV_LOCAL_REQUEST);
            Assert.AreEqual(new[] { AsoK.REQ_SEEK, 1 }, new[] { seek.I[0], seek.I[1] });
            Assert.AreEqual(12.5, seek.D[0]);
            Assert.AreEqual(2, c.Enqueue(SimScript.FILE_B, "second", AsoK.EF_LIVE));
            ProbeEvent enqueue = Probes.Last(c, AsoK.EV_LOCAL_REQUEST);
            Assert.AreEqual(AsoK.EF_LIVE, enqueue.I[3]);
            Assert.AreEqual(SimScript.FILE_B, ((VRCUrl)enqueue.O[0]).Get());
            Assert.AreEqual("second", enqueue.O[2]);
            Assert.AreSame(VRCUrl.Empty, enqueue.O[3]);
            Assert.AreEqual(3, c.SetPaused(true));
            Assert.AreEqual(1, Probes.Last(c, AsoK.EV_LOCAL_REQUEST).I[4]);
            Assert.AreEqual(4, c.Advance(-1));
            Assert.AreEqual(-1, Probes.Last(c, AsoK.EV_LOCAL_REQUEST).I[3]);
            Assert.AreEqual(4, c.Trace.Requests.Count);
            Assert.AreEqual(AsoK.REQ_ENQUEUE, c.Trace.Requests[1].Kind);
            world.Suspend(c);
            Assert.AreEqual(-1, c.Seek(1.0));
        }

        [Test]
        public void User_PostsTheLocalEvent()
        {
            SimWorld world = Probes.World();
            SimClient c = world.Join();
            c.User(AsoK.USER_OFFSET, 0, -1.25);
            ProbeEvent e = Probes.Last(c, AsoK.EV_USER);
            Assert.AreEqual(AsoK.USER_OFFSET, e.I[0]);
            Assert.AreEqual(-1.25, e.D[0]);
        }

        [Test]
        public void Commands_AreRecordedInTheTrace()
        {
            SimWorld world = Probes.World();
            SimClient c = world.Join();
            Probes.Do(c, k =>
            {
                k.Emit(AsoK.CMD_REQUEST_RESULT, 4, AsoK.RES_LOCKED, 2);
                k.Emit(AsoK.CMD_RAISE, AsoK.RAISE_SEEK, 1, 0, 2.5);
                k.Emit(AsoK.CMD_LOCAL_STATE, AsoK.L_STOPPED, AsoK.FAIL_TIMEOUT);
                k.Emit(AsoK.CMD_OUTPUT_STATE, AsoK.OUT_ERROR, 1);
                k.Emit(AsoK.CMD_LOG, AsoK.LOG_WARN, 12, 3);
                k.Emit(AsoK.CMD_SLOT_RESULT, AsoK.BACKEND_UNITY, AsoK.SLOT_TIMEOUT);
            });
            Assert.AreEqual(AsoK.RES_LOCKED, c.Trace.ResultOf(4));
            Assert.AreEqual(-1, c.Trace.ResultOf(5));
            Assert.AreEqual(1, c.Trace.Raised(AsoK.RAISE_SEEK));
            Assert.AreEqual(2.5, c.Trace.Raises[0].Value);
            Assert.AreEqual(AsoK.FAIL_TIMEOUT, c.Trace.LocalStates[0].FailClass);
            Assert.AreEqual(AsoK.OUT_ERROR, c.Trace.OutState);
            Assert.IsTrue(c.Trace.Animating);
            Assert.AreEqual(new[] { AsoK.LOG_WARN, 12, 3 }, c.Trace.Logs[0]);
            Assert.AreEqual(new[] { AsoK.BACKEND_UNITY, AsoK.SLOT_TIMEOUT }, c.Trace.SlotResults[0]);
            Assert.AreEqual(1, c.Trace.Count(AsoK.CMD_LOG));
        }

        [Test]
        public void TheRealKernelEntryPointsAreDrivenWithoutAnException()
        {
            SimWorld world = new SimWorld(SimProfile.Ordered(), 3);
            SimScript.Catalog(world);
            SimClient[] clients = world.JoinMany(3);
            SimScript.Schedule(world, SimScript.Generate(3, 30.0, 30));
            world.Run(40.0);
            foreach (SimClient c in clients) Assert.IsNotNull(c.Bag[AsoK.BAG_I]);
        }
    }

    public class SimPropertyTests
    {
        private sealed class Script : SimScenario
        {
            public void Passes() { }
            public void Breaks() { Assert.Fail("broken"); }
            public void Throws() { throw new InvalidOperationException(); }
            public void Expects(int mutation) { Assert.AreEqual(mutation, Mutation); }
        }

        [Test]
        public void Vacuous_NamesWhatARunNeverDid()
        {
            SimWorld world = Probes.World();
            SimChecker checker = new SimChecker(world);
            SimClient a = world.Join();
            world.Run(1.0);
            StringAssert.Contains("authority", SimProperty.Vacuous(world, checker));
            Probes.SetI(a, AsoK.I_ROLE, AsoK.R_AUTHORITY);
            Probes.SetI(a, AsoK.I_CONFIRMED, 1);
            a.User(1);
            StringAssert.Contains("load", SimProperty.Vacuous(world, checker));
            Probes.Do(a, k => k.Emit(AsoK.CMD_LOAD_REQUEST, AsoK.PRIO_ACTIVE, 0, AsoK.BACKEND_UNITY));
            StringAssert.Contains("load", SimProperty.Vacuous(world, checker));
            a.Trace.DroppedLocal = 1;
            StringAssert.Contains("request", SimProperty.Vacuous(world, checker), "the event of the grant may have been dropped");
            a.Trace.DroppedLocal = 0;
            Probes.Do(a, k => k.Emit(AsoK.CMD_BACKEND_LOAD, 0, 1));
            StringAssert.Contains("request", SimProperty.Vacuous(world, checker));
            Probes.Do(a, k => k.Emit(AsoK.CMD_REQUEST_RESULT, 1, AsoK.RES_STALE, 1));
            StringAssert.Contains("request", SimProperty.Vacuous(world, checker));
            Probes.Do(a, k => k.Emit(AsoK.CMD_REQUEST_RESULT, 2, AsoK.RES_OK, 1));
            Assert.IsNull(SimProperty.Vacuous(world, checker));
        }

        [Test]
        public void Violates_AVacuousRunFailsNoSingleInvariant()
        {
            List<SimViolation> found = new List<SimViolation> { new SimViolation { Invariant = 0 } };
            Assert.IsFalse(SimProperty.Violates(found, 0));
            Assert.IsFalse(SimProperty.Violates(found, 7));
            found.Add(new SimViolation { Invariant = 7 });
            Assert.IsTrue(SimProperty.Violates(found, 0));
            Assert.IsTrue(SimProperty.Violates(found, 7));
            Assert.IsFalse(SimProperty.Violates(found, 8));
        }

        [Test]
        public void Fails_RunsAScenarioWithoutFailingTheTestThatAsks()
        {
            Assert.IsFalse(SimScenario.Fails<Script>(0, s => s.Passes()));
            Assert.IsTrue(SimScenario.Fails<Script>(0, s => s.Breaks()));
            Assert.IsTrue(SimScenario.Fails<Script>(0, s => s.Throws()));
            Assert.IsFalse(SimScenario.Fails<Script>(SimMutation.PLAYING_MARK, s => s.Expects(SimMutation.PLAYING_MARK)));
        }

        [Test]
        public void EveryMechanismWithoutAnOracleInTheSeededRunHasAScenario()
        {
            int[] scripted =
            {
                SimMutation.ENQUEUE_IDEMPOTENT, SimMutation.PLAYING_MARK, SimMutation.CONFIRMED_CLOCK, SimMutation.VOTE_MINIMUM, SimMutation.EMPTY_SINCE,
                SimMutation.COLD_EXPECTATIONS, SimMutation.WRAP_FROM_TARGET, SimMutation.FOLD_ON_DURATION, SimMutation.REPORT_REFRESH
            };
            foreach (int mechanism in scripted) Assert.IsNotNull(SimMutationScenarios.For(mechanism), "mechanism " + mechanism);
            Assert.IsNull(SimMutationScenarios.For(SimMutation.AUTHORITY_PRECHECK), "the seeded run has a caller without the tier");
            Assert.IsNull(SimMutationScenarios.For(SimMutation.DOUBT), "the simulator times the doubt itself");
        }
    }
}
