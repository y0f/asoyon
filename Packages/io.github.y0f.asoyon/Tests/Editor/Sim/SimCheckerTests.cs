using Asoyon.Core;
using NUnit.Framework;
using VRC.SDKBase;

namespace Asoyon.Tests.Sim
{
    // Each checker is shown a hand-built state that breaks its invariant, and one that does not.
    public class SimCheckerTests
    {
        private SimWorld world;
        private SimChecker checker;
        private SimClient a, b, c;

        [SetUp]
        public void SetUp()
        {
            world = Probes.World();
            checker = new SimChecker(world);
            a = world.Join();
            b = world.Join();
            c = world.Join();
            world.Run(1.0);
        }

        private static void Authority(SimClient x, bool confirmed = true)
        {
            Probes.SetI(x, AsoK.I_ROLE, AsoK.R_AUTHORITY);
            Probes.SetI(x, AsoK.I_CONFIRMED, confirmed ? 1 : 0);
            Probes.SetI(x, AsoK.I_HAS_STATE, 1);
            Probes.SetI(x, AsoK.I_SELF_BOOT, 1);
            Probes.SetD(x, AsoK.D_BECAME_AT, x.NowLocal - 100.0);
        }

        private static void Answer(SimClient x, int result, int times = 1)
        {
            x.Probe.React = (k, e) =>
            {
                if (e.Ev != AsoK.EV_LOCAL_REQUEST) return;
                for (int i = 0; i < times; i++) k.Emit(AsoK.CMD_REQUEST_RESULT, e.I[1], result, 1);
            };
        }

        private string After(int invariant, bool quiescent = false)
        {
            checker.Finish(quiescent);
            return checker.First(invariant);
        }

        [Test]
        public void QuietWorld_HasNoViolation()
        {
            Authority(a);
            world.Run(10.0);
            Assert.IsNull(After(0, true));
            Assert.AreEqual(0, checker.Finish(true).Count);
        }

        [Test]
        public void Finish_CanBeRepeated()
        {
            Probes.SetI(b, AsoK.I_ROLE, AsoK.R_AUTHORITY);
            b.User(1);
            b.Backend.Load(new VRCUrl(SimScript.FILE_A), 1);
            b.Backend.Load(new VRCUrl(SimScript.FILE_A), 2);
            int first = checker.Finish(false).Count;
            Assert.AreEqual(first, checker.Finish(false).Count);
            Assert.AreEqual(2, first);
            StringAssert.StartsWith("I23 at ", checker.First(23));
        }

        [Test]
        public void I01_SeesAClientThatDiffersFromTheAuthority()
        {
            Authority(a);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 5);
            Probes.SetI(c, AsoK.I_MEDIA_ID, 9);
            Assert.IsNull(After(1, true), "a client without the core is not compared");
            Probes.SetI(b, AsoK.I_CORE_EVER_RECEIVED, 1);
            Probes.SetI(b, AsoK.I_MEDIA_ID, 6);
            StringAssert.Contains("mediaId", After(1, true));
            Probes.SetI(b, AsoK.I_MEDIA_ID, 5);
            Assert.IsNull(After(1, true));
            b.Bag[AsoK.BAG_Q_ID] = new[] { 1 };
            StringAssert.Contains("queue ids", After(1, true));
            b.Bag[AsoK.BAG_Q_ID] = new int[0];
            Probes.SetI(b, AsoK.I_PHASE, AsoK.PHASE_PLAYING);
            StringAssert.Contains("phase", After(1, true));
            Probes.SetI(b, AsoK.I_PHASE, 0);
            Probes.SetUrl(b, SimScript.FILE_B);
            StringAssert.Contains("source", After(1, true));
        }

        [Test]
        public void I02_SeesAnAcceptedEntryThatIsGone()
        {
            Authority(a);
            b.Probe.NextEntryId = 4242;
            Answer(b, AsoK.RES_OK);
            b.Enqueue(SimScript.FILE_A);
            Assert.AreEqual(4242, b.Trace.Requests[0].Arg);
            StringAssert.Contains("4242", After(2, true));
            a.Bag[AsoK.BAG_Q_ID] = new[] { 4242 };
            Assert.IsNull(After(2, true));
            a.Bag[AsoK.BAG_Q_ID] = new int[0];
            a.Bag[AsoK.BAG_H_ID] = new[] { 4242 };
            Assert.IsNull(After(2, true));
            a.Bag[AsoK.BAG_H_ID] = new int[0];
            Probes.SetI(a, AsoK.I_ENTRY_ID, 4242);
            Assert.IsNull(After(2, true));
            Probes.SetI(a, AsoK.I_ENTRY_ID, 0);
            Answer(c, AsoK.RES_OK);
            c.QueueRemove(4242);
            Assert.IsNull(After(2, true), "a later accepted removal explains it");
        }

        [Test]
        public void I02_SeesAnEntryStartedTwice()
        {
            checker.StrictStarts = true;
            Authority(a);
            Probes.SetI(a, AsoK.I_ENTRY_ID, 77);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 1);
            a.User(1);
            Assert.IsNull(After(2));
            Probes.SetI(a, AsoK.I_MEDIA_ID, 2);
            a.User(1);
            StringAssert.Contains("started 2 times", After(2));
        }

        [TestCase(false, false, true, true)]
        [TestCase(true, false, true, false)]
        [TestCase(false, true, true, false)]
        [TestCase(false, false, false, false)]
        public void I02_SeesAnEntryTheQueueStartedTwice(bool byRequest, bool addedAgain, bool marked, bool violated)
        {
            Authority(a);
            world.Net.SentMedia.UnionWith(new[] { 1, 2, 3 });
            a.Bag[AsoK.BAG_Q_ID] = new[] { 77 };
            a.User(1);
            Probes.SetI(a, AsoK.I_ENTRY_ID, 77);
            Probes.SetI(a, AsoK.I_QPLAYING_ID, 77);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 1);
            a.User(1);
            Probes.SetI(a, AsoK.I_QPLAYING_ID, 0);
            Probes.SetI(a, AsoK.I_ENTRY_ID, 78);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 2);
            if (addedAgain) a.Bag[AsoK.BAG_Q_ID] = new int[0];
            a.User(1);
            a.Bag[AsoK.BAG_Q_ID] = new[] { 77 };
            a.User(1);
            Assert.IsNull(After(2));
            a.Probe.React = (k, e) =>
            {
                Probes.SetI(a, AsoK.I_ENTRY_ID, 77);
                Probes.SetI(a, AsoK.I_QPLAYING_ID, marked ? 77 : 0);
                Probes.SetI(a, AsoK.I_MEDIA_ID, 3);
            };
            if (byRequest) a.PlayEntry(77);
            else a.User(1);
            Assert.AreEqual(violated, After(2) != null);
        }

        [TestCase(true, true)]
        [TestCase(false, false)]
        public void I03_SeesTwoSkipsAgainstOneMediaThatEachStartNewMedia(bool secondApplies, bool violated)
        {
            Authority(a);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 77);
            Probes.SetI(b, AsoK.I_MEDIA_ID, 77);
            a.User(1);
            int next = 78;
            a.Probe.React = (k, e) =>
            {
                if (e.Ev == AsoK.EV_LOCAL_REQUEST || (e.Ev == AsoK.EV_REQUEST && secondApplies)) Probes.SetI(a, AsoK.I_MEDIA_ID, next++);
            };
            int late = b.Advance(1);
            a.Advance(1);
            a.OnRequest(b.Id, AsoK.REQ_ADVANCE, late, new int[4], 0.0, 0.0, new object[5]);
            Assert.AreEqual(violated, After(3) != null);
        }

        [Test]
        public void I03_AllowsASecondSkipOnTopOfAnotherAuthoritysCopy()
        {
            Authority(a);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 77);
            a.User(1);
            int next = 78;
            a.Probe.React = (k, e) => { if (e.Ev == AsoK.EV_LOCAL_REQUEST) Probes.SetI(a, AsoK.I_MEDIA_ID, next++); };
            a.Advance(1);
            Probes.SetI(a, AsoK.I_AUTH_ID, b.Id);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 77);
            a.User(1);
            Probes.SetI(a, AsoK.I_AUTH_ID, a.Id);
            a.Advance(1);
            Assert.IsNull(After(3), "the skip it had made was replaced");
        }

        [Test]
        public void I03_AllowsTwoAcceptedSkipsWithNothingNext()
        {
            Authority(a);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 77);
            Probes.SetI(a, AsoK.I_PHASE, AsoK.PHASE_PLAYING);
            a.User(1);
            a.Probe.React = (k, e) =>
            {
                if (e.Ev != AsoK.EV_LOCAL_REQUEST) return;
                Probes.SetI(a, AsoK.I_PHASE, AsoK.PHASE_ENDED);
                k.Emit(AsoK.CMD_REQUEST_RESULT, e.I[1], AsoK.RES_OK, 1);
            };
            a.Advance(1);
            a.Advance(-1);
            Assert.AreEqual(2, a.Trace.Results.FindAll(r => r.Result == AsoK.RES_OK).Count);
            Assert.IsNull(After(3), "ENDED twice from one media is one advance by nothing, not two");
        }

        [Test]
        public void I03_AStepByVerdictIsTheStagedRequest()
        {
            Authority(a);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 77);
            a.User(1);
            int next = 78;
            a.Probe.React = (k, e) =>
            {
                if (e.Ev == AsoK.EV_LOCAL_REQUEST) k.Emit(AsoK.CMD_RUN_GUARDS, 3);
                if (e.Ev == AsoK.EV_VERDICT) Probes.SetI(a, AsoK.I_MEDIA_ID, next++);
            };
            int first = a.Advance(1);
            Assert.AreEqual(new[] { a.Id, AsoK.REQ_ADVANCE, first }, new[] { a.CauseCaller, a.CauseKind, a.CauseReqId });
            Assert.IsNull(After(3));
            a.Probe.React = (k, e) => { if (e.Ev == AsoK.EV_REQUEST) Probes.SetI(a, AsoK.I_MEDIA_ID, next++); };
            a.OnRequest(a.Id, AsoK.REQ_ADVANCE, first, new int[4], 0.0, 0.0, new object[5]);
            StringAssert.Contains("2 skips against media 77", After(3), "the verdict step was counted as the skip it staged");
        }

        [Test]
        public void I04_SeesTwoSources()
        {
            Probes.SetI(b, AsoK.I_LOCAL, AsoK.L_PLAYING);
            Probes.SetI(c, AsoK.I_LOCAL, AsoK.L_HOLD);
            ((string[])b.Bag[AsoK.BAG_S])[AsoK.S_APPLIED_MAIN] = SimScript.FILE_A;
            ((string[])c.Bag[AsoK.BAG_S])[AsoK.S_APPLIED_MAIN] = SimScript.FILE_A;
            Assert.IsNull(After(4, true));
            ((string[])c.Bag[AsoK.BAG_S])[AsoK.S_APPLIED_MAIN] = SimScript.FILE_B;
            Assert.IsNotNull(After(4, true));
            Probes.SetI(c, AsoK.I_LOCAL, AsoK.L_WAIT_SLOT);
            Assert.IsNull(After(4, true), "a client that is still loading plays nothing");
        }

        [TestCase(0, true)]
        [TestCase(AsoK.F_PAUSED, false)]
        public void I05_SeesAnEntryThatWaitsWhileNothingPlays(int flags, bool violated)
        {
            Authority(a);
            Probes.SetI(a, AsoK.I_PHASE, AsoK.PHASE_ENDED);
            Probes.SetI(a, AsoK.I_FLAGS, flags);
            a.Bag[AsoK.BAG_Q_ID] = new[] { 9 };
            world.Run(50.0);
            Assert.IsNull(After(5, true));
            world.Run(20.0);
            Assert.AreEqual(violated, After(5, true) != null);
        }

        [TestCase(0, false)]
        [TestCase(9, true)]
        public void I05_WaitingEntriesInIdleAreOwedOnlyWhenOneIsMarked(int mark, bool violated)
        {
            Authority(a);
            Probes.SetI(a, AsoK.I_PHASE, AsoK.PHASE_IDLE);
            Probes.SetI(a, AsoK.I_QPLAYING_ID, mark);
            a.Bag[AsoK.BAG_Q_ID] = new[] { 9 };
            world.Run(70.0);
            Assert.AreEqual(violated, After(5, true) != null, "a user's Stop leaves waiting entries in IDLE");
        }

        [Test]
        public void I05_OneAuthoritysStepsDoNotRestartAnothersWait()
        {
            Authority(a);
            Probes.SetI(a, AsoK.I_PHASE, AsoK.PHASE_ENDED);
            a.Bag[AsoK.BAG_Q_ID] = new[] { 9 };
            Authority(b);
            Probes.SetI(b, AsoK.I_PHASE, AsoK.PHASE_PLAYING);
            world.Run(70.0);
            world.Suspend(b);
            Assert.IsNotNull(After(5, true));
        }

        [Test]
        public void I06_SeesTwoLoadsInsideTheWindow()
        {
            c.Backend.Load(new VRCUrl(SimScript.FILE_A), 1);
            world.Run(5.0);
            c.Backend.Load(new VRCUrl(SimScript.FILE_A), 2);
            Assert.IsNull(After(6));
            world.Run(4.99);
            c.Backend.Load(new VRCUrl(SimScript.FILE_A), 3);
            StringAssert.Contains("client 3", After(6));
        }

        [Test]
        public void I10_I22_SeeASerialisationByAClientThatMustNot()
        {
            Authority(a);
            Probes.Do(a, k => k.Emit(AsoK.CMD_SERIALIZE_CORE));
            Assert.IsNull(After(0));
            Probes.SetD(b, AsoK.D_DOUBT_SINCE, AsoK.NO_TIME);
            Probes.SetD(c, AsoK.D_DOUBT_SINCE, AsoK.NO_TIME);
            // The flag of the kernel does not count: b never got the queue from the network.
            Probes.SetI(b, AsoK.I_QUEUE_EVER_RECEIVED, 1);
            Probes.Do(b, k => k.Emit(AsoK.CMD_SERIALIZE_QUEUE));
            StringAssert.Contains("client 2", After(10));
            StringAssert.Contains("never received", After(22));
            Probes.SetI(c, AsoK.I_ROLE, AsoK.R_AUTHORITY);
            c.HeldObjects |= AsoK.SYNC_QUEUE;
            Probes.Do(c, k => k.Emit(AsoK.CMD_SERIALIZE_QUEUE));
            Assert.AreEqual(1, checker.Finish(false).FindAll(v => v.Invariant == 22).Count, "a received object may be serialised");
            Assert.AreEqual(2, checker.Finish(false).FindAll(v => v.Invariant == 10).Count, "but not without the whole state");
        }

        [Test]
        public void I22_SeesASerialisationWhileInDoubt()
        {
            Authority(a);
            Probes.SetD(a, AsoK.D_DOUBT_SINCE, a.NowLocal - 3.0);
            Probes.Do(a, k => k.Emit(AsoK.CMD_SERIALIZE_CORE));
            Assert.IsNull(After(22), "the latch alone is no doubt");
            // A heartbeat of its epoch names a queue stamp it has not applied.
            Probes.SetI(a, AsoK.I_AUTH_ID, a.Id);
            Probes.SetI(a, AsoK.I_AUTH_SEQ, 7);
            Probes.SetI(a, AsoK.I_BEAT_AUTH_ID, a.Id);
            Probes.SetI(a, AsoK.I_BEAT_AUTH_SEQ, 7);
            Probes.SetI(a, AsoK.I_BEAT_QREV, 5);
            Probes.Do(a, k => k.Emit(AsoK.CMD_SERIALIZE_CORE));
            StringAssert.Contains("doubt", After(22));
        }

        private static void Roster(SimClient x, int index, int id, int flags, int state)
        {
            int[] roster = (int[])x.Bag[AsoK.BAG_ROSTER_I];
            roster[index * AsoK.RS_STRIDE + AsoK.RS_ID] = id;
            roster[index * AsoK.RS_STRIDE + AsoK.RS_FLAGS] = flags;
            roster[index * AsoK.RS_STRIDE + AsoK.RS_TALLY_STATE] = state;
            if (x.I(AsoK.I_ROSTER_COUNT) <= index) Probes.SetI(x, AsoK.I_ROSTER_COUNT, index + 1);
        }

        [TestCase(AsoK.RF_SUSPENDED, false)]
        [TestCase(0, true)]
        public void I22_AloneIsWhatTheClientsOwnRosterSays(int neighbourFlags, bool violated)
        {
            Authority(a);
            Roster(a, 0, a.Id, 0, 0);
            Roster(a, 1, b.Id, neighbourFlags, 0);
            Roster(a, 2, c.Id, neighbourFlags, 0);
            Probes.SetD(a, AsoK.D_DOUBT_SINCE, a.NowLocal - 3.0);
            Probes.SetI(a, AsoK.I_AUTH_ID, a.Id);
            Probes.SetI(a, AsoK.I_AUTH_SEQ, 7);
            Probes.SetI(a, AsoK.I_BEAT_AUTH_ID, a.Id);
            Probes.SetI(a, AsoK.I_BEAT_AUTH_SEQ, 7);
            Probes.SetI(a, AsoK.I_BEAT_QREV, 5);
            Probes.Do(a, k => k.Emit(AsoK.CMD_SERIALIZE_CORE));
            Assert.AreEqual(violated, After(22) != null);
        }

        [TestCase(AsoK.RF_SUSPENDED, false)]
        [TestCase(0, true)]
        public void I19_AnUnknownDurationMayBeSetWhileRebuildingByAnAuthorityThatIsAlone(int neighbourFlags, bool violated)
        {
            Roster(a, 0, a.Id, 0, 0);
            Roster(a, 1, b.Id, neighbourFlags, 0);
            Duration(0.0, 120.0, 1.0);
            Assert.AreEqual(violated, After(19) != null);
        }

        [Test]
        public void I11_SeesAPayloadOverItsBudget()
        {
            Authority(a);
            Probes.SetUrl(a, SimScript.FILE_A);
            a.Bag[AsoK.BAG_Q_ID] = new int[20];
            a.Bag[AsoK.BAG_Q_MAIN] = new VRCUrl[20];
            for (int i = 0; i < 20; i++) ((VRCUrl[])a.Bag[AsoK.BAG_Q_MAIN])[i] = new VRCUrl(new string('u', 60));
            Probes.Do(a, k =>
            {
                k.Emit(AsoK.CMD_SERIALIZE_CORE);
                k.Emit(AsoK.CMD_SERIALIZE_QUEUE);
            });
            Assert.IsNull(After(11));
            for (int i = 0; i < 20; i++) ((VRCUrl[])a.Bag[AsoK.BAG_Q_MAIN])[i] = new VRCUrl(new string('u', 200));
            Probes.Do(a, k => k.Emit(AsoK.CMD_SERIALIZE_QUEUE));
            StringAssert.Contains("object 2", After(11));
            Probes.SetUrl(a, new string('u', 4000));
            Probes.Do(a, k => k.Emit(AsoK.CMD_SERIALIZE_CORE));
            Assert.AreEqual(2, checker.Finish(false).FindAll(v => v.Invariant == 11).Count);
        }

        [Test]
        public void I13_SeesARequestWithTwoResultsOrNone()
        {
            Answer(a, AsoK.RES_OK);
            a.Seek(1.0);
            Answer(b, AsoK.RES_OK, 2);
            b.Seek(1.0);
            c.Seek(1.0);
            checker.Finish(false);
            Assert.AreEqual(1, checker.Violations.FindAll(v => v.Invariant == 13).Count);
            StringAssert.Contains("2 results", checker.First(13));
            world.Run(AsoK.DEF_REQ_EXPIRY + AsoK.DEF_TICK_IDLE + 1.5);
            checker.Finish(false);
            Assert.AreEqual(2, checker.Violations.FindAll(v => v.Invariant == 13).Count);
            Assert.IsTrue(checker.Violations.Exists(v => v.Client == c.Id && v.Text.Contains("no result")));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void I02_AnAuthorityThatWasNeverToldOfAStartMayStartTheEntry(bool told)
        {
            world.Net.SentMedia.UnionWith(new[] { 1, 2 });
            for (int media = 1; media <= 2; media++)
            {
                SimClient x = media == 1 ? a : b;
                Authority(x);
                x.Bag[AsoK.BAG_Q_ID] = new[] { 77 };
                world.Net.TrueOwner = x.Id;
                x.OwnerView = x.Id;
                x.User(1);
                if (told && x == b)
                {
                    b.Bag[AsoK.BAG_H_ID] = new[] { 77 };
                    Probes.SetI(b, AsoK.I_HREV, 9);
                    b.User(1);
                }
                Probes.SetI(x, AsoK.I_ENTRY_ID, 77);
                Probes.SetI(x, AsoK.I_QPLAYING_ID, 77);
                Probes.SetI(x, AsoK.I_MEDIA_ID, media);
                x.User(1);
                Probes.SetI(x, AsoK.I_ROLE, AsoK.R_VIEWER);
            }
            Assert.AreEqual(told, After(2) != null);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void I02_AStartIsUndoneByAnAuthorityThatWasNeverToldOfIt(bool told)
        {
            world.Net.SentMedia.UnionWith(new[] { 1, 2, 3 });
            SimClient[] acts = { a, b, a };
            for (int i = 0; i < acts.Length; i++)
            {
                SimClient x = acts[i];
                Authority(x);
                x.Bag[AsoK.BAG_Q_ID] = new[] { 77 };
                world.Net.TrueOwner = x.Id;
                x.OwnerView = x.Id;
                Probes.SetI(x, AsoK.I_ENTRY_ID, 0);
                Probes.SetI(x, AsoK.I_QPLAYING_ID, x == b && told ? 77 : 0);
                x.User(1);
                Probes.SetI(x, AsoK.I_QREV, 5 + i);
                x.User(1);
                if (x == a)
                {
                    Probes.SetI(a, AsoK.I_ENTRY_ID, 77);
                    Probes.SetI(a, AsoK.I_QPLAYING_ID, 77);
                    Probes.SetI(a, AsoK.I_MEDIA_ID, i + 1);
                    a.User(1);
                }
                Probes.SetI(x, AsoK.I_ROLE, AsoK.R_VIEWER);
            }
            Assert.AreEqual(told, After(2) != null);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void I02_OnlyATakerTheNetworkRefusedMayLoseWhatItAccepted(bool asksItself)
        {
            Authority(a);
            SimClient asker = asksItself ? b : c;
            // Both askers see the wrong owner; only one of them answered its own request as that owner.
            asker.OwnerView = b.Id;
            asker.Probe.NextEntryId = 4242;
            Answer(asker, AsoK.RES_OK);
            asker.Enqueue(SimScript.FILE_A);
            Assert.AreEqual(!asksItself, After(2, true) != null);
        }

        [TestCase(2, true)]
        [TestCase(1, false)]
        public void I13_SeesARequestAppliedTwiceByOneAuthority(int edits, bool violated)
        {
            Authority(a);
            a.User(1);
            int left = edits;
            a.Probe.React = (k, e) =>
            {
                if (e.Ev == AsoK.EV_REQUEST && left-- > 0) Probes.SetI(a, AsoK.I_REV, a.I(AsoK.I_REV) + 1);
            };
            for (int i = 0; i < 2; i++) a.OnRequest(b.Id, AsoK.REQ_SEEK, 5, new int[4], 30.0, 0.0, new object[5]);
            a.OnRequest(b.Id, AsoK.REQ_SEEK, 6, new int[4], 40.0, 0.0, new object[5]);
            Assert.AreEqual(violated, After(13) != null);
        }

        [TestCase(AsoK.I_AUTH_ID)]
        [TestCase(AsoK.I_QAUTH_ID)]
        [TestCase(AsoK.I_HAUTH_ID)]
        public void I13_ARequestMayBeAppliedAgainOnTopOfAnotherAuthoritysCopy(int writer)
        {
            Authority(a);
            a.User(1);
            a.Probe.React = (k, e) =>
            {
                if (e.Ev == AsoK.EV_REQUEST) Probes.SetI(a, AsoK.I_QREV, a.I(AsoK.I_QREV) + 1);
            };
            a.OnRequest(b.Id, AsoK.REQ_SEEK, 5, new int[4], 30.0, 0.0, new object[5]);
            Probes.SetI(a, writer, b.Id);
            a.User(1);
            Probes.SetI(a, writer, a.Id);
            a.OnRequest(b.Id, AsoK.REQ_SEEK, 5, new int[4], 30.0, 0.0, new object[5]);
            Assert.IsNull(After(13), "the copy it had written to was replaced");
            a.OnRequest(b.Id, AsoK.REQ_SEEK, 5, new int[4], 30.0, 0.0, new object[5]);
            StringAssert.Contains("applied twice", After(13));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void I09_SeesAWriteForADeniedCaller(bool denied)
        {
            Authority(a);
            if (denied) checker.Denied.Add(b.Id);
            a.User(1);
            a.OnRequest(b.Id, AsoK.REQ_SET_LOCKED, 5, new int[4], 0.0, 0.0, new object[5]);
            Assert.IsNull(After(9), "it was refused");
            a.Probe.React = (k, e) =>
            {
                if (e.Ev == AsoK.EV_REQUEST) Probes.SetI(a, AsoK.I_REV, a.I(AsoK.I_REV) + 1);
            };
            a.OnRequest(b.Id, AsoK.REQ_SET_LOCKED, 6, new int[4], 0.0, 0.0, new object[5]);
            Assert.AreEqual(denied, After(9) != null);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void I02_AnAnswerThatComesAfterTheOwnershipSettledIsStillOfTheSplitView(bool apart)
        {
            Authority(a);
            a.User(1);
            a.Probe.NextEntryId = 4242;
            a.Probe.React = (k, e) => { if (e.Ev == AsoK.EV_LOCAL_REQUEST) Probes.SetI(a, AsoK.I_QREV, a.I(AsoK.I_QREV) + 1); };
            if (apart) world.Net.TrueOwner = b.Id;
            int reqId = a.Enqueue(SimScript.FILE_A);
            world.Net.TrueOwner = a.Id;
            a.Probe.React = (k, e) => k.Emit(AsoK.CMD_REQUEST_RESULT, reqId, AsoK.RES_OK, 1);
            a.User(1);
            Assert.AreEqual(!apart, After(2, true) != null);
        }

        [Test]
        public void I02_SeesAnAcceptedEnqueueWhoseEntryIdCannotBeRead()
        {
            Authority(a);
            Answer(b, AsoK.RES_OK);
            b.Enqueue(SimScript.FILE_A);
            Assert.AreEqual(0, b.Trace.Requests[0].Arg);
            StringAssert.Contains("could not be read", After(2, true));
        }

        [TestCase(AsoK.RES_OK, true)]
        [TestCase(AsoK.RES_PERMISSION, false)]
        public void I09_SeesAnAcceptedRequestOfADeniedCaller(int result, bool violated)
        {
            checker.Denied.Add(b.Id);
            Answer(b, result);
            Answer(c, AsoK.RES_OK);
            b.SetLocked(true);
            c.SetLocked(true);
            Assert.AreEqual(violated, After(9) != null);
        }

        [Test]
        public void I14_SeesNoneOrTwoActingAuthorities()
        {
            Assert.IsNull(After(14, true), "nobody holds state, so nobody has to act");
            Probes.SetI(c, AsoK.I_HAS_STATE, 1);
            StringAssert.Contains("0 acting", After(14, true));
            Authority(a);
            Assert.IsNull(After(14, true));
            Authority(a, false);
            StringAssert.Contains("0 acting", After(14, true));
            Authority(a);
            Authority(b);
            StringAssert.Contains("2 acting", After(14, true));
            world.Suspend(b);
            Assert.IsNull(After(14, true), "a sleeping client is not counted");
        }

        [Test]
        public void I15_SeesAReportForAnotherMedia()
        {
            Probes.SetI(b, AsoK.I_REPORT_MEDIA_ID, 5);
            Probes.SetI(b, AsoK.I_APPLIED_MEDIA_ID, 6);
            Probes.Do(b, k => k.Emit(AsoK.CMD_SEND_REPORT));
            Assert.IsNull(After(15), "an empty report names no media");
            Probes.SetI(b, AsoK.I_REPORT_STATE, AsoK.REP_READY);
            Probes.Do(b, k => k.Emit(AsoK.CMD_SEND_REPORT));
            Assert.IsNotNull(After(15));
        }

        [Test]
        public void I16_SeesASeekStorm()
        {
            c.Probe.Interval = 0.5f;
            Probes.OnUser(b, (k, e) => k.Emit(AsoK.CMD_BACKEND_SEEK, 0, 0, 0, 10.0));
            for (int i = 0; i < 60; i++) b.User(1);
            c.Probe.React = (k, e) => { if (e.Ev == AsoK.EV_TIMER) k.Emit(AsoK.CMD_BACKEND_SEEK, 0, 0, 0, 10.0); };
            world.Run(15.0);
            Assert.IsNull(After(16), "only seeks from the drift check count, and few are fine");
            world.Run(15.0);
            StringAssert.Contains("client 3", After(16));
        }

        private void Playing(SimClient x)
        {
            x.Backend.Load(new VRCUrl(SimScript.FILE_A), 1);
            world.Run(1.1);
            x.Backend.Play();
            Probes.SetI(x, AsoK.I_LOCAL, AsoK.L_PLAYING);
            Probes.SetI(x, AsoK.I_FOLLOW_SHARED, 1);
            Probes.SetI(x, AsoK.I_PHASE, AsoK.PHASE_PLAYING);
            Probes.SetD(x, AsoK.D_SPEED, 1.0);
            Probes.SetD(x, AsoK.D_TOL, 0.3);
            Anchor(x);
        }

        // The probe kernel stores no clocks, so set the last step to now and the shared position to the decoder's.
        private static void Anchor(SimClient x)
        {
            double server = x.NowServer();
            Probes.SetD(x, AsoK.D_NOW_LOCAL, x.NowLocal);
            Probes.SetD(x, AsoK.D_NOW_SERVER, server);
            Probes.SetD(x, AsoK.D_ANCHOR_SERVER, server);
            Probes.SetD(x, AsoK.D_ANCHOR_MEDIA, x.Backend.Time());
        }

        [TestCase(AsoK.EV_CORE_RECEIVED, 6.0, true)]
        [TestCase(AsoK.EV_CORE_RECEIVED, 2.0, false)]
        [TestCase(AsoK.EV_USER, 6.0, false)]
        public void I16_SeesASeekOnAReapplyByAClientThatWasOnTarget(int ev, double sinceLastSeek, bool violated)
        {
            Playing(c);
            Probes.Do(c, k => k.Emit(AsoK.CMD_BACKEND_SEEK, 0, 0, 0, 10.0));
            // The decoder stands still while the seek settles.
            world.Run(1.0);
            Anchor(c);
            world.Run(sinceLastSeek - 1.0);
            c.Probe.React = (k, e) =>
            {
                Probes.SetD(c, AsoK.D_NOW_LOCAL, e.NowLocal);
                Probes.SetD(c, AsoK.D_NOW_SERVER, e.NowServer);
                if (e.Ev == ev) k.Emit(AsoK.CMD_BACKEND_SEEK, 0, 0, 0, 10.0);
            };
            if (ev == AsoK.EV_USER) c.User(1);
            else c.ReceiveState(SimBag.Capture(a.Bag, AsoK.SYNC_CORE, a.Id, 1, world.Now));
            Assert.AreEqual(2, c.Backend.Seeks.Count);
            Assert.AreEqual(violated, After(16) != null);
        }

        [TestCase(20.0, false)]
        [TestCase(0.0, true)]
        public void I16_AWholeRangeAwayFromTheTargetIsNotOnIt(double abEnd, bool violated)
        {
            // Just before B and just past A are neighbours on the loop, but no decoder wraps at B by itself.
            // Without a range the same distance is the wrap of the file, which it does take.
            Playing(c);
            if (abEnd > 0.0)
            {
                Probes.SetD(c, AsoK.D_AB_START, 10.0);
                Probes.SetD(c, AsoK.D_AB_END, abEnd);
            }
            else Probes.SetI(c, AsoK.I_FLAGS, AsoK.REPEAT_ONE << AsoK.F_REPEAT_SHIFT);
            double b = abEnd > 0.0 ? abEnd : 120.0;
            Probes.SetD(c, AsoK.D_DURATION, 120.0);
            c.Backend.Seek(b - 6.0, 0, 0, false);
            world.Run(0.5);
            Anchor(c);
            world.Run(b - c.Backend.Time() - 0.02);
            c.Probe.React = (k, e) =>
            {
                Probes.SetD(c, AsoK.D_NOW_LOCAL, e.NowLocal);
                Probes.SetD(c, AsoK.D_NOW_SERVER, e.NowServer);
                Probes.SetD(c, AsoK.D_ANCHOR_SERVER, e.NowServer);
                Probes.SetD(c, AsoK.D_ANCHOR_MEDIA, abEnd > 0.0 ? 10.0 : 0.0);
                if (e.Ev == AsoK.EV_CORE_RECEIVED) k.Emit(AsoK.CMD_BACKEND_SEEK, 0, 0, 0, 10.0);
            };
            c.ReceiveState(SimBag.Capture(a.Bag, AsoK.SYNC_CORE, a.Id, 1, world.Now));
            Assert.AreEqual(violated, After(16) != null);
        }

        [Test]
        public void I16_ATargetThatPassedTheEndSinceTheLastStepIsNotTheOneItFollows()
        {
            // Repeat one is switched on in the step in which the file ran out: the target it followed had stopped at the end.
            Playing(c);
            Probes.SetD(c, AsoK.D_DURATION, 120.0);
            Probes.SetD(c, AsoK.D_LOCAL_DURATION, 120.0);
            c.Backend.Seek(114.0, 0, 0, false);
            world.Run(5.0);
            Anchor(c);
            world.Run(120.0 - c.Backend.Time() - 0.02);
            c.Probe.React = (k, e) =>
            {
                Probes.SetD(c, AsoK.D_NOW_LOCAL, e.NowLocal);
                Probes.SetD(c, AsoK.D_NOW_SERVER, e.NowServer);
                Probes.SetD(c, AsoK.D_ANCHOR_SERVER, e.NowServer);
                Probes.SetD(c, AsoK.D_ANCHOR_MEDIA, 0.0);
                Probes.SetI(c, AsoK.I_FLAGS, AsoK.REPEAT_ONE << AsoK.F_REPEAT_SHIFT);
                if (e.Ev == AsoK.EV_CORE_RECEIVED) k.Emit(AsoK.CMD_BACKEND_SEEK, 0, 0, 0, 0.0);
            };
            c.ReceiveState(SimBag.Capture(a.Bag, AsoK.SYNC_CORE, a.Id, 1, world.Now));
            Assert.AreEqual(2, c.Backend.Seeks.Count);
            Assert.IsNull(After(16));
        }

        [Test]
        public void I16_AReapplyThatChangesTheMediaMaySeek()
        {
            Playing(c);
            world.Run(6.0);
            c.Probe.React = (k, e) =>
            {
                if (e.Ev != AsoK.EV_CORE_RECEIVED) return;
                Probes.SetI(c, AsoK.I_MEDIA_ID, 9);
                k.Emit(AsoK.CMD_BACKEND_SEEK, 0, 0, 0, 10.0);
            };
            c.ReceiveState(SimBag.Capture(a.Bag, AsoK.SYNC_CORE, a.Id, 1, world.Now));
            Assert.IsNull(After(16));
        }

        // The second seek is in the same pass, 0.1 s before the next wrap (so it counts as that wrap's seek), or one pass later.
        [TestCase(1.0, true)]
        [TestCase(6.0, true)]
        [TestCase(9.9, false)]
        [TestCase(10.0, false)]
        public void I16_SeesTwoWrapSeeksInOnePass(double apart, bool violated)
        {
            Probes.SetD(c, AsoK.D_AB_START, 10.0);
            Probes.SetD(c, AsoK.D_AB_END, 20.0);
            Probes.SetD(c, AsoK.D_SPEED, 1.0);
            Probes.SetD(c, AsoK.D_ANCHOR_MEDIA, 10.0);
            c.Probe.React = (k, e) => { if (e.Ev == AsoK.EV_TIMER && e.I[0] == AsoK.T_WRAP) k.Emit(AsoK.CMD_BACKEND_SEEK, 0, 0, 0, 10.0); };
            c.Local(AsoK.EV_TIMER, AsoK.T_WRAP);
            world.Run(apart);
            Probes.SetD(c, AsoK.D_ANCHOR_MEDIA, 10.0 + apart);
            c.Local(AsoK.EV_TIMER, AsoK.T_WRAP);
            Assert.AreEqual(violated, After(16) != null);
        }

        [Test]
        public void I16_AWrapSeekRightAfterAWakeIsNoPass()
        {
            Probes.SetD(c, AsoK.D_AB_START, 10.0);
            Probes.SetD(c, AsoK.D_AB_END, 20.0);
            Probes.SetD(c, AsoK.D_SPEED, 1.0);
            Probes.SetD(c, AsoK.D_ANCHOR_MEDIA, 10.0);
            c.Probe.React = (k, e) => { if (e.Ev == AsoK.EV_TIMER && e.I[0] == AsoK.T_WRAP) k.Emit(AsoK.CMD_BACKEND_SEEK, 0, 0, 0, 10.0); };
            world.Freeze(c, 3.0);
            c.Local(AsoK.EV_TIMER, AsoK.T_WRAP);
            world.Run(4.5);
            c.Local(AsoK.EV_TIMER, AsoK.T_WRAP);
            Assert.AreEqual(2, c.Backend.Seeks.Count);
            Assert.IsNull(After(16));
        }

        [Test]
        public void I17_SeesASeekOrAHoldPauseOnLiveMedia()
        {
            Probes.SetI(b, AsoK.I_LOCAL_LIVE, 1);
            Probes.Do(b, k => k.Emit(AsoK.CMD_BACKEND_SEEK, 0, 0, 0, 3.0));
            StringAssert.Contains("seek", After(17));
            Assert.AreEqual(1, checker.Violations.Count);
            Probes.SetI(c, AsoK.I_LOCAL_LIVE, 1);
            Probes.SetI(c, AsoK.I_FOLLOW_SHARED, 1);
            Probes.SetI(c, AsoK.I_PHASE, AsoK.PHASE_PLAYING);
            Probes.SetI(c, AsoK.I_LOCAL, AsoK.L_HOLD);
            Probes.Do(c, k => k.Emit(AsoK.CMD_BACKEND_PAUSE));
            Assert.AreEqual(2, checker.Finish(false).Count);
            Probes.SetI(c, AsoK.I_FLAGS, AsoK.F_PAUSED);
            Probes.Do(c, k => k.Emit(AsoK.CMD_BACKEND_PAUSE));
            Assert.AreEqual(1, c.Backend.HoldPauses, "a shared pause is not a hold");
        }

        [TestCase(AsoK.L_ENDED, AsoK.PHASE_PLAYING)]
        [TestCase(AsoK.L_ENDED, AsoK.PHASE_ENDED)]
        [TestCase(AsoK.L_HOLD, AsoK.PHASE_FAILED)]
        public void I17_TheLastFramePauseOfAnEndIsNoHoldPause(int local, int phase)
        {
            Probes.SetI(c, AsoK.I_LOCAL_LIVE, 1);
            Probes.SetI(c, AsoK.I_FOLLOW_SHARED, 1);
            Probes.SetI(c, AsoK.I_PHASE, phase);
            Probes.SetI(c, AsoK.I_LOCAL, local);
            Probes.Do(c, k => k.Emit(AsoK.CMD_BACKEND_PAUSE));
            Assert.AreEqual(0, c.Backend.HoldPauses);
            Assert.IsNull(After(17));
        }

        [Test]
        public void I17_AllowsAUsersSkipToEndMediaWithALiveHint()
        {
            Authority(a);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 5);
            Probes.SetI(a, AsoK.I_FLAGS, AsoK.F_LIVE_HINT);
            Probes.SetI(a, AsoK.I_PHASE, AsoK.PHASE_PLAYING);
            a.User(1);
            a.Probe.React = (k, e) => { if (e.Ev == AsoK.EV_LOCAL_REQUEST) Probes.SetI(a, AsoK.I_PHASE, AsoK.PHASE_ENDED); };
            a.Advance(1);
            for (int i = 0; i < 3; i++) a.User(1);
            Assert.IsNull(After(17), "Advance with nothing next sets ENDED and keeps the hint");
            Assert.IsNull(After(8));
        }

        [Test]
        public void I17_SeesLiveMediaThatEnded()
        {
            Authority(a);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 5);
            Probes.SetI(a, AsoK.I_FLAGS, AsoK.F_LIVE_HINT);
            Probes.SetI(a, AsoK.I_PHASE, AsoK.PHASE_PLAYING);
            a.User(1);
            Assert.IsNull(After(17));
            Probes.SetI(a, AsoK.I_PHASE, AsoK.PHASE_ENDED);
            a.User(1);
            StringAssert.Contains("live hint", After(17));
        }

        [TestCase(12.0, 8.0, true)]
        [TestCase(12.0, 5.5, false)]
        [TestCase(0.0, 5.5, true)]
        [TestCase(10.5, 8.0, false)]
        public void I18_AClientMayStandAtItsEndForOnePassAndForTwoWhenItsFileCoversAMomentOfTheRange(double localDuration, double passes, bool violated)
        {
            Probes.SetD(b, AsoK.D_AB_START, 10.0);
            Probes.SetD(b, AsoK.D_AB_END, 30.0);
            Probes.SetD(b, AsoK.D_SPEED, 2.0);
            Probes.SetD(b, AsoK.D_LOCAL_DURATION, localDuration);
            Probes.SetI(b, AsoK.I_PHASE, AsoK.PHASE_PLAYING);
            Probes.SetI(b, AsoK.I_FOLLOW_SHARED, 1);
            Probes.SetI(b, AsoK.I_LOCAL, AsoK.L_ENDED);
            b.User(1);
            world.Run(4.0 * passes);
            b.User(1);
            Assert.AreEqual(violated, After(18) != null);
        }

        [TestCase(5.0, true)]
        [TestCase(20.0, true)]
        [TestCase(10.0, false)]
        [TestCase(19.9, false)]
        public void I18_SeesAnAnchorOutsideTheRange(double anchor, bool violated)
        {
            Authority(a);
            Probes.SetD(a, AsoK.D_AB_START, 10.0);
            Probes.SetD(a, AsoK.D_AB_END, 20.0);
            Probes.SetD(a, AsoK.D_ANCHOR_MEDIA, anchor);
            a.User(1);
            Assert.AreEqual(violated, After(18) != null);
        }

        private void Duration(double from, double to, double becameAgo)
        {
            Authority(a);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 5);
            Probes.SetD(a, AsoK.D_DURATION, from);
            Probes.SetD(a, AsoK.D_BECAME_AT, a.NowLocal - becameAgo);
            a.User(1);
            Probes.SetD(a, AsoK.D_DURATION, to);
            a.User(1);
        }

        private void Tally(int index, int state, int value)
        {
            int[] roster = (int[])a.Bag[AsoK.BAG_ROSTER_I];
            roster[index * AsoK.RS_STRIDE + AsoK.RS_TALLY_STATE] = state;
            roster[index * AsoK.RS_STRIDE + AsoK.RS_TALLY_VALUE] = value;
            Probes.SetI(a, AsoK.I_ROSTER_COUNT, 3);
        }

        [Test]
        public void I19_SeesADurationThatBecameUnknown()
        {
            Duration(100.0, 0.0, 100.0);
            StringAssert.Contains("unknown", After(19));
        }

        [Test]
        public void I19_SeesAChangeWhileTheTalliesAreRebuilt()
        {
            Duration(100.0, 200.0, 1.0);
            StringAssert.Contains("TALLY_REBUILD", After(19));
        }

        [Test]
        public void I19_AllowsALongerDurationAndAnUnknownOneThatBecomesKnown()
        {
            Duration(0.0, 100.0, 100.0);
            Duration(100.0, 600.0, 100.0);
            Assert.IsNull(After(19));
        }

        [TestCase(2, false)]
        [TestCase(1, true)]
        public void I19_SeesADurationLoweredWithoutAMajority(int agreeing, bool violated)
        {
            Tally(0, AsoK.REP_READY, agreeing >= 1 ? 30000 : 100000);
            Tally(1, AsoK.REP_ENDED, agreeing >= 2 ? 30200 : 100000);
            Tally(2, AsoK.REP_READY, 100000);
            Duration(100.0, 30.0, 100.0);
            Assert.AreEqual(violated, After(19) != null);
        }

        [Test]
        public void I20_SeesATickThatStopped()
        {
            SimWorld other = Probes.World();
            other.NewKernel = id => new ProbeKernel { StartsTick = false };
            SimChecker otherChecker = new SimChecker(other);
            other.Join();
            other.Run(10.0);
            otherChecker.Finish(true);
            StringAssert.Contains("tick stopped", otherChecker.First(20));
            world.Run(10.0);
            Assert.IsNull(After(20, true));
        }

        [TestCase(AsoK.L_LOADING, 30.0, 40.0)]
        [TestCase(AsoK.L_RETRY_WAIT, 75.0, 85.0)]
        [TestCase(AsoK.L_WAIT_SLOT, 110.0, 130.0)]
        public void I20_SeesALocalStateThatNeverLeaves(int local, double fine, double tooLong)
        {
            Probes.SetI(b, AsoK.I_LOCAL, local);
            b.User(1);
            world.Run(fine);
            Assert.IsNull(After(20));
            world.Run(tooLong - fine);
            StringAssert.Contains("client 2", After(20));
        }

        [TestCase(2, 0, false)]
        [TestCase(6, 0, true)]
        [TestCase(6, 3, false)]
        public void I20_ALocalStateMayLastOneTickLongerForEveryTickThatWasLost(double over, int lost, bool violated)
        {
            Probes.SetI(b, AsoK.I_LOCAL, AsoK.L_LOADING);
            b.User(1);
            b.Trace.DroppedTicks += lost;
            world.Run(AsoK.DEF_LOAD_TIMEOUT + AsoK.DEF_TIMER_LATE + 2.0 * AsoK.DEF_TICK_IDLE + over);
            Assert.AreEqual(violated, After(20) != null);
        }

        [TestCase(3, 130.0, true)]
        [TestCase(4, 130.0, false)]
        [TestCase(4, 160.0, true)]
        public void I20_AWaitForASlotMayLastOnePeriodLongerForEveryGrantLostBeyondThree(int lost, double waited, bool violated)
        {
            Probes.SetI(b, AsoK.I_LOCAL, AsoK.L_WAIT_SLOT);
            b.User(1);
            b.Trace.DroppedGrants += lost;
            world.Run(waited);
            Assert.AreEqual(violated, After(20) != null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void I20_CountsOnlyTheTimeAClientWasAwake(bool freeze)
        {
            Probes.SetI(b, AsoK.I_LOCAL, AsoK.L_LOADING);
            b.User(1);
            world.Run(0.3);
            if (freeze) world.Freeze(b, 110.0);
            else world.Suspend(b);
            world.Run(111.0);
            world.Wake(b);
            b.User(1);
            Assert.IsNull(After(20), "it could not leave L_LOADING while it did not run");
            world.Run(40.0);
            StringAssert.Contains("L_LOADING", After(20));
        }

        [Test]
        public void I21_SeesAFailureReportFromAPrivatePause()
        {
            Probes.SetI(b, AsoK.I_REPORT_STATE, AsoK.REP_FAILED);
            Probes.SetI(b, AsoK.I_LOCAL_PAUSED, 1);
            Probes.SetI(b, AsoK.I_FOLLOW_SHARED, 1);
            Probes.Do(b, k => k.Emit(AsoK.CMD_SEND_REPORT));
            Assert.IsNull(After(21));
            Probes.SetI(b, AsoK.I_FOLLOW_SHARED, 0);
            Probes.Do(b, k => k.Emit(AsoK.CMD_SEND_REPORT));
            Assert.IsNotNull(After(21));
        }

        [TestCase(AsoK.REP_ENDED, false, false, Description = "cleared before a new start while the client slept, and nothing plays")]
        [TestCase(AsoK.REP_FAILED, false, false)]
        [TestCase(AsoK.REP_ENDED, true, true, Description = "the report came after the clearing")]
        [TestCase(AsoK.REP_READY, false, true, Description = "a ready client answers the discontinuity of the new start")]
        public void I24_ATallyTheAuthorityClearedItselfIsOwedAgainLikeALostReport(int state, bool arrivedAfter, bool violated)
        {
            Authority(a);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 7);
            Probes.SetI(a, AsoK.I_AUTH_SEQ, 9);
            Probes.SetI(a, AsoK.I_PHASE, AsoK.PHASE_ENDED);
            Roster(a, 0, a.Id, 0, AsoK.REP_NONE);
            Roster(a, 1, b.Id, 0, state);
            Tally(1, state, 5);
            Probes.SetI(b, AsoK.I_REPORT_MEDIA_ID, 7);
            Probes.SetI(b, AsoK.I_REPORT_STATE, state);
            Probes.SetI(b, AsoK.I_REPORT_VALUE, 5);
            Probes.SetI(b, AsoK.I_KNOWN_AUTH_SEQ, 9);
            SimReport report = new SimReport { At = world.Now, MediaId = 7, AppliedMediaId = 7, State = state, Value = 5, AuthSeq = 9 };
            report.ArrivedAt = a.Id;
            report.ArrivedSeq = 9;
            report.ArrivedTime = world.Now;
            b.Trace.Reports.Add(report);
            a.User(1);
            b.User(1);
            Assert.IsNull(After(24, true));
            world.Run(1.0);
            Tally(1, AsoK.REP_NONE, 0);
            a.User(1);
            if (arrivedAfter) report.ArrivedTime = world.Now + 0.1;
            Assert.AreEqual(violated, After(24, true) != null);
        }

        [Test]
        public void I23_SeesAnAuthorityThatIsNotTheOwner()
        {
            Authority(a);
            a.User(1);
            Assert.IsNull(After(23));
            Probes.SetI(b, AsoK.I_ROLE, AsoK.R_AUTHORITY);
            b.User(1);
            StringAssert.Contains("owner is 1", After(23));
        }

        [TestCase(false, true)]
        [TestCase(true, false)]
        public void I25_SeesAnUnconfirmedAuthorityChangeWhatPlays(bool confirmed, bool violated)
        {
            Authority(a, confirmed);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 5);
            a.User(1);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 6);
            a.User(1);
            Probes.SetD(a, AsoK.D_DURATION, 50.0);
            a.User(1);
            checker.Finish(false);
            Assert.AreEqual(violated ? 2 : 0, checker.Violations.FindAll(v => v.Invariant == 25).Count);
        }

        [Test]
        public void I25_SeesAnUnconfirmedAuthorityExtendTheStart()
        {
            Authority(a, false);
            Probes.SetI(a, AsoK.I_FLAGS, AsoK.F_START_PENDING);
            Probes.SetD(a, AsoK.D_START_DELAY, 2.0);
            a.User(1);
            Probes.SetD(a, AsoK.D_START_DELAY, 10.0);
            Probes.SetD(a, AsoK.D_ANCHOR_SERVER, 55.0);
            a.User(1);
            StringAssert.Contains("extended the start", After(25));
        }

        private void Advance(int flags, double abEnd, double becameAgo)
        {
            Authority(a);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 5);
            Probes.SetI(a, AsoK.I_PHASE, AsoK.PHASE_PLAYING);
            Probes.SetI(a, AsoK.I_FLAGS, flags);
            Probes.SetD(a, AsoK.D_AB_END, abEnd);
            Probes.SetD(a, AsoK.D_ANCHOR_MEDIA, 1.0);
            Probes.SetD(a, AsoK.D_BECAME_AT, a.NowLocal - becameAgo);
            a.User(1);
        }

        [TestCase(AsoK.F_PAUSED, 0.0, 100.0, "paused")]
        [TestCase(AsoK.REPEAT_ONE << AsoK.F_REPEAT_SHIFT, 0.0, 100.0, "looping")]
        [TestCase(0, 30.0, 100.0, "looping")]
        [TestCase(AsoK.F_LIVE_HINT, 0.0, 100.0, "live hint")]
        [TestCase(0, 0.0, 1.0, "TALLY_REBUILD")]
        public void I08_SeesAnAdvanceThatARuleForbids(int flags, double abEnd, double becameAgo, string reason)
        {
            Advance(flags, abEnd, becameAgo);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 6);
            a.User(1);
            StringAssert.Contains(reason, After(8));
        }

        [TestCase(AsoK.REPEAT_ONE << AsoK.F_REPEAT_SHIFT, 0.0)]
        [TestCase(0, 30.0)]
        [TestCase(AsoK.F_LIVE_HINT, 0.0)]
        public void I08_AllowsAFailureSkipWhileLoopingOrLive(int flags, double abEnd)
        {
            Advance(flags, abEnd, 100.0);
            Probes.SetI(a, AsoK.I_FAIL_STREAK, 1);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 6);
            a.User(1);
            Assert.IsNull(After(8), "FailSkip runs before the loop and live returns");
            Assert.IsNull(After(17));
        }

        [Test]
        public void I08_AllowsLiveMediaToFailWithNothingNext()
        {
            Advance(AsoK.F_LIVE_HINT, 0.0, 100.0);
            Probes.SetI(a, AsoK.I_FAIL_STREAK, 1);
            Probes.SetI(a, AsoK.I_PHASE, AsoK.PHASE_FAILED);
            a.User(1);
            Assert.IsNull(After(0));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void I08_SeesAFailureSkipWhilePaused(bool next)
        {
            Advance(AsoK.F_PAUSED, 0.0, 100.0);
            Probes.SetI(a, AsoK.I_FAIL_STREAK, 1);
            if (next) Probes.SetI(a, AsoK.I_MEDIA_ID, 6);
            else Probes.SetI(a, AsoK.I_PHASE, AsoK.PHASE_FAILED);
            a.User(1);
            StringAssert.Contains("paused", After(8));
        }

        [Test]
        public void I08_SeesAFailureSkipInsideTheRebuild()
        {
            Advance(0, 0.0, 1.0);
            Probes.SetI(a, AsoK.I_FAIL_STREAK, 1);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 6);
            a.User(1);
            StringAssert.Contains("TALLY_REBUILD", After(8));
        }

        private void FailureSkip(int stateOfB, double emptySince, int reporter = 0, int flagsOfBAfter = 0)
        {
            Roster(a, 0, a.Id, 0, AsoK.REP_FAILED);
            Roster(a, 1, b.Id, 0, stateOfB);
            Roster(a, 2, c.Id, 0, AsoK.REP_FAILED);
            Probes.SetD(a, AsoK.D_EMPTY_SINCE, emptySince);
            Advance(0, 0.0, 100.0);
            a.Probe.React = (k, e) =>
            {
                Probes.SetI(a, AsoK.I_FAIL_STREAK, 1);
                Probes.SetI(a, AsoK.I_MEDIA_ID, 6);
                Roster(a, 1, b.Id, flagsOfBAfter, 0);
            };
            if (reporter != 0) a.Net(AsoK.EV_NET_REPORT, reporter, 5, 0, AsoK.REP_FAILED, 0);
            else a.User(1);
        }

        [Test]
        public void I08_SeesAFailureSkipWhileAnActiveClientIsReady()
        {
            FailureSkip(AsoK.REP_READY, AsoK.NO_TIME);
            StringAssert.Contains("client 2 is ready", After(8));
        }

        [Test]
        public void I08_AllowsAFailureSkipInTheStepThatTookTheLastReadyClientAway()
        {
            FailureSkip(AsoK.REP_READY, AsoK.NO_TIME, b.Id);
            Assert.IsNull(After(8), "its own failure report is the cause");
            SetUp();
            FailureSkip(AsoK.REP_READY, AsoK.NO_TIME, 0, AsoK.RF_SUSPENDED);
            Assert.IsNull(After(8), "it was suspended in this step");
        }

        [Test]
        public void I08_SeesAFailureSkipWhileAClientIsStillTryingBeforeTheCap()
        {
            FailureSkip(AsoK.REP_TRYING, AsoK.NO_TIME);
            StringAssert.Contains("still trying", After(8));
            SetUp();
            FailureSkip(AsoK.REP_TRYING, a.NowLocal - AsoGate.SkipCap(a.Bag) + 10.0);
            StringAssert.Contains("still trying", After(8));
            SetUp();
            FailureSkip(AsoK.REP_TRYING, a.NowLocal - AsoGate.SkipCap(a.Bag) - 1.0);
            Assert.IsNull(After(8), "the period without a ready client is longer than SkipCap");
        }

        [Test]
        public void I08_SeesAnEndThatARuleForbids()
        {
            Advance(AsoK.F_PAUSED, 0.0, 100.0);
            Probes.SetI(a, AsoK.I_PHASE, AsoK.PHASE_ENDED);
            a.User(1);
            StringAssert.Contains("paused", After(8));
        }

        [Test]
        public void I08_AllowsAnAdvanceByARequest()
        {
            Advance(AsoK.F_PAUSED, 0.0, 100.0);
            a.Probe.React = (k, e) => { if (e.Ev == AsoK.EV_LOCAL_REQUEST) Probes.SetI(a, AsoK.I_MEDIA_ID, 7); };
            a.Advance(1);
            Assert.IsNull(After(8));
        }

        [Test]
        public void I08_AllowsAnOrdinaryAdvance()
        {
            Advance(0, 0.0, 100.0);
            Probes.SetI(a, AsoK.I_MEDIA_ID, 8);
            a.User(1);
            Assert.IsNull(After(8));
        }

        [Test]
        public void I07_SeesABackendAtAnotherSpeed()
        {
            b.Backend.Load(new VRCUrl(SimScript.FILE_A), 1);
            world.Run(1.1);
            b.Backend.Play();
            Probes.SetI(b, AsoK.I_LOCAL, AsoK.L_PLAYING);
            Probes.SetI(b, AsoK.I_FOLLOW_SHARED, 1);
            Probes.SetI(b, AsoK.I_PHASE, AsoK.PHASE_PLAYING);
            Probes.SetD(b, AsoK.D_SPEED, 1.5);
            StringAssert.Contains("shared speed", After(7, true));
            Probes.SetI(b, AsoK.I_FOLLOW_SHARED, 0);
            Assert.IsNull(After(7, true), "a private viewer is not held to the shared position");
        }

        [TestCase(100.0, true)]
        [TestCase(0.3, false)]
        public void I07_AFileThatEndsBetweenTwoTicksHasNoPosition(double left, bool violated)
        {
            Playing(b);
            world.Run(6.0);
            Anchor(b);
            Probes.SetD(b, AsoK.D_LOCAL_DURATION, b.Backend.Time() + left + 0.25);
            b.Backend.Pause();
            world.Run(0.9);
            Assert.AreEqual(violated, After(7, true) != null);
        }

        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, true)]
        public void I07_ADecoderThatStandsAtTheEndOfARepeatedFileIsStartedAgainWithinTwoTicks(int ticks, bool violated)
        {
            Playing(b);
            world.Run(6.0);
            Anchor(b);
            Probes.SetI(b, AsoK.I_FLAGS, AsoK.REPEAT_ONE << AsoK.F_REPEAT_SHIFT);
            b.Backend.SetLoop(true);
            // Its end event was lost: the decoder stands at the end, and the shared position is a second into the next pass.
            double end = b.Backend.Time() + 0.1;
            Probes.SetD(b, AsoK.D_DURATION, end);
            Probes.SetD(b, AsoK.D_LOCAL_DURATION, end);
            b.Backend.Pause();
            world.Run(1.0);
            Probes.SetD(b, AsoK.D_NOW_LOCAL, b.NowLocal);
            Probes.SetD(b, AsoK.D_NOW_SERVER, b.NowServer());
            for (int i = 0; i < ticks; i++) b.Local(AsoK.EV_TIMER, AsoK.T_TICK);
            Assert.AreEqual(violated, After(7, true) != null);
        }

        [Test]
        public void I07_ComparesTheRateTheBackendPlaysAt()
        {
            b.Backend.Select(AsoK.BACKEND_AVPRO);
            Playing(b);
            b.Backend.SetSpeed(1.5f);
            Probes.SetD(b, AsoK.D_SPEED, 1.5);
            Assert.AreEqual(1.5, b.Backend.SetRate);
            StringAssert.Contains("plays at 1", After(7, true), "a fixed-rate backend that was not reloaded still plays at the old speed");
        }

        [Test]
        public void I07_ComparesTheSpeedAsTheFloatTheBackendWasGiven()
        {
            Playing(b);
            b.Backend.SetSpeed(AsoNum.ToFloatSat(1.1));
            Probes.SetD(b, AsoK.D_SPEED, 1.1);
            Assert.IsNull(After(7, true));
            world.Media[SimScript.FILE_A].HonoursSpeed = false;
            Probes.SetD(b, AsoK.D_SPEED, 1.5);
            Assert.IsNull(After(7, true), "a backend that ignores the speed is the business of I16, which lets sync give up");
        }
    }
}
