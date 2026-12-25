using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoGateDutiesTests
    {
        private const int Me = C2Bag.Me;
        private const int A = 6;
        private const int B = 7;
        private const int Media = 77;
        private const int Disc = 9001;

        private static object[] Instance(params int[] ids)
        {
            object[] bag = C2Bag.New();
            C2Bag.Roster(bag, ids.Length == 0 ? new[] { Me, A, B } : ids);
            C2Bag.Authority(bag);
            C2Bag.Playing(bag, Media, 0.0, 30.0);
            C2Bag.D(bag)[AsoK.D_EMPTY_SINCE] = C2Bag.Local;
            C2Bag.D(bag)[AsoK.D_LAST_REPORT_CHANGE] = C2Bag.Local;
            return bag;
        }

        // LOADING, `remaining` seconds before the start deadline, loaded `age` seconds ago.
        private static object[] Loading(double remaining, double age, params int[] ids)
        {
            object[] bag = Instance(ids);
            C2Bag.I(bag)[AsoK.I_PHASE] = AsoK.PHASE_LOADING;
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_START_PENDING;
            C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER] = C2Bag.Server - (AsoK.DEF_START_MAX_WAIT - remaining);
            C2Bag.D(bag)[AsoK.D_START_DELAY] = AsoK.DEF_START_MAX_WAIT;
            C2Bag.D(bag)[AsoK.D_LOAD_START_LOCAL] = C2Bag.Local - age;
            return bag;
        }

        // Every client is ready and the duration is confirmed.
        private static object[] Confirmed(double duration, double position)
        {
            object[] bag = Instance();
            C2Bag.Playing(bag, Media, duration, position);
            int ms = AsoNum.ToIntSat(duration * 1000.0);
            C2Bag.Tally(bag, Me, AsoK.REP_READY, ms);
            C2Bag.Tally(bag, A, AsoK.REP_READY, ms);
            C2Bag.Tally(bag, B, AsoK.REP_READY, ms);
            C2Bag.I(bag)[AsoK.I_OWN_DUR_MS] = ms;
            C2Bag.D(bag)[AsoK.D_OWN_DUR_STABLE_SINCE] = C2Bag.Local - 60.0;
            C2Bag.D(bag)[AsoK.D_EMPTY_SINCE] = AsoK.NO_TIME;
            return bag;
        }

        private static int Phase(object[] bag) { return C2Bag.I(bag)[AsoK.I_PHASE]; }
        private static int MediaId(object[] bag) { return C2Bag.I(bag)[AsoK.I_MEDIA_ID]; }
        private static bool Advanced(object[] bag) { return Phase(bag) == AsoK.PHASE_ENDED || Phase(bag) == AsoK.PHASE_FAILED || MediaId(bag) != Media; }

        private static void Report(object[] bag, int caller, int state, int value, int disc = Disc, int media = Media)
        {
            AsoGate.OnReport(bag, caller, media, disc, state, value);
        }

        [Test]
        public void ASecondReportFromOnePlayerReplacesTheFirst()
        {
            object[] bag = Instance();
            Report(bag, A, AsoK.REP_READY, 60000);
            Report(bag, A, AsoK.REP_TRYING, 0);
            Report(bag, A, AsoK.REP_READY, 61000);
            int[] five = new int[5];
            AsoGate.Count(bag, five);
            Assert.AreEqual(new[] { 3, 1, 0, 0, 0 }, five);
            Assert.AreEqual(61000, C2Bag.Rs(bag, A, AsoK.RS_TALLY_VALUE));
            Assert.AreEqual(Disc, C2Bag.Rs(bag, A, AsoK.RS_TALLY_DISC));
        }

        [Test]
        public void ARepeatedReportIsNoTallyChangeAndRestartsNoTimer()
        {
            object[] bag = Instance();
            Report(bag, A, AsoK.REP_FAILED, AsoK.FAIL_TIMEOUT);
            Assert.AreEqual(C2Bag.Local, C2Bag.D(bag)[AsoK.D_LAST_REPORT_CHANGE]);
            C2Bag.Pass(bag, 7.0);
            Report(bag, A, AsoK.REP_FAILED, AsoK.FAIL_TIMEOUT);
            Assert.AreEqual(C2Bag.Local, C2Bag.D(bag)[AsoK.D_LAST_REPORT_CHANGE], "repeats do not restart FAIL_QUIET");
            Report(bag, A, AsoK.REP_FAILED, AsoK.FAIL_BLOCKED);
            Assert.AreEqual(C2Bag.Local, C2Bag.D(bag)[AsoK.D_LAST_REPORT_CHANGE], "nor does another reason for the same failure");
            Assert.AreEqual(AsoK.FAIL_BLOCKED, C2Bag.Rs(bag, A, AsoK.RS_TALLY_VALUE));
            Report(bag, A, AsoK.REP_TRYING, 0);
            Assert.AreEqual(C2Bag.Local + 7.0, C2Bag.D(bag)[AsoK.D_LAST_REPORT_CHANGE]);
        }

        [Test]
        public void AViewerWhoIsAwayIsNotCounted()
        {
            object[] bag = Instance();
            int[] five = new int[5];
            Report(bag, A, AsoK.REP_FAILED, AsoK.FAIL_PLAYER);
            Report(bag, B, AsoK.REP_AWAY, 0);
            AsoGate.Count(bag, five);
            Assert.AreEqual(new[] { 2, 0, 0, 1, 0 }, five);
            Report(bag, B, AsoK.REP_NONE, 0);
            AsoGate.Count(bag, five);
            Assert.AreEqual(3, five[0], "counted again after the return");
        }

        [Test]
        public void AReportForOtherMediaIsIgnored()
        {
            object[] bag = Instance();
            Report(bag, A, AsoK.REP_READY, 60000, Disc, Media - 1);
            Report(bag, A, AsoK.REP_ENDED, 60000, Disc, 0);
            Assert.AreEqual(AsoK.REP_NONE, C2Bag.Rs(bag, A, AsoK.RS_TALLY_STATE));
            Assert.AreEqual(0, C2Bag.Rs(bag, A, AsoK.RS_ENDED_DISC));
        }

        [Test]
        public void AReportWithoutStateEmptiesTheEntry()
        {
            object[] bag = Instance();
            Report(bag, A, AsoK.REP_READY, 60000);
            Report(bag, A, AsoK.REP_NONE, 0);
            Assert.AreEqual(AsoK.REP_NONE, C2Bag.Rs(bag, A, AsoK.RS_TALLY_STATE));
            Assert.AreEqual(0, C2Bag.Rs(bag, A, AsoK.RS_TALLY_VALUE));
        }

        [TestCase(-1)]
        [TestCase(6)]
        [TestCase(1000)]
        public void AReportWithAnUnknownStateOrFromAnUnknownPlayerChangesNothing(int state)
        {
            object[] bag = Instance();
            Report(bag, A, state, 7);
            Report(bag, 99, AsoK.REP_READY, 7);
            Assert.AreEqual(AsoK.REP_NONE, C2Bag.Rs(bag, A, AsoK.RS_TALLY_STATE));
            Assert.AreEqual(0, C2Bag.Rs(bag, A, AsoK.RS_TALLY_VALUE));
        }

        [Test]
        public void AReportFromAnotherClientConfirmsTheAuthorityAlsoWithNothingToReport()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_CONFIRMED] = 0;
            Report(bag, Me, AsoK.REP_READY, 0);
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_CONFIRMED], "its own report is no second opinion");
            Report(bag, A, AsoK.REP_NONE, 0, 0, 0);
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_CONFIRMED]);
        }

        [Test]
        public void AnEndReportIsRememberedAsAStickyVoteOnlyUnderTheCurrentDiscSeq()
        {
            object[] bag = Instance();
            Report(bag, A, AsoK.REP_ENDED, -1, Disc - 1);
            Assert.AreEqual(0, C2Bag.Rs(bag, A, AsoK.RS_ENDED_DISC));
            Report(bag, A, AsoK.REP_ENDED, -1, Disc);
            Assert.AreEqual(Disc, C2Bag.Rs(bag, A, AsoK.RS_ENDED_DISC));

            // After a reconnect the client reports ready; its end vote stays.
            C2Bag.Pass(bag, AsoK.DEF_END_WAIT);
            Report(bag, A, AsoK.REP_READY, -1, Disc);
            int[] five = new int[5];
            AsoGate.Count(bag, five);
            Assert.AreEqual(1, five[4]);
        }

        [Test]
        public void TheAuthoritysOwnReadyReportPullsTheStartIn()
        {
            object[] bag = Loading(9.0, 1.0);
            Report(bag, Me, AsoK.REP_READY, 60000);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Phase(bag));
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_START_PENDING));
            Assert.AreEqual(AsoK.DEF_READY_GRACE, C2Bag.D(bag)[AsoK.D_START_DELAY]);
            Assert.AreEqual(C2Bag.Server, C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER]);
            Assert.AreEqual(AsoK.NO_TIME, C2Bag.D(bag)[AsoK.D_EMPTY_SINCE]);
        }

        [Test]
        public void OneViewersEarlyReadyReportDoesNotPullTheStartInButTwoDo()
        {
            object[] bag = Loading(9.5, 0.5);
            Report(bag, A, AsoK.REP_READY, 1000);
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_START_PENDING));
            Report(bag, B, AsoK.REP_READY, 1000);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Phase(bag));
        }

        [Test]
        public void Duties_AnOldAnchorIsRewrittenFirstAlsoWhilePausedAndUnconfirmed()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            double[] bd = C2Bag.D(bag);
            bi[AsoK.I_FLAGS] |= AsoK.F_PAUSED;
            bi[AsoK.I_CONFIRMED] = 0;
            bd[AsoK.D_UNCONFIRMED_SINCE] = C2Bag.Local;
            bd[AsoK.D_ANCHOR_MEDIA] = 42.0;
            bd[AsoK.D_ANCHOR_SERVER] = C2Bag.Server - AsoK.DEF_REANCHOR_AFTER + 10.0;
            AsoGate.Duties(bag);
            Assert.AreEqual(C2Bag.Server - AsoK.DEF_REANCHOR_AFTER + 10.0, bd[AsoK.D_ANCHOR_SERVER]);

            C2Bag.Pass(bag, 11.0);
            AsoGate.Duties(bag);
            Assert.AreEqual(C2Bag.Server + 11.0, bd[AsoK.D_ANCHOR_SERVER]);
            Assert.AreEqual(42.0, bd[AsoK.D_ANCHOR_MEDIA]);
            Assert.AreEqual(Disc, bi[AsoK.I_DISC_SEQ], "rewritten without a discontinuity");
            Assert.AreNotEqual(0, bi[AsoK.I_CORE_CHANGED]);
        }

        [Test]
        public void Duties_AClientThatIsNotActingDoesNothing()
        {
            object[] bag = Instance(Me);
            C2Bag.I(bag)[AsoK.I_ROLE] = AsoK.R_VIEWER;
            C2Bag.Tally(bag, Me, AsoK.REP_ENDED, 0, Disc);
            C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER] = C2Bag.Server - AsoK.DEF_REANCHOR_AFTER - 10.0;
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_CORE_CHANGED]);
        }

        [Test]
        public void Duties_AnUnconfirmedAuthorityChangesNothingThatPlays()
        {
            object[] bag = Loading(0.1, 60.0);
            int[] bi = C2Bag.I(bag);
            bi[AsoK.I_CONFIRMED] = 0;
            C2Bag.D(bag)[AsoK.D_UNCONFIRMED_SINCE] = C2Bag.Local;
            C2Bag.Tally(bag, Me, AsoK.REP_FAILED, AsoK.FAIL_TIMEOUT);
            C2Bag.Tally(bag, A, AsoK.REP_FAILED, AsoK.FAIL_TIMEOUT);
            C2Bag.Tally(bag, B, AsoK.REP_FAILED, AsoK.FAIL_TIMEOUT);
            double anchor = C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER];

            AsoGate.Duties(bag);

            Assert.IsFalse(Advanced(bag));
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
            Assert.AreEqual(anchor, C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER], "no start extension");
            Assert.AreEqual(0.0, C2Bag.D(bag)[AsoK.D_DURATION]);
            Assert.AreEqual(0, bi[AsoK.I_CORE_CHANGED]);

            bi[AsoK.I_CONFIRMED] = 1;
            AsoGate.Duties(bag);
            Assert.IsTrue(Advanced(bag));
        }

        [TestCase(AsoK.PHASE_IDLE)]
        [TestCase(AsoK.PHASE_ENDED)]
        [TestCase(AsoK.PHASE_FAILED)]
        public void Duties_NothingRunsWhenNoMediaIsLoadingOrPlaying(int phase)
        {
            object[] bag = Instance(Me);
            C2Bag.I(bag)[AsoK.I_PHASE] = phase;
            C2Bag.Tally(bag, Me, AsoK.REP_FAILED, AsoK.FAIL_TIMEOUT);
            AsoGate.Duties(bag);
            Assert.AreEqual(phase, Phase(bag));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_CORE_CHANGED]);
            Assert.AreEqual(0, C2Bag.HistoryIds(bag).Length);
        }

        [Test]
        public void Duties_TheStartIsExtendedWhileNobodyIsReadyAndTheAuthorityIsAlive()
        {
            object[] bag = Loading(2.0, 8.0);
            C2Bag.Tally(bag, A, AsoK.REP_TRYING, 0);
            double anchor = C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER];
            AsoGate.Duties(bag);
            Assert.AreEqual(anchor, C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER], "the deadline is not near yet");

            C2Bag.Pass(bag, 1.6);
            AsoGate.Duties(bag);
            Assert.AreEqual(C2Bag.Server + 1.6, C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER]);
            Assert.AreEqual(AsoK.DEF_START_MAX_WAIT, C2Bag.D(bag)[AsoK.D_START_DELAY]);
            Assert.AreEqual(Disc, C2Bag.I(bag)[AsoK.I_DISC_SEQ]);
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
            Assert.IsFalse(Advanced(bag));
        }

        [Test]
        public void Duties_TheStartIsNotExtendedWhileTheTalliesAreRebuilt()
        {
            object[] bag = Loading(0.2, 8.0);
            C2Bag.D(bag)[AsoK.D_BECAME_AT] = C2Bag.Local - 1.0;
            double anchor = C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER];
            AsoGate.Duties(bag);
            Assert.AreEqual(anchor, C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER]);
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
        }

        [Test]
        public void Duties_StartEvidenceIsALevelSoAStartThatWasMissedIsPulledInOnTheNextTick()
        {
            object[] bag = Loading(8.0, 2.0);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 0);
            AsoGate.Duties(bag);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Phase(bag));
            Assert.AreEqual(AsoK.DEF_READY_GRACE, C2Bag.D(bag)[AsoK.D_START_DELAY]);
        }

        [Test]
        public void Duties_LoadingWithoutAPendingStartBecomesPlayingWithoutTouchingTheAnchor()
        {
            object[] bag = Loading(-3.0, 13.0);
            C2Bag.I(bag)[AsoK.I_FLAGS] &= ~AsoK.F_START_PENDING;
            double anchor = C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER];
            AsoGate.Duties(bag);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Phase(bag));
            Assert.AreEqual(anchor, C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER]);
            Assert.AreNotEqual(0, C2Bag.I(bag)[AsoK.I_CORE_CHANGED]);
        }

        [Test]
        public void Duties_EndVotesAdvance()
        {
            object[] bag = Instance();
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 0);
            C2Bag.Tally(bag, A, AsoK.REP_ENDED, 0, Disc);
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag), "one vote of two ready clients");
            C2Bag.Tally(bag, Me, AsoK.REP_ENDED, 0, Disc);
            AsoGate.Duties(bag);
            Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag));
            Assert.AreEqual(1, C2Bag.HistoryIds(bag).Length);
        }

        [Test]
        public void Duties_NothingEndsWhilePaused()
        {
            object[] bag = Confirmed(60.0, 500.0);
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_PAUSED;
            C2Bag.Tally(bag, Me, AsoK.REP_ENDED, 60000, Disc);
            C2Bag.Tally(bag, A, AsoK.REP_ENDED, 60000, Disc);
            C2Bag.Tally(bag, B, AsoK.REP_ENDED, 60000, Disc);
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag));
        }

        [TestCase(true, 60.0, TestName = "Duties_RepeatOneNeverEnds")]
        [TestCase(true, 0.0, TestName = "Duties_RepeatOneWithAnUnknownDurationIsNotEndedByVotes")]
        [TestCase(false, 60.0, TestName = "Duties_AnABRangeNeverEnds")]
        public void Looping(bool repeatOne, double duration)
        {
            object[] bag = Confirmed(60.0, 500.0);
            C2Bag.D(bag)[AsoK.D_DURATION] = duration;
            if (repeatOne) C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.REPEAT_ONE << AsoK.F_REPEAT_SHIFT;
            else
            {
                C2Bag.D(bag)[AsoK.D_AB_START] = 10.0;
                C2Bag.D(bag)[AsoK.D_AB_END] = 20.0;
            }
            C2Bag.Tally(bag, Me, AsoK.REP_ENDED, 60000, Disc);
            C2Bag.Tally(bag, A, AsoK.REP_ENDED, 60000, Disc);
            C2Bag.Tally(bag, B, AsoK.REP_ENDED, 60000, Disc);
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag));
        }

        [Test]
        public void Duties_MediaThatIsLiveByHintNeverEnds()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_LIVE_HINT;
            C2Bag.D(bag)[AsoK.D_DURATION] = -1.0;
            C2Bag.I(bag)[AsoK.I_DURATION_SRC] = AsoK.SRC_HINT;
            C2Bag.Tally(bag, Me, AsoK.REP_ENDED, 3600000, Disc);
            C2Bag.Tally(bag, A, AsoK.REP_ENDED, 3600000, Disc);
            C2Bag.Tally(bag, B, AsoK.REP_ENDED, 3600000, Disc);
            C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER] = C2Bag.Server - 7200.0;
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag));
            Assert.AreEqual(-1.0, C2Bag.D(bag)[AsoK.D_DURATION]);
        }

        [Test]
        public void Duties_MediaTakenForLiveEndsOnStaggeredStickyVotes()
        {
            object[] bag = Instance();
            C2Bag.D(bag)[AsoK.D_DURATION] = -1.0;
            C2Bag.I(bag)[AsoK.I_DURATION_SRC] = AsoK.SRC_REPORTS;
            Report(bag, Me, AsoK.REP_READY, -1);
            Report(bag, A, AsoK.REP_READY, -1);
            Report(bag, B, AsoK.REP_READY, -1);

            // Three clients end 30 s apart; each reconnects after END_WAIT and reports ready again.
            Report(bag, A, AsoK.REP_ENDED, -1);
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag));
            C2Bag.Pass(bag, AsoK.DEF_END_WAIT);
            Report(bag, A, AsoK.REP_READY, -1);
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag));

            C2Bag.Pass(bag, 20.0);
            Report(bag, B, AsoK.REP_ENDED, -1);
            AsoGate.Duties(bag);
            Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag), "two of three within END_STICKY");
        }

        [Test]
        public void Duties_TwoEndsFurtherApartThanEndStickyDoNotEndAStream()
        {
            object[] bag = Instance();
            C2Bag.D(bag)[AsoK.D_DURATION] = -1.0;
            C2Bag.I(bag)[AsoK.I_DURATION_SRC] = AsoK.SRC_REPORTS;
            Report(bag, Me, AsoK.REP_READY, -1);
            Report(bag, A, AsoK.REP_READY, -1);
            Report(bag, B, AsoK.REP_READY, -1);
            Report(bag, A, AsoK.REP_ENDED, -1);
            C2Bag.Pass(bag, AsoK.DEF_END_WAIT);
            Report(bag, A, AsoK.REP_READY, -1);
            C2Bag.Pass(bag, AsoK.DEF_END_STICKY);
            Report(bag, B, AsoK.REP_ENDED, -1);
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag));
        }

        [Test]
        public void Duties_AConfirmedDurationEndsAtTheClockEndOnceOneClientReportedItsEnd()
        {
            object[] bag = Confirmed(60.0, 60.0 - AsoK.DEF_END_EPS - 0.5);
            C2Bag.Tally(bag, A, AsoK.REP_ENDED, 60000, Disc);
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag), "one vote of three before the clock end");
            C2Bag.Pass(bag, 0.6);
            AsoGate.Duties(bag);
            Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag));
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_DURATION_CONFIRMED]);
        }

        [TestCase(1.0)]
        [TestCase(2.0)]
        public void Duties_WithoutAnyEndReportTheClockEndIsActedOnAfterEndGrace(double speed)
        {
            object[] bag = Confirmed(60.0, 0.0);
            C2Bag.D(bag)[AsoK.D_SPEED] = speed;
            C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER] = C2Bag.Server - (60.0 + AsoK.DEF_END_GRACE * speed - 0.2) / speed;
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag));
            C2Bag.Pass(bag, 0.3);
            AsoGate.Duties(bag);
            Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag));
        }

        [Test]
        public void Duties_AnUnknownDurationNeverEndsByClock()
        {
            object[] bag = Instance();
            C2Bag.Tally(bag, A, AsoK.REP_READY, 0);
            C2Bag.Tally(bag, B, AsoK.REP_READY, 0);
            C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER] = C2Bag.Server - 100000.0;
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag));
            Assert.AreEqual(0.0, C2Bag.D(bag)[AsoK.D_DURATION]);
        }

        [Test]
        public void Duties_AnUnconfirmedDurationNeverEndsByClock()
        {
            // The authority's file lasts 30 s and the viewer's 600 s, so one report backs the duration and it is never confirmed.
            object[] bag = Instance(Me, A);
            C2Bag.Playing(bag, Media, 0.0, 31.0);
            C2Bag.Tally(bag, Me, AsoK.REP_ENDED, 30000, Disc);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 600000);
            C2Bag.D(bag)[AsoK.D_OWN_DUR_STABLE_SINCE] = C2Bag.Local - 60.0;
            C2Bag.I(bag)[AsoK.I_OWN_DUR_MS] = 30000;
            AsoGate.Duties(bag);
            Assert.AreEqual(600.0, C2Bag.D(bag)[AsoK.D_DURATION]);
            Assert.AreEqual(AsoK.SRC_SINGLE, C2Bag.I(bag)[AsoK.I_DURATION_SRC]);
            Assert.IsFalse(Advanced(bag), "no advance at 0:30: the authority's own end is one vote of two");

            C2Bag.Pass(bag, 700.0);
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag), "and none by clock at the longer end");
            C2Bag.Tally(bag, A, AsoK.REP_ENDED, 600000, Disc);
            AsoGate.Duties(bag);
            Assert.AreEqual(AsoK.PHASE_ENDED, Phase(bag), "it advances when the viewer ends");
        }

        [Test]
        public void Duties_NoEndRuleFiresWhileTheTalliesAreRebuilt()
        {
            object[] bag = Confirmed(60.0, 500.0);
            C2Bag.Tally(bag, Me, AsoK.REP_ENDED, 60000, Disc);
            C2Bag.Tally(bag, A, AsoK.REP_ENDED, 60000, Disc);
            C2Bag.Tally(bag, B, AsoK.REP_ENDED, 60000, Disc);
            C2Bag.D(bag)[AsoK.D_BECAME_AT] = C2Bag.Local - 0.5;
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag));
            C2Bag.Pass(bag, AsoK.DEF_TALLY_REBUILD);
            AsoGate.Duties(bag);
            Assert.IsTrue(Advanced(bag));
        }

        [Test]
        public void FailSkip_MediaIsSkippedAtOnceWhenEveryActiveClientHasFailed()
        {
            object[] bag = Instance();
            C2Bag.Tally(bag, Me, AsoK.REP_FAILED, AsoK.FAIL_INVALID);
            C2Bag.Tally(bag, A, AsoK.REP_FAILED, AsoK.FAIL_INVALID);
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag), "the third client has not answered");
            C2Bag.SetRs(bag, B, AsoK.RS_FLAGS, AsoK.RF_SUSPENDED);
            AsoGate.Duties(bag);
            Assert.AreEqual(AsoK.PHASE_FAILED, Phase(bag));
            Assert.AreEqual(AsoK.FAIL_INVALID, C2Bag.I(bag)[AsoK.I_FAIL_REASON]);
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_FAIL_STREAK]);
        }

        [Test]
        public void FailSkip_TwoClientsThatFailByLocalPolicyDoNotSkipWhatSeventyEightAreLoading()
        {
            int[] ids = new int[80];
            for (int i = 0; i < 80; i++) ids[i] = 100 + i;
            object[] bag = Instance(ids);
            C2Bag.I(bag)[AsoK.I_LOCAL_ID] = 100;
            C2Bag.Authority(bag);
            C2Bag.Tally(bag, 100, AsoK.REP_FAILED, AsoK.FAIL_BLOCKED);
            C2Bag.Tally(bag, 101, AsoK.REP_FAILED, AsoK.FAIL_INSECURE);
            for (int i = 2; i < 80; i++) C2Bag.Tally(bag, 100 + i, AsoK.REP_TRYING, 0);
            C2Bag.Pass(bag, 60.0);
            Assert.IsFalse(AsoGate.FailSkip(bag));
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag));
        }

        [Test]
        public void FailSkip_TheRestAreTakenAsUnresponsiveAfterFailQuiet()
        {
            object[] bag = Instance();
            Report(bag, A, AsoK.REP_FAILED, AsoK.FAIL_TIMEOUT);
            C2Bag.Pass(bag, AsoK.DEF_FAIL_QUIET - 0.5);
            Assert.IsFalse(AsoGate.FailSkip(bag));
            Report(bag, A, AsoK.REP_FAILED, AsoK.FAIL_TIMEOUT);
            C2Bag.Pass(bag, 1.0);
            Assert.IsTrue(AsoGate.FailSkip(bag), "the repeat did not restart the wait");
            Assert.AreEqual(AsoK.PHASE_FAILED, Phase(bag));
        }

        // The authority cannot play the media, the last viewer who could has left, and a new viewer joins 600 s later.
        private static object[] EndedLongAgo()
        {
            object[] bag = Instance(Me, B);
            C2Bag.Tally(bag, Me, AsoK.REP_FAILED, AsoK.FAIL_BLOCKED);
            C2Bag.I(bag)[AsoK.I_PHASE] = AsoK.PHASE_ENDED;
            AsoGate.TrackReady(bag);
            C2Bag.Pass(bag, 600.0);
            return bag;
        }

        private static void Replay(object[] bag, bool seek)
        {
            if (seek) AsoAuthority.EditSeek(bag, 0.0);
            else AsoAuthority.EditResume(bag);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Phase(bag));
        }

        [Test]
        public void NothingIsSkippedDuringAPauseAndTheResumeStartsANewPeriod()
        {
            object[] bag = Instance();
            AsoAuthority.EditPause(bag);
            foreach (int id in new[] { Me, A, B }) C2Bag.Tally(bag, id, AsoK.REP_FAILED, AsoK.FAIL_PLAYER);
            C2Bag.Pass(bag, AsoGate.SkipCap(bag) + 60.0);
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag));

            int reload = C2Bag.I(bag)[AsoK.I_RELOAD_SEQ];
            AsoAuthority.EditResume(bag);
            Assert.AreNotEqual(reload, C2Bag.I(bag)[AsoK.I_RELOAD_SEQ], "clients that gave up try again");
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag));

            foreach (int id in new[] { Me, A, B }) C2Bag.Tally(bag, id, AsoK.REP_FAILED, AsoK.FAIL_PLAYER);
            AsoGate.Duties(bag);
            Assert.AreEqual(AsoK.PHASE_FAILED, Phase(bag), "failures after the resume count");
        }

        [Test]
        public void AStartThatNobodyIsReadyForIsNotMovedDuringAPause()
        {
            object[] bag = Instance();
            C2Bag.I(bag)[AsoK.I_PHASE] = AsoK.PHASE_LOADING;
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_START_PENDING | AsoK.F_PAUSED;
            double anchor = C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER];
            C2Bag.Pass(bag, 60.0);
            AsoGate.Duties(bag);
            Assert.AreEqual(anchor, C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER]);
            C2Bag.I(bag)[AsoK.I_FLAGS] &= ~AsoK.F_PAUSED;
            AsoGate.Duties(bag);
            Assert.AreNotEqual(anchor, C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER]);
        }

        private static object[] EveryoneAway(double remaining)
        {
            object[] bag = Loading(remaining, 8.0);
            foreach (int id in new[] { Me, A, B }) C2Bag.Tally(bag, id, AsoK.REP_AWAY, 0);
            return bag;
        }

        // Ticks for `seconds` and counts the ticks that marked the core for sending.
        private static int Writes(object[] bag, double seconds)
        {
            int writes = 0;
            for (double t = 0.0; t < seconds; t += AsoK.DEF_TICK_ACTIVE)
            {
                C2Bag.Pass(bag, AsoK.DEF_TICK_ACTIVE);
                C2Bag.I(bag)[AsoK.I_CORE_CHANGED] = 0;
                AsoGate.Duties(bag);
                if (C2Bag.I(bag)[AsoK.I_CORE_CHANGED] != 0) writes++;
            }
            return writes;
        }

        [Test]
        public void AStartWithEveryoneAwayIsHeldWithOneWrite()
        {
            object[] bag = EveryoneAway(2.0);
            // Shorter than REANCHOR_AFTER, which rewrites any old anchor.
            Assert.AreEqual(1, Writes(bag, 5.0 * 3600.0));
            Assert.IsTrue(AsoAuthority.StartHeld(bag));
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_START_PENDING));
            Assert.AreEqual(Disc, C2Bag.I(bag)[AsoK.I_DISC_SEQ]);
            Assert.IsFalse(Advanced(bag));
        }

        [Test]
        public void AHeldStartSurvivesTheRewriteOfAnOldAnchor()
        {
            object[] bag = EveryoneAway(2.0);
            Assert.AreEqual(3, Writes(bag, 2.5 * AsoK.DEF_REANCHOR_AFTER));
            Assert.IsTrue(AsoAuthority.StartHeld(bag));
            Assert.IsTrue(C2Bag.Flag(bag, AsoK.F_START_PENDING));
        }

        [Test]
        public void AHeldStartGetsTheUsualWaitWhenAViewerEnters()
        {
            object[] bag = EveryoneAway(2.0);
            Writes(bag, 600.0);
            Report(bag, A, AsoK.REP_TRYING, 0);
            Assert.IsTrue(AsoAuthority.StartHeld(bag), "a viewer who only loads starts nothing");
            Assert.AreEqual(1, Writes(bag, AsoK.DEF_TICK_ACTIVE));
            Assert.AreEqual(C2Bag.D(bag)[AsoK.D_NOW_SERVER], C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER]);
            Assert.AreEqual(AsoK.DEF_START_MAX_WAIT, C2Bag.D(bag)[AsoK.D_START_DELAY]);
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));

            Report(bag, A, AsoK.REP_READY, 0);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Phase(bag));
            Assert.AreEqual(AsoK.DEF_READY_GRACE, C2Bag.D(bag)[AsoK.D_START_DELAY]);
            Assert.IsFalse(C2Bag.Flag(bag, AsoK.F_START_PENDING));
        }

        [Test]
        public void AHeldStartIsPulledInForAViewerWhoIsReadyAtOnce()
        {
            object[] bag = EveryoneAway(2.0);
            Writes(bag, 600.0);
            Report(bag, A, AsoK.REP_READY, 0);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Phase(bag));
            Assert.AreEqual(C2Bag.D(bag)[AsoK.D_NOW_SERVER], C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER]);
            Assert.AreEqual(AsoK.DEF_READY_GRACE, C2Bag.D(bag)[AsoK.D_START_DELAY]);
        }

        [Test]
        public void AStartIsHeldAgainWhenTheOnlyViewerLeavesBeforeItLoaded()
        {
            object[] bag = EveryoneAway(2.0);
            Writes(bag, 600.0);
            Report(bag, A, AsoK.REP_TRYING, 0);
            Writes(bag, 2.0);
            Report(bag, A, AsoK.REP_AWAY, 0);
            Assert.AreEqual(1, Writes(bag, 3600.0));
            Assert.IsTrue(AsoAuthority.StartHeld(bag));
        }

        [TestCase(true, AsoK.REP_TRYING)]
        [TestCase(false, AsoK.REP_TRYING)]
        [TestCase(true, AsoK.REP_NONE)]
        [TestCase(false, AsoK.REP_NONE)]
        public void AReplayAfterALongEndIsNotSkippedByTheTimesOfTheEarlierRun(bool seek, int viewerState)
        {
            object[] bag = EndedLongAgo();
            Replay(bag, seek);
            C2Bag.Tally(bag, B, viewerState, 0);
            AsoGate.Duties(bag);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Phase(bag));
            Assert.AreEqual(Media, MediaId(bag));
            Assert.AreEqual(C2Bag.D(bag)[AsoK.D_NOW_LOCAL], C2Bag.D(bag)[AsoK.D_EMPTY_SINCE], "the replay starts a new period without a ready client");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AReplayNobodyCanPlayIsStillSkippedAtTheCap(bool seek)
        {
            object[] bag = EndedLongAgo();
            Replay(bag, seek);
            C2Bag.Tally(bag, B, AsoK.REP_TRYING, 0);
            C2Bag.Pass(bag, AsoGate.SkipCap(bag) - 1.0);
            AsoGate.Duties(bag);
            Assert.AreEqual(AsoK.PHASE_PLAYING, Phase(bag));
            C2Bag.Pass(bag, 2.0);
            AsoGate.Duties(bag);
            Assert.AreEqual(AsoK.PHASE_FAILED, Phase(bag));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AReplayWithAReadyClientOpensNoEmptyPeriod(bool seek)
        {
            object[] bag = EndedLongAgo();
            C2Bag.Tally(bag, B, AsoK.REP_ENDED, 0, Disc);
            Replay(bag, seek);
            Assert.AreEqual(AsoK.NO_TIME, C2Bag.D(bag)[AsoK.D_EMPTY_SINCE]);
        }

        [Test]
        public void FailSkip_AClientThatIsStillTryingKeepsTheMediaAliveUpToTheCap()
        {
            object[] bag = Instance();
            Report(bag, A, AsoK.REP_FAILED, AsoK.FAIL_TIMEOUT);
            Report(bag, B, AsoK.REP_TRYING, 0);
            C2Bag.Pass(bag, AsoGate.SkipCap(bag) - 1.0);
            Assert.IsFalse(AsoGate.FailSkip(bag));
            C2Bag.Pass(bag, 2.0);
            Assert.IsTrue(AsoGate.FailSkip(bag));
        }

        [Test]
        public void FailSkip_AReadyClientPreventsEverySkip()
        {
            object[] bag = Instance();
            Report(bag, A, AsoK.REP_FAILED, AsoK.FAIL_TIMEOUT);
            Report(bag, B, AsoK.REP_READY, 0);
            C2Bag.Pass(bag, 5000.0);
            Assert.IsFalse(AsoGate.FailSkip(bag));
        }

        [Test]
        public void FailSkip_TheCapCountsOnePeriodWithoutAReadyClientNotTheTimeSinceTheLoad()
        {
            object[] bag = Instance(Me);
            C2Bag.D(bag)[AsoK.D_LOAD_START_LOCAL] = C2Bag.Local;
            Report(bag, Me, AsoK.REP_READY, 0);
            // The only client reloads after a transient error.
            C2Bag.Pass(bag, 300.0);
            Report(bag, Me, AsoK.REP_TRYING, 0);
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag), "media that has played is not skipped the moment no client is ready");

            C2Bag.Pass(bag, AsoGate.SkipCap(bag) - 1.0);
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag));
            C2Bag.Pass(bag, 2.0);
            AsoGate.Duties(bag);
            Assert.AreEqual(AsoK.PHASE_FAILED, Phase(bag));
        }

        [Test]
        public void FailSkip_AClientThatBecomesReadyAgainEndsThePeriod()
        {
            object[] bag = Instance(Me);
            Report(bag, Me, AsoK.REP_TRYING, 0);
            C2Bag.Pass(bag, AsoGate.SkipCap(bag) - 5.0);
            Report(bag, Me, AsoK.REP_READY, 0);
            C2Bag.Pass(bag, 10.0);
            Report(bag, Me, AsoK.REP_TRYING, 0);
            C2Bag.Pass(bag, 100.0);
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag));
        }

        [Test]
        public void SkipCapIsNeverShorterThanTheRetryPlan()
        {
            object[] bag = Instance();
            Assert.AreEqual(AsoK.DEF_FAIL_SKIP_CAP, AsoGate.SkipCap(bag), "187 s of plan at the defaults");
            C2Bag.CfgD(bag)[AsoK.CD_LOAD_TIMEOUT] = 60.0;
            double plan = AsoRetry.PlanSeconds(60.0, 5.25);
            Assert.Greater(plan, AsoK.DEF_FAIL_SKIP_CAP);
            Assert.AreEqual(plan, AsoGate.SkipCap(bag));
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_LIVE_HINT;
            Assert.AreEqual(AsoRetry.LivePlanSeconds(60.0, 5.25), AsoGate.SkipCap(bag), "a stream");
        }

        [TestCase(AsoK.F_LIVE_HINT, 0.0, AsoK.FAIL_STREAM_OFFLINE, false)]
        [TestCase(0, -1.0, AsoK.FAIL_STREAM_OFFLINE, false)]
        [TestCase(0, 600.0, AsoK.FAIL_STALL, false)]
        [TestCase(AsoK.F_LIVE_HINT, 0.0, AsoK.FAIL_BLOCKED, true)]
        [TestCase(0, 600.0, AsoK.FAIL_TIMEOUT, true)]
        public void FailSkip_MediaThatCanComeBackFailsOnlyWhenSomethingElseWaits(int flags, double duration, int failClass, bool fails)
        {
            foreach (bool playlist in new[] { false, true })
            {
                object[] bag = Instance(Me);
                if (playlist)
                {
                    C2Bag.Playlists(bag, new[] { "https://example.com/a.mp4", "https://example.com/b.mp4" });
                    C2Bag.I(bag)[AsoK.I_LIST_INDEX] = 0;
                    C2Bag.I(bag)[AsoK.I_TRACK_INDEX] = 0;
                }
                C2Bag.I(bag)[AsoK.I_FLAGS] |= flags;
                C2Bag.D(bag)[AsoK.D_DURATION] = duration;
                C2Bag.Tally(bag, Me, AsoK.REP_FAILED, failClass);
                Assert.AreEqual(fails || playlist, AsoGate.FailSkip(bag), "playlist " + playlist);
            }
        }

        [Test]
        public void FailSkip_AManifestOfUnknownLengthCountsAsAStream()
        {
            object[] bag = Instance(Me);
            ((VRC.SDKBase.VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN] = C2Bag.Url("https://example.com/live.m3u8");
            C2Bag.Tally(bag, Me, AsoK.REP_FAILED, AsoK.FAIL_STREAM_OFFLINE);
            Assert.IsFalse(AsoGate.FailSkip(bag));
            C2Bag.D(bag)[AsoK.D_DURATION] = 600.0;
            Assert.IsTrue(AsoGate.FailSkip(bag));
        }

        [Test]
        public void FailSkip_NoFailureRuleFiresWhileTheTalliesAreRebuilt()
        {
            object[] bag = Instance(Me, A);
            C2Bag.Tally(bag, Me, AsoK.REP_FAILED, AsoK.FAIL_TIMEOUT);
            C2Bag.Tally(bag, A, AsoK.REP_FAILED, AsoK.FAIL_TIMEOUT);
            C2Bag.D(bag)[AsoK.D_EMPTY_SINCE] = C2Bag.Local - 5000.0;
            C2Bag.D(bag)[AsoK.D_BECAME_AT] = C2Bag.Local - 1.0;
            Assert.IsFalse(AsoGate.FailSkip(bag));
            AsoGate.Duties(bag);
            Assert.IsFalse(Advanced(bag));
        }

        [Test]
        public void FailSkip_AdvancesToTheNextEntryWhenThereIsOne()
        {
            object[] bag = Instance(Me);
            C2Bag.Playlists(bag, new[] { "https://example.com/a.mp4", "https://example.com/b.mp4" });
            C2Bag.I(bag)[AsoK.I_LIST_INDEX] = 0;
            C2Bag.I(bag)[AsoK.I_TRACK_INDEX] = 0;
            C2Bag.Tally(bag, Me, AsoK.REP_FAILED, AsoK.FAIL_INVALID);
            AsoGate.Duties(bag);
            Assert.AreEqual(AsoK.PHASE_LOADING, Phase(bag));
            Assert.AreEqual("https://example.com/b.mp4", C2Bag.MainUrl(bag));
            Assert.AreEqual(AsoK.REP_NONE, C2Bag.Rs(bag, Me, AsoK.RS_TALLY_STATE), "the new media starts with empty tallies");
            Assert.AreEqual(C2Bag.Local, C2Bag.D(bag)[AsoK.D_EMPTY_SINCE]);
        }

        [Test]
        public void ADurationChangeUnderRepeatOneMovesNobody()
        {
            object[] bag = Instance(Me);
            C2Bag.Playing(bag, Media, 10.0, 3003.0);
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.REPEAT_ONE << AsoK.F_REPEAT_SHIFT;
            double before = AsoSync.SharedTarget(bag);
            Assert.AreEqual(3.0, before, 1e-6);

            AsoGate.SetDuration(bag, 10.03, AsoK.SRC_OWN);

            Assert.AreEqual(before, AsoSync.SharedTarget(bag), 1e-6, "300 loops times 30 ms would be 9 s");
            Assert.AreEqual(10.03, C2Bag.D(bag)[AsoK.D_DURATION]);
            Assert.AreEqual(Disc, C2Bag.I(bag)[AsoK.I_DISC_SEQ]);
        }

        [Test]
        public void ADurationChangeWithoutALoopDoesNotRewriteTheAnchor()
        {
            object[] bag = Instance(Me);
            C2Bag.Playing(bag, Media, 100.0, 30.0);
            double anchor = C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER];
            AsoGate.SetDuration(bag, 100.5, AsoK.SRC_OWN);
            Assert.AreEqual(anchor, C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER]);

            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.REPEAT_ONE << AsoK.F_REPEAT_SHIFT;
            C2Bag.D(bag)[AsoK.D_AB_START] = 10.0;
            C2Bag.D(bag)[AsoK.D_AB_END] = 50.0;
            AsoGate.SetDuration(bag, 101.0, AsoK.SRC_OWN);
            Assert.AreEqual(anchor, C2Bag.D(bag)[AsoK.D_ANCHOR_SERVER], "an A-B range folds by its own length");
        }

        [Test]
        public void ARangeBeyondTheDurationThatBecomesKnownIsClampedToIt()
        {
            object[] bag = Instance(Me);
            C2Bag.Playing(bag, Media, 0.0, 3.0);
            double[] bd = C2Bag.D(bag);
            bd[AsoK.D_AB_START] = 30.0;
            bd[AsoK.D_AB_END] = 60.0;
            bd[AsoK.D_ANCHOR_MEDIA] = 50.0;

            AsoGate.SetDuration(bag, 45.0, AsoK.SRC_OWN);

            Assert.AreEqual(30.0, bd[AsoK.D_AB_START]);
            Assert.AreEqual(45.0, bd[AsoK.D_AB_END], "B never lies beyond the known end");
            Assert.AreEqual(30.0, bd[AsoK.D_ANCHOR_MEDIA], "the position on screen was beyond the new B");
            Assert.AreNotEqual(Disc, C2Bag.I(bag)[AsoK.I_DISC_SEQ]);
        }

        [Test]
        public void ARangeWhollyBeyondTheDurationThatBecomesKnownIsCleared()
        {
            object[] bag = Instance(Me, A);
            C2Bag.Playing(bag, Media, 0.0, 3.0);
            double[] bd = C2Bag.D(bag);
            bd[AsoK.D_AB_START] = 64.0;
            bd[AsoK.D_AB_END] = 93.0;
            bd[AsoK.D_ANCHOR_MEDIA] = 64.0;
            C2Bag.Tally(bag, Me, AsoK.REP_ENDED, 45000, Disc);
            C2Bag.Tally(bag, A, AsoK.REP_ENDED, 45000, Disc);

            AsoGate.Duties(bag);

            Assert.AreEqual(45.0, bd[AsoK.D_DURATION]);
            Assert.AreEqual(0.0, bd[AsoK.D_AB_START], "no client can play a position of the range");
            Assert.AreEqual(0.0, bd[AsoK.D_AB_END]);
            Assert.AreEqual(Media, C2Bag.I(bag)[AsoK.I_MEDIA_ID]);
            Assert.AreEqual(AsoK.PHASE_PLAYING, C2Bag.I(bag)[AsoK.I_PHASE], "the end rules do not read tallies made inside the loop in this step");
        }

        [Test]
        public void Duties_ResolveTheDurationFromTheTalliesOnEveryTick()
        {
            object[] bag = Instance(Me, A);
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 120000);
            AsoGate.Duties(bag);
            Assert.AreEqual(120.0, C2Bag.D(bag)[AsoK.D_DURATION]);
            Assert.AreEqual(AsoK.SRC_OWN, C2Bag.I(bag)[AsoK.I_DURATION_SRC]);
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_DURATION_CONFIRMED]);
            Assert.AreEqual(AsoK.NO_TIME, C2Bag.D(bag)[AsoK.D_EMPTY_SINCE]);
            C2Bag.Pass(bag, AsoK.DEF_DURATION_STABLE + 0.5);
            AsoGate.Duties(bag);
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_DURATION_CONFIRMED]);
            Assert.IsFalse(Advanced(bag));
        }
    }
}
