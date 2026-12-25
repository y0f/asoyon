using System;
using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests.Sim
{
    public class SimVerifierScenarios : SimScenario
    {
        [Test]
        public void FailureCapCountsFromTheMomentNobodyCanPlay()
        {
            Start(3);
            int media = PlayAll(LONG), next = Queued(B);
            Run(150.0);
            foreach (SimClient c in W.Clients) c.Backend.Fail(SimMedia.ERR_PLAYER);
            Run(2.0);
            NoAdvance(media, next, "150 s of playback are not held against the media");
            Assert.AreNotEqual(AsoK.NO_TIME, Auth.D(AsoK.D_EMPTY_SINCE));
            Until(() => AllOn(LONG), 60.0, "the retry plan brings everyone back");
            NoAdvance(media, next);
            Assert.AreEqual(AsoK.NO_TIME, Auth.D(AsoK.D_EMPTY_SINCE));
            Assert.GreaterOrEqual(AsoGate.SkipCap(Auth.Bag), AsoRetry.PlanSeconds(AsoK.DEF_LOAD_TIMEOUT, 5.25));
            Holds(5, 8);
        }

        [Test]
        public void ShortFileOnTheAuthorityDoesNotLowerTheDuration()
        {
            Start(3);
            Auth.Backend.Overrides[LONG] = SimMedia.File(30.0);
            int media = PlayAll(LONG), next = Queued(B);
            Run(40.0);
            Assert.AreEqual(600.0, Auth.D(AsoK.D_DURATION), 0.01);
            NoAdvance(media, next);
            Assert.AreEqual(AsoK.L_ENDED, Auth.LocalState, "the authority waits on its last frame");
            Holds(8, 19);
        }

        [Test]
        public void MarkedEntrySurvivesAnAuthorityWithTheNewQueueAndTheOldCore()
        {
            Start(3);
            Check.StrictStarts = true;
            PlayAll(SHORT);
            int first = Enqueue(Auth, A), second = Enqueue(Auth, B);
            SimClient next = Viewer;
            NearEnd(Auth);
            next.StateFault = snap => snap.Which == AsoK.SYNC_CORE ? -1.0 : 0.0;
            next.EventFault = name => name == "NetBeat" ? -1.0 : 0.0;
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == first, 40.0, "the first entry starts");
            Until(() => next.I(AsoK.I_QPLAYING_ID) == first, 5.0, "the next owner has the new queue");
            Assert.AreNotEqual(first, next.I(AsoK.I_ENTRY_ID), "and the old core");
            next.StateFault = null;
            next.EventFault = null;
            Takeover(next);
            Until(() => AllOn(A), 60.0, "the marked entry plays");
            Assert.AreEqual(first, Auth.I(AsoK.I_ENTRY_ID));
            Assert.Contains(second, Auth.QueueIds());
            Holds(2);
        }

        [Test]
        public void InSyncClientsDoNotSeekOnTakeoverResumeOrSpeedChange()
        {
            Start(4);
            PlayAll(LONG);
            Run(20.0);
            double from = W.Now;
            Takeover(Viewer);
            Run(10.0);
            W.Freeze(Auth, 5.0);
            Run(20.0);
            Ok(Viewer, Viewer.SetSpeed(1.25));
            Run(20.0);
            Assert.AreEqual(0, Seeks(from));
            Holds(7, 16);
        }

        [Test]
        public void ClientThatObservesLiveMediaNeverSeeksOrHolds()
        {
            Start(3);
            PlayAll(DVR);
            Run(60.0);
            Assert.AreEqual(0, Seeks(0.0));
            foreach (SimClient c in W.Clients)
            {
                Assert.AreNotEqual(0, c.I(AsoK.I_LOCAL_LIVE));
                Assert.AreEqual(0, c.Backend.HoldPauses);
                Assert.Greater(c.Backend.Time(), 80.0, "at the live edge, not at the shared position");
            }
            Holds(17);
        }

        [Test]
        public void LateDurationSampleDoesNotMakeAFileLookLive()
        {
            Start(3);
            W.Media[A].DurationDelay = 0.3;
            W.Media[A].PositionAtReady = 0.0;
            PlayAll(A);
            Run(AsoK.DEF_DURATION_OWNER_WAIT + 12.0);
            Assert.AreEqual(120.0, Auth.D(AsoK.D_DURATION), 0.01);
            foreach (SimClient c in W.Clients)
            {
                Assert.AreEqual(0, c.I(AsoK.I_LOCAL_LIVE));
                Assert.AreEqual(120000, c.I(AsoK.I_REPORT_VALUE));
            }
        }

        [Test]
        public void SpeedAndLoopFlagReachAJoinerThatLoadsFromItsFirstCore()
        {
            Start(2);
            UseBackend(AsoK.BACKEND_AVPRO);
            PlayAll(LONG);
            Ok(Auth, Auth.SetSpeed(1.5));
            Ok(Auth, Auth.SetRepeat(AsoK.REPEAT_ONE));
            Until(() => AllOn(LONG), 30.0, "everyone reloaded at the new speed");
            SimClient joiner = W.Join();
            Until(() => joiner.LocalState == AsoK.L_PLAYING, 20.0, "the joiner plays");
            Assert.AreEqual(1.5, joiner.Backend.Rate);
            Assert.IsTrue(joiner.Backend.Loop);
            Assert.AreEqual(1, joiner.Backend.Loads.Count);
            double landed = W.Now + 5.0;
            Run(120.0);
            Assert.AreEqual(0, joiner.Backend.SeeksSince(landed));
            Holds(7, 16);
        }

        [Test]
        public void ClientWithOnlyTheCoreSerialisesNothing()
        {
            Start(3);
            PlayAll(LONG);
            int entry = Enqueue(Viewer, B);
            SimClient partial = JoinWithout(AsoK.SYNC_QUEUE | AsoK.SYNC_HISTORY);
            partial.EventFault = name => name == "NetBeat" ? -1.0 : 0.0;
            Run(3.0);
            Assert.IsFalse(partial.HasState);
            W.Net.ForcedNextOwner = partial.Id;
            W.Leave(Auth);
            Until(() => W.Authority() != null, 45.0, "a client with all three objects takes over");
            Assert.AreNotSame(partial, Auth);
            Assert.AreEqual(0, Serials(partial));
            Assert.Greater(partial.Trace.HollowBeats, 0, "it announced that it holds no state");
            Assert.Contains(entry, Auth.QueueIds());
            Holds(2, 22);
        }

        [Test]
        public void PrivatePauseIsNotAStallAndPrivateViewersFollowMediaChanges()
        {
            Start(3);
            PlayAll(LONG);
            SimClient own = Viewer;
            own.User(AsoK.USER_FOLLOW, 0);
            own.User(AsoK.USER_LOCAL_PAUSE, 1);
            int reports = own.Trace.Reports.Count;
            Run(60.0);
            Assert.AreEqual(AsoK.L_HOLD, own.LocalState);
            Assert.AreEqual(1, own.Backend.Loads.Count);
            Assert.AreEqual(AsoK.REP_READY, own.I(AsoK.I_REPORT_STATE));
            Assert.LessOrEqual(own.Trace.Reports.Count - reports, 3, "only the refresh");
            Auth.PlayUrl(A);
            Until(() => own.LocalState == AsoK.L_PLAYING && own.Backend.Url == A, 20.0, "the private viewer plays the new media");
            Assert.AreEqual(AsoK.REP_READY, own.I(AsoK.I_REPORT_STATE));
            Holds(21);
        }

        [Test]
        public void LocalEndInsideALoopDoesNotParkTheClient()
        {
            Start(3);
            W.Media[SHORT].LoopSupported = false;
            Ok(Auth, Auth.SetRepeat(AsoK.REPEAT_ONE));
            int media = PlayAll(SHORT), next = Queued(B);
            for (int pass = 0; pass < 5; pass++)
            {
                Run(20.0);
                foreach (SimClient c in W.Clients) Assert.AreEqual(AsoK.L_PLAYING, c.LocalState, "client " + c.Id + " in pass " + pass);
            }
            NoAdvance(media, next);
            Assert.AreEqual(0, Tallies()[4]);
            Holds(8, 18);
        }

        [Test]
        public void SetABWithThePositionOutsideMovesTheAnchorIntoTheRange()
        {
            Start(3);
            PlayAll(LONG);
            Run(60.0);
            Ok(Viewer, Viewer.SetAB(10.0, 20.0));
            Assert.AreEqual(10.0, Auth.D(AsoK.D_ANCHOR_MEDIA), 1e-6);
            Assert.AreEqual(AsoK.DEF_DISC_LEAD, Auth.D(AsoK.D_START_DELAY), 1e-6);
            Ok(Viewer, Viewer.SetAB(5.0, 9000.0));
            Assert.AreEqual(600.0, Auth.D(AsoK.D_AB_END), 0.01, "B is clamped to the known end");
            Holds(18);
        }

        [Test]
        public void DurationChangeUnderRepeatOneMovesNobody()
        {
            Start(3);
            Ok(Auth, Auth.SetRepeat(AsoK.REPEAT_ONE));
            PlayAll(SHORT);
            Run(50.0 * 20.0 + 7.0);
            double before = AsoSync.SharedTarget(Auth.Bag);
            double from = W.Now;
            W.Media[SHORT].Duration = 20.03;
            // The shared duration follows the authority's own file unless a group disagrees by more than 2 s, so the authority reloads.
            SimClient reloading = Auth;
            reloading.User(AsoK.USER_RELOAD);
            Until(() => Math.Abs(Auth.D(AsoK.D_DURATION) - 20.03) < 0.001, 30.0, "the longer duration is adopted");
            double moved = AsoSync.Err(Auth.Bag, AsoSync.SharedTarget(Auth.Bag), before + (W.Now - from));
            Assert.Less(Math.Abs(moved), 1.0, "not fifty loops times 30 ms");
            Run(20.0);
            foreach (SimClient c in W.Clients)
            {
                if (c != reloading) Assert.AreEqual(0, c.Backend.SeeksSince(from), "client " + c.Id);
            }
            Holds(19);
        }

        [Test]
        public void NoEndWithZeroVotesAndZeroReadyClients()
        {
            Start(3);
            W.Media[A].LoadDelay = 25.0;
            Auth.PlayUrl(A);
            double asked = W.Now;
            int media = Auth.MediaId, next = Queued(B);
            // The load takes 25 s from the slot grant, and the enqueue is confirmed a second or two after it was asked.
            while (W.Now - asked < 24.0)
            {
                Run(1.0);
                Assert.AreEqual(media, Auth.MediaId);
                Waits(next);
                Assert.AreEqual(AsoK.PHASE_LOADING, Auth.Phase);
                Assert.IsFalse(AsoGate.EndVotes(Auth.Bag));
            }
            Until(() => AllOn(A), 15.0, "the slow load plays");
        }

        [Test]
        public void ResendThatFellOutOfTheTableIsNotAppliedAgain()
        {
            Start(3);
            PlayAll(LONG);
            SimClient viewer = Viewer;
            int[] a = new int[4];
            object[] o = new object[5];
            SimClient auth = Auth;
            Ok(viewer, viewer.Seek(100.0));
            int first = viewer.Trace.Requests[viewer.Trace.Requests.Count - 1].ReqId;
            // More than THROTTLE_COUNT requests inside THROTTLE_WINDOW would be refused as RES_RATE_LIMITED.
            for (int i = 0; i < AsoK.DEDUPE_RING + 2; i++)
            {
                Ok(viewer, viewer.SetTitle("title " + i));
                Run(0.6);
            }
            Run(2.0);
            int disc = auth.I(AsoK.I_DISC_SEQ);
            int acks = auth.Trace.Acks.Count;
            auth.OnRequest(viewer.Id, AsoK.REQ_SEEK, first, a, 100.0, 0.0, o);
            Assert.AreEqual(disc, auth.I(AsoK.I_DISC_SEQ));
            Assert.AreEqual(acks + 1, auth.Trace.Acks.Count);
            Assert.AreEqual(AsoK.RES_STALE, auth.Trace.Acks[acks][2]);
        }

        [Test]
        public void SubtitleAddAndRemoveAreIdempotent()
        {
            Start(3);
            PlayAll(LONG);
            SimClient viewer = Viewer;
            Ok(viewer, viewer.AddSubtitle("https://subs.example/en.vtt", "en"));
            // The authority answers RES_DUPLICATE, which the requester reports as success.
            int again = viewer.AddSubtitle("https://subs.example/en.vtt", "en");
            Ok(viewer, again);
            Assert.IsTrue(Auth.Trace.Acks.Exists(k => k[0] == viewer.Id && k[1] == again && k[2] == AsoK.RES_DUPLICATE));
            Ok(viewer, viewer.AddSubtitle("https://subs.example/ja.vtt", "ja"));
            Run(2.0);
            Assert.AreEqual(2, ((VRC.SDKBase.VRCUrl[])Auth.Bag[AsoK.BAG_SUB_URL]).Length);
            int stale = viewer.RemoveSubtitle(0);
            Ok(viewer, stale);
            Run(2.0);
            int hash = AsoUrl.Hash("https://subs.example/en.vtt");
            Auth.OnRequest(viewer.Id, AsoK.REQ_REMOVE_SUBTITLE, 900, new[] { Auth.MediaId, 0, hash, 0 }, 0.0, 0.0, new object[5]);
            VRC.SDKBase.VRCUrl[] left = (VRC.SDKBase.VRCUrl[])Auth.Bag[AsoK.BAG_SUB_URL];
            Assert.AreEqual(1, left.Length, "the track that moved to index 0 was not removed by the repeat");
            Assert.AreEqual("https://subs.example/ja.vtt", left[0].Get());
        }

        [Test]
        public void OwnersOwnRequestWaitsUntilItActs()
        {
            SimWorld world = new SimWorld(SimProfile.Ordered(), 1);
            SimScript.Catalog(world);
            W = world;
            Check = new SimChecker(world);
            SimClient solo = world.Join();
            P = new[] { solo };
            Run(0.2);
            Assert.AreNotEqual(AsoK.R_AUTHORITY, solo.Role);
            int reqId = solo.PlayUrl(A);
            Assert.Greater(reqId, 0);
            Run(1.0);
            Assert.AreEqual(0, solo.Trace.RequestsSent, "nothing goes on the wire for an owner");
            Assert.AreEqual(0, solo.Trace.ResultsOf(reqId).Count);
            Ok(solo, reqId, AsoK.DEF_SETTLE_FALLBACK + AsoK.DEF_CLAIM_CONFIRM + 4.0);
            Until(() => AllOn(A), 15.0, "the request was applied");
            Holds(13);
        }

        [TestCase(AsoK.EV_SLOT_GRANTED, -1)]
        [TestCase(AsoK.EV_BACKEND_READY, -1)]
        [TestCase(AsoK.EV_TIMER, AsoK.T_HOLD)]
        [TestCase(AsoK.EV_TIMER, AsoK.T_TICK)]
        public void OneLostLocalEventBlocksNothing(int ev, int arg)
        {
            Start(3);
            SimClient unlucky = Viewer;
            unlucky.DropNext(ev, arg);
            Auth.PlayUrl(A);
            Until(() => AllOn(A), AsoK.DEF_LOAD_TIMEOUT + AsoK.DEF_SLOT_WATCHDOG + 30.0, "the client recovers by a watchdog");
            Assert.AreEqual(1, unlucky.Trace.DroppedLocal);
            Holds(20);
        }

        [Test]
        public void LostEndReportsAreRepeated()
        {
            Start(3);
            W.Media[SHORT].DurationDelay = 1000.0;
            PlayAll(SHORT);
            int next = Queued(B);
            SimClient auth = Auth, viewer = Viewer;
            Assert.IsTrue(W.RunUntil(() => viewer.I(AsoK.I_REPORT_STATE) == AsoK.REP_ENDED, 40.0, 0.005));
            auth.EventFault = Faults("NetReport", 2, -1.0);
            Run(1.0);
            Assert.AreNotEqual(next, auth.I(AsoK.I_ENTRY_ID), "one vote of three, and the clock cannot end an unknown duration");
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, 3.0 * AsoK.DEF_REPORT_REPEAT + 3.0, "the end reports arrive on their repeat");
        }

        [Test]
        public void LostReadyReportIsRefreshed()
        {
            Start(3);
            PlayAll(LONG);
            SimClient auth = Auth, viewer = Viewer;
            viewer.User(AsoK.USER_RELOAD);
            Until(() => Tallies()[1] == 2, 10.0, "the reload is tallied");
            bool losing = true;
            auth.EventFault = name => name == "NetReport" && losing ? -1.0 : 0.0;
            Until(() => viewer.LocalState == AsoK.L_PLAYING, 30.0, "the viewer plays again");
            Run(1.0);
            losing = false;
            Assert.AreEqual(2, Tallies()[1], "its ready report was lost, and nothing waits for it");
            Until(() => Tallies()[1] == 3, 1.25 * AsoK.DEF_REPORT_REFRESH + 3.0, "the refresh brings the tally up to date");
            Quiet(24);
        }

        [Test]
        public void ViewersThatPlayOnThroughANewStartAreCountedAgain()
        {
            Start(3);
            PlayAll(LONG);
            SimClient auth = Auth;
            Until(() => Tallies()[1] == 3, 5.0, "everyone is tallied");
            // Only the authority's backend takes a new speed with a load: it holds a new start and forgets who was ready.
            auth.Backend.FixedRateKinds = 1 << auth.Backend.Kind;
            foreach (SimClient viewer in Viewers) Assert.IsFalse(viewer.Backend.SpeedNeedsReload);
            double from = W.Now;
            bool losing = true;
            auth.EventFault = name => name == "NetReport" && losing ? -1.0 : 0.0;
            Ok(Viewer, Viewer.SetSpeed(1.5));
            Assert.AreEqual(AsoK.PHASE_LOADING, auth.Phase);
            Until(() => auth.Phase == AsoK.PHASE_PLAYING, 15.0, "the authority loaded again and the start is pulled in");
            losing = false;
            Assert.AreEqual(1, Tallies()[1], "what the viewers reported while the start was pending was lost");
            Until(() => Tallies()[1] == 3, 3.0, "a viewer that needs no new load reports for the new start");
            Assert.AreEqual(1, Loads(from), "only the authority loaded again");
            Quiet(24);
        }

        [Test]
        public void HollowBeatResetsNobody()
        {
            Start(3);
            PlayAll(LONG);
            Run(10.0);
            SimClient auth = Auth;
            int seq = auth.I(AsoK.I_AUTH_SEQ);
            double became = auth.D(AsoK.D_BECAME_AT);
            for (int i = 0; i < 10; i++)
            {
                auth.Net(AsoK.EV_NET_BEAT, Viewer.Id);
                Run(1.0);
            }
            Assert.AreEqual(seq, auth.I(AsoK.I_AUTH_SEQ));
            Assert.AreEqual(became, auth.D(AsoK.D_BECAME_AT));
            Assert.AreEqual(AsoK.R_AUTHORITY, auth.Role);
            Assert.AreEqual(3, Tallies()[1]);
            Holds(14);
        }

        [Test]
        public void ShortHitchWhileIdleIsNotAFreeze()
        {
            Start(2);
            SimClient auth = Auth;
            int seq = auth.I(AsoK.I_AUTH_SEQ);
            W.Freeze(auth, 1.0);
            Run(1.05);
            Assert.AreEqual(AsoK.R_AUTHORITY, auth.Role);
            Assert.AreEqual(seq, auth.I(AsoK.I_AUTH_SEQ));
            double asked = W.Now;
            int reqId = Viewer.PlayUrl(A);
            Ok(Viewer, reqId, 2.5);
            Assert.Less(W.Now - asked, AsoK.DEF_TICK_IDLE + 0.5);
        }

        [Test]
        public void CandidateWhoseTakeNeverResolvesChangesNothing()
        {
            Start(4, SimProfile.HungNever());
            PlayAll(SHORT);
            int entry = Enqueue(Viewer, A);
            SimClient hung = Auth;
            int media = hung.MediaId;
            W.Freeze(hung, 120.0);
            Run(100.0);
            foreach (SimClient c in W.Clients)
            {
                if (c == hung) continue;
                Assert.AreEqual(media, c.MediaId, "client " + c.Id + " advanced a private copy");
                Assert.Contains(entry, c.QueueIds());
                Assert.IsFalse(c.Acting);
            }
            Holds(14, 25);
        }

        [Test]
        public void ClientThatPlaysWhenTheStartIsExtendedReturnsToItsHold()
        {
            Start(3);
            W.Media[A].LoadDelay = 14.0;
            SimClient early = Viewer;
            early.Backend.Overrides[A] = new SimMedia { LoadDelay = 9.2 };
            SimClient auth = Auth;
            auth.EventFault = name => name == "NetReport" ? 4.0 : 0.0;
            auth.PlayUrl(A);
            Until(() => early.LocalState == AsoK.L_PLAYING, 12.0, "the deadline passes for the early client");
            double tol = early.D(AsoK.D_TOL);
            Until(() => early.LocalState == AsoK.L_HOLD, 3.0 * Tick + 1.0, "it returns to its hold after the start was extended");
            Assert.LessOrEqual(early.D(AsoK.D_TOL), Math.Max(tol, AsoK.DEF_TOL_UNITY), "its tolerance is not widened");
            auth.EventFault = null;
            Until(() => AllOn(A), 30.0, "everyone plays");
            Holds(7);
        }

        [TestCase(-1)]
        [TestCase(999)]
        public void OwnerThatIsNoValidPlayerHaltsNothing(int ownerId)
        {
            Start(3);
            PlayAll(LONG);
            SimClient viewer = Viewer;
            viewer.OwnerView = ownerId;
            Run(3.0);
            Assert.AreEqual(AsoK.R_VIEWER, viewer.Role);
            Assert.AreNotEqual(AsoK.NO_TIME, viewer.D(AsoK.D_OWNER_MISSING_SINCE), "the owner-missing hold started");
            viewer.OwnerView = W.Net.TrueOwner;
            Run(3.0);
            Assert.AreEqual(0, viewer.Trace.Count(AsoK.CMD_TAKE_OWNERSHIP));
            Holds(23);
        }

        [Test]
        public void ReadyClientsThatAllReloadDoNotLowerTheDuration()
        {
            Start(3);
            Auth.Backend.Overrides[LONG] = SimMedia.File(30.0);
            PlayAll(LONG);
            Run(AsoK.DEF_DURATION_OWNER_WAIT + 2.0);
            Assert.AreEqual(600.0, Auth.D(AsoK.D_DURATION), 0.01);
            foreach (SimClient viewer in Viewers) viewer.User(AsoK.USER_RELOAD);
            double until = W.Now + 8.0;
            while (W.Now < until)
            {
                Run(0.25);
                Assert.AreEqual(600.0, Auth.D(AsoK.D_DURATION), 0.01, "the authority's short file alone lowers nothing");
            }
            Holds(19);
        }
    }
}
