using System;
using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoSyncPlaybackTests
    {
        private const double Dt = 0.5;

        private static SyncRig Playing(double sharedPos)
        {
            return new SyncRig().Media(AsoK.PHASE_PLAYING).At(sharedPos).Loaded(AsoK.L_PLAYING, 600.0, sharedPos);
        }

        [Test]
        public void AnInSyncClientIsLeftAlone()
        {
            SyncRig r = Playing(100.0);
            for (int i = 0; i < 20; i++) r.Tick(Dt, i % 2 == 0 ? 0.2 : -0.2);
            Assert.AreEqual(0, r.Seeks);
            Assert.AreEqual(0, r.I[AsoK.I_OUT_TICKS]);
            Assert.AreEqual(0.25, r.Tol, 1e-9);
        }

        [Test]
        public void DriftNeedsTwoConsecutiveTicksBeforeASeek()
        {
            SyncRig r = Playing(100.0);
            r.D[AsoK.D_SEEK_LEAD] = 0.2;
            r.Tick(Dt, 1.0);
            Assert.AreEqual(1, r.I[AsoK.I_OUT_TICKS]);
            Assert.AreEqual(0, r.Seeks);
            r.Tick(Dt, 0.1);
            Assert.AreEqual(0, r.I[AsoK.I_OUT_TICKS], "an in-tolerance tick restarts the count");
            r.Tick(Dt, 1.0);
            Assert.AreEqual(0, r.Seeks);
            r.Tick(Dt, 1.0);
            Assert.AreEqual(1, r.Seeks);
            Assert.AreEqual(AsoSync.LocalTarget(r.Bag) + 0.2, r.SeekTarget, 1e-9);
            Assert.AreEqual(1, r.I[AsoK.I_DRIFT_SEEKS]);
            Assert.AreEqual(1, r.I[AsoK.I_LANDING_CHECK_PENDING]);
            r.ExpectI(AsoK.CMD_LOG, AsoK.LOG_INFO);
        }

        [Test]
        public void NoDriftCheckDuringTheSeekCooldown()
        {
            SyncRig r = Playing(100.0);
            r.Tick(Dt, 1.0);
            r.Tick(Dt, 1.0);
            Assert.AreEqual(1, r.Seeks);
            r.Tick(Dt, 1.0);
            r.Tick(Dt, 1.0);
            r.Tick(Dt, 1.0);
            Assert.AreEqual(1, r.Seeks);
            Assert.AreEqual(0, r.I[AsoK.I_OUT_TICKS]);
            Assert.AreEqual(1, r.I[AsoK.I_LANDING_CHECK_PENDING]);
        }

        [TestCase(false, 0.0, -0.4, 1.0, 0.4)]
        [TestCase(false, 0.2, 0.1, 1.0, 0.1)]
        [TestCase(false, 0.0, 0.4, 1.0, 0.0)]
        [TestCase(false, 0.0, -9.0, 1.0, 1.5)]
        [TestCase(false, 0.0, -0.4, 2.0, 0.2)]
        [TestCase(true, 0.0, -0.4, 1.0, 0.2)]
        [TestCase(true, 0.2, 0.2, 1.0, 0.1)]
        [TestCase(true, 1.4, -1.0, 1.0, 1.5)]
        [TestCase(true, 0.0, -0.4, 2.0, 0.1)]
        public void TheLandingCheckAdaptsTheSeekLead(bool learned, double lead, double landing, double speed, double expected)
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.D[AsoK.D_SPEED] = speed;
            r.At(100.0).Loaded(AsoK.L_PLAYING, 600.0, 100.0);
            r.D[AsoK.D_SEEK_LEAD] = lead;
            r.I[AsoK.I_LEAD_LEARNED] = learned ? 1 : 0;
            r.I[AsoK.I_LANDING_CHECK_PENDING] = 1;
            r.Tick(Dt, landing);
            Assert.AreEqual(expected, r.D[AsoK.D_SEEK_LEAD], 1e-9);
            Assert.AreEqual(0, r.I[AsoK.I_LANDING_CHECK_PENDING]);
            Assert.AreEqual(1, r.I[AsoK.I_LEAD_LEARNED]);
        }

        [TestCase(0.0, -0.6, 0.6)]
        [TestCase(1.0, -0.6, 1.0)]
        [TestCase(1.0, 0.2, 1.0)]
        public void ALandingAfterAHoldOnlyRaisesTheSeekLead(double lead, double landing, double expected)
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.At(-0.4).Loaded(AsoK.L_PLAYING, 600.0, 50.0);
            r.D[AsoK.D_SEEK_LEAD] = lead;
            AsoSync.ApplyDiscontinuity(r.Bag, 0.1, false);
            Assert.IsTrue(r.Sought);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            r.At(100.0).Loaded(AsoK.L_PLAYING, 600.0, 100.0);
            r.D[AsoK.D_SEEK_COOLDOWN_UNTIL] = 0.0;
            r.Tick(Dt, landing);
            Assert.AreEqual(expected, r.D[AsoK.D_SEEK_LEAD], 1e-9);
            Assert.AreEqual(0, r.I[AsoK.I_LEAD_LEARNED], "the next landing still shows the whole delay");
        }

        [Test]
        public void EachBackendKeepsItsOwnSeekLead()
        {
            SyncRig r = Playing(100.0);
            r.D[AsoK.D_SEEK_LEAD] = 0.9;
            AsoSync.SwapSeekLead(r.Bag);
            Assert.AreEqual(0.0, r.D[AsoK.D_SEEK_LEAD]);
            r.D[AsoK.D_SEEK_LEAD] = 0.2;
            AsoSync.SwapSeekLead(r.Bag);
            Assert.AreEqual(0.9, r.D[AsoK.D_SEEK_LEAD]);
            Assert.AreEqual(0.2, r.D[AsoK.D_OTHER_SEEK_LEAD]);
        }

        [Test]
        public void ALandingInsideTheToleranceClearsTheMissCount()
        {
            SyncRig r = Playing(100.0);
            r.I[AsoK.I_MISS_COUNT] = 2;
            r.I[AsoK.I_LANDING_CHECK_PENDING] = 1;
            r.Tick(Dt, 0.1);
            Assert.AreEqual(0, r.I[AsoK.I_MISS_COUNT]);
        }

        [Test]
        public void ThreeMissedLandingsWidenTheToleranceAndTheSeekingStops()
        {
            SyncRig r = Playing(100.0);
            for (int i = 0; i < 200; i++) r.Tick(Dt, 0.3);
            Assert.AreEqual(3, r.Seeks);
            Assert.AreEqual(0.5, r.Tol, 1e-9);
            Assert.AreEqual(0, r.I[AsoK.I_SYNC_GAVE_UP]);
        }

        [Test]
        public void AMissWidensToAtLeastOneAndAHalfTimesTheError()
        {
            SyncRig r = Playing(100.0);
            r.I[AsoK.I_MISS_COUNT] = 2;
            r.I[AsoK.I_LANDING_CHECK_PENDING] = 1;
            r.Tick(Dt, 0.8);
            Assert.AreEqual(1.2, r.Tol, 1e-9);
            Assert.AreEqual(0, r.I[AsoK.I_MISS_COUNT]);
            Assert.AreEqual(0, r.Seeks);
        }

        [Test]
        public void TheFourthCorrectiveSeekInAWindowWidensTheToleranceInstead()
        {
            SyncRig r = Playing(100.0);
            int seeks = 0;
            for (int i = 0; i < 60 && r.Tol < 0.3; i++)
            {
                // Each seek lands well, then the backend drifts off again.
                r.Tick(Dt, r.I[AsoK.I_LANDING_CHECK_PENDING] != 0 ? 0.0 : 0.4);
                seeks = r.Seeks;
            }
            Assert.AreEqual(3, seeks);
            Assert.AreEqual(0.5, r.Tol, 1e-9);
            Assert.AreEqual(0, r.I[AsoK.I_DRIFT_SEEKS]);
            for (int i = 0; i < 20; i++) r.Tick(Dt, 0.4);
            Assert.AreEqual(3, r.Seeks);
        }

        [Test]
        public void TheDriftWindowForgetsOldSeeks()
        {
            SyncRig r = Playing(100.0);
            r.I[AsoK.I_DRIFT_SEEKS] = 3;
            r.D[AsoK.D_DRIFT_WINDOW_START] = r.Now - 61.0;
            r.Tick(Dt, 1.0);
            r.Tick(Dt, 1.0);
            Assert.AreEqual(1, r.Seeks);
            Assert.AreEqual(1, r.I[AsoK.I_DRIFT_SEEKS]);
            Assert.AreEqual(0.25, r.Tol, 1e-9);
        }

        [Test]
        public void AFourthSeekStillHappensWhenTheWiderToleranceDoesNotCoverTheError()
        {
            SyncRig r = Playing(100.0);
            r.I[AsoK.I_DRIFT_SEEKS] = 3;
            r.D[AsoK.D_DRIFT_WINDOW_START] = r.Now;
            r.Tick(Dt, 1.0);
            r.Tick(Dt, 1.0);
            Assert.AreEqual(0.5, r.Tol, 1e-9);
            Assert.AreEqual(1, r.Seeks);
            Assert.AreEqual(0, r.I[AsoK.I_DRIFT_SEEKS]);
        }

        [Test]
        public void SeekingThatNeverConvergesGivesUp()
        {
            SyncRig r = Playing(100.0);
            int widenings = 0;
            double tol = r.Tol;
            for (int i = 0; i < 2000; i++)
            {
                r.Tick(Dt, 6.0);
                if (r.Tol != tol) widenings++;
                tol = r.Tol;
            }
            Assert.AreEqual(1, r.I[AsoK.I_SYNC_GAVE_UP]);
            Assert.AreEqual(5.0, r.Tol, 1e-9);
            Assert.LessOrEqual(widenings, 5);
            Assert.LessOrEqual(r.Seeks, 2 * AsoK.DEF_DRIFT_SEEK_MAX);
        }

        [Test]
        public void SeeksThatLandButAreNeededAgainAreBoundedPerTolerance()
        {
            SyncRig r = Playing(100.0);
            int widenings = 0;
            int seeksBefore = 0;
            double tol = r.Tol;
            for (int i = 0; i < 4000; i++)
            {
                r.Tick(Dt, r.I[AsoK.I_LANDING_CHECK_PENDING] != 0 ? 0.0 : 6.0);
                if (r.Tol == tol) continue;
                Assert.LessOrEqual(r.Seeks - seeksBefore, 2 * AsoK.DEF_DRIFT_SEEK_MAX);
                seeksBefore = r.Seeks;
                widenings++;
                tol = r.Tol;
            }
            Assert.AreEqual(5, widenings);
            Assert.AreEqual(1, r.I[AsoK.I_SYNC_GAVE_UP]);
            Assert.LessOrEqual(r.Seeks - seeksBefore, 2 * AsoK.DEF_DRIFT_SEEK_MAX);
            int total = r.Seeks;
            for (int i = 0; i < 200; i++) r.Tick(Dt, 6.0);
            Assert.AreEqual(total, r.Seeks, "a client that gave up stops correcting");
        }

        [TestCase(0.25, 0.0, true, 0.5, false)]
        [TestCase(0.25, 0.45, true, 0.5, false)]
        [TestCase(0.25, 1.2, true, 1.2, false)]
        [TestCase(0.25, 9.0, true, 5.0, false)]
        [TestCase(4.0, 0.0, true, 5.0, false)]
        [TestCase(5.0, 0.0, false, 5.0, true)]
        [TestCase(7.0, 0.0, false, 7.0, true)]
        public void Widen(double tol, double atLeast, bool widened, double after, bool gaveUp)
        {
            SyncRig r = Playing(100.0);
            r.D[AsoK.D_TOL] = tol;
            r.Mark();
            Assert.AreEqual(widened, AsoSync.Widen(r.Bag, atLeast));
            Assert.AreEqual(after, r.Tol, 1e-9);
            Assert.AreEqual(gaveUp ? 1 : 0, r.I[AsoK.I_SYNC_GAVE_UP]);
            if (gaveUp) r.ExpectI(AsoK.CMD_LOG, AsoK.LOG_WARN);
            else r.ExpectNone(AsoK.CMD_LOG);
        }

        [Test]
        public void TheToleranceDoublesAtMostFiveTimes()
        {
            SyncRig r = Playing(100.0);
            int n = 0;
            while (AsoSync.Widen(r.Bag, 0.0)) n++;
            Assert.AreEqual(5, n);
            Assert.AreEqual(5.0, r.Tol, 1e-9);
        }

        [Test]
        public void ABufferingClientIsNeverSoughtAndItsStallIsTimed()
        {
            SyncRig r = Playing(100.0);
            r.D[AsoK.D_HEALTHY_SINCE] = r.Now - 5.0;
            r.D[AsoK.D_LAST_POS] = r.D[AsoK.D_SAMPLE_POS];
            for (int i = 0; i < 10; i++)
            {
                r.Advance(Dt);
                r.Step();
                AsoSync.LocalPlayback(r.Bag);
            }
            Assert.IsFalse(r.Sought);
            Assert.AreEqual(0, r.I[AsoK.I_OUT_TICKS]);
            Assert.AreEqual(r.Now - 4.5, r.D[AsoK.D_BUFFER_SINCE], 1e-9);
            Assert.AreEqual(AsoK.NO_TIME, r.D[AsoK.D_HEALTHY_SINCE]);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            r.Tick(Dt, 0.0);
            Assert.AreEqual(AsoK.NO_TIME, r.D[AsoK.D_BUFFER_SINCE]);
            Assert.AreEqual(r.Now, r.D[AsoK.D_HEALTHY_SINCE]);
        }

        [Test]
        public void AStallLongerThanTheLimitFailsTheLoad()
        {
            SyncRig r = Playing(100.0);
            for (int i = 0; i < 40 && r.Local == AsoK.L_PLAYING; i++)
            {
                r.Advance(Dt);
                r.Step();
                AsoSync.LocalPlayback(r.Bag);
            }
            Assert.AreNotEqual(AsoK.L_PLAYING, r.Local);
            Assert.GreaterOrEqual(r.Now - 300.0, 15.0);
        }

        [Test]
        public void TheStallDetectorRunsForLiveMediaToo()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(100.0);
            r.Flag(AsoK.F_LIVE_HINT, true);
            r.Loaded(AsoK.L_PLAYING, 0.0, 50.0);
            r.I[AsoK.I_LOCAL_LIVE] = 1;
            r.Advance(Dt);
            r.D[AsoK.D_SAMPLE_POS] = 50.5;
            r.Step();
            AsoSync.LocalPlayback(r.Bag);
            Assert.AreEqual(AsoK.NO_TIME, r.D[AsoK.D_BUFFER_SINCE]);
            for (int i = 0; i < 3; i++)
            {
                r.Advance(Dt);
                r.Step();
                AsoSync.LocalPlayback(r.Bag);
            }
            Assert.AreEqual(r.Now - 1.0, r.D[AsoK.D_BUFFER_SINCE], 1e-9);
            Assert.IsFalse(r.Sought);
        }

        [Test]
        public void ABackendWithoutAPositionIsJudgedByItsPlayingFlag()
        {
            SyncRig r = Playing(100.0);
            r.D[AsoK.D_SAMPLE_POS] = double.NaN;
            r.Advance(Dt);
            r.Step();
            AsoSync.LocalPlayback(r.Bag);
            Assert.AreEqual(AsoK.NO_TIME, r.D[AsoK.D_BUFFER_SINCE]);
            Assert.IsFalse(r.Sought);
            r.I[AsoK.I_SAMPLE_FLAGS] &= ~AsoK.SAMPLE_PLAYING;
            r.Advance(Dt);
            r.Step();
            AsoSync.LocalPlayback(r.Bag);
            Assert.AreEqual(r.Now, r.D[AsoK.D_BUFFER_SINCE]);
        }

        [Test]
        public void ResumingAfterALongPauseDoesNotCountThePauseAsAStall()
        {
            SyncRig r = Playing(100.0);
            r.D[AsoK.D_BUFFER_SINCE] = r.Now - 10.0;
            r.Flag(AsoK.F_PAUSED, true);
            AsoSync.ApplyDiscontinuity(r.Bag, 0.1, false);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            r.Advance(3600.0);
            r.Flag(AsoK.F_PAUSED, false);
            r.Anchor(r.D[AsoK.D_ANCHOR_MEDIA], 0.0);
            r.D[AsoK.D_SAMPLE_POS] = r.D[AsoK.D_ANCHOR_MEDIA];
            AsoSync.ApplyDiscontinuity(r.Bag, 0.1, false);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.AreEqual(AsoK.NO_TIME, r.D[AsoK.D_BUFFER_SINCE]);
            r.Advance(0.001);
            r.Step();
            AsoSync.LocalPlayback(r.Bag);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.AreEqual(r.Now, r.D[AsoK.D_BUFFER_SINCE]);
        }

        [Test]
        public void UninterruptedPlaybackResetsTheRetryBudget()
        {
            SyncRig r = Playing(100.0);
            r.I[AsoK.I_ATTEMPT] = 3;
            r.I[AsoK.I_STALL_COUNT] = 2;
            r.I[AsoK.I_RATE_LIMITED_RUN] = 1;
            for (int i = 0; i < 120; i++) r.Tick(Dt, 0.0);
            Assert.AreEqual(3, r.I[AsoK.I_ATTEMPT]);
            for (int i = 0; i < 3; i++) r.Tick(Dt, 0.0);
            Assert.AreEqual(1, r.I[AsoK.I_ATTEMPT]);
            Assert.AreEqual(0, r.I[AsoK.I_STALL_COUNT]);
            Assert.AreEqual(0, r.I[AsoK.I_RATE_LIMITED_RUN]);
        }

        [Test]
        public void PlayingWithoutAFrameBecomesAudioOnly()
        {
            SyncRig r = Playing(100.0);
            r.I[AsoK.I_HAS_TEXTURE] = 0;
            r.Tick(Dt, 0.0);
            Assert.AreEqual(AsoK.OUT_PLAYING, r.I[AsoK.I_OUT_STATE]);
            for (int i = 0; i < 5; i++) r.Tick(Dt, 0.0);
            Assert.AreEqual(AsoK.OUT_AUDIO_ONLY, r.I[AsoK.I_OUT_STATE]);
            r.ExpectNone(AsoK.CMD_OUTPUT_STATE);
            r.I[AsoK.I_HAS_TEXTURE] = 1;
            r.I[AsoK.I_OUT_STATE] = AsoK.OUT_PLAYING;
            r.Tick(Dt, 0.0);
            Assert.AreEqual(AsoK.OUT_PLAYING, r.I[AsoK.I_OUT_STATE]);
        }

        [Test]
        public void ALoadThatNeverBecomesReadyTimesOut()
        {
            SyncRig r = Playing(100.0);
            r.I[AsoK.I_LOCAL] = AsoK.L_LOADING;
            r.D[AsoK.D_LOAD_ISSUED_AT] = r.Now;
            r.Advance(29.0);
            AsoSync.LocalPlayback(r.Bag);
            Assert.AreEqual(AsoK.L_LOADING, r.Local);
            r.Advance(1.5);
            AsoSync.LocalPlayback(r.Bag);
            Assert.AreNotEqual(AsoK.L_LOADING, r.Local);
        }

        [Test]
        public void MediaLiveByObservationReconnectsAfterItsEndVote()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(100.0);
            r.D[AsoK.D_DURATION] = -1.0;
            r.Loaded(AsoK.L_ENDED, 0.0, 50.0);
            r.D[AsoK.D_ENDED_AT] = r.Now;
            int serial = r.I[AsoK.I_LOAD_SERIAL];
            r.Advance(9.0);
            AsoSync.LocalPlayback(r.Bag);
            Assert.AreEqual(serial, r.I[AsoK.I_LOAD_SERIAL]);
            r.Advance(1.5);
            AsoSync.LocalPlayback(r.Bag);
            Assert.AreNotEqual(serial, r.I[AsoK.I_LOAD_SERIAL]);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void AFreeRunningClientIsNotCorrected(int why)
        {
            SyncRig r = Playing(100.0);
            switch (why)
            {
                case 0: r.I[AsoK.I_SYNC_GAVE_UP] = 1; break;
                case 1: r.I[AsoK.I_SPEED_RELOAD_PENDING] = 1; break;
                case 2: r.I[AsoK.I_FOLLOW_SHARED] = 0; break;
                case 3:
                    r.Repeat(AsoK.REPEAT_ONE);
                    r.D[AsoK.D_DURATION] = 0.0;
                    break;
                case 4:
                    r.Repeat(AsoK.REPEAT_ONE);
                    r.D[AsoK.D_DURATION] = 2.5;
                    r.D[AsoK.D_LOCAL_DURATION] = 2.5;
                    r.D[AsoK.D_SAMPLE_DUR] = 2.5;
                    r.D[AsoK.D_DUR_AT_READY] = 2.5;
                    break;
                default:
                    r.D[AsoK.D_DURATION] = -1.0;
                    r.I[AsoK.I_LOCAL_LIVE] = 1;
                    break;
            }
            for (int i = 0; i < 12; i++)
            {
                r.Advance(Dt);
                r.D[AsoK.D_SAMPLE_POS] += 0.9;
                r.Step();
                AsoSync.LocalPlayback(r.Bag);
                Assert.IsFalse(r.Sought);
            }
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.AreEqual(0, r.I[AsoK.I_OUT_TICKS]);
        }

        [Test]
        public void AClientPlayingBeforeAnExtendedStartReturnsToItsHold()
        {
            SyncRig r = Playing(100.0);
            r.I[AsoK.I_PHASE] = AsoK.PHASE_LOADING;
            r.Anchor(0.0, -3.0);
            r.Tick(Dt, 2.0);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            Assert.AreEqual(0.0, r.SeekTarget, 1e-9);
            r.ExpectTimer(AsoK.T_HOLD, 2.5);
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        public void NeitherAStallNorAReloadThatWaitsKeepsAClientPlayingBeforeTheStart(bool stalled, bool speedReload)
        {
            SyncRig r = Playing(100.0);
            r.I[AsoK.I_PHASE] = AsoK.PHASE_LOADING;
            r.Anchor(0.0, -3.0);
            r.I[AsoK.I_SPEED_RELOAD_PENDING] = speedReload ? 1 : 0;
            if (stalled) r.D[AsoK.D_LAST_POS] = 2.0;
            r.Tick(Dt, 2.0);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
        }

        [Test]
        public void AStartLessThanTheSlackAwayIsNotAReasonToHold()
        {
            SyncRig r = Playing(100.0);
            r.Anchor(100.0, -0.54);
            r.Tick(Dt, 0.0);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
        }

        [Test]
        public void NoCorrectionCloseToTheLocalEnd()
        {
            SyncRig r = Playing(590.0);
            for (int i = 0; i < 15; i++) r.Tick(Dt, i < 2 ? 0.0 : -3.0);
            Assert.Greater(r.Seeks, 0, "corrected while the target is more than END_SKIP_WINDOW from the end");
            SyncRig late = Playing(598.5);
            for (int i = 0; i < 20; i++) late.Tick(Dt, -3.0);
            Assert.AreEqual(0, late.Seeks);
            Assert.AreEqual(0, late.I[AsoK.I_OUT_TICKS]);
        }

        [Test]
        public void ALoopIsCorrectedAcrossItsWrapByTheShortestDistance()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.D[AsoK.D_DURATION] = 100.0;
            r.Anchor(0.0, 100.1).Loaded(AsoK.L_PLAYING, 100.0, 99.95);
            r.Advance(Dt);
            r.D[AsoK.D_SAMPLE_POS] = 0.45;
            r.Step();
            AsoSync.LocalPlayback(r.Bag);
            Assert.AreEqual(0, r.I[AsoK.I_OUT_TICKS]);
            r.Advance(Dt);
            r.D[AsoK.D_SAMPLE_POS] = 99.9;
            r.Step();
            AsoSync.LocalPlayback(r.Bag);
            Assert.AreEqual(1, r.I[AsoK.I_OUT_TICKS], "1.2 s behind across the wrap");
        }

        [Test]
        public void APlayingClientWhoseFileIsShorterThanTheLoopIsParkedByTheTick()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.At(100.0).Loaded(AsoK.L_PLAYING, 90.0, 89.0);
            r.Advance(Dt);
            r.D[AsoK.D_SAMPLE_POS] = 89.5;
            r.Step();
            AsoSync.LocalPlayback(r.Bag);
            Assert.AreEqual(AsoK.L_ENDED, r.Local);
            Assert.IsFalse(r.Sought);
            r.ExpectTimer(AsoK.T_WRAP, 499.5);
        }

        [Test]
        public void AFileAsLongAsTheLoopIsLeftToWrapByItself()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.At(599.4).Loaded(AsoK.L_PLAYING, 599.6, 597.0);
            r.Advance(0.1);
            r.D[AsoK.D_SAMPLE_POS] = 597.1;
            r.Step();
            AsoSync.LocalPlayback(r.Bag);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.IsFalse(r.Sought);
            Assert.AreEqual(0, r.I[AsoK.I_OUT_TICKS]);
        }

        [TestCase(AsoK.L_HOLD)]
        [TestCase(AsoK.L_ENDED)]
        [TestCase(AsoK.L_NONE)]
        [TestCase(AsoK.L_STOPPED)]
        public void OnlyAPlayingClientIsChecked(int local)
        {
            SyncRig r = Playing(100.0);
            r.I[AsoK.I_LOCAL] = local;
            for (int i = 0; i < 40; i++)
            {
                r.Advance(Dt);
                r.Step();
                AsoSync.LocalPlayback(r.Bag);
            }
            Assert.AreEqual(local, r.Local);
            Assert.IsFalse(r.Sought);
            Assert.AreEqual(AsoK.NO_TIME, r.D[AsoK.D_BUFFER_SINCE]);
        }

        [Test]
        public void AHoldWhoseTimerWasLostIsReleasedByTheWatchdog()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).Anchor(50.0, -3.0).Loaded(AsoK.L_HOLD, 600.0, 50.0);
            r.Mark();
            AsoSync.Watchdogs(r.Bag);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            r.Advance(3.0);
            r.Mark();
            AsoSync.Watchdogs(r.Bag);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            r.Expect(AsoK.CMD_BACKEND_PLAY);
            r.ExpectNoTimer(AsoK.T_HOLD);
        }

        [TestCase(true, true, false)]
        [TestCase(false, false, false)]
        [TestCase(false, true, true)]
        public void TheHoldWatchdogLeavesPausedAndPrivateHoldsAlone(bool paused, bool follows, bool released)
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(100.0);
            r.Flag(AsoK.F_PAUSED, paused);
            r.Loaded(AsoK.L_HOLD, 600.0, 100.0);
            r.I[AsoK.I_FOLLOW_SHARED] = follows ? 1 : 0;
            AsoSync.Watchdogs(r.Bag);
            Assert.AreEqual(released ? AsoK.L_PLAYING : AsoK.L_HOLD, r.Local);
        }

        [Test]
        public void AClientWaitingForASlotAsksTheSchedulerToMakeSureItsRequestExists()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(100.0);
            r.I[AsoK.I_LOCAL] = AsoK.L_WAIT_SLOT;
            r.I[AsoK.I_WAIT_PRIO] = AsoK.PRIO_ACTIVE;
            r.D[AsoK.D_WAIT_SLOT_SINCE] = r.Now;
            r.Advance(30.0);
            r.Mark();
            AsoSync.Watchdogs(r.Bag);
            Assert.AreEqual(r.Now - 30.0, r.D[AsoK.D_WAIT_SLOT_SINCE], 1e-9);
            r.ExpectNone(AsoK.CMD_LOAD_REQUEST);
            r.Advance(0.5);
            AsoSync.Watchdogs(r.Bag);
            Assert.AreEqual(r.Now, r.D[AsoK.D_WAIT_SLOT_SINCE]);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, r.Local);
            Assert.AreEqual(1, r.Count(AsoK.CMD_LOAD_REQUEST));
            int[] cmdI = (int[])r.Bag[AsoK.BAG_CMD_I];
            Assert.AreEqual(AsoK.CMD_LOAD_REQUEST, cmdI[0]);
            Assert.AreEqual(AsoK.PRIO_ACTIVE, cmdI[1]);
            Assert.AreEqual(AsoK.LOAD_ENSURE_ONLY, cmdI[2]);
            Assert.AreEqual(AsoK.BACKEND_UNITY, cmdI[3]);
        }

        [Test]
        public void TheSlotWatchdogKeepsARetryARetry()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(100.0);
            r.I[AsoK.I_LOCAL] = AsoK.L_WAIT_SLOT;
            r.I[AsoK.I_WAIT_PRIO] = AsoK.PRIO_RETRY;
            r.I[AsoK.I_WAIT_FLAGS] = AsoK.LOAD_IS_RETRY;
            r.D[AsoK.D_WAIT_SLOT_SINCE] = r.Now - 31.0;
            r.Mark();
            AsoSync.Watchdogs(r.Bag);
            int[] cmdI = (int[])r.Bag[AsoK.BAG_CMD_I];
            Assert.AreEqual(AsoK.PRIO_RETRY, cmdI[1]);
            Assert.AreEqual(AsoK.LOAD_ENSURE_ONLY | AsoK.LOAD_IS_RETRY, cmdI[2]);
        }

        [Test]
        public void NoSampleAndNoStateThrows()
        {
            Fuzz(false);
        }

        [Test]
        public void NoSampleAndNoStatePutsANonFiniteNumberInACommand()
        {
            Fuzz(true);
        }

        private static void Fuzz(bool commands)
        {
            double[] odd = { double.NaN, double.PositiveInfinity, double.NegativeInfinity, -1.0, 0.0, 1e300, -1e300, 0.3 };
            Random random = new Random(7);
            for (int n = 0; n < 3000; n++)
            {
                SyncRig r = new SyncRig().Media(random.Next(5));
                r.I[AsoK.I_FLAGS] = random.Next(1 << 16);
                r.I[AsoK.I_LOCAL] = random.Next(8);
                r.I[AsoK.I_FOLLOW_SHARED] = random.Next(2);
                r.I[AsoK.I_MEDIA_ID] = random.Next(3);
                r.I[AsoK.I_APPLIED_MEDIA_ID] = random.Next(3);
                r.I[AsoK.I_DISC_SEQ] = random.Next(3);
                r.I[AsoK.I_LANDING_CHECK_PENDING] = random.Next(2);
                foreach (int slot in new[]
                {
                    AsoK.D_ANCHOR_SERVER, AsoK.D_START_DELAY, AsoK.D_ANCHOR_MEDIA, AsoK.D_SPEED, AsoK.D_DURATION, AsoK.D_AB_START,
                    AsoK.D_AB_END, AsoK.D_SAMPLE_POS, AsoK.D_SAMPLE_DUR, AsoK.D_LOCAL_DURATION, AsoK.D_USER_OFFSET, AsoK.D_NOW_SERVER,
                })
                {
                    r.D[slot] = random.Next(3) == 0 ? odd[random.Next(odd.Length)] : random.NextDouble() * 700.0 - 50.0;
                }
                r.Step();
                Action[] calls =
                {
                    () => AsoSync.ApplyCore(r.Bag, random.Next(2) == 0, random.Next(2) == 0),
                    () => AsoSync.LocalPlayback(r.Bag),
                    () => AsoSync.Watchdogs(r.Bag),
                    () => AsoSync.OnHoldTimer(r.Bag),
                    () => AsoSync.OnWrapTimer(r.Bag),
                    () => AsoSync.PrivateReport(r.Bag),
                    () => AsoSync.OnUser(r.Bag, 1 + random.Next(9), random.Next(3), odd[random.Next(odd.Length)]),
                    () => AsoSync.ApplyDiscontinuity(r.Bag, 0.1, random.Next(2) == 0),
                    () => AsoSync.LoopRestart(r.Bag, random.Next(2) == 0),
                };
                foreach (Action call in calls)
                {
                    Assert.DoesNotThrow(() => call());
                    if (commands) r.ExpectFiniteCommands();
                    else r.I[AsoK.I_CMD_COUNT] = 0;
                }
                Assert.IsFalse(double.IsNaN(r.D[AsoK.D_SEEK_TARGET]));
                Assert.IsFalse(double.IsInfinity(r.D[AsoK.D_SEEK_TARGET]));
                Assert.GreaterOrEqual(r.D[AsoK.D_SEEK_TARGET], 0.0);
            }
        }

        [Test]
        public void ADecoderFarFromASeekTargetOutsideTheRangeIsCorrected()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.AB(60.0, 70.0);
            r.At(30.0).Loaded(AsoK.L_PLAYING, 600.0, 10.0);
            r.Tick(Dt, -20.0);
            r.Tick(Dt, -20.0);
            Assert.AreEqual(1, r.Seeks);
            Assert.AreEqual(AsoSync.LocalTarget(r.Bag), r.SeekTarget, 1e-9);
        }

        [Test]
        public void ALoopIsCorrectedCloseToItsEnd()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.D[AsoK.D_DURATION] = 100.0;
            r.At(98.0).Loaded(AsoK.L_PLAYING, 100.0, 96.0);
            r.Tick(Dt, -2.0);
            r.Tick(Dt, -2.0);
            Assert.AreEqual(1, r.Seeks);
            Assert.AreEqual(99.0, r.SeekTarget, 1e-9);
        }

        [Test]
        public void TheLeadOfADriftSeekScalesWithTheSpeed()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.D[AsoK.D_SPEED] = 2.0;
            r.At(100.0).Loaded(AsoK.L_PLAYING, 600.0, 100.0);
            r.D[AsoK.D_SEEK_LEAD] = 0.3;
            r.Tick(Dt, 1.0);
            r.Tick(Dt, 1.0);
            Assert.AreEqual(1, r.Seeks);
            Assert.AreEqual(AsoSync.LocalTarget(r.Bag) + 0.6, r.SeekTarget, 1e-9);
        }

        // An end on live media counts as a disconnect only while the media is wanted and followed.
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void AnEndedLiveClientIsNotReloadedOnceThePhaseEndedOrWhilePrivate(bool phaseEnded, bool isPrivate)
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(100.0);
            r.D[AsoK.D_DURATION] = -1.0;
            r.Loaded(AsoK.L_ENDED, 0.0, 50.0);
            r.D[AsoK.D_ENDED_AT] = r.Now;
            if (phaseEnded) r.I[AsoK.I_PHASE] = AsoK.PHASE_ENDED;
            if (isPrivate) r.I[AsoK.I_FOLLOW_SHARED] = 0;
            int serial = r.I[AsoK.I_LOAD_SERIAL];
            r.Advance(11.0);
            AsoSync.LocalPlayback(r.Bag);
            Assert.AreEqual(serial, r.I[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(AsoK.L_ENDED, r.Local);
        }

        [Test]
        public void AudioOnlyMediaStaysAudioOnlyAcrossAPause()
        {
            SyncRig r = Playing(100.0);
            r.I[AsoK.I_HAS_TEXTURE] = 0;
            for (int i = 0; i < 6; i++) r.Tick(Dt, 0.0);
            Assert.AreEqual(AsoK.OUT_AUDIO_ONLY, r.I[AsoK.I_OUT_STATE]);
            double at = AsoSync.SharedTarget(r.Bag);
            foreach (bool paused in new[] { true, false })
            {
                r.Advance(1.0);
                r.Step();
                r.Flag(AsoK.F_PAUSED, paused);
                r.Anchor(at, 0.0);
                r.I[AsoK.I_DISC_SEQ]++;
                AsoSync.ApplyCore(r.Bag, false, false);
                Assert.AreEqual(paused ? AsoK.L_HOLD : AsoK.L_PLAYING, r.Local);
                Assert.AreEqual(paused ? AsoK.OUT_PAUSED : AsoK.OUT_AUDIO_ONLY, r.I[AsoK.I_OUT_STATE]);
            }
            r.ExpectI(AsoK.CMD_OUTPUT_STATE, AsoK.OUT_AUDIO_ONLY);
        }

        [TestCase(false, 1.0, AsoK.OUT_PLAYING)]
        [TestCase(false, 3.0, AsoK.OUT_AUDIO_ONLY)]
        [TestCase(true, 3.0, AsoK.OUT_PLAYING)]
        public void AClientThatStartsToPlayShowsVideoUntilTheFrameIsOverdue(bool hasTexture, double since, int expected)
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(100.0).Loaded(AsoK.L_HOLD, 600.0, 100.0);
            r.I[AsoK.I_HAS_TEXTURE] = hasTexture ? 1 : 0;
            r.Advance(since);
            AsoSync.OnHoldTimer(r.Bag);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.AreEqual(expected, r.I[AsoK.I_OUT_STATE]);
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void ANonFiniteAnchorReachesNoCommand(double anchor)
        {
            foreach (int local in new[] { AsoK.L_PLAYING, AsoK.L_HOLD, AsoK.L_ENDED })
            {
                SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
                r.AB(10.0, 20.0);
                r.Anchor(12.0, 2.0).Loaded(local, 600.0, 14.0);
                r.D[AsoK.D_ANCHOR_MEDIA] = anchor;
                r.I[AsoK.I_DISC_SEQ]++;
                AsoSync.ApplyCore(r.Bag, false, false);
                if (!AsoNum.IsFinite(AsoSync.SharedTarget(r.Bag))) r.ExpectRaise(AsoK.RAISE_SEEK, false);
                r.ExpectFiniteCommands();
                AsoSync.ArmLoopWrap(r.Bag);
                r.ExpectFiniteCommands();
                for (int i = 0; i < 8; i++)
                {
                    r.Advance(Dt);
                    r.D[AsoK.D_SAMPLE_POS] += Dt;
                    AsoSync.LocalPlayback(r.Bag);
                    r.ExpectFiniteCommands();
                }
                AsoSync.OnWrapTimer(r.Bag);
                r.ExpectFiniteCommands();
                AsoSync.OnHoldTimer(r.Bag);
                r.ExpectFiniteCommands();
                AsoSync.LoopRestart(r.Bag, true);
                r.ExpectFiniteCommands();
                AsoSync.LoopRestart(r.Bag, false);
                r.ExpectFiniteCommands();
                foreach (int timer in new[] { AsoK.T_HOLD, AsoK.T_WRAP })
                {
                    if (r.I[AsoK.I_TIMER_ARMED + timer] != 0) Assert.IsTrue(AsoNum.IsFinite(r.D[AsoK.D_TIMER_DUE + timer]), "timer " + timer);
                }
            }
        }
    }
}
