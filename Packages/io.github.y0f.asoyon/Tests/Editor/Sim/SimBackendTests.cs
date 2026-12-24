using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Asoyon.Core;
using NUnit.Framework;
using VRC.SDKBase;

namespace Asoyon.Tests.Sim
{
    public class SimBackendTests
    {
        private SimWorld world;
        private SimClient c;
        private SimBackend backend;

        [SetUp]
        public void SetUp()
        {
            world = Probes.World();
            c = world.Join();
            c.Probe.StartsTick = false;
            backend = c.Backend;
            world.Run(1.0);
        }

        private void Load(string url, int serial)
        {
            backend.Load(new VRCUrl(url), serial);
        }

        private void LoadAndPlay(string url, int serial = 1)
        {
            Load(url, serial);
            world.Run(world.MediaFor(c, url).LoadDelay + 0.001);
            backend.Play();
        }

        private int Count(int ev)
        {
            return c.Probe.Count(ev);
        }

        [Test]
        public void Load_BecomesReadyAfterTheDelayWithItsSerial()
        {
            Load(SimScript.FILE_A, 4);
            Assert.IsTrue(backend.IsLoading);
            world.Run(0.99);
            Assert.AreEqual(0, Count(AsoK.EV_BACKEND_READY));
            world.Run(0.02);
            ProbeEvent ready = Probes.Last(c, AsoK.EV_BACKEND_READY);
            Assert.AreEqual(4, ready.I[0]);
            Assert.AreEqual(1, Probes.Last(c, AsoK.EV_BACKEND_TEXTURE).I[0]);
            Assert.IsTrue(backend.IsReady);
            Assert.IsFalse(backend.IsPlaying);
            Assert.AreEqual(0.0, backend.Time());
            Assert.AreEqual(120.0, backend.Duration());
            Assert.AreEqual(SimScript.FILE_A, backend.Url);
            Assert.AreEqual(4, backend.Armed);
        }

        [Test]
        public void Load_FollowsTheOutcomeSequence()
        {
            Load(SimScript.FLAKY, 1);
            world.Run(1.1);
            ProbeEvent error = Probes.Last(c, AsoK.EV_BACKEND_ERROR);
            Assert.AreEqual(new[] { 1, SimMedia.ERR_PLAYER }, new[] { error.I[0], error.I[1] });
            Assert.IsFalse(backend.IsReady);
            world.Run(5.0);
            Load(SimScript.FLAKY, 2);
            world.Run(1.1);
            Assert.AreEqual(2, Probes.Last(c, AsoK.EV_BACKEND_READY).I[0]);
            world.Run(5.0);
            Load(SimScript.FLAKY, 3);
            world.Run(1.1);
            Assert.AreEqual(3, Probes.Last(c, AsoK.EV_BACKEND_READY).I[0], "the last outcome repeats");
        }

        [TestCase(SimMedia.ERR_UNKNOWN)]
        [TestCase(SimMedia.ERR_INVALID_URL)]
        [TestCase(SimMedia.ERR_ACCESS_DENIED)]
        [TestCase(SimMedia.ERR_PLAYER)]
        [TestCase(SimMedia.ERR_RATE_LIMITED)]
        public void Load_ReportsEachVideoError(int videoError)
        {
            world.Media["https://media.example/e.mp4"] = SimMedia.Dead(videoError);
            Load("https://media.example/e.mp4", 9);
            world.Run(1.1);
            Assert.AreEqual(videoError, Probes.Last(c, AsoK.EV_BACKEND_ERROR).I[1]);
        }

        [Test]
        public void Load_ThatTimesOutSaysNothing()
        {
            world.Media["https://media.example/slow.mp4"] = new SimMedia { Outcomes = new[] { SimMedia.TIMEOUT } };
            Load("https://media.example/slow.mp4", 1);
            world.Run(120.0);
            Assert.AreEqual(0, Count(AsoK.EV_BACKEND_READY) + Count(AsoK.EV_BACKEND_ERROR));
            Assert.IsTrue(backend.IsLoading);
        }

        [Test]
        public void Load_InsideFiveSecondsFailsWithRateLimited()
        {
            Load(SimScript.FILE_A, 1);
            world.Run(4.9);
            Load(SimScript.FILE_B, 2);
            world.Run(0.06);
            ProbeEvent error = Probes.Last(c, AsoK.EV_BACKEND_ERROR);
            Assert.AreEqual(new[] { 2, SimMedia.ERR_RATE_LIMITED }, new[] { error.I[0], error.I[1] });
            Assert.IsTrue(backend.Loads[1].RateLimited);
            world.Run(0.05);
            Load(SimScript.FILE_B, 3);
            world.Run(1.1);
            Assert.AreEqual(3, Probes.Last(c, AsoK.EV_BACKEND_READY).I[0], "a refused load does not restart the window");
            Assert.IsFalse(backend.Loads[2].RateLimited);
            Assert.AreEqual(3, backend.LoadsSince(0.0));
        }

        [Test]
        public void Play_AdvancesAtTheSetRateAndPauseHolds()
        {
            LoadAndPlay(SimScript.FILE_A);
            world.Run(2.0);
            Assert.AreEqual(2.0, backend.Time(), 1e-6);
            Assert.AreEqual(1, Count(AsoK.EV_BACKEND_START));
            backend.SetSpeed(1.5);
            world.Run(2.0);
            Assert.AreEqual(5.0, backend.Time(), 1e-6);
            backend.Pause();
            world.Run(3.0);
            Assert.AreEqual(5.0, backend.Time(), 1e-6);
            Assert.IsFalse(backend.IsPlaying);
            backend.Play();
            backend.Play();
            world.Run(1.0);
            Assert.AreEqual(6.5, backend.Time(), 1e-6);
            Assert.AreEqual(2, backend.Plays);
            Assert.AreEqual(1, backend.Pauses);
        }

        [Test]
        public void FixedRateBackend_ReadsTheSpeedOnlyAtLoad()
        {
            backend.Select(AsoK.BACKEND_AVPRO);
            Assert.IsTrue(backend.SpeedNeedsReload);
            backend.SetSpeed(1.5);
            LoadAndPlay(SimScript.FILE_A);
            backend.SetSpeed(1.0);
            world.Run(2.0);
            Assert.AreEqual(3.0, backend.Time(), 1e-6);
            Assert.AreEqual(1.5, backend.Rate);
            Assert.AreEqual(1.0, backend.SetRate);
            world.Run(4.0);
            LoadAndPlay(SimScript.FILE_A, 2);
            world.Run(2.0);
            Assert.AreEqual(2.0, backend.Time(), 1e-6);
        }

        [Test]
        public void BackendThatIgnoresSpeed_PlaysAtOne()
        {
            world.Media[SimScript.FILE_A].HonoursSpeed = false;
            backend.SetSpeed(1.5);
            LoadAndPlay(SimScript.FILE_A);
            backend.SetSpeed(2.0);
            world.Run(4.0);
            Assert.AreEqual(4.0, backend.Time(), 1e-6);
        }

        [Test]
        public void Seek_LandsOffTargetAfterADelayAndIsCountedByCause()
        {
            LoadAndPlay(SimScript.FILE_A);
            for (int i = 0; i < 100; i++)
            {
                double target = 10.0 + i;
                backend.Seek(target, AsoK.EV_TIMER, i % 2 == 0 ? AsoK.T_TICK : AsoK.T_WRAP);
                double error = Math.Abs(backend.Time() - target);
                Assert.GreaterOrEqual(error, 0.04 - 1e-9);
                Assert.LessOrEqual(error, 0.08 + 1e-9);
            }
            double landed = backend.Time();
            Assert.IsTrue(backend.Stalled);
            world.Run(0.15);
            Assert.AreEqual(landed, backend.Time(), 1e-6);
            world.Run(1.0);
            Assert.AreEqual(landed + 1.0, backend.Time(), 1e-6);
            Assert.AreEqual(100, backend.Seeks.Count);
            Assert.AreEqual(50, backend.Seeks.FindAll(s => s.Corrective).Count);
            Assert.AreEqual(50, backend.Seeks.FindAll(s => s.Wrap).Count);
            Assert.AreEqual(0, backend.SeeksSince(world.Now));
        }

        [Test]
        public void Seek_CommandCarriesTheEventThatCausedIt()
        {
            LoadAndPlay(SimScript.FILE_A);
            c.Probe.React = (k, e) => { if (e.Ev == AsoK.EV_CORE_RECEIVED || e.Ev == AsoK.EV_USER) k.Emit(AsoK.CMD_BACKEND_SEEK, 0, 0, 0, 30.0); };
            c.ReceiveState(new SimSnapshot { Which = AsoK.SYNC_CORE });
            c.User(AsoK.USER_LOCAL_SEEK);
            Assert.AreEqual(AsoK.EV_CORE_RECEIVED, backend.Seeks[0].Ev);
            Assert.AreEqual(AsoK.EV_USER, backend.Seeks[1].Ev);
            Assert.AreEqual(AsoK.USER_LOCAL_SEEK, backend.Seeks[1].Arg);
            Assert.AreEqual(30.0, backend.Seeks[1].Target);
            Assert.AreEqual(30.0, backend.Time(), 0.081);
        }

        [Test]
        public void End_IsRaisedAtTheDuration()
        {
            LoadAndPlay(SimScript.SHORT, 6);
            world.Run(19.9);
            Assert.AreEqual(0, Count(AsoK.EV_BACKEND_END));
            world.Run(0.2);
            Assert.AreEqual(6, Probes.Last(c, AsoK.EV_BACKEND_END).I[0]);
            Assert.IsFalse(backend.IsPlaying);
            Assert.AreEqual(20.0, backend.Time(), 1e-6);
            world.Run(30.0);
            Assert.AreEqual(1, backend.Ends);
        }

        [TestCase(AsoK.BACKEND_UNITY, true, 2, 0)]
        [TestCase(AsoK.BACKEND_UNITY, false, 0, 1)]
        [TestCase(AsoK.BACKEND_AVPRO, true, 0, 1)]
        public void Loop_WrapsWhenTheBackendSupportsIt(int kind, bool supported, int loops, int ends)
        {
            backend.Select(kind);
            world.Media[SimScript.SHORT].LoopSupported = supported;
            backend.SetLoop(true);
            LoadAndPlay(SimScript.SHORT);
            world.Run(45.0);
            Assert.AreEqual(loops, Count(AsoK.EV_BACKEND_LOOP));
            Assert.AreEqual(ends, Count(AsoK.EV_BACKEND_END));
            Assert.AreEqual(loops, backend.Loops);
            if (loops > 0) Assert.AreEqual(5.0, backend.Time(), 0.01);
        }

        [TestCase(false, 0)]
        [TestCase(true, 1)]
        public void Stop_DisarmsSoALateCallbackCarriesSerialZero(bool late, int events)
        {
            backend.LateCallbacks = late;
            Load(SimScript.FILE_A, 3);
            world.Run(0.5);
            backend.Stop();
            world.Run(2.0);
            Assert.AreEqual(events, Count(AsoK.EV_BACKEND_READY));
            if (late) Assert.AreEqual(0, Probes.Last(c, AsoK.EV_BACKEND_READY).I[0]);
            Assert.IsFalse(backend.IsReady);
            Assert.AreEqual(1, backend.Stops);
        }

        [TestCase(false, 0)]
        [TestCase(true, 1)]
        public void SupersededLoad_CallsBackWithTheNewSerialWhenNotStopped(bool late, int early)
        {
            backend.LateCallbacks = late;
            world.Media[SimScript.FILE_B].LoadDelay = 6.0;
            Load(SimScript.FILE_B, 4);
            world.Run(5.1);
            Load(SimScript.FILE_A, 5);
            world.Run(0.95);
            Assert.AreEqual(early, Count(AsoK.EV_BACKEND_READY), "the callback of the superseded load");
            world.Run(0.1);
            Assert.AreEqual(early + 1, Count(AsoK.EV_BACKEND_READY));
            foreach (ProbeEvent e in c.Probe.Of(AsoK.EV_BACKEND_READY)) Assert.AreEqual(5, e.I[0]);
        }

        [Test]
        public void Duration_MayBeMissingAtReadyInfiniteOrGrowing()
        {
            world.Media[SimScript.FILE_A].DurationDelay = 0.3;
            Load(SimScript.FILE_A, 1);
            world.Run(1.01);
            Assert.AreEqual(0.0, backend.Duration());
            world.Run(0.3);
            Assert.AreEqual(120.0, backend.Duration());
            world.Run(5.0);
            LoadAndPlay(SimScript.LIVE, 2);
            Assert.IsTrue(double.IsPositiveInfinity(backend.Duration()));
            world.Run(600.0);
            Assert.AreEqual(600.0, backend.Time(), 1e-6);
            Assert.AreEqual(0, Count(AsoK.EV_BACKEND_END));
            LoadAndPlay(SimScript.DVR, 3);
            Assert.AreEqual(28.0, backend.Time(), 0.01);
            double first = backend.Duration();
            world.Run(100.0);
            Assert.AreEqual(first + 100.0, backend.Duration(), 1e-6);
            Assert.AreEqual(128.0, backend.Time(), 0.01);
            Assert.AreEqual(0, Count(AsoK.EV_BACKEND_END));
        }

        [Test]
        public void Duration_MayBeNaN()
        {
            world.Media[SimScript.FILE_A].Duration = double.NaN;
            LoadAndPlay(SimScript.FILE_A);
            world.Run(10.0);
            Assert.IsTrue(double.IsNaN(backend.Duration()));
            Assert.AreEqual(10.0, backend.Time(), 1e-6);
        }

        [Test]
        public void Stall_HoldsThePositionAndDelaysTheEnd()
        {
            LoadAndPlay(SimScript.SHORT);
            world.Run(5.0);
            backend.Stall(3.0);
            world.Run(2.9);
            Assert.AreEqual(5.0, backend.Time(), 1e-6);
            Assert.IsTrue(backend.Stalled);
            Assert.IsTrue(backend.IsPlaying);
            world.Run(2.1);
            Assert.AreEqual(7.0, backend.Time(), 1e-6);
            world.Run(12.9);
            Assert.AreEqual(0, Count(AsoK.EV_BACKEND_END));
            world.Run(0.2);
            Assert.AreEqual(1, Count(AsoK.EV_BACKEND_END));
        }

        [Test]
        public void Freeze_NeverResumes()
        {
            LoadAndPlay(SimScript.LIVE);
            world.Run(5.0);
            backend.Freeze();
            world.Run(500.0);
            Assert.AreEqual(5.0, backend.Time(), 1e-6);
            Assert.IsTrue(backend.IsPlaying);
        }

        [Test]
        public void FalseEnd_RaisesTheEventWhileMediaKeepsPlaying()
        {
            LoadAndPlay(SimScript.FILE_A, 8);
            world.Run(5.0);
            backend.FalseEnd();
            Assert.AreEqual(8, Probes.Last(c, AsoK.EV_BACKEND_END).I[0]);
            world.Run(1.0);
            Assert.IsTrue(backend.IsPlaying);
            Assert.AreEqual(6.0, backend.Time(), 1e-6);
            backend.Disconnect();
            world.Run(1.0);
            Assert.IsFalse(backend.IsPlaying);
            Assert.AreEqual(2, Count(AsoK.EV_BACKEND_END));
        }

        [Test]
        public void Fail_RaisesAnErrorForTheArmedLoad()
        {
            LoadAndPlay(SimScript.FILE_A, 8);
            backend.Fail(SimMedia.ERR_PLAYER);
            ProbeEvent error = Probes.Last(c, AsoK.EV_BACKEND_ERROR);
            Assert.AreEqual(new[] { 8, SimMedia.ERR_PLAYER }, new[] { error.I[0], error.I[1] });
            Assert.IsFalse(backend.IsReady);
            backend.Stop();
            backend.Fail(SimMedia.ERR_PLAYER);
            backend.FalseEnd();
            Assert.AreEqual(1, Count(AsoK.EV_BACKEND_ERROR));
            Assert.AreEqual(0, Count(AsoK.EV_BACKEND_END));
        }

        [Test]
        public void Select_StopsTheBackendThatBecomesInactive()
        {
            LoadAndPlay(SimScript.FILE_A);
            backend.Select(AsoK.BACKEND_UNITY);
            Assert.IsTrue(backend.IsPlaying);
            backend.Select(AsoK.BACKEND_AVPRO);
            Assert.IsFalse(backend.IsReady);
            Assert.AreEqual(0, backend.Armed);
            Assert.AreEqual(AsoK.BACKEND_AVPRO, backend.Kind);
        }

        [Test]
        public void SuspendedClient_DoesNotDecode()
        {
            LoadAndPlay(SimScript.SHORT);
            world.Run(5.0);
            world.Suspend(c);
            world.Run(60.0);
            world.Wake(c);
            Assert.AreEqual(5.0, backend.Time(), 1e-6);
            Assert.AreEqual(0, Count(AsoK.EV_BACKEND_END));
            world.Run(15.1);
            Assert.AreEqual(1, Count(AsoK.EV_BACKEND_END));
        }

        [Test]
        public void Media_CanDifferPerClient()
        {
            SimClient other = world.Join();
            other.Backend.Overrides[SimScript.FILE_A] = SimMedia.File(30.0);
            Assert.AreEqual(30.0, world.MediaFor(other, SimScript.FILE_A).Duration);
            Assert.AreEqual(120.0, world.MediaFor(c, SimScript.FILE_A).Duration);
            Assert.AreSame(world.DefaultMedia, world.MediaFor(c, "https://unknown.example/x"));
        }

        [Test]
        public void DroppedCallback_NeverReachesTheKernel()
        {
            c.DropNext(AsoK.EV_BACKEND_READY);
            Load(SimScript.FILE_A, 1);
            world.Run(2.0);
            Assert.AreEqual(0, Count(AsoK.EV_BACKEND_READY));
            Assert.AreEqual(1, Count(AsoK.EV_BACKEND_TEXTURE));
            Assert.IsTrue(backend.IsReady);
        }

        [Test]
        public void BackendCommands_DriveTheBackend()
        {
            Probes.SetUrl(c, SimScript.FILE_A);
            ((VRCUrl[])c.Bag[AsoK.BAG_U])[AsoK.U_ALT] = new VRCUrl(SimScript.FILE_B);
            Probes.Do(c, k =>
            {
                k.Emit(AsoK.CMD_BACKEND_SELECT, AsoK.BACKEND_AVPRO);
                k.Emit(AsoK.CMD_BACKEND_SPEED, 0, 0, 0, 1.25);
                k.Emit(AsoK.CMD_BACKEND_LOOP, 1);
                k.Emit(AsoK.CMD_BACKEND_LOAD, 1, 12);
            });
            Assert.AreEqual(SimScript.FILE_B, backend.Url);
            Assert.AreEqual(12, backend.Armed);
            Assert.IsTrue(backend.Loop);
            Assert.AreEqual(1.25, backend.Rate);
            world.Run(1.1);
            Probes.Do(c, k => k.Emit(AsoK.CMD_BACKEND_PLAY));
            world.Run(1.0);
            Probes.Do(c, k => k.Emit(AsoK.CMD_BACKEND_PAUSE));
            Assert.AreEqual(1.25, backend.Time(), 1e-6);
            Probes.Do(c, k => k.Emit(AsoK.CMD_BACKEND_STOP));
            Assert.AreEqual(0, backend.Armed);
        }

        [Test]
        public void SchedulerCommands_ReachTheSchedulerCore()
        {
            Probes.Do(c, k =>
            {
                k.Emit(AsoK.CMD_LOAD_REQUEST, AsoK.PRIO_ACTIVE, AsoK.LOAD_IS_RETRY, AsoK.BACKEND_UNITY, 0.5);
                k.Emit(AsoK.CMD_LOAD_CANCEL, AsoK.BACKEND_UNITY);
            });
            c.OccupySlots(3);
            world.Run(1.0);
            Assert.AreEqual(1, c.Trace.Count(AsoK.CMD_LOAD_REQUEST));
            Assert.AreEqual(1, c.Trace.Count(AsoK.CMD_LOAD_CANCEL));
        }
    }

    public class SimDeterminismTests
    {
        private static string Signature(SimProfile profile, int seed)
        {
            SimWorld world = Probes.World(profile, seed);
            world.NewKernel = id =>
            {
                ProbeKernel kernel = new ProbeKernel();
                kernel.React = (k, e) =>
                {
                    if (e.Ev == AsoK.EV_LOCAL_REQUEST)
                    {
                        k.Emit(AsoK.CMD_SEND_BEAT, 1);
                        k.Emit(AsoK.CMD_SERIALIZE_CORE);
                        k.Emit(AsoK.CMD_SEND_SYNC_PLEASE, e.I[1]);
                        k.Emit(AsoK.CMD_TAKE_OWNERSHIP);
                    }
                    if (e.Ev == AsoK.EV_NET_SYNC_PLEASE) k.Emit(AsoK.CMD_SEND_ACK, e.I[0], e.I[1], 0);
                };
                return kernel;
            };
            world.JoinMany(3);
            SimScript.Schedule(world, SimScript.Generate(seed, 60.0, 60));
            world.Run(70.0);
            StringBuilder text = new StringBuilder();
            foreach (SimClient c in world.Clients)
            {
                text.Append('#').Append(c.Id).Append(c.Left ? "L" : "").Append(' ');
                foreach (ProbeEvent e in c.Probe.Taken)
                {
                    text.Append(e.Ev).Append(',').Append(e.I[0]).Append(',').Append(e.OwnerId).Append(',')
                        .Append(e.NowLocal.ToString("F6", CultureInfo.InvariantCulture)).Append(',')
                        .Append(e.NowServer.ToString("F6", CultureInfo.InvariantCulture)).Append(';');
                }
            }
            text.Append(world.Net.EventsSent).Append('/').Append(world.Net.StatesDelivered).Append('/').Append(world.Net.Transfers);
            return text.ToString();
        }

        [Test]
        public void SameSeed_GivesTheSameRunInEveryProfile()
        {
            foreach (SimProfile profile in SimProfile.All())
            {
                string first = Signature(SimProfile.ByName(profile.Name), 11);
                Assert.AreEqual(first, Signature(SimProfile.ByName(profile.Name), 11), profile.Name);
                Assert.Greater(first.Length, 2000, profile.Name);
            }
        }

        [Test]
        public void DifferentSeeds_GiveDifferentRuns()
        {
            HashSet<string> seen = new HashSet<string>();
            for (int seed = 1; seed <= 8; seed++) seen.Add(Signature(SimProfile.Ordered(), seed));
            Assert.AreEqual(8, seen.Count);
        }

        [Test]
        public void DifferentProfiles_GiveDifferentRuns()
        {
            HashSet<string> seen = new HashSet<string>();
            foreach (SimProfile profile in SimProfile.All()) seen.Add(Signature(profile, 5));
            Assert.Greater(seen.Count, 4);
        }

        [Test]
        public void PropertyRun_IsRepeatable()
        {
            List<SimViolation> first = SimProperty.Run(SimProfile.LossyEvents(), 21);
            List<SimViolation> second = SimProperty.Run(SimProfile.LossyEvents(), 21);
            Assert.AreEqual(first.Count, second.Count);
            for (int i = 0; i < first.Count; i++) Assert.AreEqual(first[i].ToString(), second[i].ToString());
        }
    }

    public class SimScriptTests
    {
        [Test]
        public void Generate_IsRepeatableSortedAndInsideTheRun()
        {
            List<SimAction> a = SimScript.Generate(4, 100.0, 200), b = SimScript.Generate(4, 100.0, 200);
            Assert.AreEqual(200, a.Count);
            for (int i = 0; i < a.Count; i++)
            {
                Assert.AreEqual(a[i].At, b[i].At);
                Assert.AreEqual(a[i].Kind, b[i].Kind);
                Assert.AreEqual(a[i].Actor, b[i].Actor);
                Assert.That(a[i].At, Is.InRange(2.0, 100.0));
                if (i > 0) Assert.GreaterOrEqual(a[i].At, a[i - 1].At);
            }
        }

        [Test]
        public void Generate_CoversEveryActionAndFault()
        {
            bool[] seen = new bool[SimScript.KINDS];
            for (int seed = 1; seed <= 20; seed++)
            {
                foreach (SimAction a in SimScript.Generate(seed, 100.0, 100)) seen[a.Kind] = true;
            }
            for (int kind = 0; kind < seen.Length; kind++) Assert.IsTrue(seen[kind], "kind " + kind);
            foreach (SimAction a in SimScript.Generate(1, 100.0, 300, false)) Assert.Less(a.Kind, SimScript.USER_KINDS);
        }

        [Test]
        public void Apply_RunsEveryKindAgainstAWorld()
        {
            SimWorld world = Probes.World(SimProfile.Ordered(), 2);
            world.JoinMany(3);
            world.Run(1.0);
            int requests = 0;
            for (int round = 0; round < 3; round++)
            {
                for (int kind = 0; kind < SimScript.KINDS; kind++)
                {
                    SimScript.Apply(world, new SimAction { Kind = kind, Actor = round + kind, A = round * 7 + kind, D = 10.0 * kind });
                    world.Run(0.5);
                }
            }
            foreach (SimClient c in world.Clients) requests += c.Trace.Requests.Count;
            Assert.GreaterOrEqual(requests, 20);
            Assert.GreaterOrEqual(world.Present(), 1);
            Assert.LessOrEqual(world.Present(), SimScript.MAX_PLAYERS);
            world.Heal();
            Assert.IsTrue(world.Clients.TrueForAll(c => !c.Suspended));
        }

        [Test]
        public void Apply_NeverRemovesTheLastPlayer()
        {
            SimWorld world = Probes.World();
            world.Join();
            SimScript.Apply(world, new SimAction { Kind = SimScript.LEAVE });
            Assert.AreEqual(1, world.Present());
            for (int i = 0; i < 20; i++) SimScript.Apply(world, new SimAction { Kind = SimScript.JOIN });
            Assert.AreEqual(SimScript.MAX_PLAYERS, world.Present());
        }

        [Test]
        public void Catalog_DescribesEveryUrl()
        {
            SimWorld world = new SimWorld();
            SimScript.Catalog(world);
            foreach (string url in SimScript.Urls) Assert.IsTrue(world.Media.ContainsKey(url), url);
            Assert.IsTrue(double.IsPositiveInfinity(world.Media[SimScript.LIVE].Duration));
            Assert.Greater(world.Media[SimScript.DVR].DurationGrowth, 0.0);
            Assert.AreNotSame(world.Media[SimScript.FILE_A], world.Media[SimScript.FILE_A].Clone());
        }

        [Test]
        public void Profiles_AreNamedOnceAndFoundByName()
        {
            HashSet<string> names = new HashSet<string>();
            foreach (string name in SimProfile.Names())
            {
                Assert.IsTrue(names.Add(name), name);
                Assert.AreEqual(name, SimProfile.ByName(name).Name);
            }
            Assert.AreEqual(9, names.Count);
            Assert.IsNull(SimProfile.ByName("none"));
            Assert.IsTrue(SimProfile.Reordered().Reorder);
            Assert.Greater(SimProfile.LossyEvents().EventLoss, 0.0);
            Assert.Greater(SimProfile.LossyLocal().LocalLoss, 0.0);
            Assert.IsTrue(SimProfile.OwnerAtSend().OwnerRoutedAtSend);
            Assert.AreEqual(SimProfile.HUNG_REVERTED, SimProfile.HungReverted().HungTake);
            Assert.AreEqual(SimProfile.HUNG_NEVER, SimProfile.HungNever().HungTake);
            Assert.IsTrue(SimProfile.WakeLate().SuspendClockStops);
            Assert.That(SimClock.HALF - SimProfile.Wrap().ServerStart, Is.InRange(1.0, 60.0));
        }

        [Test]
        public void Mutations_CoverEveryInvariantAndAreAllUsed()
        {
            bool[] used = new bool[SimMutation.COUNT + 1];
            for (int invariant = 1; invariant <= SimChecker.COUNT; invariant++)
            {
                Assert.Greater(SimMutation.For(invariant).Length, 0, "I" + invariant);
                foreach (int id in SimMutation.For(invariant))
                {
                    Assert.That(id, Is.InRange(1, SimMutation.COUNT));
                    used[id] = true;
                }
            }
            for (int id = 1; id < used.Length; id++) Assert.IsTrue(used[id], "mechanism " + id);
        }

        [Test]
        public void Mutations_AreTheSwitchesOfTheKernel()
        {
            // AsoMut is internal and absent from the Udon programs, so it is read by reflection.
            Type switches = typeof(AsoK).Assembly.GetType("Asoyon.Core.AsoMut");
            Assert.IsNotNull(switches, "Asoyon.Core.AsoMut");
            System.Reflection.BindingFlags all = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
            Assert.AreEqual(SimBag.I_TEST_MUTATION, switches.GetField("SLOT", all).GetRawConstantValue());
            int ids = 0;
            foreach (System.Reflection.FieldInfo field in typeof(SimMutation).GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public))
            {
                if (!field.IsLiteral) continue;
                System.Reflection.FieldInfo theirs = switches.GetField(field.Name, all);
                Assert.IsNotNull(theirs, "AsoMut." + field.Name);
                Assert.AreEqual(field.GetRawConstantValue(), theirs.GetRawConstantValue(), field.Name);
                if (field.Name != "COUNT") ids++;
            }
            Assert.AreEqual(SimMutation.COUNT, ids);
        }

        [Test]
        public void Seeds_DefaultToTheCiBudget()
        {
            string before = Environment.GetEnvironmentVariable("ASO_SIM_SEEDS");
            try
            {
                Environment.SetEnvironmentVariable("ASO_SIM_SEEDS", null);
                Assert.AreEqual(SimProperty.DEFAULT_SEEDS, SimProperty.Seeds());
                Environment.SetEnvironmentVariable("ASO_SIM_SEEDS", "100000");
                Assert.AreEqual(100000, SimProperty.Seeds());
                Environment.SetEnvironmentVariable("ASO_SIM_SEEDS", "x");
                Assert.AreEqual(SimProperty.DEFAULT_SEEDS, SimProperty.Seeds());
            }
            finally
            {
                Environment.SetEnvironmentVariable("ASO_SIM_SEEDS", before);
            }
        }

        [TestCase(null, 1)]
        [TestCase("50001", 50001)]
        [TestCase("0", 1)]
        [TestCase("x", 1)]
        public void FirstSeed_DefaultsToTheFirst(string text, int expected)
        {
            string before = Environment.GetEnvironmentVariable("ASO_SIM_FIRST_SEED");
            try
            {
                Environment.SetEnvironmentVariable("ASO_SIM_FIRST_SEED", text);
                Assert.AreEqual(expected, SimProperty.FirstSeed());
            }
            finally
            {
                Environment.SetEnvironmentVariable("ASO_SIM_FIRST_SEED", before);
            }
        }
    }
}
