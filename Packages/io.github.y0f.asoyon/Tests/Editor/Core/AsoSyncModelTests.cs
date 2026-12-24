using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoSyncModelTests
    {
        private static SyncRig Playing()
        {
            return new SyncRig().Media(AsoK.PHASE_PLAYING);
        }

        [Test]
        public void ElapsedSubtractsTheStartDelay()
        {
            SyncRig r = Playing().Anchor(0.0, 12.0);
            Assert.AreEqual(12.0, AsoSync.Elapsed(r.Bag), 1e-9);
            r.D[AsoK.D_START_DELAY] = 10.0;
            Assert.AreEqual(2.0, AsoSync.Elapsed(r.Bag), 1e-9);
            r.D[AsoK.D_START_DELAY] = 15.0;
            Assert.AreEqual(-3.0, AsoSync.Elapsed(r.Bag), 1e-9);
        }

        [TestCase(AsoK.PHASE_IDLE, false, 5.0, false)]
        [TestCase(AsoK.PHASE_LOADING, false, 5.0, true)]
        [TestCase(AsoK.PHASE_PLAYING, false, 5.0, true)]
        [TestCase(AsoK.PHASE_ENDED, false, 5.0, false)]
        [TestCase(AsoK.PHASE_FAILED, false, 5.0, false)]
        [TestCase(AsoK.PHASE_PLAYING, true, 5.0, false)]
        [TestCase(AsoK.PHASE_PLAYING, false, 0.0, false)]
        [TestCase(AsoK.PHASE_PLAYING, false, -2.0, false)]
        [TestCase(AsoK.PHASE_LOADING, false, -2.0, false)]
        public void MovingNeedsAnActivePhaseNoPauseAndAStartInThePast(int phase, bool paused, double elapsed, bool expected)
        {
            SyncRig r = new SyncRig().Media(phase).Anchor(30.0, elapsed);
            r.Flag(AsoK.F_PAUSED, paused);
            Assert.AreEqual(expected, AsoSync.Moving(r.Bag));
            Assert.AreEqual(expected ? 30.0 + elapsed : 30.0, AsoSync.RawPosition(r.Bag), 1e-9);
        }

        [Test]
        public void RawPositionScalesWithSpeedAndIsNotClamped()
        {
            SyncRig r = Playing().Anchor(590.0, 20.0);
            r.D[AsoK.D_SPEED] = 2.0;
            Assert.AreEqual(630.0, AsoSync.RawPosition(r.Bag), 1e-9);
        }

        [Test]
        public void BeforeTheStartTimeTheTargetIsTheAnchor()
        {
            SyncRig r = Playing().Anchor(42.0, -0.4);
            Assert.IsFalse(AsoSync.Moving(r.Bag));
            Assert.AreEqual(42.0, AsoSync.SharedTarget(r.Bag), 1e-9);
            Assert.AreEqual(42.0, AsoSync.LocalTarget(r.Bag), 1e-9);
            Assert.AreEqual(0.4, AsoSync.LocalDelay(r.Bag), 1e-9);
        }

        // abStart, abEnd, repeat, duration -> length, looping, native, start, end
        [TestCase(0.0, 0.0, AsoK.REPEAT_NONE, 600.0, 0.0, false, false, 0.0, 600.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_ALL, 600.0, 0.0, false, false, 0.0, 600.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_ONE, 600.0, 600.0, true, true, 0.0, 600.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_ONE, 0.0, 0.0, true, true, 0.0, 0.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_ONE, -1.0, 0.0, true, true, 0.0, 0.0)]
        [TestCase(10.0, 25.0, AsoK.REPEAT_NONE, 600.0, 15.0, true, false, 10.0, 25.0)]
        [TestCase(10.0, 25.0, AsoK.REPEAT_ONE, 600.0, 15.0, true, false, 10.0, 25.0)]
        [TestCase(10.0, 25.0, AsoK.REPEAT_NONE, 0.0, 15.0, true, false, 10.0, 25.0)]
        [TestCase(25.0, 10.0, AsoK.REPEAT_NONE, 600.0, 0.0, false, false, 0.0, 600.0)]
        [TestCase(10.0, 10.0, AsoK.REPEAT_ONE, 600.0, 600.0, true, true, 0.0, 600.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_NONE, 0.0, 0.0, false, false, 0.0, 0.0)]
        public void LoopShape(double a, double b, int repeat, double duration, double length, bool looping, bool native, double start, double end)
        {
            SyncRig r = Playing();
            r.AB(a, b);
            r.Repeat(repeat);
            r.D[AsoK.D_DURATION] = duration;
            Assert.AreEqual(length, AsoSync.LoopLength(r.Bag), 1e-9);
            Assert.AreEqual(looping, AsoSync.Looping(r.Bag));
            Assert.AreEqual(native, AsoSync.NativeLoop(r.Bag));
            Assert.AreEqual(start, AsoSync.LoopStart(r.Bag), 1e-9);
            Assert.AreEqual(end, AsoSync.LoopEnd(r.Bag), 1e-9);
        }

        // abStart, abEnd, repeat, duration, p -> folded
        [TestCase(10.0, 25.0, AsoK.REPEAT_NONE, 600.0, 12.0, 12.0)]
        [TestCase(10.0, 25.0, AsoK.REPEAT_NONE, 600.0, 5.0, 5.0)]
        [TestCase(10.0, 25.0, AsoK.REPEAT_NONE, 600.0, -3.0, 0.0)]
        [TestCase(10.0, 25.0, AsoK.REPEAT_NONE, 600.0, 25.0, 10.0)]
        [TestCase(10.0, 25.0, AsoK.REPEAT_NONE, 600.0, 24.999, 24.999)]
        [TestCase(10.0, 25.0, AsoK.REPEAT_NONE, 600.0, 26.0, 11.0)]
        [TestCase(10.0, 25.0, AsoK.REPEAT_NONE, 600.0, 1000.0, 10.0)]
        [TestCase(10.0, 25.0, AsoK.REPEAT_NONE, 600.0, 1007.5, 17.5)]
        [TestCase(10.0, 25.0, AsoK.REPEAT_ONE, 600.0, 700.0, 10.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_ONE, 600.0, 599.0, 599.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_ONE, 600.0, 600.0, 0.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_ONE, 600.0, 1850.0, 50.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_ONE, 600.0, -4.0, 0.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_ONE, 0.0, 1850.0, 1850.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_NONE, 600.0, 599.0, 599.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_NONE, 600.0, 700.0, 600.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_NONE, 600.0, -1.0, 0.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_ALL, 600.0, 700.0, 600.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_NONE, 0.0, 700.0, 700.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_NONE, 0.0, -1.0, 0.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_NONE, -1.0, 700.0, 700.0)]
        public void Fold(double a, double b, int repeat, double duration, double p, double expected)
        {
            SyncRig r = Playing();
            r.AB(a, b);
            r.Repeat(repeat);
            r.D[AsoK.D_DURATION] = duration;
            Assert.AreEqual(expected, AsoSync.Fold(r.Bag, p), 1e-9);
        }

        [Test]
        public void AnUnknownDurationNeitherClampsNorEndsTheTarget()
        {
            SyncRig r = Playing().Anchor(0.0, 4000.0);
            r.D[AsoK.D_DURATION] = 0.0;
            Assert.AreEqual(4000.0, AsoSync.SharedTarget(r.Bag), 1e-9);
            Assert.AreEqual(4000.0, AsoSync.LocalTarget(r.Bag), 1e-9);
            r.D[AsoK.D_LOCAL_DURATION] = 3000.0;
            Assert.AreEqual(2999.75, AsoSync.LocalTarget(r.Bag), 1e-9);
        }

        [Test]
        public void TheUserOffsetNeverEntersTheSharedTarget()
        {
            SyncRig r = Playing().Anchor(100.0, 20.0);
            r.D[AsoK.D_USER_OFFSET] = 3.5;
            Assert.AreEqual(120.0, AsoSync.SharedTarget(r.Bag), 1e-9);
            Assert.AreEqual(120.0, AsoSync.RawPosition(r.Bag), 1e-9);
            Assert.AreEqual(123.5, AsoSync.LocalTarget(r.Bag), 1e-9);
        }

        [Test]
        public void TheOffsetIsAddedBeforeTheFold()
        {
            SyncRig r = Playing().Anchor(10.0, 14.0);
            r.AB(10.0, 25.0);
            r.D[AsoK.D_USER_OFFSET] = 2.0;
            Assert.AreEqual(24.0, AsoSync.SharedTarget(r.Bag), 1e-9);
            Assert.AreEqual(11.0, AsoSync.LocalTarget(r.Bag), 1e-9);
        }

        // localDuration, raw position, offset -> local target
        [TestCase(0.0, 50.0, 0.0, 50.0)]
        [TestCase(100.0, 50.0, 0.0, 50.0)]
        [TestCase(100.0, 99.9, 0.0, 99.75)]
        [TestCase(100.0, 300.0, 0.0, 99.75)]
        [TestCase(100.0, 1.0, -3.0, 0.0)]
        [TestCase(0.1, 50.0, 0.0, 0.0)]
        public void LocalTargetIsClampedToTheLocalFile(double localDuration, double raw, double offset, double expected)
        {
            SyncRig r = Playing().Anchor(0.0, raw);
            r.D[AsoK.D_LOCAL_DURATION] = localDuration;
            r.D[AsoK.D_USER_OFFSET] = offset;
            Assert.AreEqual(expected, AsoSync.LocalTarget(r.Bag), 1e-9);
        }

        // elapsed, anchorMedia, offset, speed -> delay
        [TestCase(5.0, 0.0, 0.0, 1.0, -5.0)]
        [TestCase(-0.4, 30.0, 0.0, 1.0, 0.4)]
        [TestCase(1.0, 0.0, -3.0, 1.0, 2.0)]
        [TestCase(1.0, 0.0, -3.0, 2.0, 0.5)]
        [TestCase(4.0, 0.0, -3.0, 1.0, -1.0)]
        [TestCase(-2.0, 0.0, -3.0, 1.0, 3.0)]
        [TestCase(0.0, 0.0, 0.0, 1.0, 0.0)]
        public void LocalDelay(double elapsed, double anchorMedia, double offset, double speed, double expected)
        {
            SyncRig r = Playing();
            r.D[AsoK.D_SPEED] = speed;
            r.Anchor(anchorMedia, elapsed);
            r.D[AsoK.D_USER_OFFSET] = offset;
            Assert.AreEqual(expected, AsoSync.LocalDelay(r.Bag), 1e-9);
        }

        [Test]
        public void LocalDelayIsInfiniteWhilePaused()
        {
            SyncRig r = Playing().Anchor(0.0, 5.0);
            r.Flag(AsoK.F_PAUSED, true);
            Assert.IsTrue(double.IsPositiveInfinity(AsoSync.LocalDelay(r.Bag)));
        }

        // abStart, abEnd, repeat, duration, pos, target -> err
        [TestCase(0.0, 0.0, AsoK.REPEAT_NONE, 600.0, 101.0, 100.0, 1.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_NONE, 600.0, 1.0, 599.0, -598.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_ONE, 600.0, 1.0, 599.0, 2.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_ONE, 600.0, 599.0, 1.0, -2.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_ONE, 600.0, 250.0, 100.0, 150.0)]
        [TestCase(0.0, 0.0, AsoK.REPEAT_ONE, 0.0, 1.0, 599.0, -598.0)]
        [TestCase(10.0, 25.0, AsoK.REPEAT_NONE, 600.0, 24.5, 10.5, -1.0)]
        [TestCase(10.0, 25.0, AsoK.REPEAT_NONE, 600.0, 10.5, 24.5, 1.0)]
        [TestCase(10.0, 25.0, AsoK.REPEAT_NONE, 600.0, 14.0, 12.0, 2.0)]
        [TestCase(10.0, 25.0, AsoK.REPEAT_NONE, 600.0, 25.05, 10.05, 0.0)]
        [TestCase(60.0, 70.0, AsoK.REPEAT_NONE, 600.0, 10.0, 30.0, -20.0)]
        [TestCase(60.0, 70.0, AsoK.REPEAT_NONE, 600.0, 65.0, 25.0, 40.0)]
        [TestCase(60.0, 70.0, AsoK.REPEAT_NONE, 600.0, 25.0, 65.0, -40.0)]
        public void ErrIsTheShortestWayRoundALoop(double a, double b, int repeat, double duration, double pos, double target, double expected)
        {
            SyncRig r = Playing();
            r.AB(a, b);
            r.Repeat(repeat);
            r.D[AsoK.D_DURATION] = duration;
            Assert.AreEqual(expected, AsoSync.Err(r.Bag, pos, target), 1e-9);
        }

        // localDuration, raw, offset, repeat -> past
        [TestCase(0.0, 5000.0, 0.0, AsoK.REPEAT_NONE, false)]
        [TestCase(100.0, 99.0, 0.0, AsoK.REPEAT_NONE, false)]
        [TestCase(100.0, 99.75, 0.0, AsoK.REPEAT_NONE, true)]
        [TestCase(100.0, 99.0, 0.8, AsoK.REPEAT_NONE, true)]
        [TestCase(100.0, 100.5, -1.0, AsoK.REPEAT_NONE, false)]
        [TestCase(100.0, 650.0, 0.0, AsoK.REPEAT_ONE, false)]
        [TestCase(100.0, 750.0, 0.0, AsoK.REPEAT_ONE, true)]
        public void PastLocalEnd(double localDuration, double raw, double offset, int repeat, bool expected)
        {
            SyncRig r = Playing().Anchor(0.0, raw);
            r.Repeat(repeat);
            r.D[AsoK.D_LOCAL_DURATION] = localDuration;
            r.D[AsoK.D_USER_OFFSET] = offset;
            Assert.AreEqual(expected, AsoSync.PastLocalEnd(r.Bag));
        }

        [Test]
        public void TheTargetIsContinuousAcrossTheClockWrap()
        {
            SyncRig r = Playing();
            double anchor = 2147483.648 - 20.0;
            r.D[AsoK.D_ANCHOR_SERVER] = anchor;
            r.D[AsoK.D_START_DELAY] = 0.4;
            r.D[AsoK.D_ANCHOR_MEDIA] = 100.0;
            for (double dt = 1.0; dt < 60.0; dt += 3.25)
            {
                double now = anchor + dt;
                if (now > 2147483.648) now -= 4294967.296;
                r.D[AsoK.D_NOW_SERVER] = now;
                Assert.AreEqual(100.0 + dt - 0.4, AsoSync.SharedTarget(r.Bag), 1e-6);
            }
        }

        [TestCase(AsoK.L_NONE)]
        [TestCase(AsoK.L_WAIT_SLOT)]
        [TestCase(AsoK.L_LOADING)]
        [TestCase(AsoK.L_RETRY_WAIT)]
        [TestCase(AsoK.L_STOPPED)]
        public void PosIsUnknownWithoutLoadedMedia(int local)
        {
            SyncRig r = Playing();
            r.I[AsoK.I_LOCAL] = local;
            r.D[AsoK.D_SAMPLE_POS] = 12.0;
            Assert.AreEqual(AsoK.UNKNOWN_POS, AsoSync.Pos(r.Bag));
        }

        [Test]
        public void PosIsTheSampleOnceASeekHasSettled()
        {
            foreach (int local in new[] { AsoK.L_HOLD, AsoK.L_PLAYING, AsoK.L_ENDED })
            {
                SyncRig r = Playing().At(100.0).Loaded(local, 600.0, 12.0);
                Assert.AreEqual(12.0, AsoSync.Pos(r.Bag));
            }
        }

        [Test]
        public void PosFollowsTheSeekTargetWhileTheBackendSettles()
        {
            SyncRig r = Playing().At(100.0).Loaded(AsoK.L_PLAYING, 600.0, 12.0);
            r.D[AsoK.D_SPEED] = 2.0;
            AsoSync.Seek(r.Bag, 200.0);
            Assert.AreEqual(200.0, AsoSync.Pos(r.Bag), 1e-9);
            r.Advance(0.25);
            Assert.AreEqual(200.5, AsoSync.Pos(r.Bag), 1e-9);
            r.I[AsoK.I_LOCAL] = AsoK.L_HOLD;
            Assert.AreEqual(200.0, AsoSync.Pos(r.Bag), 1e-9);
            r.Advance(0.25);
            Assert.AreEqual(12.0, AsoSync.Pos(r.Bag), 1e-9);
        }

        [Test]
        public void ANonFiniteSampleIsAnUnknownPosition()
        {
            foreach (double sample in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
            {
                SyncRig r = Playing().At(100.0).Loaded(AsoK.L_PLAYING, 600.0, sample);
                Assert.AreEqual(AsoK.UNKNOWN_POS, AsoSync.Pos(r.Bag));
            }
        }

        [Test]
        public void ACoreThatWasNeverAppliedGivesFiniteAnswers()
        {
            SyncRig r = new SyncRig();
            r.D[AsoK.D_SPEED] = 0.0;
            Assert.AreEqual(0.0, AsoSync.SharedTarget(r.Bag));
            Assert.AreEqual(0.0, AsoSync.LocalTarget(r.Bag));
            Assert.IsFalse(double.IsNaN(AsoSync.LocalDelay(r.Bag)));
            Assert.IsFalse(AsoSync.Looping(r.Bag));
            Assert.IsFalse(AsoSync.PastLocalEnd(r.Bag));
            Assert.AreEqual(AsoK.UNKNOWN_POS, AsoSync.Pos(r.Bag));
        }
    }
}
