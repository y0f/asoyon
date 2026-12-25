using System;
using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests.Sim
{
    public class SimBugScenarios : SimScenario
    {
        [Test]
        public void ReadyReportsSentToADepartingOwnerAreSentAgain()
        {
            Start(3);
            SimClient old = Auth;
            old.PlayUrl(A);
            Run(1.2);
            double left = W.Now;
            W.Leave(old);
            Until(() => W.Authority() != null && Auth.Phase == AsoK.PHASE_PLAYING && !Flag(Auth, AsoK.F_START_PENDING), 12.0, "the new authority pulls the start in");
            // The new authority's own report pulls the start in; the other client reports again within REPORT_JITTER of the new epoch.
            Until(() => Tallies()[1] >= 2, AsoK.DEF_REPORT_JITTER + 1.0, "both remaining clients are tallied as ready");
            Until(() => AllOn(A), 6.0, "everyone plays");
            Assert.Less(W.Now - left, AsoK.DEF_START_MAX_WAIT + 6.0);
        }

        [Test]
        public void NewOwnerWithOlderStateStillConverges()
        {
            Start(3);
            PlayAll(A);
            SimClient behind = Viewer;
            behind.StateFault = snap => -1.0;
            behind.EventFault = name => name == "NetBeat" ? -1.0 : 0.0;
            Auth.PlayUrl(B);
            Run(0.6);
            behind.StateFault = null;
            behind.EventFault = null;
            W.Net.ForcedNextOwner = behind.Id;
            W.Leave(Auth);
            Quiet(1, 4, 14);
            Assert.IsTrue(AllOn(Auth.UrlText(AsoK.U_MAIN)));
        }

        // The woken client sees itself as owner for two more seconds, long enough for a step and a tick.
        // After a hang only the clocks show that it was away.
        [TestCase(false)]
        [TestCase(true)]
        public void WokenExOwnerDoesNotActOnWhatItHeld(bool hung)
        {
            SimProfile profile = SimProfile.WakeLate();
            profile.HungTake = SimProfile.HUNG_SUCCEEDS;
            Start(3, profile);
            PlayAll(LONG);
            SimClient old = Auth;
            int serials = Serials(old), beats = old.Trace.FullBeats;
            if (hung) W.Freeze(old, 60.0);
            else W.Suspend(old);
            Until(() => W.ActingAuthorities().Exists(c => c != old), 40.0, "another client takes over");
            SimClient next = W.ActingAuthorities().Find(c => c != old);
            Ok(next, next.PlayUrl(A));
            Run(10.0);
            if (hung) Until(() => !old.Frozen, 60.0, "the old owner runs again");
            else W.Wake(old);
            old.OwnerView = old.Id;
            Run(2.0);
            old.OwnerView = next.Id;
            Run(AsoK.DEF_WAKE_HOLD + 4.0);
            Assert.AreEqual(serials, Serials(old), "no serialisation from the woken client");
            Assert.AreEqual(beats, old.Trace.FullBeats, "no heartbeat of the epoch it slept through");
            Assert.AreSame(next, Auth);
            Until(() => AllOn(A), 30.0, "the woken client follows the new media");
        }

        [Test]
        public void EnqueueWithLostAcksIsAddedOnce()
        {
            Start(3);
            PlayAll(A);
            SimClient viewer = Viewer;
            viewer.EventFault = Faults("NetAck", 2, -1.0);
            int entry = Enqueue(viewer, B);
            Run(15.0);
            Assert.AreEqual(1, Array.FindAll(Auth.QueueIds(), id => id == entry).Length);
            // The synced queue confirms the entry before ACK_TIMEOUT, so the lost acknowledgements cause no resend.
            Assert.AreEqual(1, viewer.Trace.RequestsSent);
        }

        [TestCase(AsoK.ACT_SEEK, false, AsoK.RES_PERMISSION)]
        [TestCase(AsoK.ACT_SEEK, true, AsoK.RES_LOCKED)]
        public void RefusalIsAnExplicitResult(int action, bool locked, int expected)
        {
            Start(3);
            foreach (SimClient c in W.Clients) ((int[])c.Bag[AsoK.BAG_CFG_TIERS])[locked ? AsoK.ACT_COUNT + action : action] = AsoK.TIER_INSTANCE_OWNER;
            PlayAll(A);
            if (locked) Ok(Auth, Auth.SetLocked(true));
            SimClient viewer = Viewers.Find(c => c != W.Master());
            double asked = W.Now;
            int reqId = viewer.Seek(30.0);
            if (reqId < 0)
            {
                Assert.AreEqual(expected, viewer.I(AsoK.I_LAST_REFUSAL));
                return;
            }
            Result(viewer, reqId, expected, 3.0);
            Assert.Less(W.Now - asked, AsoK.DEF_ACK_TIMEOUT, "answered, not timed out");
        }

        [Test]
        public void TwoPressesOfSkipAdvanceOnce()
        {
            Start(3);
            PlayAll(A);
            int first = Enqueue(Viewer, B), second = Enqueue(Viewer, SHORT);
            SimClient x = Viewers[0], y = Viewers[1];
            int rx = x.Advance(1), ry = y.Advance(1);
            Until(() => x.Trace.ResultOf(rx) >= 0 && y.Trace.ResultOf(ry) >= 0, 10.0, "both skips are answered");
            int accepted = (x.Trace.ResultOf(rx) == AsoK.RES_OK ? 1 : 0) + (y.Trace.ResultOf(ry) == AsoK.RES_OK ? 1 : 0);
            Assert.AreEqual(1, accepted);
            Assert.IsTrue(x.Trace.ResultOf(rx) == AsoK.RES_STALE || y.Trace.ResultOf(ry) == AsoK.RES_STALE);
            Assert.AreEqual(first, Auth.I(AsoK.I_ENTRY_ID));
            Assert.Contains(second, Auth.QueueIds());
            Holds(3);
        }

        [Test]
        public void SecondUrlRightAfterTheFirstCostsOneLoad()
        {
            Start(3);
            double from = W.Now;
            Auth.PlayUrl(A);
            Run(0.1);
            Auth.PlayUrl(B);
            Until(() => AllOn(B), 5.0, "everyone plays the second URL without waiting for a second slot");
            foreach (SimClient c in W.Clients)
            {
                Assert.AreEqual(1, c.Backend.LoadsSince(from), "loads of client " + c.Id);
                Assert.AreEqual(B, c.Backend.Loads[c.Backend.Loads.Count - 1].Url);
            }
        }

        [Test]
        public void SlowLoadDoesNotBlockTheNextMedia()
        {
            Start(3);
            W.Media[A].LoadDelay = 40.0;
            Auth.PlayUrl(A);
            Run(6.0);
            double asked = W.Now;
            Auth.PlayUrl(B);
            Until(() => AllOn(B), 4.0, "the newer media loads at once");
            foreach (SimClient c in W.Clients) Assert.Less(c.Backend.Loads[c.Backend.Loads.Count - 1].At - asked, 1.5);
            Run(40.0);
            Assert.IsTrue(AllOn(B), "the old load's callbacks change nothing");
        }

        [Test]
        public void RateLimitedRephasesWithoutWideningThePeriod()
        {
            Start(1);
            W.Media[A].Outcomes = new[] { SimMedia.ERR_RATE_LIMITED, SimMedia.ERR_RATE_LIMITED, SimMedia.ERR_RATE_LIMITED, SimMedia.READY };
            Auth.PlayUrl(A);
            Until(() => AllOn(A), 60.0, "the load succeeds after the refusals");
            var loads = P[0].Backend.Loads;
            Assert.AreEqual(4, loads.Count);
            for (int i = 1; i < loads.Count; i++) Assert.That(loads[i].At - loads[i - 1].At, Is.InRange(5.0, 12.0), "gap " + i);
            Assert.That(loads[3].At - loads[2].At, Is.LessThanOrEqualTo(loads[1].At - loads[0].At + 6.0), "the period does not grow");
        }

        [Test]
        public void BlockedStreamStopsReconnecting()
        {
            Start(2);
            W.Media[LIVE] = SimMedia.Dead(SimMedia.ERR_ACCESS_DENIED);
            Auth.PlayUrl(LIVE, "", AsoK.EF_LIVE);
            Run(900.0);
            foreach (SimClient c in W.Clients)
            {
                Assert.AreEqual(AsoK.L_STOPPED, c.LocalState);
                Assert.AreEqual(AsoK.FAIL_BLOCKED, c.I(AsoK.I_LOCAL_FAIL_CLASS));
                Assert.AreEqual(1, c.Backend.Loads.Count);
            }
            Assert.AreEqual(AsoK.PHASE_FAILED, Auth.Phase);
        }

        [Test]
        public void DeadStreamThatReturnsPlaysWithoutAPress()
        {
            Start(2);
            W.Media[LIVE] = SimMedia.Dead(SimMedia.ERR_PLAYER);
            Auth.PlayUrl(LIVE, "", AsoK.EF_LIVE);
            Run(1500.0);
            foreach (SimClient c in W.Clients)
            {
                Assert.AreEqual(AsoK.FAIL_STREAM_OFFLINE, c.I(AsoK.I_LOCAL_FAIL_CLASS));
                Assert.Less(c.Backend.LoadsSince(W.Now - 600.0), 11, "about one load per minute");
            }
            Assert.IsTrue(Wanted(Auth.Phase), "nothing else waits, so the stream stays");
            W.Media[LIVE] = SimMedia.Live();
            Until(() => AllOn(LIVE), 90.0, "the stream plays");
        }

        [Test]
        public void StallsNeverEndTheAttemptsOfASlowConnection()
        {
            Start(1);
            int media = PlayAll(LONG);
            for (int stall = 0; stall < 5; stall++)
            {
                Auth.Backend.Freeze();
                Until(() => Auth.LocalState != AsoK.L_PLAYING, 40.0, "the stall is seen");
                Until(() => Auth.LocalState == AsoK.L_PLAYING, 90.0, "it plays again after stall " + stall);
            }
            Assert.AreEqual(media, Auth.MediaId);
        }

        [Test]
        public void ARestartAfterAFailureForEveryonePlays()
        {
            Start(1);
            W.Media[A] = SimMedia.Dead(SimMedia.ERR_ACCESS_DENIED);
            Auth.PlayUrl(A);
            Until(() => Auth.Phase == AsoK.PHASE_FAILED, 30.0, "the media fails");
            W.Media[A] = SimMedia.File(120.0);
            Ok(Auth, Auth.ReloadAll());
            Until(() => AllOn(A), 30.0, "it plays");
        }

        [Test]
        public void ALinkThatFailedPlaysWhenSomeonePicksItAgain()
        {
            Start(3);
            W.Media[A] = SimMedia.Dead(SimMedia.ERR_INVALID_URL);
            Auth.PlayUrl(A);
            Until(() => Auth.Phase == AsoK.PHASE_FAILED, 60.0, "the media fails for everyone");
            W.Media[A] = SimMedia.File(120.0);
            Auth.PlayUrl(A);
            Until(() => AllOn(A), 30.0, "nobody still holds the link for dead");
        }

        [Test]
        public void AReloadForEveryoneLoadsAgainForEveryone()
        {
            Start(3);
            int media = PlayAll(LONG);
            Run(20.0);
            double from = W.Now;
            Ok(Auth, Auth.ReloadAll());
            Until(() => W.Clients.TrueForAll(c => c.Backend.LoadsSince(from) == 1) && AllOn(LONG), 30.0, "every client loads once");
            Assert.AreEqual(media, Auth.MediaId);
            Run(10.0);
            Assert.AreEqual(3, Loads(from));
        }

        [Test]
        public void ReconnectingClientIsTalliedOnce()
        {
            Start(3);
            PlayAll(A);
            Run(10.0);
            Assert.AreEqual(3, Tallies()[1]);
            Viewer.User(AsoK.USER_RELOAD);
            Until(() => AllOn(A), 20.0, "the viewer plays again");
            Run(3.0);
            int[] tally = Tallies();
            Assert.AreEqual(3, tally[0]);
            Assert.AreEqual(3, tally[1]);
            Assert.AreEqual(0, tally[2] + tally[3] + tally[4]);
        }

        [Test]
        public void FlaggedStreamWithAFiniteDurationNeverEndsByClock()
        {
            Start(3);
            int media = PlayAll(DVR, AsoK.EF_LIVE);
            Assert.IsTrue(Flag(Auth, AsoK.F_LIVE_HINT));
            Run(600.0);
            Assert.AreEqual(media, Auth.MediaId);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Auth.Phase);
            Assert.AreEqual(-1.0, Auth.D(AsoK.D_DURATION));
            Assert.AreEqual(0, Seeks(0.0));
        }

        [Test]
        public void RequestTimeoutsNeverCauseATakeover()
        {
            Start(3);
            PlayAll(A);
            SimClient viewer = Viewer, auth = Auth;
            viewer.EventFault = name => name == "NetAck" ? -1.0 : 0.0;
            int[] ids = { viewer.SetSpeed(1.25), viewer.SetLocked(true), viewer.SetRepeat(AsoK.REPEAT_ALL) };
            Run(AsoK.DEF_REQ_EXPIRY + 5.0);
            foreach (int id in ids) Assert.AreEqual(1, viewer.Trace.ResultsOf(id).Count);
            Assert.AreEqual(0, viewer.Trace.Count(AsoK.CMD_TAKE_OWNERSHIP));
            Assert.AreSame(auth, Auth);
            Assert.AreEqual(1.25, Auth.D(AsoK.D_SPEED), 1e-6, "each request was applied once all the same");
        }

        [Test]
        public void SuspendedSuccessorDoesNotDeadlockTheElection()
        {
            Start(4);
            PlayAll(A);
            SimClient asleep = Viewer;
            W.Suspend(asleep);
            Run(1.0);
            W.Net.ForcedNextOwner = asleep.Id;
            W.Leave(Auth);
            Until(() => W.Authority() != null, 30.0, "an awake client takes over");
            Assert.AreNotSame(asleep, Auth);
            Assert.AreEqual(1, W.ActingAuthorities().Count);
        }

        [Test]
        public void RequestLostWithTheOldOwnerIsSentToTheNewOne()
        {
            Start(3);
            PlayAll(LONG);
            SimClient viewer = Viewers[1];
            W.Net.ForcedNextOwner = Viewers[0].Id;
            int disc = viewer.I(AsoK.I_DISC_SEQ);
            int reqId = viewer.Seek(200.0);
            W.Leave(Auth);
            Result(viewer, reqId, AsoK.RES_OK, AsoK.DEF_REQ_EXPIRY + 2.0);
            Run(5.0);
            Assert.AreNotEqual(disc, Auth.I(AsoK.I_DISC_SEQ));
            Assert.That(AsoSync.SharedTarget(Auth.Bag), Is.InRange(200.0, 240.0), "applied once, not twice and not at all");
        }

        [Test]
        public void TwoPlayersStartOnTheFirstReadyClient()
        {
            Start(2);
            double asked = W.Now;
            Auth.PlayUrl(A);
            Until(() => AllOn(A), 6.0, "playback starts on evidence, not at the deadline");
            Assert.Less(W.Now - asked, AsoK.DEF_START_MAX_WAIT - 3.0);
        }

        [Test]
        public void TrackDoesNotEndWhilePaused()
        {
            Start(3);
            int media = PlayAll(SHORT);
            Enqueue(Viewer, B);
            Run(5.0);
            Ok(Auth, Auth.SetPaused(true));
            Run(90.0);
            Assert.AreEqual(media, Auth.MediaId);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Auth.Phase);
            Assert.IsTrue(All(AsoK.L_HOLD));
            Holds(8);
        }

        [Test]
        public void EndEventsWhilePausedEndNothing()
        {
            Start(3);
            int media = PlayAll(SHORT), next = Queued(B);
            Ok(Auth, Auth.SetPaused(true));
            Run(2.0);
            // A decoder may still raise its end while paused: the votes are there, and only the pause keeps the media.
            foreach (SimClient c in W.Clients) c.Local(AsoK.EV_BACKEND_END, c.I(AsoK.I_LOAD_SERIAL));
            Run(5.0);
            NoAdvance(media, next);
            Assert.AreEqual(3, Tallies()[4], "every client voted");
            Holds(8);
        }

        [Test]
        public void UnknownDurationNeitherEndsNorClampsToZero()
        {
            Start(3);
            W.Media[A].DurationDelay = 20.0;
            int media = PlayAll(A);
            Run(10.0);
            Assert.AreEqual(media, Auth.MediaId);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Auth.Phase);
            foreach (SimClient c in W.Clients) Assert.Greater(c.Backend.Time(), 8.0);
            Assert.Greater(AsoSync.SharedTarget(Auth.Bag), 8.0);
        }

        [Test]
        public void OneViewerWithATinyDurationSkipsNothing()
        {
            Start(3);
            Viewer.Backend.Overrides[A] = SimMedia.File(1.0);
            Auth.PlayUrl(A);
            int media = Auth.MediaId, next = Queued(B);
            Run(60.0);
            Assert.AreEqual(A, Auth.UrlText(AsoK.U_MAIN));
            NoAdvance(media, next);
            Assert.AreEqual(120.0, Auth.D(AsoK.D_DURATION), 0.01);
            Holds(8, 19);
        }

        [Test]
        public void OneSeekRequestCostsOneSeekPerClient()
        {
            Start(3);
            PlayAll(LONG);
            Run(10.0);
            double from = W.Now;
            Ok(Viewer, Viewer.Seek(300.0));
            Run(30.0);
            foreach (SimClient c in W.Clients) Assert.AreEqual(1, c.Backend.SeeksSince(from), "seeks of client " + c.Id);
            Assert.AreEqual(1, P[0].Trace.Raises.FindAll(r => r.Kind == AsoK.RAISE_SEEK && r.At >= from).Count);
        }

        [Test]
        public void SeekAndResumeAreFutureDatedAndClientsHold()
        {
            Start(3);
            PlayAll(LONG);
            Ok(Viewer, Viewer.Seek(100.0));
            Assert.AreEqual(AsoK.DEF_DISC_LEAD, Auth.D(AsoK.D_START_DELAY), 1e-6);
            Run(5.0);
            Ok(Viewer, Viewer.SetPaused(true));
            Run(5.0);
            Ok(Viewer, Viewer.SetPaused(false));
            Assert.AreEqual(AsoK.DEF_DISC_LEAD, Auth.D(AsoK.D_START_DELAY), 1e-6);
            Run(5.0);
            Assert.IsTrue(AllOn(LONG));
            Holds(7);
        }

        [Test]
        public void EndedMediaWithNothingQueuedIsLeftAlone()
        {
            Start(3);
            PlayAll(SHORT);
            Until(() => Auth.Phase == AsoK.PHASE_ENDED, 40.0, "the media ends");
            Run(3.0);
            double ended = W.Now;
            Run(120.0);
            Assert.AreEqual(0, Seeks(ended));
            Assert.AreEqual(0, Loads(ended));
            Assert.IsTrue(All(AsoK.L_ENDED));
        }

        [Test]
        public void ServerClockWrapsDuringPlayback()
        {
            Start(3, SimProfile.Wrap());
            int media = PlayAll(LONG);
            Run(5.0);
            double from = W.Now;
            Assert.Greater(P[0].NowServer(), 0.0);
            Run(120.0);
            Assert.Less(P[0].NowServer(), 0.0, "the clock wrapped");
            Assert.AreEqual(media, Auth.MediaId);
            Assert.AreEqual(0, Seeks(from));
            Ok(Viewer, Viewer.Seek(300.0));
            Run(10.0);
            Quiet(1, 7, 8, 14);
        }

        [Test]
        public void NoRateNudge()
        {
            Start(3);
            PlayAll(LONG);
            Run(300.0);
            foreach (SimClient c in W.Clients) Assert.AreEqual(1.0, c.Backend.Rate);
            Assert.AreEqual(0, Seeks(20.0));
        }

        [TestCase(SimMedia.ERR_UNKNOWN)]
        [TestCase(SimMedia.ERR_INVALID_URL)]
        [TestCase(SimMedia.ERR_ACCESS_DENIED)]
        [TestCase(SimMedia.ERR_PLAYER)]
        [TestCase(SimMedia.ERR_RATE_LIMITED)]
        public void EveryVideoErrorEndsInANamedClass(int videoError)
        {
            Start(2);
            W.Media[A] = SimMedia.Dead(videoError);
            Auth.PlayUrl(A);
            Until(() => W.Clients.TrueForAll(c => c.I(AsoK.I_REPORT_STATE) == AsoK.REP_FAILED) || Auth.Phase == AsoK.PHASE_FAILED, 400.0, "the retry plan ends");
            foreach (SimClient c in W.Clients) Assert.AreNotEqual(AsoK.FAIL_NONE, c.I(AsoK.I_LOCAL_FAIL_CLASS));
            Holds(6, 20);
        }

        [Test]
        public void TheAuthoritysOwnRequestNeverTravelsAsAnEvent()
        {
            Start(3);
            PlayAll(LONG);
            SimClient auth = Auth;
            int sent = auth.Trace.RequestsSent, received = auth.Trace.RequestsReceived;
            Ok(auth, auth.Seek(100.0), 1.0);
            Ok(auth, auth.SetPaused(true), 1.0);
            Assert.AreEqual(sent, auth.Trace.RequestsSent);
            Assert.AreEqual(received, auth.Trace.RequestsReceived);
        }

        [TestCase(AsoK.SYNC_CORE)]
        [TestCase(AsoK.SYNC_QUEUE)]
        [TestCase(AsoK.SYNC_HISTORY)]
        [TestCase(AsoK.SYNC_CORE | AsoK.SYNC_QUEUE)]
        [TestCase(AsoK.SYNC_QUEUE | AsoK.SYNC_HISTORY)]
        public void AnySubsetAndOrderOfTheThreeObjectsConverges(int late)
        {
            Start(2);
            PlayAll(A);
            Enqueue(Viewer, B);
            SimClient joiner = JoinWithout(late);
            Run(3.0);
            Assert.IsFalse(joiner.HasState);
            Assert.AreEqual(0, Serials(joiner));
            joiner.StateFault = null;
            Quiet(1, 4, 14, 22);
            Assert.IsTrue(joiner.HasState, "the missing objects were requested and applied");
        }

        [Test]
        public void SuspendedOwnerIsReplacedAndStepsDownOnWake()
        {
            Start(3);
            PlayAll(LONG);
            SimClient old = Auth;
            W.Suspend(old);
            Until(() => W.Authority() != null && W.Authority() != old, 30.0, "a takeover while the owner sleeps");
            Run(20.0);
            W.Wake(old);
            Quiet(1, 10, 14);
            Assert.AreNotSame(old, Auth);
        }

        [Test]
        public void NewAuthorityReadsStartEvidenceAsALevel()
        {
            Start(3);
            Auth.PlayUrl(A);
            Until(() => Viewers.TrueForAll(c => c.I(AsoK.I_REPORT_STATE) == AsoK.REP_READY), 6.0, "the viewers are ready");
            double left = W.Now;
            W.Leave(Auth);
            Until(() => W.Authority() != null && AllOn(A), AsoK.DEF_START_MAX_WAIT, "the start is pulled in by the next authority");
            Assert.IsFalse(Flag(Auth, AsoK.F_START_PENDING));
            Assert.Less(W.Now - left, AsoK.DEF_START_MAX_WAIT);
        }

        [Test]
        public void StartIsNotGatedOnTheAuthoritysOwnLoad()
        {
            Start(3);
            Auth.Backend.Overrides[A] = new SimMedia { Outcomes = new[] { SimMedia.TIMEOUT } };
            double asked = W.Now;
            Auth.PlayUrl(A);
            Until(() => Viewers.TrueForAll(c => c.LocalState == AsoK.L_PLAYING), AsoK.DEF_START_MAX_WAIT, "the viewers start without the authority");
            Assert.Less(W.Now - asked, AsoK.DEF_START_MAX_WAIT);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Auth.Phase);
        }

        [Test]
        public void ReadyEventOfTheOldMediaDoesNotStartTheNewOne()
        {
            Start(3);
            foreach (SimClient c in W.Clients) c.Backend.LateCallbacks = true;
            // The late ready event of A must arrive while the slot for B is still seconds away: once B loads, both callbacks carry B's serial.
            W.Media[A].LoadDelay = 4.0;
            W.Media[B].LoadDelay = 3.0;
            Auth.PlayUrl(A);
            Run(3.0);
            Auth.PlayUrl(B);
            Run(1.9);
            foreach (SimClient c in W.Clients)
            {
                Assert.AreNotEqual(AsoK.L_PLAYING, c.LocalState, "client " + c.Id + " took the ready event of A for B");
                Assert.AreNotEqual(AsoK.REP_READY, c.I(AsoK.I_REPORT_STATE));
            }
            Until(() => AllOn(B), 10.0, "B becomes ready on its own load");
            Holds(15);
        }

        [Test]
        public void RequesterNeverAppliesItsOwnActionOrTakesOwnership()
        {
            Start(3);
            PlayAll(LONG);
            SimClient viewer = Viewer;
            W.Freeze(Auth, AsoK.DEF_OWNER_SILENT - 5.0);
            int disc = viewer.I(AsoK.I_DISC_SEQ), rev = viewer.I(AsoK.I_REV);
            viewer.Seek(400.0);
            Run(AsoK.DEF_ACK_TIMEOUT * 2.0 + 1.0);
            Assert.AreEqual(disc, viewer.I(AsoK.I_DISC_SEQ));
            Assert.AreEqual(rev, viewer.I(AsoK.I_REV));
            Assert.AreEqual(0, Serials(viewer));
            Assert.AreEqual(0, viewer.Trace.Count(AsoK.CMD_TAKE_OWNERSHIP));
        }

        [Test]
        public void SameMediaIdWithAnotherUrlReloads()
        {
            Start(3);
            PlayAll(A);
            SimClient viewer = Viewer;
            SimSnapshot real = W.Net.Latest[AsoK.SYNC_CORE];
            SimSnapshot forged = SimBag.Capture(Auth.Bag, AsoK.SYNC_CORE, real.Writer, real.Serial + 1000, W.Now);
            forged.Main = new VRC.SDKBase.VRCUrl(B);
            forged.I[AsoK.I_REV] = real.I[AsoK.I_REV] + 1;
            double from = W.Now;
            viewer.ReceiveState(forged);
            Assert.AreNotEqual(AsoK.L_PLAYING, viewer.LocalState, "the load of A was invalidated at once");
            Until(() => viewer.Backend.Loads.Exists(l => l.At >= from && l.Url == B), 12.0, "the other source is loaded although the mediaId is equal");
            Quiet(1, 4);
        }

        [Test]
        public void TwoPausesPauseOnce()
        {
            Start(3);
            PlayAll(LONG);
            Run(5.0);
            SimClient x = Viewers[0], y = Viewers[1];
            int core = Auth.Trace.SerialCount(AsoK.SYNC_CORE);
            int rx = x.SetPaused(true), ry = y.SetPaused(true);
            // Whichever arrives second is the first request this authority hears from its sender, and was issued against the discSeq
            // that the other pause replaced: RES_STALE.
            Until(() => x.Trace.ResultOf(rx) >= 0 && y.Trace.ResultOf(ry) >= 0, 10.0, "both pauses are answered");
            int[] results = { x.Trace.ResultOf(rx), y.Trace.ResultOf(ry) };
            Array.Sort(results);
            Assert.AreEqual(new[] { AsoK.RES_OK, AsoK.RES_STALE }, results);
            Run(3.0);
            Assert.IsTrue(Auth.Paused);
            Assert.AreEqual(core + 1, Auth.Trace.SerialCount(AsoK.SYNC_CORE), "the second pause is a no-op");
            int after = Auth.I(AsoK.I_DISC_SEQ);
            Ok(x, x.SetPaused(true));
            Assert.AreEqual(after, Auth.I(AsoK.I_DISC_SEQ));
        }

        [Test]
        public void EndDetectionIgnoresTheAuthoritysOffset()
        {
            Start(3);
            Auth.User(AsoK.USER_OFFSET, 0, 5.0);
            int media = PlayAll(SHORT);
            double started = W.Now;
            Run(15.0 - (W.Now - started) + 2.0);
            Assert.AreEqual(media, Auth.MediaId);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Auth.Phase, "the authority's own position is 5 s ahead and past its end");
            Until(() => Auth.Phase == AsoK.PHASE_ENDED, 12.0, "the media ends on the shared clock");
        }

        [Test]
        public void PauseDoesNotLeakTheAuthoritysOffsetIntoTheAnchor()
        {
            Start(3);
            Auth.User(AsoK.USER_OFFSET, 0, 3.0);
            PlayAll(LONG);
            Run(20.0);
            double viewerAt = Viewer.Backend.Time();
            Ok(Auth, Auth.SetPaused(true));
            Assert.AreEqual(viewerAt, Auth.D(AsoK.D_ANCHOR_MEDIA), 0.6);
            Run(3.0);
            Position(Viewer, Auth.D(AsoK.D_ANCHOR_MEDIA), 0.5);
            Position(Auth, Auth.D(AsoK.D_ANCHOR_MEDIA) + 3.0, 0.5);
        }

        [Test]
        public void OneClientWithAShortFileSkipsForNobody()
        {
            Start(3);
            Viewer.Backend.Overrides[A] = SimMedia.File(10.0);
            Auth.PlayUrl(A);
            int media = Auth.MediaId, next = Queued(B);
            Run(60.0);
            NoAdvance(media, next);
            Assert.AreEqual(1, Tallies()[4], "its end is one vote of three");
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, 80.0, "the playlist continues at the real end");
        }

        [Test]
        public void AuthorityThatCannotPlayStillAdvancesALockedInstance()
        {
            Start(3);
            Ok(Auth, Auth.SetLocked(true));
            Auth.Backend.Overrides[SHORT] = SimMedia.Dead(SimMedia.ERR_PLAYER);
            Auth.PlayUrl(SHORT);
            int next = Queued(B);
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, 20.0 + 60.0, "the next entry starts although the authority never played");
            Assert.AreEqual(20.0, P[1].Backend.Duration(), 0.01);
        }

        [Test]
        public void DeadUrlIsSkippedWhenEveryClientFailed()
        {
            Start(3);
            Auth.PlayUrl(DEAD);
            int next = Queued(A);
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, AsoK.DEF_FAIL_SKIP_CAP + 60.0, "the dead media is skipped");
            Until(() => AllOn(A), 30.0, "the next entry plays");
            Assert.AreEqual(1, Auth.I(AsoK.I_FAIL_STREAK));
        }

        [Test]
        public void RanksThatCannotActDoNotDoubleTheTakeover()
        {
            Start(6);
            PlayAll(SHORT);
            Enqueue(Viewer, A);
            Enqueue(Viewer, B);
            SimClient old = Auth;
            foreach (SimClient c in Viewers.GetRange(0, 3)) W.Freeze(c, 40.0);
            SimClient hung = W.Clients.Find(c => c.Frozen);
            W.Net.ForcedNextOwner = hung.Id;
            W.Leave(old);
            Until(() => W.Authority() != null, 45.0, "a lower rank takes over");
            Until(() => Auth.UrlText(AsoK.U_MAIN) == A, 60.0, "the playlist advances");
            Run(30.0);
            Assert.AreEqual(A, Auth.UrlText(AsoK.U_MAIN), "one advance, not one per rank");
            Assert.AreEqual(1, Auth.QueueIds().Length - (Auth.I(AsoK.I_QPLAYING_ID) != 0 ? 1 : 0));
            Holds(2, 3);
        }

        [Test]
        public void StalledAuthorityStillEndsTheMediaAndRecoversItsOwnPlayback()
        {
            Start(3);
            PlayAll(LONG);
            int next = Queued(B);
            Ok(Auth, Auth.Seek(560.0));
            Run(3.0);
            SimClient auth = Auth;
            double from = W.Now;
            auth.Backend.Freeze();
            Until(() => auth.Backend.LoadsSince(from) == 1, AsoK.DEF_STALL_RELOAD + 12.0, "the stall detector reloads");
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, 60.0, "the end duty did not wait for the decoder");
        }

        [Test]
        public void ToleranceWidensAndSyncGivesUpInsteadOfSeekingForEver()
        {
            Start(3);
            SimClient slow = Viewer;
            slow.Backend.Overrides[LONG] = new SimMedia { Duration = 600.0, HonoursSpeed = false };
            PlayAll(LONG);
            Ok(Auth, Auth.SetSpeed(1.5));
            double from = W.Now;
            Run(400.0);
            int bound = 2 * AsoK.DEF_DRIFT_SEEK_MAX * 6;
            Assert.LessOrEqual(slow.Backend.SeeksSince(from), bound);
            Assert.AreNotEqual(0, slow.I(AsoK.I_SYNC_GAVE_UP));
            double gaveUp = W.Now;
            Run(120.0);
            Assert.AreEqual(0, slow.Backend.SeeksSince(gaveUp));
            Holds(16);
        }

        [Test]
        public void ABRangeWrapsWithOneSeekPerPassAndNoOvershoot()
        {
            Start(3);
            PlayAll(LONG);
            Ok(Viewer, Viewer.SetAB(100.0, 110.0));
            Run(5.0);
            double from = W.Now;
            for (int i = 0; i < 100; i++)
            {
                Run(1.0);
                foreach (SimClient c in W.Clients) Assert.That(c.Backend.Time(), Is.InRange(99.5, 110.8), "client " + c.Id);
            }
            foreach (SimClient c in W.Clients) Assert.AreEqual(10, c.Backend.SeeksSince(from), "one seek per pass on client " + c.Id);
            Result(Viewer, Viewer.SetAB(100.0, 100.5), AsoK.RES_INVALID, 5.0);
            Holds(16, 18);
        }

        [Test]
        public void LiveIsNotDecidedFromTheAuthoritysDuration()
        {
            Start(3);
            Auth.Backend.Overrides[A] = SimMedia.Live();
            PlayAll(A);
            Run(AsoK.DEF_DURATION_OWNER_WAIT + 10.0);
            Assert.AreEqual(120.0, Auth.D(AsoK.D_DURATION), 0.01, "two of three clients see a file");
            Assert.AreEqual(0, Viewer.I(AsoK.I_LOCAL_LIVE));
        }

        [Test]
        public void BurstOfLargeEnqueuesIsConfirmedByState()
        {
            Start(3);
            PlayAll(LONG);
            SimClient viewer = Viewer;
            int[] reqs = new int[8];
            for (int i = 0; i < reqs.Length; i++)
            {
                reqs[i] = viewer.Enqueue("https://media.example/" + new string((char)('a' + i), 300) + ".mp4", "entry " + i);
                Run(0.6);
            }
            foreach (int reqId in reqs) Ok(viewer, reqId, 30.0);
            Run(10.0);
            Assert.AreEqual(8, Auth.QueueIds().Length);
            Assert.AreEqual(8, new System.Collections.Generic.HashSet<int>(Auth.QueueIds()).Count);
            Holds(2, 11, 13);
        }

        [Test]
        public void PausedLateJoinerLoadsSeeksAndHolds()
        {
            Start(2);
            PlayAll(LONG);
            Run(30.0);
            Ok(Auth, Auth.SetPaused(true));
            Run(2.0);
            SimClient joiner = W.Join();
            Until(() => joiner.LocalState == AsoK.L_HOLD && joiner.Backend.IsReady, 20.0, "the joiner holds the paused frame");
            Run(3.0);
            Assert.IsFalse(joiner.Backend.IsPlaying);
            Position(joiner, Auth.D(AsoK.D_ANCHOR_MEDIA), 0.3);
            Assert.AreEqual(1, joiner.Backend.Seeks.Count);
            Assert.AreEqual(1, joiner.Backend.Loads.Count);
        }

        [Test]
        public void EnqueueResentToANewAuthorityIsAddedOnce()
        {
            Start(4);
            PlayAll(LONG);
            SimClient asker = Viewers[0], next = Viewers[1];
            // Neither the acknowledgement nor the queue reaches the requester, so its request is still pending when the authority changes.
            asker.EventFault = name => name == "NetAck" ? -1.0 : 0.0;
            asker.StateFault = snap => snap.Which == AsoK.SYNC_QUEUE ? -1.0 : 0.0;
            int reqId = asker.Enqueue(B, B);
            int entry = asker.Trace.Requests[asker.Trace.Requests.Count - 1].Arg;
            Until(() => Array.IndexOf(next.QueueIds(), entry) >= 0, 5.0, "the next authority holds the entry");
            Takeover(next);
            asker.EventFault = null;
            // The queue that would confirm the request stays away a little longer, so the resend reaches the new authority first.
            Run(3.0);
            asker.StateFault = null;
            Ok(asker, reqId, 25.0);
            Run(5.0);
            Assert.AreEqual(1, Array.FindAll(Auth.QueueIds(), id => id == entry).Length, "the resend added no second copy");
        }

        [Test]
        public void FlaggedMediaWithAFixedDurationNeverEndsByClock()
        {
            Start(3);
            int media = PlayAll(SHORT, AsoK.EF_LIVE);
            Run(40.0);
            Assert.AreEqual(media, Auth.MediaId);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Auth.Phase);
            Assert.AreEqual(-1.0, Auth.D(AsoK.D_DURATION));
            Holds(8, 17);
        }

        [Test]
        public void EventsThatCarryTheSerialOfASupersededLoadHaveNoEffect()
        {
            Start(3);
            PlayAll(A);
            W.Media[B].LoadDelay = 4.0;
            Auth.PlayUrl(B);
            Until(() => All(AsoK.L_LOADING), 12.0, "B is loading everywhere");
            foreach (SimClient c in W.Clients)
            {
                int old = c.I(AsoK.I_LOAD_SERIAL) - 1;
                c.Local(AsoK.EV_BACKEND_READY, old, 1920, 1080);
                Assert.AreEqual(AsoK.L_LOADING, c.LocalState, "client " + c.Id + " took an old ready event for its load");
                c.Local(AsoK.EV_BACKEND_ERROR, old, SimMedia.ERR_PLAYER);
                Assert.AreEqual(AsoK.L_LOADING, c.LocalState, "client " + c.Id + " took an old error for its load");
            }
            Until(() => AllOn(B), 10.0, "B becomes ready on its own load");
            foreach (SimClient c in W.Clients)
            {
                c.Local(AsoK.EV_BACKEND_END, c.I(AsoK.I_LOAD_SERIAL) - 1);
                Assert.AreEqual(AsoK.L_PLAYING, c.LocalState, "client " + c.Id + " took an old end for its load");
                Assert.AreEqual(AsoK.REP_READY, c.I(AsoK.I_REPORT_STATE));
            }
            Holds(15);
        }
    }
}
