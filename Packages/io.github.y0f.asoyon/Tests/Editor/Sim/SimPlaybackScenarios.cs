using System;
using System.Collections.Generic;
using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests.Sim
{
    public class SimPlaybackScenarios : SimScenario
    {
        private void UseAvPro()
        {
            UseBackend(AsoK.BACKEND_AVPRO);
        }

        [Test]
        public void MediaChangeWhileTheOldLoadIsInFlightAndTheSlotIsUsedUp()
        {
            Start(3);
            foreach (SimClient c in W.Clients) c.Backend.LateCallbacks = true;
            W.Media[A].LoadDelay = 4.0;
            Auth.PlayUrl(A);
            Run(1.0);
            Auth.PlayUrl(B);
            double changed = W.Now;
            while (W.Now < changed + 4.5)
            {
                Run(0.25);
                foreach (SimClient c in W.Clients) Assert.AreNotEqual(AsoK.L_PLAYING, c.LocalState, "client " + c.Id + " before the load of B");
            }
            Until(() => AllOn(B), 8.0, "B loads at its slot");
            foreach (SimClient c in W.Clients)
            {
                Assert.AreEqual(2, c.Backend.Loads.Count);
                Assert.GreaterOrEqual(c.Backend.Loads[1].At - c.Backend.Loads[0].At, SimBackend.RATE_WINDOW);
            }
            Holds(15);
        }

        [Test]
        public void NaturalTrackChangeWhileTheOldMediaStillDecodes()
        {
            Start(3);
            PlayAll(SHORT);
            int next = Queued(A);
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, 40.0, "the natural advance");
            int media = Auth.MediaId;
            Run(3.0);
            Assert.AreEqual(0, Tallies()[4], "the end of the old media is no vote for the new one");
            Run(40.0);
            Assert.AreEqual(media, Auth.MediaId);
            Assert.IsTrue(AllOn(A));
        }

        [Test]
        public void EightyPlayers_TwoFailByLocalPolicyWhileTheRestLoad()
        {
            Start(80);
            const string insecure = "http://insecure.example/a.mp4";
            W.Media[insecure] = new SimMedia { LoadDelay = 20.0 };
            List<SimClient> mobile = Viewers.GetRange(0, 2);
            foreach (SimClient c in mobile) ((int[])c.Bag[AsoK.BAG_I])[AsoK.I_PLATFORM] = AsoK.PLATFORM_ANDROID;
            Auth.PlayUrl(insecure);
            int media = Auth.MediaId, next = Queued(B);
            Run(3.0);
            foreach (SimClient c in mobile) Assert.AreEqual(AsoK.L_STOPPED, c.LocalState);
            int[] tally = Tallies();
            Assert.AreEqual(2, tally[3]);
            Assert.AreEqual(78, tally[2]);
            Run(AsoK.DEF_FAIL_QUIET + 5.0);
            NoAdvance(media, next, "no skip while 78 clients load", true);
            Until(() => Tallies()[1] == 78, 20.0, "the rest become ready");
            NoAdvance(media, next, "no skip", true);
        }

        [Test]
        public void AuthorityHitchesThreeSecondsDuringLoading()
        {
            Start(3);
            SimClient auth = Auth;
            auth.PlayUrl(A);
            int media = auth.MediaId;
            Run(0.5);
            W.Freeze(auth, 3.0);
            Run(3.05);
            Until(() => !Flag(auth, AsoK.F_START_PENDING), AsoK.DEF_CLAIM_CONFIRM + 3.0, "the start is pulled in after it resumes");
            Until(() => AllOn(A), 8.0, "everyone plays");
            Assert.AreEqual(media, Auth.MediaId);
        }

        [Test]
        public void ABClearedAfterTwentyPasses()
        {
            Start(3);
            int media = PlayAll(LONG);
            Ok(Viewer, Viewer.SetAB(100.0, 105.0));
            Run(102.0);
            double from = W.Now;
            double[] at = W.Clients.ConvertAll(c => c.Backend.Time()).ToArray();
            Ok(Viewer, Viewer.SetAB(0.0, 0.0));
            Run(10.0);
            Assert.AreEqual(0, Seeks(from), "clearing a loop moves nobody");
            for (int i = 0; i < at.Length; i++) Assert.AreEqual(at[i] + (W.Now - from), W.Clients[i].Backend.Time(), 0.2);
            Assert.AreEqual(media, Auth.MediaId);
            Holds(18);
        }

        [Test]
        public void RepeatOneSwitchedOffDuringTheThirdLoop()
        {
            Start(3);
            Ok(Auth, Auth.SetRepeat(AsoK.REPEAT_ONE));
            int media = PlayAll(SHORT), next = Queued(B);
            Run(45.0);
            double from = W.Now;
            double at = Viewer.Backend.Time();
            Ok(Viewer, Viewer.SetRepeat(AsoK.REPEAT_NONE));
            Run(5.0);
            Assert.AreEqual(0, Seeks(from));
            // The answer to the request took its own time.
            Position(Viewer, at + (W.Now - from), 0.3);
            NoAdvance(media, next, "no advance at the switch");
            Assert.That(Auth.D(AsoK.D_ANCHOR_MEDIA), Is.InRange(0.0, 20.0));
        }

        [Test]
        public void ABWrap_ExactlyOneSeekPerPassOnEveryClient()
        {
            Start(4);
            PlayAll(LONG);
            Viewer.User(AsoK.USER_OFFSET, 0, -1.0);
            Ok(Auth, Auth.SetAB(50.0, 58.0));
            Run(6.0);
            double from = W.Now;
            Run(80.0);
            foreach (SimClient c in W.Clients) Assert.AreEqual(10, c.Backend.SeeksSince(from), "client " + c.Id);
            foreach (SimClient c in W.Clients) Assert.AreEqual(10, c.Backend.Seeks.FindAll(s => s.At >= from && s.Wrap).Count);
        }

        [Test]
        public void HealthyLiveStreamForTenMinutes()
        {
            Start(3);
            int media = PlayAll(LIVE);
            Run(600.0);
            foreach (SimClient c in W.Clients) Assert.AreEqual(1, c.Backend.Loads.Count, "no reload of client " + c.Id);
            Assert.AreEqual(media, Auth.MediaId);
            Assert.AreEqual(0, Seeks(0.0));
        }

        [Test]
        public void FrozenLivePictureIsReloadedByTheStallDetector()
        {
            Start(3);
            int media = PlayAll(LIVE);
            Run(60.0);
            SimClient stuck = Viewer;
            double from = W.Now;
            stuck.Backend.Freeze();
            Until(() => stuck.Backend.LoadsSince(from) == 1, AsoK.DEF_STALL_RELOAD + 12.0, "the stall detector reloads");
            Assert.Greater(W.Now - from, AsoK.DEF_STALL_RELOAD - 1.0);
            Until(() => stuck.LocalState == AsoK.L_PLAYING, 10.0, "it plays again");
            Assert.AreEqual(media, Auth.MediaId);
        }

        [Test]
        public void DeadLiveEntryInAPlaylistIsSkippedWhenAllClientsGaveUp()
        {
            Start(3);
            W.Media[LIVE] = SimMedia.Dead(SimMedia.ERR_PLAYER);
            int request = Auth.PlayUrl(LIVE, "", AsoK.EF_LIVE);
            Ok(Auth, request);
            int next = Enqueue(Auth, A);
            double started = W.Now;
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, 900.0, "it is skipped");
            Assert.Greater(W.Now - started, 378.0, "not while a client was still in its plan");
            Until(() => AllOn(A), 30.0, "the playlist continues");
        }

        [Test]
        public void UnflaggedLiveUrlWithAGrowingDurationBecomesLiveByObservation()
        {
            Start(3);
            int media = PlayAll(DVR), next = Queued(B);
            Run(AsoK.DEF_DURATION_OWNER_WAIT + 10.0);
            Assert.AreEqual(-1.0, Auth.D(AsoK.D_DURATION));
            Assert.IsFalse(Flag(Auth, AsoK.F_LIVE_HINT));
            Run(300.0);
            NoAdvance(media, next, "never ended by the clock");
            Holds(8, 17);
        }

        [Test]
        public void FileMisreadAsLiveByEarlyReports()
        {
            Start(3);
            SimClient early = Viewer;
            early.Backend.Overrides[A] = new SimMedia { LoadDelay = 0.3, Duration = double.PositiveInfinity };
            W.Media[A].LoadDelay = 6.0;
            Auth.PlayUrl(A);
            int next = Queued(B);
            Until(() => AllOn(A), 30.0, "everyone plays");
            Run(AsoK.DEF_DURATION_OWNER_WAIT + 12.0);
            Assert.AreEqual(120.0, Auth.D(AsoK.D_DURATION), 0.01, "replaced by the finite value the others report");
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, 140.0, "it ends normally");
        }

        [Test]
        public void TwoEarlyReadyReportsWithAOneSecondDuration()
        {
            Start(5);
            List<SimClient> liars = Viewers.GetRange(0, 2);
            foreach (SimClient c in liars) c.Backend.Overrides[A] = new SimMedia { LoadDelay = 0.05, Duration = 1.0 };
            // The two short files do end a second after their start. Two votes would end the media if those were the only ready clients,
            // so the others are ready before that.
            W.Media[A].LoadDelay = 2.0;
            SimClient auth = Auth;
            double asked = W.Now;
            auth.PlayUrl(A);
            int media = auth.MediaId;
            // Two ready reports pull the start in to READY_GRACE from then, not to now.
            Run(asked + AsoK.DEF_READY_GRACE - 0.4 - W.Now);
            Assert.Less(AsoSync.Elapsed(auth.Bag), 0.0, "no early start");
            int next = Queued(B);
            Run(20.0);
            NoAdvance(media, next, "no early end");
            Assert.AreEqual(120.0, Auth.D(AsoK.D_DURATION), 0.01);
            Holds(8, 19);
        }

        [Test]
        public void EndVotesThenASeekBack()
        {
            Start(3);
            W.Media[SHORT].DurationDelay = 1000.0;
            int media = PlayAll(SHORT), next = Queued(B);
            Viewers[0].Backend.Overrides[SHORT] = SimMedia.File(8.0);
            Viewers[0].User(AsoK.USER_RELOAD);
            Until(() => Tallies()[4] == 1, 30.0, "one end vote");
            Ok(Viewers[1], Viewers[1].Seek(2.0));
            Run(3.0);
            Assert.AreEqual(0, Tallies()[4], "the vote named the old discSeq");
            NoAdvance(media, next);
        }

        [Test]
        public void ReplayFromEnded_OldVotesDoNotEndTheMedia()
        {
            Start(3);
            int media = PlayAll(SHORT);
            Until(() => Auth.Phase == AsoK.PHASE_ENDED, 40.0, "it ends");
            // A resume issued against the discSeq from before the end would be refused as stale.
            Until(() => Viewer.Phase == AsoK.PHASE_ENDED, 5.0, "the viewer sees the end");
            Ok(Viewer, Viewer.SetPaused(false));
            Until(() => AllOn(SHORT), 10.0, "the replay plays");
            Run(10.0);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Auth.Phase);
            Assert.AreEqual(0, Tallies()[4]);
            Assert.AreEqual(media, Auth.MediaId);
            Assert.AreEqual(1, Viewer.Backend.Loads.Count, "a replay costs no load");
        }

        // The drift check does not run while playback is paused, so only the discontinuity can show the new frame.
        [Test]
        public void SeekWhilePausedMovesEveryClient()
        {
            Start(3);
            PlayAll(LONG);
            Ok(Viewer, Viewer.SetPaused(true));
            Ok(Viewer, Viewer.Seek(300.0));
            Run(5.0);
            foreach (SimClient c in W.Clients)
            {
                Assert.IsFalse(c.Backend.IsPlaying, "client " + c.Id);
                Assert.AreEqual(300.0, c.Backend.Time(), c.D(AsoK.D_TOL) + c.Backend.LandingError, "client " + c.Id);
            }
            Holds(7);
        }

        [Test]
        public void SpeedChangeWithClientsOnTarget()
        {
            Start(3);
            PlayAll(LONG);
            Run(15.0);
            double from = W.Now;
            Ok(Viewer, Viewer.SetSpeed(1.5));
            Run(15.0);
            Ok(Viewer, Viewer.SetSpeed(0.75));
            Run(15.0);
            Assert.AreEqual(0, Seeks(from));
            foreach (SimClient c in W.Clients) Assert.AreEqual(0.75, c.Backend.Rate);
            Holds(7, 16);
        }

        [Test]
        public void FirstLoadTakesTwentyFiveSecondsOnEveryClient()
        {
            Start(4);
            W.Media[A].LoadDelay = 25.0;
            Auth.PlayUrl(A);
            int media = Auth.MediaId, next = Queued(B);
            Until(() => AllOn(A), 40.0, "the slow load plays");
            NoAdvance(media, next);
            Assert.AreEqual(0, Auth.HistoryIds().Length);
        }

        [Test]
        public void SevenPlayersInOneScene()
        {
            Start(3);
            foreach (SimClient c in W.Clients) c.OccupySlots(6);
            Auth.PlayUrl(A);
            int media = Auth.MediaId, next = Queued(B);
            Run(30.0);
            NoAdvance(media, next, "no skip before the clients were able to load", true);
            Assert.AreEqual(3, Tallies()[2], "waiting for a slot is reported as trying");
            Until(() => AllOn(A), 20.0, "the load is granted after the other players");
            Holds(6, 8);
        }

        [Test]
        public void LoopOfAOneAndAHalfSecondClip()
        {
            Start(3);
            Ok(Auth, Auth.SetRepeat(AsoK.REPEAT_ONE));
            int media = PlayAll(CLIP);
            double from = W.Now + 5.0;
            Run(125.0);
            Assert.LessOrEqual(Seeks(from), 3, "a short loop free-runs on the native loop");
            Assert.AreEqual(media, Auth.MediaId);
            foreach (SimClient c in W.Clients) Assert.Greater(c.Backend.Loops, 60);
            Holds(16, 18);
        }

        [Test]
        public void ABWithAViewerOffsetOfTwoSeconds()
        {
            Start(3);
            PlayAll(LONG);
            SimClient ahead = Viewer;
            ahead.User(AsoK.USER_OFFSET, 0, 2.0);
            Ok(Auth, Auth.SetAB(200.0, 210.0));
            Run(6.0);
            double from = W.Now;
            for (int i = 0; i < 100; i++)
            {
                Run(1.0);
                Assert.That(ahead.Backend.Time(), Is.InRange(199.5, 210.8));
            }
            Assert.AreEqual(10, ahead.Backend.SeeksSince(from));
        }

        [Test]
        public void SetPausedFalseDuringPlayback()
        {
            Start(3);
            PlayAll(LONG);
            Run(5.0);
            double from = W.Now;
            int disc = Auth.I(AsoK.I_DISC_SEQ), rev = Auth.I(AsoK.I_REV), core = Auth.Trace.SerialCount(AsoK.SYNC_CORE);
            Ok(Viewer, Viewer.SetPaused(false));
            Run(5.0);
            Assert.AreEqual(disc, Auth.I(AsoK.I_DISC_SEQ));
            Assert.AreEqual(rev, Auth.I(AsoK.I_REV));
            Assert.AreEqual(core, Auth.Trace.SerialCount(AsoK.SYNC_CORE));
            Assert.AreEqual(0, Seeks(from));
        }

        [Test]
        [Category("Slow")]
        public void RepeatOneForThirteenDaysWithAuthorityChangesEveryHour()
        {
            SimProfile profile = SimProfile.Ordered();
            profile.ServerStart = SimClock.StartBeforeWrap(86400.0);
            Start(3, profile);
            Ok(Auth, Auth.SetRepeat(AsoK.REPEAT_ONE));
            int media = PlayAll(LONG);
            double oldest = 0.0;
            for (int hour = 0; hour < 13 * 24; hour++)
            {
                Run(3600.0 - 60.0);
                oldest = Math.Max(oldest, AsoTime.Delta(Auth.D(AsoK.D_NOW_SERVER), Auth.D(AsoK.D_ANCHOR_SERVER)));
                SimClient joiner = W.Join();
                Run(30.0);
                Takeover(joiner);
                Run(30.0);
                Assert.AreEqual(3, W.Present());
                Assert.IsTrue(AllOn(LONG), "hour " + hour);
            }
            Assert.Less(oldest, AsoK.DEF_REANCHOR_AFTER + 60.0, "the anchor is rewritten");
            Assert.AreEqual(media, Auth.MediaId);
            Quiet(1, 7, 14);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void SoloViewerInMinuteFive(int action)
        {
            Start(1);
            int media = PlayAll(LONG), next = Queued(B);
            Run(300.0);
            SimClient solo = Auth;
            double from = W.Now;
            if (action == 0) solo.Backend.Fail(SimMedia.ERR_PLAYER);
            if (action == 1) solo.User(AsoK.USER_RELOAD);
            if (action == 2) solo.User(AsoK.USER_VARIANT, 480);
            if (action == 3) solo.User(AsoK.USER_BACKEND, AsoK.BACKEND_AVPRO);
            Run(action == 2 ? 1.5 : 0.5);
            Assert.AreNotEqual(AsoK.L_PLAYING, solo.LocalState);
            Assert.AreEqual(media, solo.MediaId);
            Until(() => solo.LocalState == AsoK.L_PLAYING, 40.0, "the reload plays");
            Assert.AreEqual(1, solo.Backend.LoadsSince(from));
            Position(solo, AsoSync.SharedTarget(solo.Bag), 1.0);
            NoAdvance(media, next);
            Assert.AreEqual(0, solo.HistoryIds().Length);
        }

        [TestCase(0)]
        [TestCase(1)]
        public void EveryClientOnAvProReloadsInMinuteFive(int action)
        {
            Start(3);
            UseAvPro();
            int media = PlayAll(LONG), next = Queued(B);
            Run(300.0);
            double from = W.Now;
            if (action == 0) Ok(Viewer, Viewer.SetSpeed(1.5));
            else Ok(Viewer, Viewer.SetBackendHint(AsoK.BACKEND_UNITY));
            Run(3.0);
            Until(() => AllOn(LONG), 60.0, "every client reloaded");
            foreach (SimClient c in W.Clients) Assert.AreEqual(1, c.Backend.LoadsSince(from));
            Assert.AreEqual(LONG, Auth.UrlText(AsoK.U_MAIN));
            if (action == 0) Assert.AreEqual(media, Auth.MediaId);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Auth.Phase);
            Waits(next);
            Assert.AreEqual(0, Auth.HistoryIds().Length, "not in the history as failed");
            Assert.AreEqual(0, Auth.I(AsoK.I_FAIL_STREAK));
            Holds(5, 8);
        }

        [Test]
        public void LiveStreamPausedForFiveMinutesAndResumed()
        {
            Start(3);
            int media = PlayAll(LIVE), next = Queued(B);
            Run(30.0);
            Ok(Viewer, Viewer.SetPaused(true));
            Run(300.0);
            double from = W.Now;
            Ok(Viewer, Viewer.SetPaused(false));
            Until(() => AllOn(LIVE) && Loads(from) == 3, 30.0, "every client rejoins the live edge by a reload");
            NoAdvance(media, next);
            Assert.AreEqual(0, Auth.HistoryIds().Length);
            Assert.AreEqual(0, Seeks(0.0));
        }

        [Test]
        public void SharedNetworkErrorStopsEveryReadyClientInMinuteFive()
        {
            Start(3);
            int media = PlayAll(LONG), next = Queued(B);
            Run(300.0);
            W.Media[LONG].Outcomes = new[] { SimMedia.ERR_PLAYER };
            double from = W.Now;
            foreach (SimClient c in W.Clients) c.Backend.Fail(SimMedia.ERR_PLAYER);
            double cap = AsoGate.SkipCap(Auth.Bag);
            SimClient trying = Viewer;
            trying.Backend.Overrides[LONG] = new SimMedia { Outcomes = new[] { SimMedia.TIMEOUT } };
            // The skip follows within a tick of the last client giving up, so poll often enough to see that first.
            bool gaveUp = false;
            while (W.Now - from < cap - 5.0 && !gaveUp)
            {
                Run(0.1);
                gaveUp = trying.I(AsoK.I_REPORT_STATE) == AsoK.REP_FAILED;
                if (!gaveUp) NoAdvance(media, next, "skipped " + (W.Now - from) + " s after the error");
            }
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, cap + 60.0, "skipped once nobody can play it");
            Holds(5, 8);
        }

        [Test]
        public void AuthoritysFileIsThirtySecondsAndTheViewersSixHundred()
        {
            Start(2);
            Auth.Backend.Overrides[LONG] = SimMedia.File(30.0);
            int media = PlayAll(LONG), next = Queued(B);
            Run(AsoK.DEF_DURATION_OWNER_WAIT + 5.0);
            Assert.AreEqual(600.0, Auth.D(AsoK.D_DURATION), 0.01);
            Assert.AreEqual(AsoK.SRC_SINGLE, Auth.I(AsoK.I_DURATION_SRC));
            Assert.AreEqual(0, Auth.I(AsoK.I_DURATION_CONFIRMED));
            Run(40.0);
            NoAdvance(media, next, "no advance at 0:30");
            Ok(Viewer, Viewer.Seek(590.0));
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, 30.0, "advance when the viewer ends");
        }

        [Test]
        public void TwoViewersWithTheLongFileReloadOneAfterTheOther()
        {
            Start(3);
            Auth.Backend.Overrides[LONG] = SimMedia.File(30.0);
            int media = PlayAll(LONG), next = Queued(B);
            Run(60.0);
            foreach (SimClient viewer in Viewers)
            {
                viewer.User(AsoK.USER_RELOAD);
                for (int i = 0; i < 20; i++)
                {
                    Run(1.0);
                    Assert.AreEqual(600.0, Auth.D(AsoK.D_DURATION), 0.01);
                    NoAdvance(media, next);
                }
            }
            Holds(8, 19);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TakeoverInMinuteFiveByAClientThatDisagreesAboutTheFile(bool cannotLoad)
        {
            Start(4);
            SimClient odd = Viewer;
            odd.Backend.Overrides[LONG] = cannotLoad ? SimMedia.Dead(SimMedia.ERR_ACCESS_DENIED) : SimMedia.File(30.0);
            Auth.PlayUrl(LONG);
            int media = Auth.MediaId, next = Queued(B);
            Run(300.0);
            double from = W.Now;
            Takeover(odd);
            for (int i = 0; i < 30; i++)
            {
                Run(1.0);
                Assert.AreEqual(600.0, Auth.D(AsoK.D_DURATION), 0.01, "the seek bar stays");
                NoAdvance(media, next);
            }
            foreach (SimClient c in W.Clients) if (c != odd) Assert.AreEqual(0, c.Backend.SeeksSince(from), "client " + c.Id);
            Holds(8, 19);
        }

        [Test]
        public void ResumeAuthorityAfterATenSecondFreezeWithStaleTallies()
        {
            SimProfile profile = SimProfile.Ordered();
            profile.HungTake = SimProfile.HUNG_REVERTED;
            Start(3, profile);
            int media = PlayAll(LONG), next = Queued(B);
            Run(30.0);
            SimClient auth = Auth;
            double duration = auth.D(AsoK.D_DURATION);
            // The freeze plus WAKE_HOLD is longer than the default OWNER_SILENT: a viewer would take over before the owner resumes.
            SetCfg(AsoK.CD_OWNER_SILENT, 30.0);
            W.Freeze(auth, 10.0);
            foreach (SimClient c in Viewers)
            {
                c.Backend.Overrides[LONG] = SimMedia.Dead(SimMedia.ERR_PLAYER);
                c.Backend.Fail(SimMedia.ERR_PLAYER);
            }
            Until(() => auth.Awake && auth.IsAuthority, 10.1 + AsoK.DEF_WAKE_HOLD + 3.0, "it resumes");
            double resumed = W.Now;
            Assert.AreEqual(auth.NowLocal, auth.D(AsoK.D_BECAME_AT), 1.0);
            while (W.Now - resumed < AsoK.DEF_TALLY_REBUILD - 0.5)
            {
                Run(0.5);
                Assert.AreEqual(media, auth.MediaId);
                Assert.AreEqual(duration, auth.D(AsoK.D_DURATION));
                Assert.AreEqual(AsoK.PHASE_PLAYING, auth.Phase);
                Assert.Contains(next, auth.QueueIds());
            }
            Holds(8, 19);
        }

        [Test]
        public void TakeoverResumeAndSpeedChangeWithALandingErrorOnEveryBackend()
        {
            SimProfile profile = SimProfile.Ordered();
            profile.HungTake = SimProfile.HUNG_REVERTED;
            Start(4, profile);
            W.Media[LONG].SeekError = 0.2;
            PlayAll(LONG);
            Ok(Auth, Auth.Seek(100.0));
            Run(20.0);
            double from = W.Now;
            double[] landing = new double[W.Clients.Count + 1];
            bool[] missed = new bool[W.Clients.Count + 1];
            W.AfterStep += c =>
            {
                double since = W.Now - c.Backend.LastSeekAt;
                if (c.Backend.LastSeekAt < from || since < c.Cfg(AsoK.CD_SEEK_SETTLE) || since > c.Cfg(AsoK.CD_SEEK_COOLDOWN)) return;
                landing[c.Id] = Math.Abs(AsoSync.Err(c.Bag, c.Backend.Time(), AsoSync.LocalTarget(c.Bag))) - c.D(AsoK.D_TOL);
                if (landing[c.Id] > 0.0) missed[c.Id] = true;
            };
            Takeover(Viewer);
            Run(15.0);
            W.Freeze(Auth, 4.0);
            Run(20.0);
            Ok(Viewer, Viewer.SetSpeed(1.25));
            Ok(Viewer, Viewer.SetRepeat(AsoK.REPEAT_ALL));
            Run(20.0);
            // A landing error of 0.2 s leaves some clients at the edge of their tolerance, and the speed change puts those outside: one correction is right.
            // That correction can itself land outside, which allows a second one. A client inside its tolerance must not seek.
            foreach (SimClient c in W.Clients)
            {
                Assert.IsFalse(c.Backend.Seeks.Exists(s => s.At >= from && s.Within), "client " + c.Id + " was inside its tolerance and sought");
                int corrections = c.Backend.SeeksSince(from);
                Assert.LessOrEqual(corrections, missed[c.Id] ? 2 : 1, "client " + c.Id);
                if (corrections > 0) Assert.LessOrEqual(landing[c.Id], 0.0, "the last correction of client " + c.Id + " landed inside its tolerance");
            }
            Holds(7, 16);
        }

        [Test]
        public void UnflaggedLiveUrlWithClientsReadyAtTheLiveEdge()
        {
            Start(3);
            PlayAll(DVR);
            Run(120.0);
            Assert.AreEqual(0, Seeks(0.0));
            foreach (SimClient c in W.Clients)
            {
                Assert.AreEqual(0, c.Backend.HoldPauses);
                Assert.Greater(c.Backend.Time(), 140.0, "client " + c.Id + " stays at the live edge");
            }
            Holds(17);
        }

        [Test]
        public void UnflaggedLiveUrlWithOneReadyViewerAndAnAuthorityThatCannotPlay()
        {
            Start(2);
            Auth.Backend.Overrides[DVR] = SimMedia.Dead(SimMedia.ERR_PLAYER);
            Auth.PlayUrl(DVR);
            SimClient viewer = Viewer;
            Until(() => viewer.LocalState == AsoK.L_PLAYING, 20.0, "the viewer plays");
            Run(300.0);
            Assert.AreEqual(0, viewer.Backend.Seeks.Count);
            Assert.AreEqual(0, viewer.I(AsoK.I_SYNC_GAVE_UP));
            Assert.AreNotEqual(0, viewer.I(AsoK.I_LOCAL_LIVE));
            Assert.Greater(viewer.Backend.Time(), 300.0);
        }

        [Test]
        public void FileMisreadAsLiveWithThreeClientsReadyThirtySecondsApart()
        {
            Start(3);
            // Only AVPro reads a missing duration as a stream.
            UseAvPro();
            W.Media[SHORT].Duration = double.NaN;
            SimMedia hidden = new SimMedia { Duration = double.PositiveInfinity };
            foreach (SimClient c in W.Clients) c.Backend.Overrides[SHORT] = hidden;
            PlayAll(SHORT);
            int next = Queued(B);
            Run(AsoK.DEF_DURATION_OWNER_WAIT + 5.0);
            Assert.AreEqual(-1.0, Auth.D(AsoK.D_DURATION));
            int ends = 0;
            foreach (SimClient c in new List<SimClient>(W.Clients))
            {
                // Two of the three ready clients are enough to end it: a third disconnect would hit the entry that follows.
                if (Auth.I(AsoK.I_ENTRY_ID) == next) break;
                c.Backend.Disconnect();
                ends++;
                Run(30.0);
            }
            Assert.AreEqual(2, ends, "one end is not half of three ready clients");
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, 20.0, "the sticky votes end it although the first client reconnected in between");
            Until(() => AllOn(B), 30.0, "the playlist continues");
        }

        [Test]
        public void FalseEndOfAnUnflaggedStreamReconnectsAndEndsNothing()
        {
            Start(1);
            UseAvPro();
            // Neither the live switch nor the scheme of the link says that it is live.
            const string stream = "https://media.example/channel.ts";
            W.Media[stream] = SimMedia.Live();
            int media = PlayAll(stream), next = Queued(B);
            Assert.IsFalse(Flag(Auth, AsoK.F_LIVE_HINT));
            Run(30.0);
            SimClient solo = Auth;
            double from = W.Now;
            // AVPro can raise the end event of an MPEG-TS stream that runs on, with an infinite position.
            solo.ForcedSamplePos = double.PositiveInfinity;
            solo.Backend.FalseEnd();
            solo.ForcedSamplePos = null;
            Until(() => solo.LocalState == AsoK.L_PLAYING && solo.Backend.LoadsSince(from) == 1, 20.0, "it reconnects");
            NoAdvance(media, next);
            Holds(8, 17);
        }

        [Test]
        public void RepeatOneOnAvProGoesRoundByItsEndEvents()
        {
            Start(3);
            UseAvPro();
            Ok(Auth, Auth.SetRepeat(AsoK.REPEAT_ONE));
            int media = PlayAll(SHORT), next = Queued(B);
            double from = W.Now;
            for (int pass = 0; pass < 6; pass++)
            {
                Run(20.0);
                foreach (SimClient c in W.Clients) Assert.AreEqual(AsoK.L_PLAYING, c.LocalState, "client " + c.Id + " in pass " + pass);
            }
            Assert.AreEqual(0, Loads(from), "no reload");
            foreach (SimClient c in W.Clients)
            {
                Assert.AreEqual(6, c.Backend.Ends, "client " + c.Id);
                Assert.LessOrEqual(c.Backend.SeeksSince(from), 7, "one seek a pass for client " + c.Id);
            }
            NoAdvance(media, next);
            Holds(7, 8, 16, 18);
        }

        [Test]
        public void RepeatOneOnAvProSurvivesALostEndEvent()
        {
            Start(3);
            UseAvPro();
            Ok(Auth, Auth.SetRepeat(AsoK.REPEAT_ONE));
            PlayAll(SHORT);
            SimClient unlucky = Viewer;
            double from = W.Now;
            unlucky.DropNext(AsoK.EV_BACKEND_END, -1);
            Until(() => unlucky.Backend.Ends == 1, 25.0, "the pass ends");
            Until(() => unlucky.Backend.IsPlaying, 3.0 * Tick, "the tick starts the next one");
            Run(10.0);
            Position(unlucky, AsoSync.LocalTarget(unlucky.Bag), 0.7);
            Assert.AreEqual(1, unlucky.Trace.DroppedLocal);
            Assert.AreEqual(0, Loads(from));
        }

        [Test]
        public void AvProReportsNoDurationAtReadyAndTheRealOneLater()
        {
            Start(3);
            UseAvPro();
            W.Media[A].DurationDelay = 0.3;
            PlayAll(A);
            // The authority's own first report is "live", alone, so the shared duration is -1 for a moment. A viewer leaves
            // the free run after the authority's tick, the serialisation and its own tick.
            Run(2.0 * Tick + W.Profile.SyncDelayMax + 2.0 * Tick);
            foreach (SimClient c in W.Clients)
            {
                Assert.AreEqual(120000, c.I(AsoK.I_REPORT_VALUE), "client " + c.Id);
                Assert.AreEqual(120.0, c.D(AsoK.D_LOCAL_DURATION), 0.01);
                Assert.AreEqual(0, c.I(AsoK.I_LOCAL_LIVE));
            }
            Run(5.0);
            Quiet(7);
        }

        // The file must not become a stream for everybody, nor switch to and fro in a pause at another speed.
        [TestCase(false)]
        [TestCase(true)]
        public void ALostBackendWhoseErrorDoesNotArriveIsNoStream(bool paused)
        {
            Start(2);
            UseAvPro();
            PlayAll(A);
            Run(5.0);
            if (paused) Ok(Auth, Auth.SetPaused(true));
            Run(2.0);
            Auth.DropNext(AsoK.EV_BACKEND_ERROR);
            Auth.Backend.Fail(SimMedia.ERR_PLAYER);
            Assert.AreEqual(0.0, Auth.Backend.Duration());
            for (int i = 0; i < 30; i++)
            {
                Run(1.0);
                foreach (SimClient c in W.Clients)
                {
                    Assert.AreEqual(120.0, c.D(AsoK.D_DURATION), 0.01, "client " + c.Id);
                    Assert.AreEqual(0, c.I(AsoK.I_LOCAL_LIVE), "client " + c.Id);
                }
            }
            if (!paused) Assert.IsTrue(Auth.Backend.IsPlaying, "the stall test loaded it again");
        }

        [Test]
        public void ADurationThatArrivesInAPauseIsReported()
        {
            Start(2);
            UseAvPro();
            W.Media[A].DurationDelay = 0.3;
            Ok(Auth, Auth.PlayUrl(A));
            Ok(Auth, Auth.SetPaused(true));
            Until(() => W.Clients.TrueForAll(c => c.Backend.IsReady), 15.0, "ready");
            Run(5.0);
            foreach (SimClient c in W.Clients)
            {
                Assert.AreEqual(AsoK.L_HOLD, c.I(AsoK.I_LOCAL), "client " + c.Id);
                Assert.AreEqual(120000, c.I(AsoK.I_REPORT_VALUE), "client " + c.Id);
                Assert.AreEqual(120.0, c.D(AsoK.D_DURATION), 0.01, "client " + c.Id);
            }
        }

        [TestCase(AsoK.BACKEND_UNITY)]
        [TestCase(AsoK.BACKEND_AVPRO)]
        public void JoinAtSpeedOnePointFive(int backend)
        {
            Start(2);
            UseBackend(backend);
            PlayAll(LONG);
            Ok(Auth, Auth.SetSpeed(1.5));
            Until(() => AllOn(LONG), 30.0, "playing at the new speed");
            Run(10.0);
            SimClient joiner = W.Join();
            Until(() => joiner.LocalState == AsoK.L_PLAYING, 20.0, "the joiner plays");
            double landed = W.Now + AsoK.DEF_SEEK_COOLDOWN + 2.0 * Tick;
            Run(120.0);
            Assert.AreEqual(1, joiner.Backend.Loads.Count);
            Assert.AreEqual(1.5, joiner.Backend.Rate);
            Assert.AreEqual(0, joiner.Backend.SeeksSince(landed));
            Quiet(7);
        }

        [Test]
        public void JoinIntoRepeatOneAfterTheFirstPass()
        {
            Start(2);
            Ok(Auth, Auth.SetRepeat(AsoK.REPEAT_ONE));
            int media = PlayAll(SHORT), next = Queued(B);
            Run(33.0);
            SimClient joiner = W.Join();
            Until(() => joiner.LocalState == AsoK.L_PLAYING, 20.0, "the joiner plays");
            Assert.IsTrue(joiner.Backend.Loop);
            Run(60.0);
            Assert.AreEqual(AsoK.L_PLAYING, joiner.LocalState);
            Assert.IsFalse(joiner.Trace.Reports.Exists(r => r.State == AsoK.REP_ENDED));
            NoAdvance(media, next);
            Holds(18);
        }

        [Test]
        public void BackendThatPlaysAtOneWhateverSpeedIsSet()
        {
            Start(3);
            SimClient slow = Viewer;
            slow.Backend.Overrides[LONG] = new SimMedia { Duration = 600.0, HonoursSpeed = false };
            PlayAll(LONG);
            Ok(Auth, Auth.SetSpeed(1.5));
            double from = W.Now;
            Run(380.0);
            Assert.LessOrEqual(slow.Backend.SeeksSince(from), 2 * AsoK.DEF_DRIFT_SEEK_MAX * 6);
            Assert.AreNotEqual(0, slow.I(AsoK.I_SYNC_GAVE_UP));
            Assert.AreEqual(0, slow.Backend.SeeksSince(W.Now - 60.0), "never a seek every few seconds for the whole video");
        }

        [TestCase(1)]
        [TestCase(3)]
        public void PrivatePauseForSixtySeconds(int players)
        {
            Start(players);
            int media = PlayAll(LONG), next = Queued(B);
            SimClient own = players == 1 ? Auth : Viewer;
            own.User(AsoK.USER_FOLLOW, 0);
            own.User(AsoK.USER_LOCAL_PAUSE, 1);
            Run(1.0);
            int state = own.I(AsoK.I_REPORT_STATE), value = own.I(AsoK.I_REPORT_VALUE);
            Run(60.0);
            Assert.AreEqual(1, own.Backend.Loads.Count, "no reload");
            Assert.AreEqual(state, own.I(AsoK.I_REPORT_STATE));
            Assert.AreEqual(value, own.I(AsoK.I_REPORT_VALUE));
            NoAdvance(media, next);
            Assert.AreEqual(players, Tallies()[1]);
            own.User(AsoK.USER_LOCAL_PAUSE, 0);
            Run(2.0);
            Assert.AreEqual(AsoK.L_PLAYING, own.LocalState);
            Holds(21);
        }

        [Test]
        public void TrackChangeAndReloadWhileNotFollowing()
        {
            Start(3);
            PlayAll(LONG);
            SimClient own = Viewer;
            own.User(AsoK.USER_FOLLOW, 0);
            own.User(AsoK.USER_LOCAL_SEEK, 0, 400.0);
            Auth.PlayUrl(A);
            Until(() => own.LocalState == AsoK.L_PLAYING && own.Backend.Url == A, 20.0, "it plays the new track");
            Assert.AreEqual(AsoK.REP_READY, own.I(AsoK.I_REPORT_STATE));
            Ok(Auth, Auth.ReloadAll());
            own.User(AsoK.USER_RELOAD);
            Until(() => own.LocalState == AsoK.L_PLAYING && own.Backend.Loads.Count == 3, 30.0, "it plays after the reload");
            Assert.AreEqual(AsoK.REP_READY, own.I(AsoK.I_REPORT_STATE));
            Until(() => Tallies()[1] == 3, 2.0, "its ready report reaches the authority");
        }

        [Test]
        public void AReloadKeepsThePlaceOfAViewerWhoDoesNotFollow()
        {
            Start(3);
            PlayAll(LONG);
            SimClient own = Viewer;
            own.User(AsoK.USER_FOLLOW, 0);
            own.User(AsoK.USER_LOCAL_SEEK, 0, 400.0);
            Run(5.0);
            own.User(AsoK.USER_RELOAD);
            Until(() => own.LocalState == AsoK.L_PLAYING && own.Backend.Loads.Count == 2, 30.0, "it plays after its own reload");
            Run(2.0);
            Assert.AreEqual(407.0, AsoSync.Pos(own.Bag), 3.0);
            own.Backend.Freeze();
            Until(() => own.LocalState == AsoK.L_PLAYING && own.Backend.Loads.Count == 3, 60.0, "it plays after a stall");
            Run(2.0);
            Assert.AreEqual(410.0, AsoSync.Pos(own.Bag), 5.0);
        }

        [Test]
        public void PrivateSeekToTheEndByTwoOfThreeClients()
        {
            Start(3);
            int media = PlayAll(LONG), next = Queued(B);
            foreach (SimClient c in Viewers)
            {
                c.User(AsoK.USER_FOLLOW, 0);
                c.User(AsoK.USER_LOCAL_SEEK, 0, 598.0);
            }
            Run(30.0);
            foreach (SimClient c in Viewers) Assert.AreEqual(AsoK.L_ENDED, c.LocalState);
            NoAdvance(media, next);
            Assert.AreEqual(0, Tallies()[4], "a private end is no vote");
            Holds(8, 21);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void LoopWhoseEndIsTheEndOfAFile(int variant)
        {
            Start(3);
            if (variant == 1) Viewer.Backend.Overrides[SHORT] = SimMedia.File(15.0);
            if (variant == 2) W.Media[SHORT].LoopSupported = false;
            int media = PlayAll(SHORT), next = Queued(B);
            if (variant == 2) Ok(Auth, Auth.SetRepeat(AsoK.REPEAT_ONE));
            else Ok(Auth, Auth.SetAB(10.0, 20.0));
            double length = variant == 2 ? 20.0 : 10.0;
            Run(length);
            for (int pass = 0; pass < 20; pass++)
            {
                int[] before = W.Clients.ConvertAll(c => c.Backend.Seeks.Count + c.Backend.Loops).ToArray();
                Run(length);
                for (int i = 0; i < before.Length; i++)
                {
                    SimClient c = W.Clients[i];
                    Assert.Greater(c.Backend.Seeks.Count + c.Backend.Loops, before[i], "client " + c.Id + " did not wrap in pass " + pass);
                }
            }
            foreach (SimClient c in W.Clients)
            {
                Assert.IsFalse(c.Trace.Reports.Exists(r => r.State == AsoK.REP_ENDED), "end report from client " + c.Id);
                Assert.AreNotEqual(AsoK.L_STOPPED, c.LocalState);
            }
            NoAdvance(media, next);
            Holds(8, 18);
        }

        [Test]
        public void RepeatOneWithAnUnknownSharedDuration()
        {
            Start(3);
            W.Media[SHORT].DurationDelay = 100000.0;
            Ok(Auth, Auth.SetRepeat(AsoK.REPEAT_ONE));
            int media = PlayAll(SHORT), next = Queued(B);
            Run(50.0);
            Assert.AreEqual(0.0, Auth.D(AsoK.D_DURATION));
            Ok(Viewer, Viewer.SetPaused(true));
            Run(5.0);
            Ok(Viewer, Viewer.SetPaused(false));
            Run(30.0);
            Takeover(Viewer);
            Run(60.0);
            NoAdvance(media, next);
            foreach (SimClient c in W.AwakeClients())
            {
                Assert.AreEqual(AsoK.L_PLAYING, c.LocalState, "client " + c.Id + " is parked");
                Assert.IsFalse(c.Backend.Seeks.Exists(s => s.Target > 19.0), "a seek to the end of the file");
            }
            Holds(8, 18);
        }

        [TestCase(250.0)]
        [TestCase(120.0)]
        public void SetABWithThePositionAtOrBeyondTheNewB(double b)
        {
            Start(3);
            PlayAll(LONG);
            Ok(Auth, Auth.Seek(120.0));
            Run(3.0);
            bool outside = b <= 123.0;
            Ok(Viewer, Viewer.SetAB(60.0, b));
            if (outside)
            {
                Assert.AreEqual(60.0, Auth.D(AsoK.D_ANCHOR_MEDIA), 1e-6);
                Assert.AreEqual(AsoK.DEF_DISC_LEAD, Auth.D(AsoK.D_START_DELAY), 1e-6);
            }
            Assert.That(Auth.D(AsoK.D_ANCHOR_MEDIA), Is.InRange(60.0, b - 1e-9));
            Holds(18);
        }

        [Test]
        public void RepeatOneForFiveHundredLoopsThenTheDurationChangesByThirtyMilliseconds()
        {
            Start(3);
            Ok(Auth, Auth.SetRepeat(AsoK.REPEAT_ONE));
            PlayAll(SHORT);
            Run(500.0 * 20.0 + 9.0);
            double from = W.Now;
            W.Media[SHORT].Duration = 20.03;
            // The shared duration follows the authority's own file unless a group disagrees by more than 2 s, so the authority reloads.
            SimClient reloading = Auth;
            reloading.User(AsoK.USER_RELOAD);
            Until(() => Math.Abs(Auth.D(AsoK.D_DURATION) - 20.03) < 0.001, 30.0, "the shared duration changes");
            Run(30.0);
            foreach (SimClient c in W.Clients)
            {
                if (c != reloading) Assert.AreEqual(0, c.Backend.SeeksSince(from), "client " + c.Id);
            }
            Holds(16, 19);
        }

        [Test]
        public void OnlyReadyClientHardStopsWhileASecondPlayerHasNoReportYet()
        {
            Start(2);
            SimClient silent = Viewer, auth = Auth;
            auth.EventFault = name => name == "NetReport" ? -1.0 : 0.0;
            W.Media[A].Outcomes = new[] { SimMedia.READY, SimMedia.ERR_ACCESS_DENIED };
            auth.PlayUrl(A);
            int next = Queued(B);
            Until(() => auth.LocalState == AsoK.L_PLAYING, 15.0, "the authority plays");
            auth.Backend.Fail(SimMedia.ERR_ACCESS_DENIED);
            Until(() => auth.LocalState == AsoK.L_STOPPED, 200.0, "it hard-stops");
            Assert.AreNotEqual(AsoK.PHASE_ENDED, auth.Phase);
            Until(() => auth.I(AsoK.I_ENTRY_ID) == next, AsoK.DEF_FAIL_SKIP_CAP + 60.0, "it is skipped");
            Assert.AreEqual(1, auth.I(AsoK.I_FAIL_STREAK));
            Assert.AreEqual(AsoK.REP_READY, silent.Trace.Reports[silent.Trace.Reports.Count - 1].State, "the second player did report; nothing arrived");
        }

        [TestCase(SimMedia.ERR_PLAYER)]
        [TestCase(SimMedia.ERR_INVALID_URL)]
        public void ViewerWhoseFileFailsPlaysItOnceItWorksAgain(int videoError)
        {
            Start(3);
            int media = PlayAll(LONG), next = Queued(B);
            SimClient viewer = Viewer;
            viewer.Backend.Overrides[LONG] = SimMedia.Dead(videoError);
            viewer.Backend.Fail(videoError);
            Until(() => viewer.I(AsoK.I_REPORT_STATE) == AsoK.REP_FAILED, 100.0, "the viewer gives up");
            Run(150.0);
            NoAdvance(media, next, "the others watch");
            Assert.AreEqual(AsoK.REP_FAILED, viewer.I(AsoK.I_REPORT_STATE));
            viewer.Backend.Overrides.Remove(LONG);
            Until(() => viewer.LocalState == AsoK.L_PLAYING, 85.0, "the next try plays");
            NoAdvance(media, next);
            Holds(6, 8, 20);
        }

        [Test]
        public void RetriesEndWithTheMediaTheyAreFor()
        {
            Start(3);
            W.Media[A] = SimMedia.Dead(SimMedia.ERR_PLAYER);
            Auth.PlayUrl(A);
            Until(() => Auth.Phase == AsoK.PHASE_FAILED, 200.0, "nobody can play it and nothing is next");
            Run(5.0);
            double from = W.Now;
            Run(200.0);
            Assert.AreEqual(0, Loads(from));
            Holds(6, 20);
        }

        [Test]
        public void TheSameLinkTwiceIsTriedTwice()
        {
            Start(1);
            W.Media[A] = SimMedia.Dead(SimMedia.ERR_PLAYER);
            Auth.PlayUrl(A);
            int next = Queued(A);
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, 200.0, "the first entry is skipped");
            double from = W.Now;
            Until(() => Auth.Phase == AsoK.PHASE_FAILED, 200.0, "the second fails too");
            Assert.AreEqual(AsoRetry.VOD_ATTEMPTS, Loads(from));
            Assert.AreEqual(AsoK.L_STOPPED, Auth.LocalState);
        }

        [Test]
        public void ResyncOfAStreamReloadsItForThatViewerOnly()
        {
            Start(3);
            PlayAll(LIVE);
            SimClient viewer = Viewer;
            double from = W.Now;
            viewer.User(AsoK.USER_RESYNC);
            Until(() => viewer.Backend.LoadsSince(from) == 1 && AllOn(LIVE), 20.0, "the stream plays again");
            Assert.AreEqual(1, Loads(from));
        }

        [Test]
        public void ViewerWhoJoinsOutsideLoadsNothingUntilTheReturn()
        {
            Start(2);
            int media = PlayAll(LONG), next = Queued(B);
            SimClient joiner = W.Join();
            joiner.User(AsoK.USER_AWAY, 1);
            Run(60.0);
            Assert.AreEqual(0, joiner.Backend.LoadsSince(0.0));
            Assert.AreEqual(new[] { 2, 2 }, new[] { Tallies()[0], Tallies()[1] });
            joiner.User(AsoK.USER_AWAY, 0);
            Until(() => AllOn(LONG), 20.0, "the joiner plays");
            Run(5.0);
            Assert.AreEqual(Auth.Backend.Time(), joiner.Backend.Time(), 0.5);
            Assert.AreEqual(3, Tallies()[0]);
            NoAdvance(media, next);
            Holds(6, 8);
        }

        [Test]
        public void OwnerOutsideKeepsTheClockAndTheQueue()
        {
            Start(3);
            SimClient owner = Auth;
            owner.User(AsoK.USER_AWAY, 1);
            Run(1.0);
            owner.PlayUrl(A);
            Until(() => Viewers.TrueForAll(c => c.LocalState == AsoK.L_PLAYING), 15.0, "the start does not wait for the owner");
            int next = Queued(B);
            Until(() => owner.I(AsoK.I_ENTRY_ID) == next, 400.0, "the queue moves on");
            Until(() => Viewers.TrueForAll(c => c.LocalState == AsoK.L_PLAYING), 15.0, "the next video plays");
            Assert.AreEqual(0, owner.Backend.LoadsSince(0.0));
            Assert.AreSame(owner, Auth);
            Holds(5, 8);
        }

        [Test]
        public void EveryoneOutsideAtTheEndMovesTheQueueOn()
        {
            Start(3);
            PlayAll(A);
            int next = Queued(LONG);
            Run(10.0);
            foreach (SimClient c in W.Clients) c.User(AsoK.USER_AWAY, 1);
            Run(AsoK.DEF_FAIL_SKIP_CAP / 2.0);
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, 400.0, "the clock ends the video");
            double from = W.Now;
            Run(AsoK.DEF_FAIL_SKIP_CAP + 60.0);
            Assert.AreEqual(next, Auth.I(AsoK.I_ENTRY_ID), "nobody failed, so nothing is skipped");
            Assert.AreEqual(0, Loads(from));
            Viewer.User(AsoK.USER_AWAY, 0);
            Until(() => Viewer.LocalState == AsoK.L_PLAYING, 20.0, "it starts for the first who enters");
            Assert.AreEqual(next, Auth.I(AsoK.I_ENTRY_ID));
            Holds(5, 8);
        }

        [Test]
        public void TheNextOwnerOutsideEndsTheVideoToo()
        {
            Start(3);
            PlayAll(A);
            int next = Queued(LONG);
            Run(10.0);
            foreach (SimClient c in W.Clients) c.User(AsoK.USER_AWAY, 1);
            Run(2.0);
            SimClient viewer = Viewer;
            W.Leave(Auth);
            Until(() => viewer.I(AsoK.I_ENTRY_ID) == next, 400.0, "the clock ends the video");
            Run(5.0);
            Assert.AreEqual(0, Tallies()[0]);
            Holds(5, 8);
        }

        // The next video starts LOADING with nobody to load it.
        private int HeldWithEveryoneOutside()
        {
            Start(3);
            PlayAll(A);
            int next = Queued(LONG);
            Run(10.0);
            foreach (SimClient c in W.Clients) c.User(AsoK.USER_AWAY, 1);
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, 400.0, "the clock ends the video");
            Until(() => AsoAuthority.StartHeld(Auth.Bag), 2.0 * AsoK.DEF_START_MAX_WAIT, "the start is held");
            Run(5.0);
            return next;
        }

        private void StaysHeld(int next, double seconds)
        {
            SimClient auth = Auth;
            int writes = auth.Trace.SerialCount(AsoK.SYNC_CORE);
            Run(seconds);
            Assert.AreSame(auth, Auth);
            Assert.AreEqual(writes, auth.Trace.SerialCount(AsoK.SYNC_CORE), "the held start is not written again");
            Assert.AreEqual(next, auth.I(AsoK.I_ENTRY_ID));
            Assert.AreEqual(AsoK.PHASE_LOADING, auth.Phase);
            Assert.IsTrue(Flag(auth, AsoK.F_START_PENDING));
        }

        private void StartsFor(SimClient viewer, int next)
        {
            viewer.User(AsoK.USER_AWAY, 0);
            Until(() => viewer.LocalState == AsoK.L_PLAYING, 20.0, "it starts for the first who enters");
            Assert.AreEqual(next, Auth.I(AsoK.I_ENTRY_ID));
            Assert.IsFalse(Flag(Auth, AsoK.F_START_PENDING));
            Assert.Less(viewer.Backend.Time(), 5.0, "it starts at the beginning");
            Run(5.0);
            Assert.AreEqual(AsoSync.RawPosition(Auth.Bag), viewer.Backend.Time(), 0.5);
        }

        [Test]
        public void EveryoneOutsideHoldsTheNextStartWithoutWriting()
        {
            int next = HeldWithEveryoneOutside();
            StaysHeld(next, 3600.0);
            StartsFor(Viewer, next);
            Holds(5, 7, 8);
        }

        [Test]
        public void HeldStartBeginsForTheOwnerToo()
        {
            int next = HeldWithEveryoneOutside();
            StartsFor(Auth, next);
            Holds(5, 7, 8);
        }

        [Test]
        public void NextOwnerKeepsTheStartHeld()
        {
            int next = HeldWithEveryoneOutside();
            W.Leave(Auth);
            Until(() => W.Authority() != null && W.Authority().I(AsoK.I_CONFIRMED) != 0, 60.0, "a viewer acts as authority");
            Run(3.0 * AsoK.DEF_START_MAX_WAIT);
            Assert.IsTrue(AsoAuthority.StartHeld(Auth.Bag));
            StaysHeld(next, 3600.0);
            StartsFor(Viewer, next);
            Holds(5, 7, 8);
        }

        [Test]
        public void QuickLeaveAndReturnJoinsAtTheSharedPosition()
        {
            Start(3);
            int media = PlayAll(LONG), next = Queued(B);
            Run(30.0);
            SimClient viewer = Viewer;
            for (int i = 0; i < 3; i++)
            {
                viewer.User(AsoK.USER_AWAY, 1);
                Run(0.3);
                viewer.User(AsoK.USER_AWAY, 0);
                Run(0.3);
            }
            Until(() => AllOn(LONG), 30.0, "the viewer is back");
            Run(5.0);
            Assert.AreEqual(Auth.Backend.Time(), viewer.Backend.Time(), 0.5);
            NoAdvance(media, next);
            Holds(6, 8);
        }

        [Test]
        public void OneLostFailedReportIsRepeated()
        {
            Start(3);
            SimClient auth = Auth;
            int lost = 0;
            auth.EventFault = name => name == "NetReport" && Viewers.TrueForAll(c => c.I(AsoK.I_REPORT_STATE) == AsoK.REP_FAILED) && lost++ < 2 ? -1.0 : 0.0;
            auth.PlayUrl(DEAD);
            int next = Queued(A);
            Until(() => Viewers.TrueForAll(c => c.I(AsoK.I_REPORT_STATE) == AsoK.REP_FAILED), 100.0, "the viewers give up");
            double stopped = W.Now;
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, AsoK.DEF_FAIL_SKIP_CAP + 60.0, "the playlist continues");
            Assert.Greater(W.Now - stopped, 0.0);
            Holds(5);
        }

        [TestCase(AsoK.EV_SLOT_GRANTED, -1)]
        [TestCase(AsoK.EV_TIMER, AsoK.T_RETRY)]
        [TestCase(AsoK.EV_TIMER, AsoK.T_HOLD)]
        [TestCase(AsoK.EV_TIMER, AsoK.T_TICK)]
        public void DroppedLocalEvent_LeavesEveryLocalStateWithinItsWatchdogTime(int ev, int arg)
        {
            Start(3);
            W.Media[A].Outcomes = new[] { SimMedia.ERR_PLAYER, SimMedia.READY };
            SimClient unlucky = Viewer;
            unlucky.DropNext(ev, arg);
            int ticks = unlucky.Trace.Ticks;
            Auth.PlayUrl(A);
            Until(() => AllOn(A), AsoK.DEF_SLOT_WATCHDOG + AsoK.DEF_LOAD_TIMEOUT + 60.0, "everyone plays in the end");
            Assert.AreEqual(1, unlucky.Trace.DroppedLocal);
            Assert.Greater(unlucky.Trace.Ticks, ticks + 5, "the tick keeps running");
            Quiet(20);
        }

        // The shared duration reads "live" for one core, and the wrap timer and the end of the file come before a tick.
        [Test]
        public void LoopRejoinedWhenTheMediaWasAStreamForLessThanATick()
        {
            Start(2);
            PlayAll(SHORT);
            SimClient auth = Auth, viewer = Viewer;
            double end = auth.D(AsoK.D_DURATION);
            Ok(auth, auth.SetAB(end - 4.2, end));
            Run(6.0);
            Until(() => viewer.D(AsoK.D_TIMER_DUE + AsoK.T_WRAP) - viewer.NowLocal < 0.1, 20.0, "the wrap is due");
            viewer.DropNext(AsoK.EV_TIMER, AsoK.T_TICK, 2);
            ((double[])viewer.Bag[AsoK.BAG_D])[AsoK.D_DURATION] = -1.0;
            Until(() => viewer.LocalState == AsoK.L_ENDED, 1.0, "its decoder reaches the end of the file");
            ((double[])viewer.Bag[AsoK.BAG_D])[AsoK.D_DURATION] = end;
            Until(() => viewer.LocalState == AsoK.L_PLAYING, 6.0, "it rejoins the loop");
            Run(8.0);
            Holds(18);
        }

        // AVPro that lost its media at the end has no duration, which must not be read as a stream.
        [Test]
        public void BackendErrorAfterTheEnd_TheReplayLoadsAgainAndTheFileStaysAFile()
        {
            Start(3);
            foreach (SimClient c in W.AwakeClients()) c.User(AsoK.USER_BACKEND, AsoK.BACKEND_AVPRO);
            PlayAll(SHORT);
            double duration = Auth.D(AsoK.D_DURATION);
            Until(() => W.AwakeClients().TrueForAll(c => c.Phase == AsoK.PHASE_ENDED), duration + 20.0, "it ends");
            SimClient auth = Auth, viewer = Viewers[0];
            int[] loads = { auth.Backend.Loads.Count, viewer.Backend.Loads.Count };
            auth.Backend.Fail(3);
            viewer.Backend.Fail(3);
            Run(5.0);
            Assert.AreEqual(loads[1], viewer.Backend.Loads.Count, "nothing plays: nothing to load");
            Ok(auth, auth.SetPaused(false));
            Until(() => W.AwakeClients().TrueForAll(c => c.LocalState == AsoK.L_PLAYING && c.Backend.IsPlaying), 20.0, "everyone plays again");
            Assert.AreEqual(loads[0] + 1, auth.Backend.Loads.Count);
            Assert.AreEqual(loads[1] + 1, viewer.Backend.Loads.Count);
            foreach (SimClient c in W.AwakeClients()) Assert.AreEqual(duration, c.D(AsoK.D_DURATION), 0.5);
            Run(5.0);
            Holds(7, 20);
        }

        // The wrap timer and the end of the file are both lost, and the checks run before the watchdog is due.
        [Test]
        public void LostWrapIsNoPositionErrorBeforeItsWatchdogIsDue()
        {
            Start(2);
            PlayAll(LONG);
            Ok(Auth, Auth.SetAB(590.0, 600.0));
            Run(15.0);
            SimClient viewer = Viewer;
            Until(() => viewer.D(AsoK.D_TIMER_DUE + AsoK.T_WRAP) - viewer.NowLocal < 0.1, 12.0, "the wrap is due");
            W.Profile.LocalLoss = 1.0;
            Run(1.2);
            Check.Finish(true);
            Assert.IsNull(Check.First(7));
            W.Profile.LocalLoss = 0.0;
            Run(AsoK.DEF_TIMER_LATE + 3.0);
            Assert.IsTrue(viewer.Backend.IsPlaying, "the watchdog makes the wrap");
            Holds(18);
        }

        // The second lost tick in a row counts as a fault, and the authority invariant counts from it.
        [Test]
        public void TwoLostTicksOfAnIdleAuthorityUnseatItForLessThanThirtySeconds()
        {
            Start(3);
            PlayAll(CLIP);
            Until(() => W.AwakeClients().TrueForAll(c => c.Phase == AsoK.PHASE_ENDED), 20.0, "nothing plays");
            Run(5.0);
            SimClient auth = Auth;
            auth.DropNext(AsoK.EV_TIMER, AsoK.T_TICK);
            Run(4.0);
            Assert.IsTrue(double.IsNegativeInfinity(auth.Trace.LastTickGap), "one lost tick is no gap");
            Assert.AreSame(auth, W.Authority());
            // Avoid the roster event, every 4 s: right after the second loss it would arm the tick again.
            Until(() => W.Now % 4.0 > 2.4 && W.Now % 4.0 < 3.0, 5.0, "the tick between two roster events has run");
            auth.DropNext(AsoK.EV_TIMER, AsoK.T_TICK, 2);
            Until(() => W.Authority() == null, 10.0, "it steps back");
            Assert.LessOrEqual(W.Now - auth.Trace.LastTickGap, 5.0);
            Run(SimProperty.QUIET - 5.0);
            Assert.IsNotNull(Auth);
            Quiet(14);
        }

        [Test]
        public void InboxFilledByFortyNetworkEventsInOneFrame()
        {
            Start(3);
            PlayAll(LONG);
            SimClient flooded = Viewer;
            flooded.Flood(40, AsoK.EV_NET_SYNC_PLEASE, Auth.Id);
            Assert.Greater(flooded.Trace.PostsRefused, 0);
            Ok(flooded, flooded.Seek(100.0));
            Ok(Auth, Auth.SetPaused(true));
            Run(3.0);
            Assert.AreEqual(AsoK.L_HOLD, flooded.LocalState);
            // The burst fills every record a network event may take before the pump runs. Local input, which nothing resends, must still get in.
            for (int i = 0; i < 40; i++) flooded.Kernel.Post(flooded.Bag, AsoK.EV_NET_SYNC_PLEASE, new[] { Auth.Id }, null, null);
            flooded.User(AsoK.USER_OFFSET, 0, 1.0);
            Assert.AreEqual(1.0, flooded.D(AsoK.D_USER_OFFSET), "the viewer's own input was not lost in the burst");
            Quiet(1, 20);
        }

        [Test]
        public void StartExtendedWhileAReadyClientsReportIsInFlight()
        {
            Start(3);
            W.Media[A].LoadDelay = 13.0;
            SimClient early = Viewer, auth = Auth;
            early.Backend.Overrides[A] = new SimMedia { LoadDelay = 9.4 };
            auth.EventFault = name => name == "NetReport" ? 3.0 : 0.0;
            auth.PlayUrl(A);
            Until(() => early.Backend.IsReady, 12.0, "the early client is ready just before the deadline");
            double tol = early.D(AsoK.D_TOL);
            Until(() => Flag(auth, AsoK.F_START_PENDING) && auth.D(AsoK.D_START_DELAY) > 5.0 && early.LocalState == AsoK.L_HOLD, 6.0,
                "it is back in its hold after the extension");
            Assert.AreEqual(tol, early.D(AsoK.D_TOL));
            Assert.AreEqual(0, early.Backend.Seeks.FindAll(s => s.Corrective).Count);
            Holds(7);
        }

        [Test]
        public void PhaseBecomesFailedWhileOneClientStillPlays()
        {
            Start(3);
            int media = PlayAll(LONG);
            W.Profile.SendQueueDelay = 1e9;
            SimClient last = W.Join();
            last.Clogged = true;
            last.Backend.Overrides[LONG] = SimMedia.File(600.0);
            Until(() => last.LocalState == AsoK.L_PLAYING, 20.0, "a client nobody hears from plays");
            W.Media[LONG].Outcomes = new[] { SimMedia.ERR_ACCESS_DENIED };
            foreach (SimClient c in W.Clients) if (c != last) c.Backend.Fail(SimMedia.ERR_ACCESS_DENIED);
            SimClient auth = Auth;
            Until(() => auth.Phase == AsoK.PHASE_FAILED, AsoK.DEF_FAIL_SKIP_CAP + 60.0, "the media fails for the instance");
            double from = W.Now;
            Until(() => last.LocalState == AsoK.L_ENDED, 5.0, "the client that still played pauses on its frame");
            Run(30.0);
            Assert.IsFalse(last.Backend.IsPlaying);
            Assert.AreEqual(0, last.Backend.SeeksSince(from), "no drift seek against a frozen target");
            Assert.AreEqual(media, auth.MediaId);
        }

        [Test]
        public void StartAtTheDeadlineNeedsNoAuthority()
        {
            Start(3);
            SimClient auth = Auth;
            auth.PlayUrl(A);
            Run(0.5);
            W.Freeze(auth, 13.0);
            Until(() => Viewers.TrueForAll(c => c.LocalState == AsoK.L_PLAYING), AsoK.DEF_START_MAX_WAIT + 1.0, "the viewers start at the deadline");
            Assert.IsTrue(auth.Frozen, "nobody pulled the start in");
            foreach (SimClient viewer in Viewers) Assert.IsTrue(Flag(viewer, AsoK.F_START_PENDING));
            Until(() => W.Authority() != null && AllOn(A) && !Flag(W.Authority(), AsoK.F_START_PENDING), 30.0, "an authority clears the flag when one acts again");
        }

        [Test]
        public void ClockAloneDoesNotEndMediaWhoseDurationALongerFileDisputes()
        {
            Start(4);
            SimClient auth = Auth;
            List<SimClient> viewers = Viewers;
            auth.Backend.Overrides[LONG] = SimMedia.Dead(SimMedia.ERR_PLAYER);
            viewers[0].Backend.Overrides[LONG] = SimMedia.File(30.0);
            viewers[1].Backend.Overrides[LONG] = SimMedia.File(30.0);
            auth.PlayUrl(LONG);
            Until(() => viewers.TrueForAll(c => c.LocalState == AsoK.L_PLAYING), 20.0, "the viewers play");
            int media = auth.MediaId;
            Run(AsoK.DEF_DURATION_OWNER_WAIT + 2.0);
            Assert.AreEqual(30.0, auth.D(AsoK.D_DURATION), 0.01, "two of three ready clients agree");
            Assert.AreEqual(0, auth.I(AsoK.I_DURATION_CONFIRMED), "the third file is longer");
            W.Leave(viewers[0]);
            Until(() => viewers[1].LocalState == AsoK.L_ENDED, 30.0, "the short file ends");
            Run(AsoK.DEF_END_GRACE + 5.0);
            Assert.AreSame(auth, Auth);
            Assert.AreEqual(media, auth.MediaId);
            Assert.AreEqual(AsoK.PHASE_PLAYING, auth.Phase, "one end vote of two ready clients ends nothing, and neither does the clock");
            Assert.AreEqual(AsoK.L_PLAYING, viewers[2].LocalState);
            Holds(8);
        }

        [Test]
        public void ASlowViewerDoesNotMissTheOpening()
        {
            Start(3);
            SimClient slow = Viewer;
            slow.Backend.Overrides[A] = new SimMedia { LoadDelay = 4.0 };
            PlayAll(A);
            Assert.Less(AsoSync.RawPosition(Auth.Bag), 0.5);
            Assert.AreEqual(0, slow.Backend.SeeksSince(0.0), "it starts at the start");
        }

        [Test]
        public void AVerySlowViewerHoldsTheRoomNoLongerThanTheViewerWait()
        {
            Start(3);
            SimClient slow = Viewer;
            slow.Backend.Overrides[A] = new SimMedia { LoadDelay = 20.0 };
            Auth.PlayUrl(A);
            Until(() => Auth.LocalState == AsoK.L_HOLD, 10.0, "the authority is ready");
            Until(() => Auth.LocalState == AsoK.L_PLAYING, AsoK.DEF_VIEWER_WAIT + AsoK.DEF_READY_GRACE + 1.0, "the others start");
            Assert.AreEqual(AsoK.L_LOADING, slow.LocalState);
            Until(() => slow.LocalState == AsoK.L_PLAYING, 30.0, "the slow viewer joins");
            Holds(7, 20);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        public void ASpeedChangeOnAvProContinuesWhereTheRoomWas(bool unityAuthority, bool unityViewer)
        {
            Start(3);
            SimClient auth = Auth, viewer = Viewer;
            UseAvPro();
            if (unityAuthority) auth.User(AsoK.USER_BACKEND, AsoK.BACKEND_UNITY);
            if (unityViewer) viewer.User(AsoK.USER_BACKEND, AsoK.BACKEND_UNITY);
            PlayAll(LONG);
            Run(30.0);
            Assert.AreEqual(unityAuthority ? AsoK.BACKEND_UNITY : AsoK.BACKEND_AVPRO, auth.Backend.Kind);
            Assert.AreEqual(unityViewer ? AsoK.BACKEND_UNITY : AsoK.BACKEND_AVPRO, viewer.Backend.Kind);
            double before = AsoSync.RawPosition(auth.Bag), from = W.Now;
            Ok(auth, auth.SetSpeed(1.5));
            int reloads = unityAuthority || unityViewer ? 2 : 3;
            Until(() => Loads(from) == reloads && AllOn(LONG), 20.0, "everyone plays at the new speed");
            // An authority on the Unity backend changes the speed without a load and does not wait.
            if (!unityAuthority) Assert.Less(AsoSync.RawPosition(auth.Bag) - before, 1.0, "the room goes on where it was");
            Run(10.0);
            foreach (SimClient c in W.Clients) Position(c, auth.Backend.Time(), 2.0 * AsoK.DEF_TOL_AVPRO);
            Holds(7, 8, 20);
        }

        [Test]
        public void ASlowSeekIsCorrectedOnceAndTheDelayIsKeptForTheNextVideo()
        {
            Start(2);
            UseAvPro();
            W.Media[LONG].SeekDelay = 1.0;
            W.Media[LONG].SeekError = 0.0;
            W.Media[A].SeekDelay = 1.0;
            W.Media[A].SeekError = 0.0;
            PlayAll(LONG);
            Run(100.0);
            SimClient late = W.Join();
            Until(() => late.LocalState == AsoK.L_PLAYING, 40.0, "the late viewer plays");
            Run(30.0);
            Assert.LessOrEqual(late.Backend.Seeks.Count, 2, "the seek to the shared position and one correction");
            Position(late, AsoSync.LocalTarget(late.Bag), AsoK.DEF_TOL_AVPRO);

            PlayAll(A);
            double from = W.Now;
            Ok(Auth, Auth.Seek(60.0));
            Run(20.0);
            Assert.LessOrEqual(late.Backend.SeeksSince(from), 2, "the seek and one correction");
            Assert.AreEqual(1.0, late.D(AsoK.D_SEEK_LEAD), 0.1, "the delay is still known");
        }

        [Test]
        public void RepeatAllPlaysAPastedVideoAgain()
        {
            Start(3);
            Ok(Auth, Auth.SetRepeat(AsoK.REPEAT_ALL));
            int media = PlayAll(SHORT);
            Until(() => Auth.MediaId != media && AllOn(SHORT), 45.0, "it plays again");
            media = Auth.MediaId;
            Until(() => Auth.MediaId != media && AllOn(SHORT), 45.0, "and once more");
            Holds(2, 5, 8);
        }

        [Test]
        public void RepeatAllPlaysTheQueueRoundAndASkippedVideoLeaves()
        {
            Start(3);
            W.Media[B] = SimMedia.File(20.0);
            Ok(Auth, Auth.SetRepeat(AsoK.REPEAT_ALL));
            Enqueue(Viewer, SHORT);
            Queued(B, Viewer);
            foreach (string url in new[] { SHORT, B, SHORT, B })
            {
                Until(() => AllOn(url), 60.0, url + " plays");
                foreach (SimClient c in W.Clients) Assert.AreEqual(2, c.QueueIds().Length);
            }
            Ok(Viewer, Viewer.Advance(1));
            Until(() => AllOn(SHORT), 30.0, "the other one plays");
            foreach (SimClient c in W.Clients) Assert.AreEqual(1, c.QueueIds().Length);
            Until(() => !AllOn(SHORT), 60.0, "it ends");
            Until(() => AllOn(SHORT), 60.0, "it plays again");
            Holds(2, 5, 8);
        }

        [Test]
        public void DurationBeyondTheIntRangeHaltsNothing()
        {
            Start(3);
            W.Media[LONG] = SimMedia.File(1e13);
            PlayAll(LONG);
            Run(5.0);
            foreach (SimClient c in W.Clients) Assert.AreEqual(int.MaxValue, c.I(AsoK.I_REPORT_VALUE), "the report of client " + c.Id + " saturates");
            Holds(23);
        }
    }
}
