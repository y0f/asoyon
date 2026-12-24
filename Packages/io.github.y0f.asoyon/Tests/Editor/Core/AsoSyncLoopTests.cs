using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoSyncLoopTests
    {
        // A client playing an A-B range of 10..20 whose shared clock stands at raw.
        private static SyncRig Range(double raw, double localDuration, int local)
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.AB(10.0, 20.0);
            r.Anchor(10.0, raw - 10.0).Loaded(local, localDuration, 0.0);
            return r;
        }

        [Test]
        public void ArmLoopWrapDoesNothingWithoutARange()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.At(100.0).Loaded(AsoK.L_PLAYING, 600.0, 100.0);
            AsoSync.ArmLoopWrap(r.Bag);
            r.ExpectNoTimer(AsoK.T_WRAP);
            r.ExpectNone(AsoK.CMD_TIMER);
        }

        // raw, offset, speed -> delay
        [TestCase(14.0, 0.0, 1.0, 6.0)]
        [TestCase(14.0, 0.0, 2.0, 3.0)]
        [TestCase(14.0, 2.5, 1.0, 3.5)]
        [TestCase(19.9, 0.0, 1.0, 0.25)]
        [TestCase(33.0, 0.0, 1.0, 7.0)]
        public void TheWrapIsScheduledFromTheSharedClock(double raw, double offset, double speed, double delay)
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.AB(10.0, 20.0);
            r.D[AsoK.D_SPEED] = speed;
            r.Anchor(10.0, (raw - 10.0) / speed).Loaded(AsoK.L_PLAYING, 600.0, 3.0);
            r.D[AsoK.D_USER_OFFSET] = offset;
            AsoSync.ArmLoopWrap(r.Bag);
            r.ExpectTimer(AsoK.T_WRAP, delay);
        }

        [Test]
        public void TheWrapTimerSeeksOnceToTheWrappedTargetAndArmsTheNextPass()
        {
            SyncRig r = Range(20.05, 600.0, AsoK.L_PLAYING);
            r.D[AsoK.D_SEEK_LEAD] = 0.2;
            r.D[AsoK.D_SAMPLE_POS] = 20.05;
            AsoSync.OnWrapTimer(r.Bag);
            Assert.IsTrue(r.Sought);
            Assert.AreEqual(10.25, r.SeekTarget, 1e-9);
            Assert.AreEqual(0, r.I[AsoK.I_LANDING_CHECK_PENDING]);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            r.ExpectTimer(AsoK.T_WRAP, 9.95);
            r.ExpectCount(AsoK.CMD_BACKEND_SEEK, 1);
        }

        [TestCase(AsoK.L_PLAYING)]
        [TestCase(AsoK.L_ENDED)]
        public void TheSeekOfAWrapIsLoggedWithItsCause(int local)
        {
            SyncRig r = Range(20.05, 600.0, local);
            r.D[AsoK.D_SAMPLE_POS] = 20.05;
            AsoSync.OnWrapTimer(r.Bag);
            r.ExpectCount(AsoK.CMD_BACKEND_SEEK, 1);
            int[] cmd = (int[])r.Bag[AsoK.BAG_CMD_I];
            int found = 0;
            for (int i = 0; i < r.I[AsoK.I_CMD_COUNT]; i++)
            {
                if (cmd[i * 4] != AsoK.CMD_LOG) continue;
                found++;
                CollectionAssert.AreEqual(new[] { AsoK.LOG_INFO, AsoK.LC_SYNC_SEEK, AsoK.SEEK_WRAP }, new[] { cmd[i * 4 + 1], cmd[i * 4 + 2], cmd[i * 4 + 3] });
                Assert.AreEqual(10.0, ((double[])r.Bag[AsoK.BAG_CMD_D])[i], 1e-9, "a whole range from the target");
            }
            Assert.AreEqual(1, found);
        }

        [Test]
        public void AWrapTimerThatFiresEarlySeeksToAAndCannotFireAgainAtOnce()
        {
            SyncRig r = Range(19.95, 600.0, AsoK.L_PLAYING);
            AsoSync.OnWrapTimer(r.Bag);
            Assert.AreEqual(10.0, r.SeekTarget, 1e-9);
            r.ExpectTimer(AsoK.T_WRAP, 10.05);
        }

        [Test]
        public void AWrapTakenEarlyDoesNotMakeTheNextTimerEarlier()
        {
            SyncRig r = Range(19.95, 600.0, AsoK.L_PLAYING);
            AsoSync.OnWrapTimer(r.Bag);
            r.ExpectTimer(AsoK.T_WRAP, 10.05);
            // The next timer comes due at the shared wrap, where the target has wrapped: one seek, and a full pass to the next.
            r.Anchor(10.0, 20.0);
            r.Mark();
            AsoSync.OnWrapTimer(r.Bag);
            Assert.AreEqual(10.0, r.SeekTarget, 1e-9);
            r.ExpectTimer(AsoK.T_WRAP, 10.0);
            r.ExpectCount(AsoK.CMD_BACKEND_SEEK, 1);
        }

        // Lossy-local seed 1789573: the load ended a moment before the wrap, and the seek of the start still settles.
        [Test]
        public void AWrapThatComesWhileTheSeekToBSettlesIsTaken()
        {
            SyncRig r = Range(19.95, 600.0, AsoK.L_PLAYING);
            AsoSync.Seek(r.Bag, 19.95);
            AsoSync.ArmLoopWrap(r.Bag);
            r.Advance(0.25);
            AsoSync.OnWrapTimer(r.Bag);
            r.ExpectCount(AsoK.CMD_BACKEND_SEEK, 2);
            Assert.AreEqual(10.2, r.SeekTarget, 1e-9);
        }

        // Lossy-local seed 445706.
        [TestCase(18.8, AsoK.L_PLAYING)]
        [TestCase(19.3, AsoK.L_PLAYING)]
        [TestCase(19.5, AsoK.L_ENDED)]
        public void AToleranceWiderThanTheRangeDoesNotKeepAClientParked(double shared, int local)
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.AB(18.8, 20.0);
            r.Anchor(shared, 0.0).Loaded(AsoK.L_ENDED, 20.0, 20.0);
            r.D[AsoK.D_TOL] = 1.27;
            AsoSync.OnWrapTimer(r.Bag);
            Assert.AreEqual(local, r.Local);
        }

        // Wake-late seed 3356580: the end event of the file was lost as well, and the client stood at its last frame until the late wrap.
        [TestCase(false)]
        [TestCase(true)]
        public void AFreezeSendsTheWrapTimerBackToTheSharedClock(bool frozen)
        {
            SyncRig r = Range(12.0, 600.0, AsoK.L_PLAYING);
            AsoSync.ArmLoopWrap(r.Bag);
            r.ExpectTimer(AsoK.T_WRAP, 8.0);
            r.I[AsoK.I_FIRST_STEP_DONE] = 1;
            r.I[AsoK.I_OWNER_ID] = 9;
            r.I[AsoK.I_PREV_OWNER_ID] = 9;
            r.D[AsoK.D_LAST_STEP_LOCAL] = r.Now;
            r.D[AsoK.D_LAST_STEP_SERVER] = r.D[AsoK.D_NOW_SERVER];
            r.D[AsoK.D_TIMER_DUE + AsoK.T_TICK] = r.Now + 0.5;
            if (frozen) r.D[AsoK.D_NOW_SERVER] += 5.0;
            r.D[AsoK.D_SAMPLE_POS] = frozen ? 17.0 : 12.0;
            AsoRole.UpdateRole(r.Bag, false);
            r.ExpectTimer(AsoK.T_WRAP, frozen ? 0.0 : 8.0);
            if (!frozen) return;
            r.Mark();
            AsoSync.OnWrapTimer(r.Bag);
            Assert.IsFalse(r.Sought, "the decoder ran on with the others");
            r.ExpectTimer(AsoK.T_WRAP, 3.0);
        }

        // Hung-reverted seed 1520663: a core that arrived a moment after the wrap put the clock a moment before it again.
        [Test]
        public void AWrapWithALongLeadIsNotTakenTwice()
        {
            SyncRig r = Range(20.0, 600.0, AsoK.L_PLAYING);
            r.D[AsoK.D_SEEK_LEAD] = 1.3;
            AsoSync.OnWrapTimer(r.Bag);
            Assert.AreEqual(11.3, r.SeekTarget, 1e-9);
            r.Anchor(10.0, 9.999);
            AsoSync.ApplyCore(r.Bag, true, false);
            r.ExpectTimer(AsoK.T_WRAP, 0.25);
            r.Advance(0.25);
            AsoSync.OnWrapTimer(r.Bag);
            r.ExpectCount(AsoK.CMD_BACKEND_SEEK, 1);
        }

        [Test]
        public void AWrapTimerThatComesAwayFromTheWrapSeeksNothingWhenTheDecoderIsOnTarget()
        {
            // The local clock stood still while the client slept: the timer of the pass before comes due in the middle of this one.
            SyncRig r = Range(14.0, 600.0, AsoK.L_PLAYING);
            r.D[AsoK.D_SAMPLE_POS] = 14.02;
            AsoSync.OnWrapTimer(r.Bag);
            Assert.IsFalse(r.Sought);
            r.ExpectTimer(AsoK.T_WRAP, 6.0);
        }

        [Test]
        public void AWrapTimerThatComesLateSeeksADecoderThatRanPastTheRange()
        {
            SyncRig r = Range(14.0, 600.0, AsoK.L_PLAYING);
            r.D[AsoK.D_SAMPLE_POS] = 24.0;
            AsoSync.OnWrapTimer(r.Bag);
            Assert.AreEqual(14.0, r.SeekTarget, 1e-9);
            r.ExpectTimer(AsoK.T_WRAP, 6.0);
        }

        [Test]
        public void AWrapTimerInTheStepThatExtendsTheStartLeavesTheSeekToTheDiscontinuity()
        {
            // The claim became authority in this step and wrote a new start; the core is applied after the timer has run.
            SyncRig r = Range(19.98, 600.0, AsoK.L_PLAYING);
            r.D[AsoK.D_SAMPLE_POS] = 19.98;
            r.Anchor(10.0, -2.0);
            r.I[AsoK.I_DISC_SEQ] = 4;
            AsoSync.OnWrapTimer(r.Bag);
            AsoSync.ApplyCore(r.Bag, false, false);
            r.ExpectCount(AsoK.CMD_BACKEND_SEEK, 1);
            Assert.AreEqual(10.0, r.SeekTarget, 1e-9);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            r.ExpectTimer(AsoK.T_HOLD, 2.0);
        }

        [Test]
        public void AClientParkedAsAStreamRejoinsTheLoopWhenTheMediaTurnsOutToBeAFile()
        {
            // It reached its end while the shared duration said "live" and waits there; the duration is known now, and no discontinuity follows.
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.AB(10.0, 20.0);
            r.Anchor(10.0, 14.0).Loaded(AsoK.L_ENDED, 20.0, 19.9);
            r.I[AsoK.I_LOCAL_LIVE] = 1;
            AsoSync.LocalPlayback(r.Bag);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.IsTrue(r.Sought);
            Assert.AreEqual(0, r.I[AsoK.I_LOCAL_LIVE]);
        }

        [TestCase(AsoK.PHASE_PLAYING, true, true, true)]
        [TestCase(AsoK.PHASE_PLAYING, true, false, false)]
        [TestCase(AsoK.PHASE_PLAYING, false, true, false)]
        [TestCase(AsoK.PHASE_ENDED, true, true, false)]
        public void ABackendThatLosesItsMediaAtTheEndIsReloadedOnlyForALoop(int phase, bool loop, bool follow, bool reloads)
        {
            SyncRig r = Lost(phase, loop, follow);
            Assert.AreEqual(reloads ? AsoK.L_RETRY_WAIT : AsoK.L_ENDED, r.Local);
            r.Expect(AsoK.CMD_BACKEND_STOP);
            Assert.IsFalse(AsoLoad.ObservesLive(r.Bag), "no duration, but no stream either");
        }

        [Test]
        public void ALostBackendAtTheEndIsLoadedAgainWhenTheMediaGoesOn()
        {
            SyncRig r = Lost(AsoK.PHASE_PLAYING, false, true);
            AsoSync.ApplyDiscontinuity(r.Bag, 0.1, false);
            Assert.AreEqual(AsoK.L_ENDED, r.Local, "the shared position is still past its end");
            r.At(100.0);
            AsoSync.ApplyDiscontinuity(r.Bag, 0.1, false);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, r.Local);
        }

        [Test]
        public void APrivateSeekLoadsALostBackendAgain()
        {
            SyncRig r = Lost(AsoK.PHASE_PLAYING, false, false);
            AsoSync.OnUser(r.Bag, AsoK.USER_LOCAL_SEEK, 0, 50.0);
            Assert.AreEqual(AsoK.L_WAIT_SLOT, r.Local);
            Assert.IsFalse(r.Sought);
        }

        private static SyncRig Lost(int phase, bool loop, bool follow)
        {
            SyncRig r = new SyncRig().Media(phase);
            if (loop) r.AB(590.0, 600.0);
            r.At(600.0).Loaded(AsoK.L_ENDED, 600.0, 600.0);
            r.I[AsoK.I_FOLLOW_SHARED] = follow ? 1 : 0;
            r.I[AsoK.I_ACTIVE_BACKEND] = AsoK.BACKEND_AVPRO;
            AsoLoad.OnBackendError(r.Bag, r.I[AsoK.I_LOAD_SERIAL], 3);
            r.D[AsoK.D_SAMPLE_DUR] = 0.0;
            return r;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AStreamThatNoTickHasSeenStillLeadsBackIntoTheLoop(bool wrapTimer)
        {
            // The shared duration said "live" for less than a tick, and in that time the wrap timer or the end of the file came.
            SyncRig r = Range(19.0, 20.0, AsoK.L_PLAYING);
            r.D[AsoK.D_DURATION] = -1.0;
            if (wrapTimer) AsoSync.OnWrapTimer(r.Bag);
            else AsoLoad.OnBackendEnd(r.Bag, r.I[AsoK.I_LOAD_SERIAL]);
            Assert.IsFalse(r.Sought);
            Assert.AreEqual(1, r.I[AsoK.I_LOCAL_LIVE]);

            r.D[AsoK.D_DURATION] = 600.0;
            r.Tick(0.5, 1.0);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            r.ExpectTimer(AsoK.T_WRAP, 0.5);
        }

        [Test]
        public void ADiscontinuityInTheStepOfAnEarlyWrapDoesNotTakeTheWrapAgain()
        {
            // B is the end of the file. The timer fires a moment early and wraps; the same step applies a new discSeq while the
            // shared position still lies at the end of the file.
            SyncRig r = Range(19.95, 20.0, AsoK.L_PLAYING);
            r.D[AsoK.D_SAMPLE_POS] = 19.95;
            AsoSync.OnWrapTimer(r.Bag);
            Assert.AreEqual(10.0, r.SeekTarget, 1e-9);
            AsoSync.ApplyDiscontinuity(r.Bag, r.CfgD[AsoK.CD_APPLY_EPS], false);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            r.ExpectCount(AsoK.CMD_BACKEND_SEEK, 1);
        }

        [Test]
        public void ARangeThatEndsAtTheEndOfTheFileStillCostsOneSeekPerPass()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.AB(10.0, 20.0);
            r.Anchor(10.0, 9.995).Loaded(AsoK.L_PLAYING, 20.0, 19.9);
            Assert.AreEqual(19.75, AsoSync.LocalTarget(r.Bag), 1e-9, "the target is held back from the end of this client's file");
            AsoSync.OnWrapTimer(r.Bag);
            Assert.AreEqual(10.0, r.SeekTarget, 1e-9, "the timer fired a moment early: the wrap, not a seek to the clamp");
            r.ExpectTimer(AsoK.T_WRAP, 10.005);
            r.ExpectCount(AsoK.CMD_BACKEND_SEEK, 1);
        }

        [Test]
        public void TheWrapSeekScalesItsLeadAndItsNextPassWithTheSpeed()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.AB(10.0, 20.0);
            r.D[AsoK.D_SPEED] = 2.0;
            r.Anchor(10.0, 5.5).Loaded(AsoK.L_PLAYING, 600.0, 20.9);
            r.D[AsoK.D_SEEK_LEAD] = 0.2;
            AsoSync.OnWrapTimer(r.Bag);
            Assert.AreEqual(11.4, r.SeekTarget, 1e-9);
            r.ExpectTimer(AsoK.T_WRAP, 4.5);
        }

        // What makes the wrap timer a no-op.
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void TheWrapTimerDoesNothingWhenThereIsNothingToWrap(int why)
        {
            SyncRig r = Range(20.05, 600.0, AsoK.L_PLAYING);
            switch (why)
            {
                case 0: r.AB(0.0, 0.0); break;
                case 1: r.Flag(AsoK.F_PAUSED, true); break;
                case 2: r.I[AsoK.I_FOLLOW_SHARED] = 0; break;
                case 3: r.I[AsoK.I_LOCAL] = AsoK.L_HOLD; break;
                case 4:
                    r.AB(0.0, 0.0);
                    r.Repeat(AsoK.REPEAT_ONE);
                    break;
                default:
                    r.Flag(AsoK.F_LIVE_HINT, true);
                    break;
            }
            int local = r.Local;
            r.Mark();
            AsoSync.OnWrapTimer(r.Bag);
            Assert.IsFalse(r.Sought);
            Assert.AreEqual(local, r.Local);
            r.ExpectNoTimer(AsoK.T_WRAP);
        }

        [Test]
        public void TheWrapTimerLeavesADecoderThatIsAboutToEndToLoopRestart()
        {
            SyncRig r = Range(16.0, 15.0, AsoK.L_PLAYING);
            AsoSync.OnWrapTimer(r.Bag);
            Assert.IsFalse(r.Sought);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
        }

        [Test]
        public void TheWrapTimerRestartsAParkedClient()
        {
            SyncRig r = Range(20.02, 15.0, AsoK.L_ENDED);
            r.D[AsoK.D_SEEK_LEAD] = 0.1;
            AsoSync.OnWrapTimer(r.Bag);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.IsTrue(r.Sought);
            Assert.AreEqual(10.12, r.SeekTarget, 1e-9);
            r.Expect(AsoK.CMD_BACKEND_PLAY);
            r.ExpectTimer(AsoK.T_WRAP, 9.98);
        }

        [Test]
        public void AStreamThatEndsUnderRepeatOneIsNotSoughtAndCastsNoVote()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.D[AsoK.D_DURATION] = -1.0;
            r.Anchor(0.0, 30.0).Loaded(AsoK.L_PLAYING, 30.0, 30.0);
            r.I[AsoK.I_REPORT_STATE] = AsoK.REP_READY;

            AsoLoad.OnBackendEnd(r.Bag, r.I[AsoK.I_LOAD_SERIAL]);

            Assert.IsFalse(r.Sought, "live for this client: no seek");
            Assert.AreEqual(AsoK.L_ENDED, r.Local);
            Assert.AreEqual(AsoK.REP_READY, r.I[AsoK.I_REPORT_STATE], "no end report while a loop is active");
            Assert.AreEqual(r.Now, r.D[AsoK.D_ENDED_AT], "END_WAIT counts from here");
        }

        [Test]
        public void TheWrapSeekStartsADecoderThatStoodAtItsEnd()
        {
            SyncRig r = Range(20.02, 600.0, AsoK.L_PLAYING);
            AsoSync.OnWrapTimer(r.Bag);
            Assert.IsTrue(r.Sought);
            r.Expect(AsoK.CMD_BACKEND_PLAY);
        }

        [Test]
        public void AClientWhoseFileEndsBeforeTheSharedPositionHoldsUntilTheStart()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_LOADING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.D[AsoK.D_DURATION] = 0.0;
            r.Anchor(75.0, 0.0);
            r.D[AsoK.D_START_DELAY] = 9.0;
            r.Loaded(AsoK.L_HOLD, 45.0, 0.0);

            AsoSync.ApplyDiscontinuity(r.Bag, 0.1, true);
            Assert.AreEqual(AsoK.L_HOLD, r.Local, "the start is 9 s away");
            r.ExpectNone(AsoK.CMD_BACKEND_PLAY);
            r.ExpectTimer(AsoK.T_HOLD, 9.0);

            r.Advance(9.0);
            r.Mark();
            AsoSync.OnHoldTimer(r.Bag);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local, "its own file loops when the shared duration is unknown");
            r.Expect(AsoK.CMD_BACKEND_PLAY);
        }

        [Test]
        public void ALocalEndWithTheSharedWrapDueWrapsWithIt()
        {
            SyncRig r = Range(19.9, 20.0, AsoK.L_PLAYING);
            r.D[AsoK.D_SEEK_LEAD] = 0.1;
            AsoSync.LoopRestart(r.Bag, true);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.AreEqual(10.1, r.SeekTarget, 1e-9);
            Assert.AreEqual(0, r.I[AsoK.I_LANDING_CHECK_PENDING]);
            // The decoder ended 0.1 s before the shared wrap: the next one is a full pass after that, not after this seek (I16c).
            r.ExpectTimer(AsoK.T_WRAP, 10.1);
        }

        [Test]
        public void ALocalEndBeforeTheSharedWrapParksOnTheLastFrame()
        {
            SyncRig r = Range(16.0, 15.0, AsoK.L_PLAYING);
            AsoSync.LoopRestart(r.Bag, true);
            Assert.AreEqual(AsoK.L_ENDED, r.Local);
            Assert.IsFalse(r.Sought);
            Assert.AreEqual(AsoK.OUT_PAUSED, r.I[AsoK.I_OUT_STATE]);
            r.Expect(AsoK.CMD_BACKEND_PAUSE);
            r.ExpectNone(AsoK.CMD_BACKEND_PLAY);
            r.ExpectTimer(AsoK.T_WRAP, 4.0);
        }

        [Test]
        public void ADecoderThatEndedEarlyRejoinsTheLoopAtTheSharedPosition()
        {
            SyncRig r = Range(15.0, 600.0, AsoK.L_PLAYING);
            AsoSync.LoopRestart(r.Bag, true);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.AreEqual(15.0, r.SeekTarget, 1e-9);
            r.ExpectTimer(AsoK.T_WRAP, 5.0);
        }

        [TestCase(true, true)]
        [TestCase(false, false)]
        public void RepeatOneWithAnUnknownSharedDurationLoopsTheOwnFile(bool atEnd, bool seeks)
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.D[AsoK.D_DURATION] = 0.0;
            r.At(700.0).Loaded(AsoK.L_ENDED, 90.0, 90.0);
            AsoSync.LoopRestart(r.Bag, atEnd);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.AreEqual(seeks, r.Sought);
            if (seeks) Assert.AreEqual(0.0, r.SeekTarget);
            r.Expect(AsoK.CMD_BACKEND_PLAY);
            r.ExpectNoTimer(AsoK.T_WRAP);
        }

        [Test]
        public void RepeatOneWithAKnownDurationRestartsAtTheSharedTargetWithoutAWrapTimer()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.At(599.9).Loaded(AsoK.L_PLAYING, 600.0, 600.0);
            AsoSync.LoopRestart(r.Bag, true);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.AreEqual(0.0, r.SeekTarget, 1e-9);
            r.ExpectNoTimer(AsoK.T_WRAP);
        }

        [Test]
        public void AParkedClientNeverReportsAnEnd()
        {
            SyncRig r = Range(16.0, 15.0, AsoK.L_PLAYING);
            AsoSync.ApplyDiscontinuity(r.Bag, 0.1, false);
            Assert.AreEqual(AsoK.L_ENDED, r.Local);
            Assert.AreEqual(AsoK.REP_READY, r.I[AsoK.I_REPORT_STATE]);
        }

        [Test]
        public void TheHoldTimerPlaysAndArmsTheWrap()
        {
            SyncRig r = Range(14.0, 600.0, AsoK.L_HOLD);
            AsoSync.OnHoldTimer(r.Bag);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.IsFalse(r.Sought);
            r.Expect(AsoK.CMD_BACKEND_PLAY);
            r.ExpectTimer(AsoK.T_WRAP, 6.0);
        }

        [Test]
        public void AHoldTimerThatFiresEarlyIsArmedAgain()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).Anchor(50.0, -1.0).Loaded(AsoK.L_HOLD, 600.0, 50.0);
            AsoSync.OnHoldTimer(r.Bag);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
            r.ExpectTimer(AsoK.T_HOLD, 1.0);
            r.ExpectNone(AsoK.CMD_BACKEND_PLAY);
            r.Advance(0.96);
            AsoSync.OnHoldTimer(r.Bag);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
        }

        // local, paused, follows -> plays
        [TestCase(AsoK.L_HOLD, false, true, true)]
        [TestCase(AsoK.L_HOLD, true, true, false)]
        [TestCase(AsoK.L_HOLD, false, false, false)]
        [TestCase(AsoK.L_ENDED, false, true, false)]
        [TestCase(AsoK.L_PLAYING, false, true, false)]
        [TestCase(AsoK.L_NONE, false, true, false)]
        public void TheHoldTimerOnlyReleasesASharedUnpausedHold(int local, bool paused, bool follows, bool plays)
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(100.0);
            r.Flag(AsoK.F_PAUSED, paused);
            r.Loaded(local, 600.0, 100.0);
            r.I[AsoK.I_FOLLOW_SHARED] = follows ? 1 : 0;
            r.Mark();
            AsoSync.OnHoldTimer(r.Bag);
            Assert.AreEqual(plays ? AsoK.L_PLAYING : local, r.Local);
            if (!plays) r.ExpectNone(AsoK.CMD_BACKEND_PLAY);
        }

        [Test]
        public void TheHoldTimerLeavesLiveMediaAlone()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING).At(100.0);
            r.Flag(AsoK.F_LIVE_HINT, true);
            r.Loaded(AsoK.L_HOLD, 0.0, 100.0);
            AsoSync.OnHoldTimer(r.Bag);
            Assert.AreEqual(AsoK.L_HOLD, r.Local);
        }

        // The decoder ended a little ahead of the shared clock: a seek back to the last moments of the file would only end again.
        [Test]
        public void ADecoderThatEndsJustBeforeTheSharedWrapWaitsForIt()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.D[AsoK.D_DURATION] = 100.0;
            r.I[AsoK.I_ACTIVE_BACKEND] = AsoK.BACKEND_AVPRO;
            r.At(99.7).Loaded(AsoK.L_PLAYING, 100.0, 100.0);
            AsoSync.LoopRestart(r.Bag, true);
            Assert.AreEqual(AsoK.L_ENDED, r.Local);
            Assert.IsFalse(r.Sought);
            r.ExpectTimer(AsoK.T_WRAP, 0.3);
            r.Advance(0.32);
            AsoSync.OnWrapTimer(r.Bag);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.AreEqual(0.02, r.SeekTarget, 1e-9);
            r.ExpectCount(AsoK.CMD_BACKEND_SEEK, 1);
        }

        [Test]
        public void ADecoderThatHasNotEndedIsSoughtToTheSharedPositionNearTheEndToo()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.D[AsoK.D_DURATION] = 100.0;
            r.I[AsoK.I_ACTIVE_BACKEND] = AsoK.BACKEND_AVPRO;
            r.At(99.7).Loaded(AsoK.L_PLAYING, 100.0, 50.0);
            AsoSync.LoopRestart(r.Bag, false);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.AreEqual(99.7, r.SeekTarget, 1e-9);
        }

        [Test]
        public void ADecoderThatEndsWithTheWrapDueSeeksToTheLoopStart()
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            r.Repeat(AsoK.REPEAT_ONE);
            r.D[AsoK.D_DURATION] = 100.0;
            r.At(99.5).Loaded(AsoK.L_PLAYING, 100.0, 100.0);
            AsoSync.LoopRestart(r.Bag, true);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.AreEqual(99.5, r.SeekTarget, 1e-9, "0.5 s ahead is outside the tolerance: corrected like any drift");
            r.Mark();
            r.Advance(0.3);
            AsoSync.LoopRestart(r.Bag, true);
            Assert.AreEqual(0.0, r.SeekTarget, 1e-9);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
        }

        // Fallback: without a native loop every pass ends in an end event, and half of them come after the shared wrap.
        [TestCase(0.0, 100.0, 100.3, 0.3)]
        [TestCase(10.0, 20.0, 20.3, 10.3)]
        public void ADecoderThatEndsJustAfterTheSharedWrapSeeksToTheSharedPosition(double a, double b, double raw, double target)
        {
            SyncRig r = new SyncRig().Media(AsoK.PHASE_PLAYING);
            if (b - a < 100.0) r.AB(a, b);
            else r.Repeat(AsoK.REPEAT_ONE);
            r.D[AsoK.D_DURATION] = b;
            r.Anchor(a, raw - a).Loaded(AsoK.L_PLAYING, b, b);
            AsoSync.LoopRestart(r.Bag, true);
            Assert.AreEqual(AsoK.L_PLAYING, r.Local);
            Assert.AreEqual(target, r.SeekTarget, 1e-9);
        }
    }
}
