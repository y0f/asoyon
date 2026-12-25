using System;
using System.Linq;
using Asoyon.Core;
using NUnit.Framework;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    public class AsoSyncApplyTests
    {
        private static SyncRig Client(int local, double sharedPos, double samplePos)
        {
            return new SyncRig().Media(AsoK.PHASE_PLAYING).At(sharedPos).Loaded(local, 600.0, samplePos);
        }

        private static readonly int[] Timers = { AsoK.T_HOLD, AsoK.T_WRAP, AsoK.T_RETRY, AsoK.T_SPEED };

        private static void Discontinuity(SyncRig r, bool fromReady)
        {
            r.Mark();
            AsoSync.ApplyDiscontinuity(r.Bag, r.CfgD[AsoK.CD_APPLY_EPS], fromReady);
        }

        [Test]
        public void SeekStoresTheTargetAndArmsSettleCooldownAndLandingCheck()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.0);
            AsoSync.Seek(r.Bag, 250.0);
            Assert.AreEqual(250.0, r.D[AsoK.D_SEEK_TARGET]);
            Assert.AreEqual(r.Now, r.D[AsoK.D_SEEK_ISSUED_AT]);
            Assert.AreEqual(r.Now + 0.5, r.D[AsoK.D_SEEK_SETTLE_UNTIL], 1e-9);
            Assert.AreEqual(r.Now + 2.0, r.D[AsoK.D_SEEK_COOLDOWN_UNTIL], 1e-9);
            Assert.AreEqual(1, r.I[AsoK.I_LANDING_CHECK_PENDING]);
            r.ExpectD(AsoK.CMD_BACKEND_SEEK, 250.0);
        }

        [Test]
        public void SeekClampsANegativeTargetAndIgnoresANonFiniteOne()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.0);
            AsoSync.Seek(r.Bag, double.NaN);
            AsoSync.Seek(r.Bag, double.PositiveInfinity);
            Assert.IsFalse(r.Sought);
            AsoSync.Seek(r.Bag, -2.0);
            Assert.AreEqual(0.0, r.SeekTarget);
        }

        [TestCase(100.0, 100.0, 0.1, 0.3, false, 0.0)]
        [TestCase(100.09, 100.0, 0.1, 0.3, false, 0.0)]
        [TestCase(100.3, 100.0, 0.25, 0.3, true, 100.3)]
        [TestCase(100.2, 100.0, 0.1, 0.3, true, 100.3)]
        [TestCase(99.8, 100.0, 0.1, 0.0, true, 100.0)]
        [TestCase(100.2, 100.0, 0.25, 0.3, false, 0.0)]
        public void SeekIfFarTestsAgainstTheTargetAndAddsTheLeadToTheDestinationOnly(
            double sample, double target, double eps, double lead, bool seeks, double destination)
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, sample);
            AsoSync.SeekIfFar(r.Bag, target, eps, lead);
            Assert.AreEqual(seeks, r.Sought);
            if (seeks) Assert.AreEqual(destination, r.SeekTarget, 1e-9);
        }

        // The lead of 1.3 s is more than the tolerance.
        [TestCase(101.3, 100.0, false)]
        [TestCase(101.3, 100.2, false)]
        [TestCase(101.3, 101.3, false)]
        [TestCase(101.3, 103.0, true)]
        public void ASeekThatSettlesWithItsLeadIsNotSoughtAgain(double destination, double target, bool seeks)
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 90.0);
            AsoSync.Seek(r.Bag, destination);
            AsoSync.SeekIfFar(r.Bag, target, 0.25, 1.3);
            r.ExpectCount(AsoK.CMD_BACKEND_SEEK, seeks ? 2 : 1);
        }

        [Test]
        public void SeekIfFarSeeksWhenThePositionIsUnknown()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, double.NaN);
            AsoSync.SeekIfFar(r.Bag, 100.0, 0.1, 0.0);
            Assert.IsTrue(r.Sought);
            Assert.AreEqual(100.0, r.SeekTarget);
        }

        [Test]
        public void SeekIfFarMeasuresInsideTheLoop()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 599.95);
            r.Repeat(AsoK.REPEAT_ONE);
            AsoSync.SeekIfFar(r.Bag, 0.02, 0.1, 0.0);
            Assert.IsFalse(r.Sought);
        }

        [TestCase(AsoK.L_NONE)]
        [TestCase(AsoK.L_WAIT_SLOT)]
        [TestCase(AsoK.L_LOADING)]
        [TestCase(AsoK.L_RETRY_WAIT)]
        [TestCase(AsoK.L_STOPPED)]
        public void DiscontinuityTouchesNothingWithoutLoadedMedia(int local)
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 0.0);
            r.I[AsoK.I_LOCAL] = local;
            r.I[AsoK.I_DISC_SEQ] = 9;
            Discontinuity(r, false);
            Assert.AreEqual(local, r.Local);
            Assert.AreEqual(3, r.I[AsoK.I_APPLIED_DISC_SEQ]);
            Assert.IsFalse(r.Sought);
            r.ExpectNone(AsoK.CMD_BACKEND_PLAY);
            r.ExpectNone(AsoK.CMD_BACKEND_PAUSE);
        }

        [Test]
        public void DiscontinuityResetsTheCountersAndAdoptsTheSequence()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.0);
            r.I[AsoK.I_DISC_SEQ] = 9;
            r.I[AsoK.I_OUT_TICKS] = 1;
            r.I[AsoK.I_MISS_COUNT] = 2;
            r.I[AsoK.I_DRIFT_SEEKS] = 3;
            r.I[AsoK.I_SYNC_GAVE_UP] = 1;
            Discontinuity(r, false);
            Assert.AreEqual(9, r.I[AsoK.I_APPLIED_DISC_SEQ]);
            Assert.AreEqual(0, r.I[AsoK.I_OUT_TICKS]);
            Assert.AreEqual(0, r.I[AsoK.I_MISS_COUNT]);
            Assert.AreEqual(0, r.I[AsoK.I_DRIFT_SEEKS]);
            Assert.AreEqual(0, r.I[AsoK.I_SYNC_GAVE_UP]);
            r.ExpectNoTimer(AsoK.T_HOLD);
            r.ExpectNoTimer(AsoK.T_WRAP);
        }

        [Test]
        public void ADiscontinuitySeeksAtOnceWithTheLeadAndPlays()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.D[AsoK.D_SPEED] = 1.5;
            r.At(100.0).Loaded(AsoK.L_HOLD, 600.0, 0.0);
            r.D[AsoK.D_SEEK_LEAD] = 0.2;
            Discontinuity(r, true);
            Assert.IsTrue(r.Sought);
            Assert.AreEqual(100.3, r.SeekTarget, 1e-9);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.AreEqual(AsoK.OUT_PLAYING, r.I[AsoK.I_OUT_STATE]);
            r.Expect(AsoK.CMD_BACKEND_PLAY);
            r.ExpectI(AsoK.CMD_LOCAL_STATE, AsoK.L_PLAYING);
            r.ExpectRaise(AsoK.RAISE_LOCAL_STATE_CHANGED, true);
            r.ExpectI(AsoK.CMD_OUTPUT_STATE, AsoK.OUT_PLAYING);
            r.ExpectNoTimer(AsoK.T_WRAP);
            r.ExpectReport(AsoK.REP_READY);
        }

        [Test]
        public void AClientAtTheTargetPlaysWithoutASeek()
        {
            SyncRig r = Client(AsoK.L_HOLD, 100.0, 100.05);
            r.D[AsoK.D_SEEK_LEAD] = 0.4;
            Discontinuity(r, false);
            Assert.IsFalse(r.Sought);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
        }

        [Test]
        public void AStartInTheFutureHoldsAtTheAnchorWithoutALead()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_LOADING).Anchor(50.0, -3.0).Loaded(AsoK.L_PLAYING, 600.0, 0.0);
            r.D[AsoK.D_SEEK_LEAD] = 0.4;
            Discontinuity(r, true);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            Assert.IsTrue(r.Sought);
            Assert.AreEqual(50.0, r.SeekTarget, 1e-9);
            Assert.AreEqual(AsoK.OUT_PAUSED, r.I[AsoK.I_OUT_STATE]);
            r.Expect(AsoK.CMD_BACKEND_PAUSE);
            r.ExpectNone(AsoK.CMD_BACKEND_PLAY);
            r.ExpectTimer(AsoK.T_HOLD, 3.0);
            r.ExpectReport(AsoK.REP_READY);
        }

        [Test]
        public void ANegativeOffsetHoldsAtZeroUntilItsOwnPositionIsPositive()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).Anchor(0.0, 1.0).Loaded(AsoK.L_PLAYING, 600.0, 1.0);
            r.D[AsoK.D_USER_OFFSET] = -3.0;
            Discontinuity(r, false);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            Assert.AreEqual(0.0, r.SeekTarget, 1e-9);
            r.ExpectTimer(AsoK.T_HOLD, 2.0);
        }

        [Test]
        public void APausedLateJoinerSeeksToTheAnchorAndHolds()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).Anchor(321.0, 900.0);
            r.Flag(AsoK.F_PAUSED, true);
            r.Loaded(AsoK.L_HOLD, 600.0, 0.0);
            r.D[AsoK.D_SEEK_LEAD] = 0.4;
            r.D[AsoK.D_USER_OFFSET] = 1.0;
            Discontinuity(r, true);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            Assert.IsTrue(r.Sought);
            Assert.AreEqual(322.0, r.SeekTarget, 1e-9);
            r.Expect(AsoK.CMD_BACKEND_PAUSE);
            r.ExpectNone(AsoK.CMD_BACKEND_PLAY);
            r.ExpectNoTimer(AsoK.T_HOLD);
            r.ExpectReport(AsoK.REP_READY);
        }

        [Test]
        public void APauseStopsAPlayingClientWhereTheAnchorSays()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.3);
            r.Flag(AsoK.F_PAUSED, true);
            r.D[AsoK.D_ANCHOR_MEDIA] = 100.0;
            Discontinuity(r, false);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            Assert.AreEqual(100.0, r.SeekTarget, 1e-9);
            Assert.AreEqual(AsoK.OUT_PAUSED, r.I[AsoK.I_OUT_STATE]);
        }

        [TestCase(AsoK.PHASE_ENDED)]
        [TestCase(AsoK.PHASE_FAILED)]
        [TestCase(AsoK.PHASE_IDLE)]
        public void AnEndedOrFailedPhaseKeepsTheLastFrameWithoutASeek(int phase)
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 40.0);
            r.I[AsoK.I_PHASE] = phase;
            Discontinuity(r, false);
            Assert.AreEqual(AsoK.L_ENDED, r.Local);
            Assert.IsFalse(r.Sought);
            r.Expect(AsoK.CMD_BACKEND_PAUSE);
            r.ExpectNone(AsoK.CMD_BACKEND_PLAY);
        }

        [Test]
        public void AFileThatEndsBeforeTheSharedPositionEndsLocallyWithAVote()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(100.0).Loaded(AsoK.L_PLAYING, 90.0, 40.0);
            Discontinuity(r, false);
            Assert.AreEqual(AsoK.L_ENDED, r.Local);
            Assert.AreEqual(r.Now, r.D[AsoK.D_ENDED_AT]);
            Assert.IsFalse(r.Sought);
            r.Expect(AsoK.CMD_BACKEND_PAUSE);
            r.ExpectReport(AsoK.REP_ENDED);
        }

        [Test]
        public void TheLocalEndTestUsesTheOffsetPosition()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(88.0).Loaded(AsoK.L_PLAYING, 90.0, 88.0);
            r.D[AsoK.D_USER_OFFSET] = 1.8;
            Discontinuity(r, false);
            Assert.AreEqual(AsoK.L_ENDED, r.Local);
        }

        [Test]
        public void AFileThatEndsInsideALoopParksOnItsLastFrameUntilTheSharedWrap()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.At(100.0).Loaded(AsoK.L_PLAYING, 90.0, 89.9);
            Discontinuity(r, false);
            Assert.AreEqual(AsoK.L_ENDED, r.Local);
            Assert.IsFalse(r.Sought);
            r.Expect(AsoK.CMD_BACKEND_PAUSE);
            r.ExpectTimer(AsoK.T_WRAP, 500.0);
            r.ExpectReport(AsoK.REP_READY);
        }

        [Test]
        public void APausedLoopBeyondTheLocalFileHoldsWithoutASeek()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.Anchor(100.0, 5.0);
            r.Flag(AsoK.F_PAUSED, true);
            r.Loaded(AsoK.L_PLAYING, 90.0, 89.9);
            Discontinuity(r, false);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            Assert.IsFalse(r.Sought);
            r.ExpectNoTimer(AsoK.T_WRAP);
            r.ExpectReport(AsoK.REP_READY);
        }

        [Test]
        public void EnteringPlayWithARangeArmsTheWrapFromTheSharedClock()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.AB(10.0, 25.0);
            r.D[AsoK.D_SPEED] = 2.0;
            r.Anchor(10.0, 2.0).Loaded(AsoK.L_HOLD, 600.0, 14.0);
            Discontinuity(r, false);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.IsFalse(r.Sought);
            r.ExpectTimer(AsoK.T_WRAP, 5.5);
        }

        [Test]
        public void ALiveClientIsNeitherSoughtNorHeld()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_LOADING).Anchor(0.0, -5.0);
            r.Flag(AsoK.F_LIVE_HINT, true);
            r.Loaded(AsoK.L_HOLD, 0.0, 7200.0);
            Discontinuity(r, true);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.AreEqual(1, r.I[AsoK.I_LOCAL_LIVE]);
            Assert.IsFalse(r.Sought);
            r.ExpectNone(AsoK.CMD_BACKEND_PAUSE);
            r.Expect(AsoK.CMD_BACKEND_PLAY);
            r.ExpectNoTimer(AsoK.T_HOLD);
            r.ExpectReport(AsoK.REP_READY);
        }

        [Test]
        public void MediaLiveBySharedDurationFreeRunsToo()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(100.0);
            r.D[AsoK.D_DURATION] = -1.0;
            r.Loaded(AsoK.L_HOLD, 0.0, 7200.0);
            Discontinuity(r, false);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.IsFalse(r.Sought);
        }

        [Test]
        public void ALivePauseHoldsAndTheResumeRejoinsTheLiveEdgeByReload()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(100.0);
            r.Flag(AsoK.F_LIVE_HINT, true);
            r.Loaded(AsoK.L_PLAYING, 0.0, 7200.0);
            r.Flag(AsoK.F_PAUSED, true);
            Discontinuity(r, false);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            Assert.AreEqual(1, r.I[AsoK.I_LIVE_PAUSED]);
            Assert.IsFalse(r.Sought);
            r.Flag(AsoK.F_PAUSED, false);
            int serial = r.I[AsoK.I_LOAD_SERIAL];
            Discontinuity(r, false);
            Assert.AreEqual(0, r.I[AsoK.I_LIVE_PAUSED]);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, r.Local);
            Assert.AreNotEqual(serial, r.I[AsoK.I_LOAD_SERIAL]);
            Assert.IsFalse(r.Sought);
        }

        [Test]
        public void APrivateViewerPlaysAtReadyAndIsNotSought()
        {
            SyncRig r = Client(AsoK.L_HOLD, 100.0, 0.0);
            r.I[AsoK.I_FOLLOW_SHARED] = 0;
            Discontinuity(r, true);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.IsFalse(r.Sought);
            r.Expect(AsoK.CMD_BACKEND_PLAY);
            r.ExpectReport(AsoK.REP_READY);
        }

        [Test]
        public void APrivatelyPausedViewerHoldsAtReady()
        {
            SyncRig r = Client(AsoK.L_HOLD, 100.0, 0.0);
            r.I[AsoK.I_FOLLOW_SHARED] = 0;
            r.I[AsoK.I_LOCAL_PAUSED] = 1;
            Discontinuity(r, true);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            Assert.IsFalse(r.Sought);
            r.Expect(AsoK.CMD_BACKEND_PAUSE);
            r.ExpectNone(AsoK.CMD_BACKEND_PLAY);
        }

        [TestCase(AsoK.L_PLAYING, false, AsoK.L_PLAYING)]
        [TestCase(AsoK.L_HOLD, false, AsoK.L_PLAYING)]
        [TestCase(AsoK.L_HOLD, true, AsoK.L_HOLD)]
        [TestCase(AsoK.L_ENDED, false, AsoK.L_ENDED)]
        public void ASharedDiscontinuityDoesNotMoveAPrivateViewer(int local, bool localPaused, int expected)
        {
            SyncRig r = Client(local, 100.0, 30.0);
            r.I[AsoK.I_FOLLOW_SHARED] = 0;
            r.I[AsoK.I_LOCAL_PAUSED] = localPaused ? 1 : 0;
            r.D[AsoK.D_ANCHOR_MEDIA] = 400.0;
            r.Flag(AsoK.F_PAUSED, true);
            Discontinuity(r, false);
            Assert.AreEqual(expected, r.Local);
            Assert.IsFalse(r.Sought);
        }

        [Test]
        public void ApplyBackendParamsSendsSpeedAndLoopFlag()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.0);
            r.D[AsoK.D_SPEED] = 1.25;
            r.D[AsoK.D_LOADED_SPEED] = 1.25;
            r.Repeat(AsoK.REPEAT_ONE);
            r.Mark();
            AsoSync.ApplyBackendParams(r.Bag);
            r.ExpectD(AsoK.CMD_BACKEND_SPEED, 1.25);
            r.ExpectI(AsoK.CMD_BACKEND_LOOP, 1);
            r.AB(10.0, 20.0);
            r.Mark();
            AsoSync.ApplyBackendParams(r.Bag);
            r.ExpectI(AsoK.CMD_BACKEND_LOOP, 0);
        }

        [Test]
        public void LiveMediaGetsSpeedOneAndNoNativeLoop()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.0);
            r.D[AsoK.D_SPEED] = 2.0;
            r.Repeat(AsoK.REPEAT_ONE);
            r.Flag(AsoK.F_LIVE_HINT, true);
            r.Mark();
            AsoSync.ApplyBackendParams(r.Bag);
            r.ExpectD(AsoK.CMD_BACKEND_SPEED, 1.0);
            r.ExpectI(AsoK.CMD_BACKEND_LOOP, 0);
        }

        [TestCase(AsoK.L_PLAYING, true, 1.0, false, true)]
        [TestCase(AsoK.L_HOLD, true, 1.0, false, true)]
        [TestCase(AsoK.L_ENDED, true, 1.0, false, true)]
        [TestCase(AsoK.L_PLAYING, false, 1.0, false, false)]
        [TestCase(AsoK.L_PLAYING, true, 2.0, false, false)]
        [TestCase(AsoK.L_LOADING, true, 1.0, false, false)]
        [TestCase(AsoK.L_PLAYING, true, 1.0, true, true)]
        public void ASpeedChangeOnAFixedSpeedBackendLoadsAgainAtOnce(int local, bool speedFixed, double loadedSpeed, bool pending, bool reloads)
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.0);
            r.I[AsoK.I_LOCAL] = local;
            r.D[AsoK.D_SPEED] = 2.0;
            r.D[AsoK.D_LOADED_SPEED] = loadedSpeed;
            if (speedFixed) r.I[AsoK.I_SAMPLE_FLAGS] |= AsoK.SAMPLE_SPEED_FIXED;
            r.I[AsoK.I_SPEED_RELOAD_PENDING] = pending ? 1 : 0;
            r.Mark();
            AsoSync.ApplyBackendParams(r.Bag);
            Assert.AreEqual(reloads ? AsoK.L_WAIT_SLOT : local, r.Local);
            r.ExpectNoTimer(AsoK.T_SPEED);
        }

        [Test]
        public void ASpeedChangeWhileTheMediaLooksLiveIsCheckedAgainLater()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.0);
            r.D[AsoK.D_SPEED] = 2.0;
            r.D[AsoK.D_LOADED_SPEED] = 1.0;
            r.I[AsoK.I_SAMPLE_FLAGS] |= AsoK.SAMPLE_SPEED_FIXED;
            r.I[AsoK.I_LOCAL_LIVE] = 1;
            r.Mark();
            AsoSync.ApplyBackendParams(r.Bag);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.AreEqual(1, r.I[AsoK.I_SPEED_RELOAD_PENDING]);
            r.ExpectTimer(AsoK.T_SPEED, 1.0);
        }

        [Test]
        public void AnInSyncClientDoesNotSeekOnAForcedReapply()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.2);
            r.D[AsoK.D_SEEK_LEAD] = 0.3;
            AsoSync.ApplyCore(r.Bag, true, false);
            Assert.IsFalse(r.Sought);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
        }

        [Test]
        public void ResyncUsesTheTightTolerance()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.2);
            r.D[AsoK.D_SEEK_LEAD] = 0.3;
            AsoSync.ApplyCore(r.Bag, true, true);
            Assert.IsTrue(r.Sought);
            Assert.AreEqual(100.3, r.SeekTarget, 1e-9);
        }

        [Test]
        public void AnUnforcedCoreWithTheAppliedSequenceDoesNotReapply()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 300.0);
            r.I[AsoK.I_OUT_TICKS] = 1;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.IsFalse(r.Sought);
            Assert.AreEqual(1, r.I[AsoK.I_OUT_TICKS]);
        }

        [Test]
        public void ASpeedChangeRewritesTheAnchorAndCostsNoSeek()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.2);
            r.D[AsoK.D_SEEK_LEAD] = 0.3;
            r.D[AsoK.D_SPEED] = 2.0;
            r.D[AsoK.D_LOADED_SPEED] = 2.0;
            r.Anchor(100.0, 0.0);
            r.I[AsoK.I_DISC_SEQ] = 4;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(4, r.I[AsoK.I_APPLIED_DISC_SEQ]);
            Assert.IsFalse(r.Sought);
            r.ExpectRaise(AsoK.RAISE_SPEED_CHANGED, true);
            r.ExpectRaise(AsoK.RAISE_SEEK, false);
        }

        // The file repeats as a whole, and the target passes its end before the core arrives.
        [TestCase(1.75, 2.0, 599.61)]
        [TestCase(1.0, 2.0, 599.7)]
        public void ASpeedChangeAtTheEndOfARepeatingFileCostsNoSeek(double before, double after, double at)
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.D[AsoK.D_SPEED] = before;
            r.D[AsoK.D_LOADED_SPEED] = before;
            double heard = at + 0.21 * before;
            r.Anchor(at, 0.21).Loaded(AsoK.L_PLAYING, 600.0, heard - 0.12 >= 600.0 ? heard - 600.12 : heard - 0.12);
            r.Step();
            r.D[AsoK.D_SPEED] = after;
            r.D[AsoK.D_LOADED_SPEED] = after;
            r.D[AsoK.D_ANCHOR_MEDIA] = at;
            r.I[AsoK.I_DISC_SEQ] = 4;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.IsFalse(r.Sought);
        }

        [TestCase(0.2, false)]
        [TestCase(0.3, true)]
        public void AnAnchorOfAnotherTimeThatAsksForTheSamePositionCostsAClientInsideItsToleranceNoSeek(double off, bool seeks)
        {
            // The client slept through a speed change and a seek. Both anchors read 100 s at this moment but not a minute earlier.
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.0 + off);
            r.D[AsoK.D_SPEED] = 1.25;
            r.D[AsoK.D_LOADED_SPEED] = 1.25;
            r.Anchor(25.0, 60.0);
            r.I[AsoK.I_DISC_SEQ] = 4;
            AsoSync.ApplyCore(r.Bag, true, false);
            Assert.AreEqual(seeks, r.Sought);
        }

        [TestCase(false, 114.0)]
        [TestCase(true, 100.0)]
        public void AFreezeEndsTheSettlingOfASeek(bool frozen, double expected)
        {
            // The local clock stood still during sleep, so by that clock the seek is still settling although the decoder is long past it.
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.0);
            r.I[AsoK.I_FIRST_STEP_DONE] = 1;
            r.I[AsoK.I_OWNER_ID] = 9;
            r.I[AsoK.I_PREV_OWNER_ID] = 9;
            r.D[AsoK.D_LAST_STEP_LOCAL] = r.Now;
            r.D[AsoK.D_LAST_STEP_SERVER] = r.D[AsoK.D_NOW_SERVER];
            r.D[AsoK.D_TIMER_DUE + AsoK.T_TICK] = r.Now + 0.5;
            AsoSync.Seek(r.Bag, 114.0);
            if (frozen) r.D[AsoK.D_NOW_SERVER] += 14.0;
            AsoRole.UpdateRole(r.Bag, false);
            Assert.AreEqual(expected, AsoSync.Pos(r.Bag), 1e-9);
        }

        [Test]
        public void ARangeSetAroundThePositionCostsNoSeek()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.2);
            r.AB(90.0, 130.0);
            r.Anchor(100.0, 0.0);
            r.I[AsoK.I_DISC_SEQ] = 4;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.IsFalse(r.Sought);
            r.ExpectTimer(AsoK.T_WRAP, 30.0);
            r.ExpectRaise(AsoK.RAISE_AB_CHANGED, true);
        }

        [Test]
        public void ASeekMovesTheTargetAndIsAppliedAtOnceWithTheTightTolerance()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.0);
            r.D[AsoK.D_ANCHOR_MEDIA] = 100.2;
            r.D[AsoK.D_ANCHOR_SERVER] = r.D[AsoK.D_NOW_SERVER];
            r.D[AsoK.D_START_DELAY] = 0.4;
            r.I[AsoK.I_DISC_SEQ] = 4;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.IsTrue(r.Sought);
            Assert.AreEqual(100.2, r.SeekTarget, 1e-9);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            r.ExpectTimer(AsoK.T_HOLD, 0.4);
            r.ExpectRaise(AsoK.RAISE_SEEK, true);
        }

        [Test]
        public void APauseAtTheSamePositionStillUsesTheTightTolerance()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.2);
            r.Flag(AsoK.F_PAUSED, true);
            r.Anchor(100.0, 0.0);
            r.I[AsoK.I_DISC_SEQ] = 4;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            Assert.IsTrue(r.Sought);
            Assert.AreEqual(100.0, r.SeekTarget, 1e-9);
            r.ExpectRaise(AsoK.RAISE_PAUSE, true);
            r.ExpectRaise(AsoK.RAISE_SEEK, false);
        }

        [Test]
        public void TheSameSourceUnderANewIdentityIsAdoptedWithoutAReloadOrASeek()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.2);
            r.D[AsoK.D_TOL] = 2.0;
            r.D[AsoK.D_SEEK_LEAD] = 0.6;
            r.I[AsoK.I_ATTEMPT] = 3;
            r.I[AsoK.I_SYNC_GAVE_UP] = 1;
            r.I[AsoK.I_MEDIA_ID] = 8;
            int serial = r.I[AsoK.I_LOAD_SERIAL];
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(8, r.I[AsoK.I_APPLIED_MEDIA_ID]);
            Assert.AreEqual(8, r.I[AsoK.I_LOAD_MEDIA_ID]);
            Assert.AreEqual(serial, r.I[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.IsFalse(r.Sought);
            Assert.AreEqual(0.25, r.Tol, 1e-9);
            Assert.AreEqual(0.6, r.D[AsoK.D_SEEK_LEAD]);
            Assert.AreEqual(1, r.I[AsoK.I_ATTEMPT]);
            Assert.AreEqual(0, r.I[AsoK.I_SYNC_GAVE_UP]);
            r.ExpectRaise(AsoK.RAISE_MEDIA_CHANGED, true);
            r.ExpectNone(AsoK.CMD_BACKEND_STOP);
            Assert.AreEqual(8, r.I[AsoK.I_REPORT_MEDIA_ID]);
        }

        // With a successor the authority starts it in the step in which the media ended, so the phase ENDED never shows.
        [TestCase(AsoK.L_ENDED, 0, false, true, true)]
        [TestCase(AsoK.L_ENDED, 0, true, true, true)]
        [TestCase(AsoK.L_PLAYING, 0, true, true, false, Description = "skipped")]
        [TestCase(AsoK.L_STOPPED, 0, true, true, false, Description = "failed here")]
        [TestCase(AsoK.L_ENDED, AsoK.REPEAT_ONE, true, true, false, Description = "a loop has no end")]
        [TestCase(AsoK.L_ENDED, 0, true, false, false, Description = "private playback")]
        public void MediaThatPlayedOutTellsItsEndBeforeTheNextOne(int local, int repeat, bool otherSource, bool follows, bool told)
        {
            SyncRig r = Client(local, 100.0, 100.0);
            r.Repeat(repeat);
            r.I[AsoK.I_FOLLOW_SHARED] = follows ? 1 : 0;
            r.Seen();
            r.I[AsoK.I_MEDIA_ID] = 8;
            if (otherSource) ((VRCUrl[])r.Bag[AsoK.BAG_U])[AsoK.U_MAIN] = new VRCUrl("https://example.com/b.mp4");
            AsoSync.ApplyCore(r.Bag, false, false);
            r.ExpectRaise(AsoK.RAISE_MEDIA_CHANGED, true);
            r.ExpectRaise(AsoK.RAISE_END, told);
            if (!told) return;
            int[] commands = (int[])r.Bag[AsoK.BAG_CMD_I];
            int[] raised = Enumerable.Range(0, r.I[AsoK.I_CMD_COUNT]).Where(i => commands[i * 4] == AsoK.CMD_RAISE).Select(i => commands[i * 4 + 1]).ToArray();
            Assert.Less(Array.IndexOf(raised, AsoK.RAISE_END), Array.IndexOf(raised, AsoK.RAISE_MEDIA_CHANGED));
        }

        [Test]
        public void ANewIdentityLeavesNoLoadMediaIdWhereNoneWasSet()
        {
            SyncRig r = Client(AsoK.L_STOPPED, 100.0, 0.0);
            r.I[AsoK.I_LOAD_MEDIA_ID] = 0;
            r.I[AsoK.I_MEDIA_ID] = 8;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreNotEqual(AsoK.L_STOPPED, r.Local);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, r.Local);
            Assert.AreEqual(0, r.I[AsoK.I_LOAD_MEDIA_ID]);
        }

        [Test]
        public void AReloadForEveryoneRearmsAStoppedClient()
        {
            SyncRig r = Client(AsoK.L_STOPPED, 100.0, 0.0);
            r.I[AsoK.I_ATTEMPT] = 4;
            r.I[AsoK.I_STALL_COUNT] = 2;
            r.I[AsoK.I_RATE_LIMITED_RUN] = 1;
            r.I[AsoK.I_RELOAD_SEQ] = 5;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(5, r.I[AsoK.I_APPLIED_RELOAD_SEQ]);
            Assert.AreEqual(1, r.I[AsoK.I_ATTEMPT]);
            Assert.AreEqual(0, r.I[AsoK.I_STALL_COUNT]);
            Assert.AreEqual(0, r.I[AsoK.I_RATE_LIMITED_RUN]);
            Assert.AreNotEqual(AsoK.L_STOPPED, r.Local);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, r.Local);
        }

        [TestCase(AsoK.PHASE_ENDED)]
        [TestCase(AsoK.PHASE_FAILED)]
        public void ARearmThatArrivesWithTheEndOfTheMediaKeepsTheReport(int phase)
        {
            SyncRig r = Client(AsoK.L_STOPPED, 100.0, 0.0);
            r.I[AsoK.I_REPORT_STATE] = AsoK.REP_FAILED;
            r.I[AsoK.I_REPORT_VALUE] = AsoK.FAIL_PLAYER;
            r.I[AsoK.I_PHASE] = phase;
            r.I[AsoK.I_RELOAD_SEQ] = 5;
            AsoSync.ApplyCore(r.Bag, false, false);
            r.ExpectNone(AsoK.CMD_LOAD_REQUEST);
            Assert.AreEqual(AsoK.REP_FAILED, r.I[AsoK.I_REPORT_STATE], "nothing is loaded that could report again");
            r.ExpectCount(AsoK.CMD_SEND_REPORT, 1);
        }

        [TestCase(AsoK.L_RETRY_WAIT)]
        [TestCase(AsoK.L_WAIT_SLOT)]
        public void ARearmThatArrivesWithTheEndOfTheMediaIsAnsweredByAClientThatGaveUpAndStillTried(int local)
        {
            SyncRig r = Client(local, 100.0, 0.0);
            r.I[AsoK.I_REPORT_STATE] = AsoK.REP_FAILED;
            r.I[AsoK.I_REPORT_VALUE] = AsoK.FAIL_PLAYER;
            r.I[AsoK.I_LOCAL_FAIL_CLASS] = AsoK.FAIL_PLAYER;
            r.I[AsoK.I_PHASE] = AsoK.PHASE_ENDED;
            r.I[AsoK.I_RELOAD_SEQ] = 5;
            AsoSync.ApplyCore(r.Bag, false, false);
            r.ExpectNone(AsoK.CMD_LOAD_REQUEST);
            Assert.AreEqual(AsoK.L_STOPPED, r.Local);
            Assert.AreEqual(AsoK.REP_FAILED, r.I[AsoK.I_REPORT_STATE]);
            r.ExpectCount(AsoK.CMD_SEND_REPORT, 1);
        }

        [Test]
        public void AStoppedClientStaysStoppedWithoutARearm()
        {
            SyncRig r = Client(AsoK.L_STOPPED, 100.0, 0.0);
            r.I[AsoK.I_DISC_SEQ] = 9;
            AsoSync.ApplyCore(r.Bag, true, false);
            Assert.AreEqual(AsoK.L_STOPPED, r.Local);
            r.ExpectNone(AsoK.CMD_LOAD_REQUEST);
        }

        [Test]
        public void AReloadForEveryoneLoadsAgainOnAClientThatPlaysOrWaitsForARetry()
        {
            foreach (int local in new[] { AsoK.L_PLAYING, AsoK.L_HOLD, AsoK.L_ENDED, AsoK.L_RETRY_WAIT })
            {
                SyncRig r = Client(local, 100.0, 100.0);
                r.I[AsoK.I_RELOAD_SEQ] = 5;
                AsoSync.ApplyCore(r.Bag, false, false);
                Assert.AreEqual(AsoK.L_WAIT_SLOT, r.Local, "from " + local);
                r.ExpectCount(AsoK.CMD_LOAD_REQUEST, 1);
            }
        }

        [TestCase(AsoK.L_WAIT_SLOT)]
        [TestCase(AsoK.L_LOADING)]
        public void AReloadForEveryoneDuringARetryTakesTheFailureBack(int local)
        {
            SyncRig r = Client(local, 100.0, 0.0);
            r.I[AsoK.I_REPORT_STATE] = AsoK.REP_FAILED;
            r.I[AsoK.I_REPORT_VALUE] = AsoK.FAIL_PLAYER;
            r.I[AsoK.I_RELOAD_SEQ] = 5;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(local, r.Local, "the load goes on");
            r.ExpectReport(AsoK.REP_TRYING);
        }

        [TestCase(AsoK.L_RETRY_WAIT, AsoK.L_WAIT_SLOT)]
        [TestCase(AsoK.L_WAIT_SLOT, AsoK.L_WAIT_SLOT)]
        [TestCase(AsoK.L_LOADING, AsoK.L_LOADING)]
        public void TheSameLinkAsNewMediaDoesNotInheritTheFailure(int local, int then)
        {
            SyncRig r = Client(local, 100.0, 0.0);
            r.I[AsoK.I_REPORT_STATE] = AsoK.REP_FAILED;
            r.I[AsoK.I_REPORT_VALUE] = AsoK.FAIL_PLAYER;
            r.I[AsoK.I_MEDIA_ID]++;
            r.I[AsoK.I_WAIT_PRIO] = AsoK.PRIO_RETRY;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(then, r.Local);
            r.ExpectReport(AsoK.REP_TRYING);
            Assert.AreEqual(r.I[AsoK.I_MEDIA_ID], r.I[AsoK.I_REPORT_MEDIA_ID]);
            if (then == AsoK.L_WAIT_SLOT) r.ExpectI(AsoK.CMD_LOAD_REQUEST, AsoK.PRIO_ACTIVE);
        }

        [TestCase(AsoK.L_RETRY_WAIT, AsoK.PHASE_FAILED)]
        [TestCase(AsoK.L_WAIT_SLOT, AsoK.PHASE_FAILED)]
        [TestCase(AsoK.L_RETRY_WAIT, AsoK.PHASE_ENDED)]
        public void AClientThatGaveUpKeepsItsErrorWhenTheMediaIsOver(int local, int phase)
        {
            SyncRig r = Client(local, 100.0, 0.0);
            r.I[AsoK.I_REPORT_STATE] = AsoK.REP_FAILED;
            r.I[AsoK.I_LOCAL_FAIL_CLASS] = AsoK.FAIL_PLAYER;
            r.I[AsoK.I_PHASE] = phase;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(AsoK.L_STOPPED, r.Local);
            Assert.AreEqual(AsoK.FAIL_PLAYER, r.I[AsoK.I_LOCAL_FAIL_CLASS]);
            Assert.AreEqual(AsoK.OUT_ERROR, r.I[AsoK.I_OUT_STATE]);
            Assert.AreEqual(0, r.I[AsoK.I_TIMER_ARMED + AsoK.T_RETRY]);
        }

        [Test]
        public void ALoadThatFailsAfterTheMediaIsOverIsNotTriedOn()
        {
            SyncRig r = Client(AsoK.L_LOADING, 100.0, 0.0);
            r.I[AsoK.I_ATTEMPT] = AsoRetry.VOD_ATTEMPTS;
            r.I[AsoK.I_PHASE] = AsoK.PHASE_FAILED;
            AsoLoad.Fail(r.Bag, AsoK.FAIL_TIMEOUT);
            Assert.AreEqual(AsoK.L_STOPPED, r.Local);
        }

        // Each loads the same media again: a reload, a stall, an error and another backend for everyone.
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void AViewerWhoDoesNotFollowComesBackToTheOwnPosition(int why)
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 250.0);
            r.I[AsoK.I_FOLLOW_SHARED] = 0;
            r.D[AsoK.D_LAST_POS] = 250.0;
            if (why == 0) AsoLoad.Reload(r.Bag, AsoK.PRIO_ACTIVE);
            else if (why == 1) AsoLoad.Fail(r.Bag, AsoK.FAIL_STALL);
            else if (why == 2)
            {
                r.I[AsoK.I_SAMPLE_FLAGS] = 0;
                r.D[AsoK.D_SAMPLE_POS] = 0.0;
                AsoLoad.Fail(r.Bag, AsoK.FAIL_PLAYER);
            }
            else
            {
                r.Flag(AsoK.BACKEND_AVPRO << AsoK.F_BACKEND_HINT_SHIFT, true);
                AsoSync.ApplyCore(r.Bag, false, false);
            }
            Assert.AreNotEqual(AsoK.L_PLAYING, r.Local);
            // Nothing is loaded now, so a second reload has no better position.
            r.D[AsoK.D_SAMPLE_POS] = 0.0;
            AsoLoad.Reload(r.Bag, AsoK.PRIO_ACTIVE);
            r.I[AsoK.I_LOCAL] = AsoK.L_HOLD;
            r.D[AsoK.D_LOCAL_DURATION] = 600.0;
            Discontinuity(r, true);
            Assert.AreEqual(250.0, r.SeekTarget, 1e-9);
            Discontinuity(r, true);
            Assert.IsFalse(r.Sought, "the position is used once");
        }

        [Test]
        public void FollowingAgainForgetsTheOwnPosition()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 250.0);
            r.I[AsoK.I_FOLLOW_SHARED] = 0;
            AsoLoad.Reload(r.Bag, AsoK.PRIO_ACTIVE);
            AsoSync.OnUser(r.Bag, AsoK.USER_FOLLOW, 1, 0.0);
            AsoSync.OnUser(r.Bag, AsoK.USER_FOLLOW, 0, 0.0);
            r.I[AsoK.I_LOCAL] = AsoK.L_HOLD;
            Discontinuity(r, true);
            Assert.IsFalse(r.Sought);
        }

        [Test]
        public void AResumeRenewsTheReloadStampWithoutLoadingAgain()
        {
            SyncRig r = Client(AsoK.L_HOLD, 100.0, 100.0);
            r.I[AsoK.I_PREV_PAUSED] = 1;
            r.I[AsoK.I_RELOAD_SEQ] = 5;
            r.I[AsoK.I_DISC_SEQ] = 9;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            r.ExpectNone(AsoK.CMD_LOAD_REQUEST);
        }

        [Test]
        public void AReloadForEveryoneForgetsEveryDeadLink()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.0);
            AsoRetry.RememberDead(r.Bag, 11);
            AsoRetry.RememberDead(r.Bag, 12);
            r.I[AsoK.I_RELOAD_SEQ] = 5;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.IsFalse(AsoRetry.IsKnownDead(r.Bag, 11));
            Assert.IsFalse(AsoRetry.IsKnownDead(r.Bag, 12));
        }

        [Test]
        public void MediaThatFailsForEveryoneIsToldToAClientThatHadStoppedBefore()
        {
            SyncRig r = Client(AsoK.L_STOPPED, 100.0, 0.0);
            r.I[AsoK.I_PHASE] = AsoK.PHASE_FAILED;
            AsoSync.ApplyCore(r.Bag, false, false);
            r.ExpectRaise(AsoK.RAISE_LOCAL_STATE_CHANGED, true);
        }

        [Test]
        public void TheLoadGateStartsALoadOnEveryCoreThatWantsOne()
        {
            SyncRig r = Client(AsoK.L_NONE, 100.0, 0.0);
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, r.Local);
            r.Expect(AsoK.CMD_LOAD_REQUEST);
            r.ExpectNone(AsoK.CMD_BACKEND_SPEED);
        }

        [TestCase(AsoK.L_WAIT_SLOT)]
        [TestCase(AsoK.L_RETRY_WAIT)]
        public void MediaThatEndedBeforeThisClientLoadedCancelsTheWait(int local)
        {
            SyncRig r = Client(local, 100.0, 0.0);
            r.I[AsoK.I_OUT_STATE] = AsoK.OUT_LOADING;
            r.I[AsoK.I_PHASE] = AsoK.PHASE_ENDED;
            r.I[AsoK.I_TIMER_ARMED + AsoK.T_RETRY] = 1;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(AsoK.L_NONE, r.Local);
            Assert.AreEqual(AsoK.OUT_STANDBY, r.I[AsoK.I_OUT_STATE]);
            r.Expect(AsoK.CMD_LOAD_CANCEL);
            r.ExpectNoTimer(AsoK.T_RETRY);
            r.ExpectI(AsoK.CMD_OUTPUT_STATE, AsoK.OUT_STANDBY);
            r.ExpectRaise(AsoK.RAISE_END, true);
        }

        [Test]
        public void ALoadInFlightIsNotCancelledByAnEndedPhase()
        {
            SyncRig r = Client(AsoK.L_LOADING, 100.0, 0.0);
            r.I[AsoK.I_PHASE] = AsoK.PHASE_ENDED;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(AsoK.L_LOADING, r.Local);
            r.ExpectNone(AsoK.CMD_LOAD_CANCEL);
        }

        [Test]
        public void ASourceChangeInvalidatesTheLoadAndStartsTheNewOne()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.0);
            r.I[AsoK.I_FOLLOW_SHARED] = 0;
            r.I[AsoK.I_LOCAL_PAUSED] = 1;
            r.I[AsoK.I_SPEED_RELOAD_PENDING] = 1;
            r.I[AsoK.I_SYNC_GAVE_UP] = 1;
            r.I[AsoK.I_ATTEMPT] = 3;
            r.D[AsoK.D_TOL] = 2.0;
            r.D[AsoK.D_SEEK_LEAD] = 0.5;
            int serial = r.I[AsoK.I_LOAD_SERIAL];
            r.I[AsoK.I_MEDIA_ID] = 8;
            ((VRCUrl[])r.Bag[AsoK.BAG_U])[AsoK.U_MAIN] = new VRCUrl("https://example.com/b.mp4");
            foreach (int timer in Timers) r.I[AsoK.I_TIMER_ARMED + timer] = 1;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, r.Local);
            Assert.AreNotEqual(serial, r.I[AsoK.I_LOAD_SERIAL]);
            Assert.AreEqual(8, r.I[AsoK.I_APPLIED_MEDIA_ID]);
            Assert.AreEqual("https://example.com/b.mp4", ((string[])r.Bag[AsoK.BAG_S])[AsoK.S_APPLIED_MAIN]);
            Assert.AreEqual(0, r.I[AsoK.I_LOCAL_PAUSED], "a media change clears the private pause");
            Assert.AreEqual(0, r.I[AsoK.I_SPEED_RELOAD_PENDING]);
            Assert.AreEqual(0, r.I[AsoK.I_SYNC_GAVE_UP]);
            Assert.AreEqual(1, r.I[AsoK.I_ATTEMPT]);
            Assert.AreEqual(0.5, r.D[AsoK.D_SEEK_LEAD], "the delay of the device is still the same");
            Assert.AreEqual(AsoK.UNKNOWN_POS, AsoSync.Pos(r.Bag));
            Assert.IsFalse(r.Sought);
            r.Expect(AsoK.CMD_BACKEND_STOP);
            r.ExpectRaise(AsoK.RAISE_MEDIA_CHANGED, true);
            foreach (int timer in Timers) r.ExpectNoTimer(timer);
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.IsFalse(AsoLoad.SourceChanged(r.Bag), "the applied source is remembered");
        }

        [Test]
        public void ALiveOrBackendHintIsPartOfTheSource()
        {
            foreach (int hint in new[] { AsoK.F_LIVE_HINT, AsoK.BACKEND_AVPRO << AsoK.F_BACKEND_HINT_SHIFT })
            {
                SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.0);
                int serial = r.I[AsoK.I_LOAD_SERIAL];
                r.I[AsoK.I_FLAGS] |= hint;
                AsoSync.ApplyCore(r.Bag, false, false);
                Assert.AreNotEqual(serial, r.I[AsoK.I_LOAD_SERIAL]);
                Assert.AreEqual(hint, r.I[AsoK.I_APPLIED_HINTS]);
            }
        }

        [Test]
        public void StoppedMediaGoesToStandby()
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.0);
            r.I[AsoK.I_MEDIA_ID] = 0;
            r.I[AsoK.I_PHASE] = AsoK.PHASE_IDLE;
            ((VRCUrl[])r.Bag[AsoK.BAG_U])[AsoK.U_MAIN] = VRCUrl.Empty;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(AsoK.L_NONE, r.Local);
            Assert.AreEqual(AsoK.OUT_STANDBY, r.I[AsoK.I_OUT_STATE]);
            Assert.AreEqual(0, r.I[AsoK.I_APPLIED_MEDIA_ID]);
            r.ExpectRaise(AsoK.RAISE_MEDIA_CHANGED, true);
            r.ExpectRaise(AsoK.RAISE_STOP, true);
            r.ExpectRaise(AsoK.RAISE_END, false);
            r.ExpectNone(AsoK.CMD_LOAD_REQUEST);
        }

        [Test]
        public void TheToleranceStartsAtTheFloorOfTheActiveBackend()
        {
            foreach (int backend in new[] { AsoK.BACKEND_UNITY, AsoK.BACKEND_AVPRO })
            {
                SyncRig r = Client(AsoK.L_HOLD, 100.0, 0.0);
                r.I[AsoK.I_ACTIVE_BACKEND] = backend;
                r.D[AsoK.D_TOL] = 0.0;
                AsoSync.ApplyCore(r.Bag, true, false);
                Assert.AreEqual(backend == AsoK.BACKEND_AVPRO ? 0.4 : 0.25, r.Tol, 1e-9);
            }
        }

        [TestCase(0, AsoK.RAISE_PAUSE)]
        [TestCase(1, AsoK.RAISE_PLAY)]
        [TestCase(2, AsoK.RAISE_END)]
        [TestCase(3, AsoK.RAISE_SPEED_CHANGED)]
        [TestCase(4, AsoK.RAISE_REPEAT_CHANGED)]
        [TestCase(5, AsoK.RAISE_REPEAT_CHANGED)]
        [TestCase(6, AsoK.RAISE_AB_CHANGED)]
        [TestCase(7, AsoK.RAISE_VIDEO_MODE_CHANGED)]
        [TestCase(8, AsoK.RAISE_VIDEO_MODE_CHANGED)]
        [TestCase(9, AsoK.RAISE_LOCK_CHANGED)]
        [TestCase(10, AsoK.RAISE_TITLE_CHANGED)]
        [TestCase(11, AsoK.RAISE_DURATION_CHANGED)]
        [TestCase(12, AsoK.RAISE_LIVE_CHANGED)]
        [TestCase(13, AsoK.RAISE_SUBTITLE_TRACKS_CHANGED)]
        [TestCase(14, AsoK.RAISE_SEEK)]
        public void ApplyCoreRaisesTheListenerEventForWhatChanged(int change, int expected)
        {
            SyncRig r = Client(AsoK.L_PLAYING, 100.0, 100.0);
            if (change == 1)
            {
                r.Flag(AsoK.F_PAUSED, true);
                r.Seen();
            }
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(0, r.Count(AsoK.CMD_RAISE), "an unchanged core raises nothing");
            r.Step();
            switch (change)
            {
                case 0: r.Flag(AsoK.F_PAUSED, true); break;
                case 1: r.Flag(AsoK.F_PAUSED, false); break;
                case 2: r.I[AsoK.I_PHASE] = AsoK.PHASE_ENDED; break;
                case 3: r.D[AsoK.D_SPEED] = 1.5; break;
                case 4: r.Repeat(AsoK.REPEAT_ALL); break;
                case 5: r.Flag(AsoK.F_SHUFFLE, true); break;
                case 6: r.AB(50.0, 150.0); break;
                case 7: r.I[AsoK.I_FLAGS] |= 2 << AsoK.F_STEREO_SHIFT; break;
                case 8: r.I[AsoK.I_FLAGS] |= 1 << AsoK.F_PROJECTION_SHIFT; break;
                case 9: r.Flag(AsoK.F_LOCKED, true); break;
                case 10: ((string[])r.Bag[AsoK.BAG_S])[AsoK.S_TITLE] = "A title"; break;
                case 11: r.D[AsoK.D_DURATION] = 620.0; break;
                case 12: r.D[AsoK.D_DURATION] = -1.0; break;
                case 13:
                    r.Bag[AsoK.BAG_SUB_URL] = new[] { new VRCUrl("https://example.com/a.srt") };
                    r.Bag[AsoK.BAG_SUB_LANG] = new[] { "en" };
                    break;
                default:
                    r.D[AsoK.D_ANCHOR_MEDIA] += 60.0;
                    r.I[AsoK.I_DISC_SEQ]++;
                    break;
            }
            AsoSync.ApplyCore(r.Bag, false, false);
            r.ExpectRaise(expected, true);
            r.Step();
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(0, r.Count(AsoK.CMD_RAISE), "raised once");
        }

        [Test]
        public void TheFirstCoreOfAPlayingInstanceRaisesPlay()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(100.0);
            r.I[AsoK.I_LOCAL] = AsoK.L_STOPPED;
            r.Step();
            AsoSync.ApplyCore(r.Bag, false, false);
            r.ExpectRaise(AsoK.RAISE_PLAY, true);
            r.ExpectRaise(AsoK.RAISE_SPEED_CHANGED, false);
            r.ExpectRaise(AsoK.RAISE_SEEK, false);
            r.ExpectRaise(AsoK.RAISE_DURATION_CHANGED, true);
        }

        [Test]
        public void TheFirstEntrySetsTheModuleDefaults()
        {
            SyncRig r = new SyncRig();
            Assert.AreEqual(1, r.I[AsoK.I_FOLLOW_SHARED]);
            Assert.AreEqual(AsoK.NO_TIME, r.D[AsoK.D_BUFFER_SINCE]);
            Assert.AreEqual(AsoK.NO_TIME, r.D[AsoK.D_HEALTHY_SINCE]);
            Assert.AreEqual(AsoK.NO_TIME, r.D[AsoK.D_DUR_AT_READY]);
            r.I[AsoK.I_FOLLOW_SHARED] = 0;
            AsoSync.OnUser(r.Bag, 0, 0, 0.0);
            Assert.AreEqual(0, r.I[AsoK.I_FOLLOW_SHARED], "only once");
        }

        // The seek distance is a whole number of loop lengths and one end of it lies before A.
        [TestCase(10.0, 30.0)]
        [TestCase(65.0, 25.0)]
        [TestCase(25.0, 65.0)]
        public void ASeekAcrossAMultipleOfTheLoopLengthOutsideTheRangeIsApplied(double from, double to)
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.AB(60.0, 70.0);
            r.At(from).Loaded(AsoK.L_PLAYING, 600.0, from);
            r.D[AsoK.D_ANCHOR_SERVER] = r.D[AsoK.D_NOW_SERVER];
            r.D[AsoK.D_START_DELAY] = 0.4;
            r.D[AsoK.D_ANCHOR_MEDIA] = to;
            r.I[AsoK.I_DISC_SEQ]++;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            Assert.IsTrue(r.Sought);
            Assert.AreEqual(to, r.SeekTarget, 1e-9);
            r.ExpectRaise(AsoK.RAISE_SEEK, true);
        }

        [Test]
        public void RepeatOneOnALaterPassPlaysAndCastsNoEndVote()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.D[AsoK.D_DURATION] = 100.0;
            r.At(150.0).Loaded(AsoK.L_HOLD, 100.0, 50.0);
            Discontinuity(r, false);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.IsFalse(r.Sought);
            r.ExpectReport(AsoK.REP_READY);
        }

        [Test]
        public void RepeatOneWithAnUnknownSharedDurationIsNotSoughtByAReapply()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.D[AsoK.D_DURATION] = 0.0;
            r.At(700.0).Loaded(AsoK.L_PLAYING, 90.0, 40.0);
            AsoSync.ApplyCore(r.Bag, true, false);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.IsFalse(r.Sought);
        }

        [Test]
        public void ANewIdentityRekeysTheReportOfAClientThatIsStillLoading()
        {
            SyncRig r = Client(AsoK.L_LOADING, 100.0, 0.0);
            r.I[AsoK.I_REPORT_STATE] = AsoK.REP_TRYING;
            r.I[AsoK.I_REPORT_MEDIA_ID] = 7;
            r.I[AsoK.I_MEDIA_ID] = 8;
            AsoSync.ApplyCore(r.Bag, false, false);
            Assert.AreEqual(AsoK.L_LOADING, r.Local);
            Assert.AreEqual(8, r.I[AsoK.I_REPORT_MEDIA_ID]);
            Assert.AreEqual(AsoK.REP_TRYING, r.I[AsoK.I_REPORT_STATE]);
            r.ExpectCount(AsoK.CMD_SEND_REPORT, 1);
        }

        [Test]
        public void ACoreThatWasNeverAppliedRunsTheBackendAtSpeedOne()
        {
            SyncRig r = new SyncRig();
            r.D[AsoK.D_SPEED] = 0.0;
            AsoSync.ApplyCore(r.Bag, true, false);
            Assert.AreEqual(1.0, r.D[AsoK.D_SEEN_SPEED]);
            r.ExpectD(AsoK.CMD_BACKEND_SPEED, 1.0);
            r.ExpectRaise(AsoK.RAISE_SPEED_CHANGED, false);
        }

        [Test]
        public void TheFirstCoreReportsTheTitleAndTheSubtitleTracksItArrivesWith()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(100.0);
            r.Bag[AsoK.BAG_SUB_URL] = new[] { new VRCUrl("https://example.com/a.srt") };
            r.Bag[AsoK.BAG_SUB_LANG] = new[] { "en" };
            ((string[])r.Bag[AsoK.BAG_S])[AsoK.S_TITLE] = "t";
            r.I[AsoK.I_SYNC_INIT] = 0;
            r.Step();
            AsoSync.ApplyCore(r.Bag, false, false);
            r.ExpectRaise(AsoK.RAISE_TITLE_CHANGED, true);
            r.ExpectRaise(AsoK.RAISE_SUBTITLE_TRACKS_CHANGED, true);
        }

        [Test]
        public void AnEmptyTrackListOfAnyShapeIsNoSubtitleChange()
        {
            object[] empty = { null, new VRCUrl[0], new VRCUrl[3], new[] { VRCUrl.Empty, null } };
            foreach (object urls in empty)
            {
                SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(100.0);
                r.Bag[AsoK.BAG_SUB_URL] = urls;
                r.Bag[AsoK.BAG_SUB_LANG] = urls == null ? null : new string[((VRCUrl[])urls).Length];
                r.I[AsoK.I_SYNC_INIT] = 0;
                r.Step();
                AsoSync.ApplyCore(r.Bag, false, false);
                Assert.AreEqual(0, r.I[AsoK.I_SEEN_SUBS]);
                r.ExpectRaise(AsoK.RAISE_SUBTITLE_TRACKS_CHANGED, false);
            }
        }
    }
}
