using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoSyncUserTests
    {
        private static SyncRig Client(int local)
        {
            return new SyncRig().Media(AsoK.PHASE_PLAYING).At(100.0).Loaded(local, 600.0, 100.0);
        }

        private static void User(SyncRig r, int kind, int intValue, double floatValue)
        {
            r.Step();
            AsoSync.OnUser(r.Bag, kind, intValue, floatValue);
        }

        [TestCase(1.5, 1.5)]
        [TestCase(-2.0, -2.0)]
        [TestCase(7.0, 5.0)]
        [TestCase(-9.0, -5.0)]
        [TestCase(0.0, 0.0)]
        public void TheOffsetIsClampedAndAppliedAtOnce(double value, double stored)
        {
            SyncRig r = Client(AsoK.L_PLAYING);
            r.D[AsoK.D_USER_OFFSET] = 0.3;
            User(r, AsoK.USER_OFFSET, 0, value);
            Assert.AreEqual(stored, r.D[AsoK.D_USER_OFFSET]);
            Assert.AreEqual(System.Math.Abs(stored) > 0.1, r.Sought);
            if (r.Sought) Assert.AreEqual(100.0 + stored, r.SeekTarget, 1e-9);
        }

        [Test]
        public void ANonFiniteOffsetIsIgnored()
        {
            SyncRig r = Client(AsoK.L_PLAYING);
            r.D[AsoK.D_USER_OFFSET] = 0.3;
            User(r, AsoK.USER_OFFSET, 0, double.NaN);
            User(r, AsoK.USER_OFFSET, 0, double.PositiveInfinity);
            Assert.AreEqual(0.3, r.D[AsoK.D_USER_OFFSET]);
        }

        [Test]
        public void AnOffsetWithoutLoadedMediaIsOnlyStored()
        {
            SyncRig r = Client(AsoK.L_WAIT_SLOT);
            User(r, AsoK.USER_OFFSET, 0, 2.0);
            Assert.AreEqual(2.0, r.D[AsoK.D_USER_OFFSET]);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, r.Local);
            Assert.IsFalse(r.Sought);
        }

        [Test]
        public void ResyncReappliesTheAnchorWithTheTightToleranceAndClearsGaveUp()
        {
            SyncRig r = Client(AsoK.L_PLAYING);
            r.D[AsoK.D_SAMPLE_POS] = 100.2;
            r.D[AsoK.D_TOL] = 5.0;
            r.I[AsoK.I_SYNC_GAVE_UP] = 1;
            User(r, AsoK.USER_RESYNC, 0, 0.0);
            Assert.IsTrue(r.Sought);
            Assert.AreEqual(100.0, r.SeekTarget, 1e-9);
            Assert.AreEqual(0, r.I[AsoK.I_SYNC_GAVE_UP]);
        }

        [Test]
        public void ReloadRearmsTheBudgetAndForgetsTheDeadUrl()
        {
            SyncRig r = Client(AsoK.L_STOPPED);
            r.I[AsoK.I_ATTEMPT] = 4;
            r.I[AsoK.I_STALL_COUNT] = 2;
            r.I[AsoK.I_RATE_LIMITED_RUN] = 3;
            r.I[AsoK.I_SYNC_GAVE_UP] = 1;
            r.I[AsoK.I_URL_HASH] = 4242;
            AsoRetry.RememberDead(r.Bag, 4242);
            AsoRetry.RememberDead(r.Bag, 77);
            User(r, AsoK.USER_RELOAD, 0, 0.0);
            Assert.AreEqual(1, r.I[AsoK.I_ATTEMPT]);
            Assert.AreEqual(0, r.I[AsoK.I_STALL_COUNT]);
            Assert.AreEqual(0, r.I[AsoK.I_RATE_LIMITED_RUN]);
            Assert.AreEqual(0, r.I[AsoK.I_SYNC_GAVE_UP]);
            Assert.IsFalse(AsoRetry.IsKnownDead(r.Bag, 4242));
            Assert.IsTrue(AsoRetry.IsKnownDead(r.Bag, 77));
            Assert.AreEqual(AsoK.L_WAIT_SLOT, r.Local);
            r.ExpectI(AsoK.CMD_LOAD_REQUEST, AsoK.PRIO_USER);
        }

        [Test]
        public void ReloadDoesNotLoadMediaNobodyWants()
        {
            SyncRig r = Client(AsoK.L_ENDED);
            r.I[AsoK.I_PHASE] = AsoK.PHASE_ENDED;
            User(r, AsoK.USER_RELOAD, 0, 0.0);
            Assert.AreEqual(AsoK.L_ENDED, r.Local);
            r.ExpectNone(AsoK.CMD_LOAD_REQUEST);
        }

        [TestCase(AsoK.USER_BACKEND, AsoK.BACKEND_AVPRO, 0.0, AsoK.I_LOCAL_BACKEND, AsoK.BACKEND_AVPRO)]
        [TestCase(AsoK.USER_URL_CHOICE, AsoK.URL_ALT, 0.0, AsoK.I_URL_CHOICE, AsoK.URL_ALT)]
        public void AViewerChoiceIsStoredAndReloadsWhatIsLoaded(int kind, int intValue, double floatValue, int slot, int stored)
        {
            SyncRig r = Client(AsoK.L_PLAYING);
            User(r, kind, intValue, floatValue);
            Assert.AreEqual(stored, r.I[slot]);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, r.Local);
            r.ExpectI(AsoK.CMD_LOAD_REQUEST, AsoK.PRIO_USER);
        }

        [TestCase(720, 1.0, 1)]
        [TestCase(1080, 0.0, 0)]
        public void AVariantIsStoredAndLoadedOnceTheViewerSettles(int resolution, double lowLatency, int stored)
        {
            SyncRig r = Client(AsoK.L_PLAYING);
            r.I[AsoK.I_VARIANT_LOWLAT] = 1 - stored;
            User(r, AsoK.USER_VARIANT, 480, lowLatency);
            User(r, AsoK.USER_VARIANT, resolution, lowLatency);
            Assert.AreEqual(resolution, r.I[AsoK.I_VARIANT_RES]);
            Assert.AreEqual(stored, r.I[AsoK.I_VARIANT_LOWLAT]);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            r.ExpectNone(AsoK.CMD_LOAD_REQUEST);
            r.ExpectTimer(AsoK.T_SPEED, 1.0);
            AsoLoad.OnSpeedTimer(r.Bag);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, r.Local);
            r.ExpectI(AsoK.CMD_LOAD_REQUEST, AsoK.PRIO_USER);
        }

        [Test]
        public void AVariantChosenDuringALoadRestartsThatLoad()
        {
            SyncRig r = Client(AsoK.L_LOADING);
            User(r, AsoK.USER_VARIANT, 720, 0.0);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, r.Local);
            r.ExpectI(AsoK.CMD_LOAD_REQUEST, AsoK.PRIO_USER);
        }

        [Test]
        public void AViewerChoiceDoesNotStartALoadByItself()
        {
            SyncRig r = Client(AsoK.L_NONE);
            User(r, AsoK.USER_BACKEND, AsoK.BACKEND_UNITY, 0.0);
            Assert.AreEqual(AsoK.L_NONE, r.Local);
            r.ExpectNone(AsoK.CMD_LOAD_REQUEST);
        }

        [TestCase(AsoK.USER_BACKEND, AsoK.BACKEND_UNITY, AsoK.L_STOPPED)]
        [TestCase(AsoK.USER_URL_CHOICE, AsoK.URL_ALT, AsoK.L_STOPPED)]
        [TestCase(AsoK.USER_BACKEND, AsoK.BACKEND_UNITY, AsoK.L_RETRY_WAIT)]
        public void AViewerChoiceAfterAFailureLoadsWithAWholePlan(int kind, int intValue, int local)
        {
            SyncRig r = Client(local);
            r.I[AsoK.I_ATTEMPT] = 4;
            User(r, kind, intValue, 0.0);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, r.Local);
            Assert.AreEqual(1, r.I[AsoK.I_ATTEMPT]);
            r.ExpectI(AsoK.CMD_LOAD_REQUEST, AsoK.PRIO_USER);
        }

        [TestCase(AsoK.L_PLAYING, 1, 0, true)]
        [TestCase(AsoK.L_PLAYING, 0, 0, false, Description = "a viewer who does not follow")]
        [TestCase(AsoK.L_HOLD, 1, AsoK.F_PAUSED, false, Description = "the resume loads it at the live edge anyway")]
        [TestCase(AsoK.L_LOADING, 1, 0, false, Description = "a load is already under way")]
        public void ResyncOfAStreamLoadsItAgain(int local, int follow, int flags, bool loads)
        {
            SyncRig r = Client(local);
            r.I[AsoK.I_FLAGS] |= flags;
            r.D[AsoK.D_DURATION] = -1.0;
            r.I[AsoK.I_FOLLOW_SHARED] = follow;
            User(r, AsoK.USER_RESYNC, 0, 0.0);
            if (loads) r.ExpectI(AsoK.CMD_LOAD_REQUEST, AsoK.PRIO_USER);
            else r.ExpectNone(AsoK.CMD_LOAD_REQUEST);
        }

        [TestCase(AsoK.L_WAIT_SLOT)]
        [TestCase(AsoK.L_LOADING)]
        [TestCase(AsoK.L_PLAYING)]
        [TestCase(AsoK.L_RETRY_WAIT)]
        [TestCase(AsoK.L_STOPPED)]
        public void AViewerWhoGoesAwayUnloadsAndLoadsAgainOnTheReturn(int local)
        {
            SyncRig r = Client(local);
            User(r, AsoK.USER_AWAY, 1, 0.0);
            Assert.AreEqual(AsoK.L_NONE, r.Local);
            Assert.AreEqual(AsoK.OUT_STANDBY, r.I[AsoK.I_OUT_STATE]);
            Assert.AreEqual(AsoK.REP_AWAY, r.I[AsoK.I_REPORT_STATE]);
            r.Expect(AsoK.CMD_LOAD_CANCEL);
            r.Expect(AsoK.CMD_BACKEND_STOP);
            r.ExpectNone(AsoK.CMD_LOAD_REQUEST);
            foreach (int kind in new[] { AsoK.USER_RELOAD, AsoK.USER_RESYNC, AsoK.USER_BACKEND })
            {
                User(r, kind, 1, 0.0);
                Assert.AreEqual(AsoK.L_NONE, r.Local, "kind " + kind);
                r.ExpectNone(AsoK.CMD_LOAD_REQUEST);
            }
            User(r, AsoK.USER_AWAY, 0, 0.0);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, r.Local);
            Assert.AreEqual(AsoK.REP_TRYING, r.I[AsoK.I_REPORT_STATE]);
        }

        [TestCase(AsoK.L_PLAYING, 0)]
        [TestCase(AsoK.L_HOLD, 1)]
        [TestCase(AsoK.L_ENDED, 0)]
        public void LeavingSharedPlaybackContinuesWhatIsOnScreen(int local, int localPaused)
        {
            SyncRig r = Client(local);
            User(r, AsoK.USER_FOLLOW, 0, 0.0);
            Assert.AreEqual(0, r.I[AsoK.I_FOLLOW_SHARED]);
            Assert.AreEqual(localPaused, r.I[AsoK.I_LOCAL_PAUSED]);
            Assert.AreEqual(local, r.Local);
            Assert.IsFalse(r.Sought);
            r.ExpectNone(AsoK.CMD_BACKEND_PLAY);
            r.ExpectNone(AsoK.CMD_BACKEND_PAUSE);
        }

        [Test]
        public void ReturningToSharedPlaybackGoesBackToTheClock()
        {
            SyncRig r = Client(AsoK.L_HOLD);
            r.I[AsoK.I_FOLLOW_SHARED] = 0;
            r.I[AsoK.I_LOCAL_PAUSED] = 1;
            r.D[AsoK.D_SAMPLE_POS] = 30.0;
            User(r, AsoK.USER_FOLLOW, 1, 0.0);
            Assert.AreEqual(1, r.I[AsoK.I_FOLLOW_SHARED]);
            Assert.AreEqual(0, r.I[AsoK.I_LOCAL_PAUSED]);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.IsTrue(r.Sought);
            Assert.AreEqual(100.0, r.SeekTarget, 1e-9);
        }

        [TestCase(1)]
        [TestCase(0)]
        public void SettingTheFollowSwitchToItsValueChangesNothing(int value)
        {
            SyncRig r = Client(AsoK.L_HOLD);
            r.I[AsoK.I_FOLLOW_SHARED] = value;
            r.I[AsoK.I_LOCAL_PAUSED] = 1 - value;
            User(r, AsoK.USER_FOLLOW, value, 0.0);
            Assert.AreEqual(1 - value, r.I[AsoK.I_LOCAL_PAUSED]);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            Assert.IsFalse(r.Sought);
        }

        [Test]
        public void APrivatePauseIsAHoldAndIsNeverReadAsAStall()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.D[AsoK.D_DURATION] = 14400.0;
            r.At(100.0).Loaded(AsoK.L_PLAYING, 14400.0, 100.0);
            User(r, AsoK.USER_FOLLOW, 0, 0.0);
            User(r, AsoK.USER_LOCAL_PAUSE, 1, 0.0);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            Assert.AreEqual(1, r.I[AsoK.I_LOCAL_PAUSED]);
            r.Expect(AsoK.CMD_BACKEND_PAUSE);
            for (int i = 0; i < 7200; i++)
            {
                r.Advance(0.5);
                r.Step();
                AsoSync.Watchdogs(r.Bag);
                AsoSync.LocalPlayback(r.Bag);
            }
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            Assert.AreEqual(AsoK.NO_TIME, r.D[AsoK.D_BUFFER_SINCE]);
            Assert.IsFalse(r.Sought);
            r.ExpectReport(AsoK.REP_READY);
            User(r, AsoK.USER_LOCAL_PAUSE, 0, 0.0);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.AreEqual(0, r.I[AsoK.I_LOCAL_PAUSED]);
            Assert.AreEqual(AsoK.NO_TIME, r.D[AsoK.D_BUFFER_SINCE]);
            Assert.AreEqual(r.D[AsoK.D_SAMPLE_POS], r.D[AsoK.D_LAST_POS]);
            r.Expect(AsoK.CMD_BACKEND_PLAY);
        }

        [TestCase(true, AsoK.L_PLAYING, false)]
        [TestCase(false, AsoK.L_ENDED, false)]
        [TestCase(false, AsoK.L_LOADING, false)]
        [TestCase(false, AsoK.L_PLAYING, true)]
        [TestCase(false, AsoK.L_HOLD, true)]
        public void APrivatePauseNeedsPrivatePlaybackOfLoadedMedia(bool follows, int local, bool accepted)
        {
            SyncRig r = Client(local);
            r.I[AsoK.I_FOLLOW_SHARED] = follows ? 1 : 0;
            User(r, AsoK.USER_LOCAL_PAUSE, 1, 0.0);
            Assert.AreEqual(accepted ? 1 : 0, r.I[AsoK.I_LOCAL_PAUSED]);
            Assert.AreEqual(accepted ? AsoK.L_HOLD : local, r.Local);
        }

        [Test]
        public void APrivateSeekToTheEndCastsNoEndVote()
        {
            SyncRig r = Client(AsoK.L_PLAYING);
            User(r, AsoK.USER_FOLLOW, 0, 0.0);
            User(r, AsoK.USER_LOCAL_SEEK, 0, 900.0);
            Assert.IsTrue(r.Sought);
            Assert.AreEqual(599.75, r.SeekTarget, 1e-9);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            r.ExpectReport(AsoK.REP_READY);
        }

        [TestCase(false, AsoK.L_PLAYING)]
        [TestCase(true, AsoK.L_HOLD)]
        public void APrivateSeekFromTheEndPlaysOrHoldsAgain(bool localPaused, int expected)
        {
            SyncRig r = Client(AsoK.L_ENDED);
            r.I[AsoK.I_FOLLOW_SHARED] = 0;
            r.I[AsoK.I_LOCAL_PAUSED] = localPaused ? 1 : 0;
            User(r, AsoK.USER_LOCAL_SEEK, 0, 20.0);
            Assert.AreEqual(20.0, r.SeekTarget, 1e-9);
            Assert.AreEqual(expected, r.Local);
        }

        [TestCase(true, AsoK.L_PLAYING, 20.0, false)]
        [TestCase(false, AsoK.L_WAIT_SLOT, 20.0, false)]
        [TestCase(false, AsoK.L_PLAYING, double.NaN, false)]
        [TestCase(false, AsoK.L_HOLD, 20.0, true)]
        public void APrivateSeekNeedsPrivatePlaybackOfLoadedMedia(bool follows, int local, double value, bool accepted)
        {
            SyncRig r = Client(local);
            r.I[AsoK.I_FOLLOW_SHARED] = follows ? 1 : 0;
            User(r, AsoK.USER_LOCAL_SEEK, 0, value);
            Assert.AreEqual(accepted, r.Sought);
            Assert.AreEqual(local, r.Local);
        }

        [TestCase(90.0, 100.0, AsoK.L_PLAYING, false, false, AsoK.PHASE_PLAYING, true)]
        [TestCase(90.0, 89.8, AsoK.L_PLAYING, false, false, AsoK.PHASE_PLAYING, true)]
        [TestCase(90.0, 50.0, AsoK.L_ENDED, false, false, AsoK.PHASE_PLAYING, false)]
        [TestCase(90.0, 100.0, AsoK.L_PLAYING, true, false, AsoK.PHASE_PLAYING, false)]
        [TestCase(90.0, 100.0, AsoK.L_PLAYING, false, true, AsoK.PHASE_PLAYING, false)]
        [TestCase(90.0, 100.0, AsoK.L_PLAYING, false, false, AsoK.PHASE_ENDED, false)]
        [TestCase(0.0, 100.0, AsoK.L_ENDED, false, false, AsoK.PHASE_PLAYING, true)]
        [TestCase(0.0, 100.0, AsoK.L_PLAYING, false, false, AsoK.PHASE_PLAYING, false)]
        [TestCase(0.0, 100.0, AsoK.L_ENDED, false, true, AsoK.PHASE_PLAYING, false)]
        public void ThePrivateReportFollowsTheSharedClock(
            double localDuration, double raw, int local, bool paused, bool repeatOne, int phase, bool ended)
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(raw).Loaded(local, localDuration, 10.0);
            r.I[AsoK.I_FOLLOW_SHARED] = 0;
            if (paused)
            {
                r.Flag(AsoK.F_PAUSED, true);
                r.D[AsoK.D_ANCHOR_MEDIA] = raw;
            }
            if (repeatOne) r.Repeat(AsoK.REPEAT_ONE);
            r.I[AsoK.I_PHASE] = phase;
            if (phase != AsoK.PHASE_PLAYING) r.D[AsoK.D_ANCHOR_MEDIA] = raw;
            AsoSync.PrivateReport(r.Bag);
            Assert.AreEqual(ended ? AsoK.REP_ENDED : AsoK.REP_READY, r.I[AsoK.I_REPORT_STATE]);
        }

        [Test]
        public void APrivateViewerAtTheEndOfItsFileVotesOnceTheInstanceGetsThere()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(80.0).Loaded(AsoK.L_PLAYING, 90.0, 80.0);
            User(r, AsoK.USER_FOLLOW, 0, 0.0);
            User(r, AsoK.USER_LOCAL_SEEK, 0, 89.9);
            Assert.AreEqual(AsoK.REP_READY, r.I[AsoK.I_REPORT_STATE]);
            r.Advance(9.0);
            r.Step();
            AsoSync.LocalPlayback(r.Bag);
            Assert.AreEqual(AsoK.REP_READY, r.I[AsoK.I_REPORT_STATE]);
            r.Advance(1.0);
            r.Step();
            AsoSync.LocalPlayback(r.Bag);
            Assert.AreEqual(AsoK.REP_ENDED, r.I[AsoK.I_REPORT_STATE]);
        }

        [Test]
        public void AnUnknownKindIsIgnored()
        {
            SyncRig r = Client(AsoK.L_PLAYING);
            User(r, 0, 5, 5.0);
            User(r, 99, 5, 5.0);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.IsFalse(r.Sought);
        }
    }
}
