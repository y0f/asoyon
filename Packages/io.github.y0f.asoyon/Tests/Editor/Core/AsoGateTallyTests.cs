using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoGateTallyTests
    {
        private const int Me = C2Bag.Me;
        private const int A = 6;
        private const int B = 7;
        private const int C = 8;
        private const int Media = 77;
        private const int Disc = 9001;

        private static object[] Instance(params int[] ids)
        {
            object[] bag = C2Bag.New();
            C2Bag.Roster(bag, ids);
            C2Bag.Authority(bag);
            C2Bag.Playing(bag, Media, 0.0, 30.0);
            return bag;
        }

        private static int[] Count(object[] bag)
        {
            int[] five = new int[5];
            AsoGate.Count(bag, five);
            return five;
        }

        private static void Suspend(object[] bag, int playerId)
        {
            C2Bag.SetRs(bag, playerId, AsoK.RS_FLAGS, AsoK.RF_SUSPENDED);
        }

        private static void StickyVote(object[] bag, int playerId, double at)
        {
            C2Bag.SetRs(bag, playerId, AsoK.RS_ENDED_DISC, Disc);
            ((double[])bag[AsoK.BAG_ROSTER_D])[C2Bag.Row(bag, playerId) * AsoK.RD_STRIDE + AsoK.RD_ENDED_AT] = at;
        }

        private static double Duration(object[] bag) { return C2Bag.D(bag)[AsoK.D_DURATION]; }
        private static int Source(object[] bag) { return C2Bag.I(bag)[AsoK.I_DURATION_SRC]; }

        private static void Known(object[] bag, double duration, int src)
        {
            C2Bag.D(bag)[AsoK.D_DURATION] = duration;
            C2Bag.I(bag)[AsoK.I_DURATION_SRC] = src;
        }

        private static void FirstReadyLongAgo(object[] bag)
        {
            C2Bag.D(bag)[AsoK.D_FIRST_READY_LOCAL] = C2Bag.Local - 60.0;
        }

        [Test]
        public void CountSortsEveryActivePlayerIntoItsSet()
        {
            object[] bag = Instance(Me, A, B, C, 9, 10);
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 60000);
            C2Bag.Tally(bag, A, AsoK.REP_ENDED, 60000, Disc);
            C2Bag.Tally(bag, B, AsoK.REP_TRYING, 0);
            C2Bag.Tally(bag, C, AsoK.REP_FAILED, AsoK.FAIL_BLOCKED);
            C2Bag.Tally(bag, 9, AsoK.REP_NONE, 0);
            C2Bag.Tally(bag, 10, AsoK.REP_READY, 60000);
            Suspend(bag, 10);
            Assert.AreEqual(new[] { 5, 2, 1, 1, 1 }, Count(bag));
        }

        [Test]
        public void CountOfAnEmptyRosterIsZero()
        {
            Assert.AreEqual(new[] { 0, 0, 0, 0, 0 }, Count(Instance()));
        }

        [Test]
        public void AnEndReportOfAnotherDiscSeqIsReadyButNoVote()
        {
            object[] bag = Instance(Me, A);
            Known(bag, 60.0, AsoK.SRC_OWN);
            C2Bag.Tally(bag, A, AsoK.REP_ENDED, 60000, Disc - 1);
            Assert.AreEqual(new[] { 2, 1, 0, 0, 0 }, Count(bag));
            C2Bag.Tally(bag, A, AsoK.REP_ENDED, 60000, Disc);
            Assert.AreEqual(new[] { 2, 1, 0, 0, 1 }, Count(bag));
        }

        [TestCase(0.0, false, true, TestName = "StickyVoteCountsWhileTheDurationIsUnknown")]
        [TestCase(-1.0, false, true, TestName = "StickyVoteCountsWhileTheMediaIsLiveByObservation")]
        [TestCase(120.0, false, false, TestName = "StickyVoteDoesNotCountWithAKnownDuration")]
        [TestCase(-1.0, true, false, TestName = "StickyVoteDoesNotCountWithALiveHint")]
        public void StickyVotes(double duration, bool liveHint, bool counted)
        {
            object[] bag = Instance(Me, A);
            Known(bag, duration, AsoK.SRC_NONE);
            if (liveHint) C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_LIVE_HINT;
            // After a reconnect the client reports ready again.
            C2Bag.Tally(bag, A, AsoK.REP_READY, -1, Disc);
            StickyVote(bag, A, C2Bag.Local - 30.0);
            Assert.AreEqual(counted ? 1 : 0, Count(bag)[4]);
        }

        [Test]
        public void AStickyVoteExpiresAndIsForgottenWithItsDiscSeq()
        {
            object[] bag = Instance(Me, A, B);
            C2Bag.Tally(bag, A, AsoK.REP_READY, -1, Disc);
            C2Bag.Tally(bag, B, AsoK.REP_READY, -1, Disc);
            StickyVote(bag, A, C2Bag.Local - AsoK.DEF_END_STICKY + 1.0);
            StickyVote(bag, B, C2Bag.Local - AsoK.DEF_END_STICKY - 1.0);
            Assert.AreEqual(1, Count(bag)[4]);

            C2Bag.I(bag)[AsoK.I_DISC_SEQ] = Disc + 1;
            Assert.AreEqual(0, Count(bag)[4]);
            C2Bag.I(bag)[AsoK.I_DISC_SEQ] = Disc;
            AsoGate.ClearStickyVotes(bag);
            Assert.AreEqual(0, Count(bag)[4]);
            Assert.AreEqual(0, C2Bag.Rs(bag, A, AsoK.RS_ENDED_DISC));
        }

        [Test]
        public void AStickyVoteOfAPlayerThatIsNoLongerReadyDoesNotCount()
        {
            object[] bag = Instance(Me, A);
            C2Bag.Tally(bag, A, AsoK.REP_TRYING, 0);
            StickyVote(bag, A, C2Bag.Local - 1.0);
            Assert.AreEqual(0, Count(bag)[4]);
        }

        [Test]
        public void StartEvidence_TheAuthoritysOwnReadyIsEnough()
        {
            object[] bag = Instance(Me, A, B);
            C2Bag.D(bag)[AsoK.D_LOAD_START_LOCAL] = C2Bag.Local;
            Assert.IsFalse(AsoGate.StartEvidence(bag));
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 0);
            Assert.IsTrue(AsoGate.StartEvidence(bag));
        }

        [Test]
        public void StartEvidence_WaitsForClientsThatStillLoadUpToTheViewerWait()
        {
            object[] bag = Instance(Me, A, B);
            C2Bag.D(bag)[AsoK.D_LOAD_START_LOCAL] = C2Bag.Local;
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 0);
            C2Bag.Tally(bag, A, AsoK.REP_TRYING, 0);
            AsoGate.TrackReady(bag);
            Assert.IsFalse(AsoGate.StartEvidence(bag));
            C2Bag.Pass(bag, AsoK.DEF_VIEWER_WAIT - 0.01);
            Assert.IsFalse(AsoGate.StartEvidence(bag));
            C2Bag.Pass(bag, 0.02);
            Assert.IsTrue(AsoGate.StartEvidence(bag));
        }

        [TestCase(AsoK.REP_READY)]
        [TestCase(AsoK.REP_FAILED)]
        [TestCase(AsoK.REP_NONE)]
        public void StartEvidence_DoesNotWaitOnceNobodyIsLoading(int state)
        {
            object[] bag = Instance(Me, A);
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 0);
            C2Bag.Tally(bag, A, AsoK.REP_TRYING, 0);
            AsoGate.TrackReady(bag);
            Assert.IsFalse(AsoGate.StartEvidence(bag));
            C2Bag.Tally(bag, A, state, 0);
            Assert.IsTrue(AsoGate.StartEvidence(bag));
        }

        [Test]
        public void StartEvidence_AViewerWaitOfZeroStartsWithTheFirst()
        {
            object[] bag = Instance(Me, A);
            C2Bag.CfgD(bag)[AsoK.CD_VIEWER_WAIT] = 0.0;
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 0);
            C2Bag.Tally(bag, A, AsoK.REP_TRYING, 0);
            AsoGate.TrackReady(bag);
            Assert.IsTrue(AsoGate.StartEvidence(bag));
        }

        [Test]
        public void ASingleViewersReadyCannotPullTheStartInBeforeMinResolve()
        {
            object[] bag = Instance(Me, A, B);
            C2Bag.D(bag)[AsoK.D_LOAD_START_LOCAL] = C2Bag.Local;
            C2Bag.Tally(bag, A, AsoK.REP_READY, 1000);
            Assert.IsFalse(AsoGate.StartEvidence(bag));
            C2Bag.Pass(bag, AsoK.DEF_MIN_RESOLVE - 0.01);
            Assert.IsFalse(AsoGate.StartEvidence(bag));
            C2Bag.Pass(bag, 0.02);
            Assert.IsTrue(AsoGate.StartEvidence(bag));
        }

        [Test]
        public void InATwoPlayerInstanceOneReadyViewerStartsItWithoutAQuorum()
        {
            object[] bag = Instance(Me, A);
            C2Bag.D(bag)[AsoK.D_LOAD_START_LOCAL] = C2Bag.Local - AsoK.DEF_MIN_RESOLVE;
            Assert.IsFalse(AsoGate.StartEvidence(bag));
            C2Bag.Tally(bag, A, AsoK.REP_READY, 0);
            Assert.IsTrue(AsoGate.StartEvidence(bag));
        }

        [Test]
        public void StartEvidence_TwoReadyViewersAreEnoughAtOnce()
        {
            object[] bag = Instance(Me, A, B, C);
            C2Bag.D(bag)[AsoK.D_LOAD_START_LOCAL] = C2Bag.Local;
            C2Bag.Tally(bag, A, AsoK.REP_READY, 0);
            C2Bag.Tally(bag, B, AsoK.REP_ENDED, 0, Disc);
            Assert.IsTrue(AsoGate.StartEvidence(bag));
        }

        [Test]
        public void StartEvidence_TheOnlyActivePlayerIsEnoughAtOnce()
        {
            object[] bag = Instance(Me, A);
            C2Bag.D(bag)[AsoK.D_LOAD_START_LOCAL] = C2Bag.Local;
            Suspend(bag, Me);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 0);
            Assert.IsTrue(AsoGate.StartEvidence(bag));
        }

        [Test]
        public void StartEvidence_TryingFailedAndSuspendedPlayersAreNoEvidence()
        {
            object[] bag = Instance(Me, A, B, C);
            C2Bag.D(bag)[AsoK.D_LOAD_START_LOCAL] = C2Bag.Local - 60.0;
            C2Bag.Tally(bag, A, AsoK.REP_TRYING, 0);
            C2Bag.Tally(bag, B, AsoK.REP_FAILED, AsoK.FAIL_TIMEOUT);
            C2Bag.Tally(bag, C, AsoK.REP_READY, 0);
            Suspend(bag, C);
            Assert.IsFalse(AsoGate.StartEvidence(bag));
        }

        [Test]
        public void AnEmptyRosterIsNoEvidenceAndNoVote()
        {
            object[] bag = Instance();
            C2Bag.D(bag)[AsoK.D_LOAD_START_LOCAL] = C2Bag.Local - 60.0;
            Assert.IsFalse(AsoGate.StartEvidence(bag));
            Assert.IsFalse(AsoGate.EndVotes(bag));
            Assert.IsFalse(AsoGate.DurationConfirmed(bag));
            AsoGate.ResolveDuration(bag);
            AsoGate.TrackReady(bag);
            Assert.AreEqual(0.0, Duration(bag));
        }

        [Test]
        public void EmptySinceStartsWhenTheLastReadyClientStops()
        {
            object[] bag = Instance(Me, A);
            double[] bd = C2Bag.D(bag);
            bd[AsoK.D_EMPTY_SINCE] = C2Bag.Local - 150.0;
            C2Bag.Tally(bag, A, AsoK.REP_READY, 0);
            AsoGate.TrackReady(bag);
            Assert.AreEqual(AsoK.NO_TIME, bd[AsoK.D_EMPTY_SINCE]);
            Assert.AreEqual(C2Bag.Local, bd[AsoK.D_FIRST_READY_LOCAL]);

            // The only ready client reloads: the empty period starts here, not at the start of the load.
            C2Bag.Pass(bag, 300.0);
            AsoGate.TrackReady(bag);
            Assert.AreEqual(AsoK.NO_TIME, bd[AsoK.D_EMPTY_SINCE]);
            C2Bag.Tally(bag, A, AsoK.REP_TRYING, 0);
            AsoGate.TrackReady(bag);
            Assert.AreEqual(C2Bag.Local + 300.0, bd[AsoK.D_EMPTY_SINCE]);

            C2Bag.Pass(bag, 20.0);
            AsoGate.TrackReady(bag);
            Assert.AreEqual(C2Bag.Local + 300.0, bd[AsoK.D_EMPTY_SINCE], "one unbroken period keeps its start");
            Assert.AreEqual(C2Bag.Local, bd[AsoK.D_FIRST_READY_LOCAL], "the first ready time is kept until the tallies are cleared");
        }

        [Test]
        public void ASuspendedReadyClientEmptiesTheReadySet()
        {
            object[] bag = Instance(Me, A);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 0);
            AsoGate.TrackReady(bag);
            Suspend(bag, A);
            AsoGate.TrackReady(bag);
            Assert.AreEqual(C2Bag.Local, C2Bag.D(bag)[AsoK.D_EMPTY_SINCE]);
        }

        [Test]
        public void ClearTalliesEmptiesEveryEntryAndRestartsTheWaits()
        {
            object[] bag = Instance(Me, A);
            double[] bd = C2Bag.D(bag);
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 60000, Disc);
            C2Bag.Tally(bag, A, AsoK.REP_ENDED, 60000, Disc);
            StickyVote(bag, A, C2Bag.Local);
            AsoGate.ResolveDuration(bag);
            bd[AsoK.D_FIRST_READY_LOCAL] = 3.0;
            bd[AsoK.D_LAST_REPORT_CHANGE] = 3.0;
            Assert.AreNotEqual(AsoK.NO_TIME, bd[AsoK.D_OWN_DUR_STABLE_SINCE]);

            AsoGate.ClearTallies(bag);

            Assert.AreEqual(new[] { 2, 0, 0, 0, 0 }, Count(bag));
            Assert.AreEqual(0, C2Bag.Rs(bag, A, AsoK.RS_TALLY_VALUE));
            Assert.AreEqual(0, C2Bag.Rs(bag, A, AsoK.RS_TALLY_DISC));
            Assert.AreEqual(0, C2Bag.Rs(bag, A, AsoK.RS_ENDED_DISC));
            Assert.AreEqual(AsoK.NO_TIME, bd[AsoK.D_FIRST_READY_LOCAL]);
            Assert.AreEqual(AsoK.NO_TIME, bd[AsoK.D_OWN_DUR_STABLE_SINCE]);
            Assert.AreEqual(C2Bag.Local, bd[AsoK.D_LAST_REPORT_CHANGE]);
        }

        [TestCase(0, 0, 0, false, TestName = "EndVotes_NoVoteAndNobodyReadyEndsNothing")]
        [TestCase(1, 0, 0, false, TestName = "EndVotes_OneReadyClientWithoutAVoteEndsNothing")]
        [TestCase(1, 1, 0, true, TestName = "EndVotes_TheOnlyClientThatCanPlayItEndsIt")]
        [TestCase(1, 1, 1, false, TestName = "EndVotes_OneEndDoesNotCountWhileAnotherClientIsLoading")]
        [TestCase(2, 1, 0, false, TestName = "EndVotes_OneOfTwoIsNotEnough")]
        [TestCase(2, 2, 0, true, TestName = "EndVotes_TwoOfTwo")]
        [TestCase(2, 2, 1, true, TestName = "EndVotes_TwoOfTwoWhileAThirdIsLoading")]
        [TestCase(3, 1, 0, false, TestName = "EndVotes_OneOfThreeIsNotEnough")]
        [TestCase(3, 2, 0, true, TestName = "EndVotes_TwoOfThree")]
        [TestCase(4, 2, 0, true, TestName = "EndVotes_HalfOfFour")]
        [TestCase(5, 2, 0, false, TestName = "EndVotes_TwoOfFiveIsLessThanHalf")]
        [TestCase(5, 3, 0, true, TestName = "EndVotes_ThreeOfFive")]
        public void EndVotes(int ready, int ended, int trying, bool expected)
        {
            int[] ids = new int[ready + trying + 1];
            for (int i = 0; i < ids.Length; i++) ids[i] = 20 + i;
            object[] bag = Instance(ids);
            for (int i = 0; i < ready; i++)
            {
                if (i < ended) C2Bag.Tally(bag, 20 + i, AsoK.REP_ENDED, 0, Disc);
                else C2Bag.Tally(bag, 20 + i, AsoK.REP_READY, 0);
            }
            for (int i = 0; i < trying; i++) C2Bag.Tally(bag, 20 + ready + i, AsoK.REP_TRYING, 0);
            Assert.AreEqual(expected, AsoGate.EndVotes(bag));
        }

        [Test]
        public void EndVotesWaitWhileTheTalliesAreRebuilt()
        {
            object[] bag = Instance(Me, A);
            C2Bag.Tally(bag, Me, AsoK.REP_ENDED, 0, Disc);
            C2Bag.Tally(bag, A, AsoK.REP_ENDED, 0, Disc);
            C2Bag.D(bag)[AsoK.D_BECAME_AT] = C2Bag.Local - AsoK.DEF_TALLY_REBUILD + 0.1;
            Assert.IsFalse(AsoGate.EndVotes(bag));
            C2Bag.Pass(bag, 0.2);
            Assert.IsTrue(AsoGate.EndVotes(bag));
        }

        [Test]
        public void EndVotes_AVoteOfAnOlderDiscSeqIsDiscarded()
        {
            object[] bag = Instance(Me);
            Known(bag, 60.0, AsoK.SRC_OWN);
            C2Bag.Tally(bag, Me, AsoK.REP_ENDED, 60000, Disc - 1);
            Assert.IsFalse(AsoGate.EndVotes(bag));
        }

        [Test]
        public void ResolveDuration_ALiveHintIsFinal()
        {
            object[] bag = Instance(Me, A);
            C2Bag.I(bag)[AsoK.I_FLAGS] |= AsoK.F_LIVE_HINT;
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 60000);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 60000);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(-1.0, Duration(bag));
            Assert.AreEqual(AsoK.SRC_HINT, Source(bag));
        }

        [Test]
        public void ResolveDuration_TheAuthoritysOwnValueWhenNobodyDisagrees()
        {
            object[] bag = Instance(Me, A, B);
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 600000);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(600.0, Duration(bag));
            Assert.AreEqual(AsoK.SRC_OWN, Source(bag));

            C2Bag.Tally(bag, A, AsoK.REP_READY, 600400);
            C2Bag.Tally(bag, B, AsoK.REP_READY, 599800);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(600.0, Duration(bag));
            Assert.AreEqual(AsoK.SRC_OWN, Source(bag));
        }

        [Test]
        public void AViewerWithATinyDurationDoesNotShortenTheAuthoritysOwn()
        {
            object[] bag = Instance(Me, A);
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 600000);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 1000);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(600.0, Duration(bag));
            Assert.AreEqual(AsoK.SRC_OWN, Source(bag));
        }

        [Test]
        public void TwoEarlyReportsWithAOneSecondDurationDecideNothingBeforeTheOwnerWait()
        {
            object[] bag = Instance(Me, A, B);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 1000);
            C2Bag.Tally(bag, B, AsoK.REP_READY, 1000);
            AsoGate.TrackReady(bag);
            C2Bag.Pass(bag, AsoK.DEF_DURATION_OWNER_WAIT - 0.1);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(0.0, Duration(bag));
            Assert.AreEqual(AsoK.SRC_NONE, Source(bag));
            Assert.IsFalse(AsoGate.DurationConfirmed(bag));
        }

        [Test]
        public void AnAuthorityThatCannotLoadTakesTheAgreedReportsAfterTheOwnerWait()
        {
            object[] bag = Instance(Me, A, B, C);
            C2Bag.Tally(bag, Me, AsoK.REP_FAILED, AsoK.FAIL_BLOCKED);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 300000);
            C2Bag.Tally(bag, B, AsoK.REP_READY, 300200);
            C2Bag.Tally(bag, C, AsoK.REP_READY, 0);
            AsoGate.TrackReady(bag);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(0.0, Duration(bag));
            C2Bag.Pass(bag, AsoK.DEF_DURATION_OWNER_WAIT);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(300.2, Duration(bag), 1e-9);
            Assert.AreEqual(AsoK.SRC_REPORTS, Source(bag));
        }

        [Test]
        public void ResolveDuration_AnAgreedGroupNeedsHalfOfTheReadyClients()
        {
            object[] bag = Instance(Me, A, B, C, 9, 10);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 300000);
            C2Bag.Tally(bag, B, AsoK.REP_READY, 300000);
            C2Bag.Tally(bag, C, AsoK.REP_READY, 0);
            C2Bag.Tally(bag, 9, AsoK.REP_READY, 0);
            C2Bag.Tally(bag, 10, AsoK.REP_READY, 0);
            FirstReadyLongAgo(bag);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(0.0, Duration(bag), "two of five is less than half");
            C2Bag.Tally(bag, C, AsoK.REP_READY, 300000);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(300.0, Duration(bag));
        }

        [TestCase(2, true, TestName = "ASingleReportDecidesInAnInstanceOfTwo")]
        [TestCase(3, false, TestName = "ASingleReportDecidesNothingInALargerInstance")]
        public void SingleReport(int players, bool adopted)
        {
            object[] bag = players == 2 ? Instance(Me, A) : Instance(Me, A, B);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 240000);
            AsoGate.TrackReady(bag);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(0.0, Duration(bag), "not before the owner wait");
            C2Bag.Pass(bag, AsoK.DEF_DURATION_OWNER_WAIT);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(adopted ? 240.0 : 0.0, Duration(bag));
            Assert.AreEqual(adopted ? AsoK.SRC_SINGLE : AsoK.SRC_NONE, Source(bag));
            Assert.IsFalse(AsoGate.DurationConfirmed(bag), "a single client's value is never confirmed");
        }

        [Test]
        public void ALongerSingleFileIsAdoptedAtOnceAndNeverConfirmed()
        {
            object[] bag = Instance(Me, A);
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 30000);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 600000);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(600.0, Duration(bag));
            Assert.AreEqual(AsoK.SRC_SINGLE, Source(bag));
            C2Bag.Pass(bag, 60.0);
            AsoGate.ResolveDuration(bag);
            Assert.IsFalse(AsoGate.DurationConfirmed(bag));
        }

        [Test]
        public void ALongerAgreedGroupReplacesTheAuthoritysShortFile()
        {
            object[] bag = Instance(Me, A, B);
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 30000);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 600000);
            C2Bag.Tally(bag, B, AsoK.REP_READY, 600000);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(600.0, Duration(bag));
            Assert.AreEqual(AsoK.SRC_REPORTS, Source(bag));
        }

        [Test]
        public void AShorterValueNeedsAStrictMajorityOfAtLeastTwo()
        {
            object[] bag = Instance(Me, A, B, C);
            Known(bag, 600.0, AsoK.SRC_REPORTS);

            C2Bag.Tally(bag, Me, AsoK.REP_READY, 30000);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(600.0, Duration(bag), "the authority's own shorter file");

            C2Bag.Tally(bag, A, AsoK.REP_READY, 30000);
            C2Bag.Tally(bag, B, AsoK.REP_READY, 600000);
            C2Bag.Tally(bag, C, AsoK.REP_READY, 600000);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(600.0, Duration(bag), "two against two: ties pick the larger value");

            C2Bag.Tally(bag, C, AsoK.REP_TRYING, 0);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(600.0, Duration(bag), "two short files of three ready clients agree with the authority: its value is a candidate, not a majority report");
            Assert.AreEqual(AsoK.SRC_REPORTS, Source(bag));
        }

        [Test]
        public void AMajorityOfViewersLowersTheAuthoritysLongerFile()
        {
            object[] bag = Instance(Me, A, B);
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 600000);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(600.0, Duration(bag));

            C2Bag.Tally(bag, A, AsoK.REP_READY, 30000);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(600.0, Duration(bag), "one viewer is no group");

            C2Bag.Tally(bag, B, AsoK.REP_READY, 30500);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(30.5, Duration(bag), "the authority's file is the odd one out");
            Assert.AreEqual(AsoK.SRC_REPORTS, Source(bag));
        }

        [Test]
        public void AShrinkingReadySetLeavesTheDurationWhereItIs()
        {
            object[] bag = Instance(Me, A, B);
            Known(bag, 600.0, AsoK.SRC_REPORTS);
            FirstReadyLongAgo(bag);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(600.0, Duration(bag));
            C2Bag.Tally(bag, A, AsoK.REP_TRYING, 0);
            C2Bag.Tally(bag, B, AsoK.REP_FAILED, AsoK.FAIL_TIMEOUT);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(600.0, Duration(bag));
            Assert.AreEqual(AsoK.SRC_REPORTS, Source(bag));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_CORE_CHANGED]);
        }

        [Test]
        public void TheInheritedDurationStandsWhileTheTalliesAreRebuilt()
        {
            object[] bag = Instance(Me, A, B);
            Known(bag, 600.0, AsoK.SRC_REPORTS);
            C2Bag.D(bag)[AsoK.D_BECAME_AT] = C2Bag.Local;
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 900000);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 900000);
            C2Bag.Tally(bag, B, AsoK.REP_READY, 900000);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(600.0, Duration(bag));
            C2Bag.Pass(bag, AsoK.DEF_TALLY_REBUILD);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(900.0, Duration(bag));
        }

        [TestCase(1, true, TestName = "DuringTheRebuildAnUnknownDurationIsResolvedByAnAuthorityThatIsAlone")]
        [TestCase(2, false, TestName = "DuringTheRebuildAnUnknownDurationWaitsWhenOthersArePresent")]
        public void RebuildWithUnknownDuration(int players, bool resolved)
        {
            object[] bag = players == 1 ? Instance(Me) : Instance(Me, A);
            C2Bag.D(bag)[AsoK.D_BECAME_AT] = C2Bag.Local;
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 120000);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(resolved ? 120.0 : 0.0, Duration(bag));
        }

        [Test]
        public void AMajorityThatObservesAStreamMakesTheMediaLive()
        {
            object[] bag = Instance(Me, A, B);
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 3600000);
            C2Bag.Tally(bag, A, AsoK.REP_READY, -1);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(3600.0, Duration(bag), "one observer of three is no majority");
            C2Bag.Tally(bag, B, AsoK.REP_READY, -1);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(-1.0, Duration(bag));
            Assert.AreEqual(AsoK.SRC_REPORTS, Source(bag));
        }

        [Test]
        public void LiveIsNotDecidedFromTheAuthoritysDurationUnlessItIsAlone()
        {
            object[] bag = Instance(Me, A);
            C2Bag.Tally(bag, Me, AsoK.REP_READY, -1);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(-1.0, Duration(bag));
            Assert.AreEqual(AsoK.SRC_OWN, Source(bag));

            object[] two = Instance(Me, A);
            C2Bag.Tally(two, Me, AsoK.REP_READY, -1);
            C2Bag.Tally(two, A, AsoK.REP_READY, 0);
            AsoGate.ResolveDuration(two);
            Assert.AreEqual(0.0, Duration(two));
        }

        [Test]
        public void LiveBecomesUnknownOnlyWhenNobodyObservesAStreamAnyMore()
        {
            object[] bag = Instance(Me, A, B);
            Known(bag, -1.0, AsoK.SRC_REPORTS);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(-1.0, Duration(bag), "nobody ready: the value stands");

            C2Bag.Tally(bag, A, AsoK.REP_READY, -1);
            C2Bag.Tally(bag, B, AsoK.REP_READY, 0);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(-1.0, Duration(bag), "one client still observes a stream");

            C2Bag.Tally(bag, A, AsoK.REP_READY, 0);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(0.0, Duration(bag));
            Assert.AreEqual(AsoK.SRC_NONE, Source(bag));
        }

        [Test]
        public void ResolveDuration_GroupsAreValuesWithinOneSecondNamedByTheLargest()
        {
            object[] bag = Instance(Me, A, B, C, 9, 10);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 100000);
            C2Bag.Tally(bag, B, AsoK.REP_READY, 100300);
            C2Bag.Tally(bag, C, AsoK.REP_READY, 300000);
            C2Bag.Tally(bag, 9, AsoK.REP_READY, 300900);
            C2Bag.Tally(bag, 10, AsoK.REP_READY, 300400);
            FirstReadyLongAgo(bag);
            AsoGate.ResolveDuration(bag);
            Assert.AreEqual(300.9, Duration(bag), 1e-9);
            Assert.AreEqual(AsoK.SRC_REPORTS, Source(bag));
        }

        [Test]
        public void ResolveDuration_FindsTheLargestGroupInARosterOfAnySize()
        {
            System.Random random = new System.Random(7);
            for (int round = 0; round < 300; round++)
            {
                int viewers = 2 + random.Next(AsoK.ROSTER_CAP - 2);
                int[] ids = new int[viewers + 1];
                ids[0] = Me;
                for (int i = 0; i < viewers; i++) ids[i + 1] = 100 + i;
                object[] bag = Instance(ids);
                int[] values = new int[viewers];
                for (int i = 0; i < viewers; i++)
                {
                    values[i] = 60000 * (1 + random.Next(3)) + random.Next(2500);
                    C2Bag.Tally(bag, ids[i + 1], AsoK.REP_READY, values[i]);
                }
                FirstReadyLongAgo(bag);

                int best = 0;
                int top = 0;
                foreach (int low in values)
                {
                    int n = 0;
                    int max = 0;
                    foreach (int v in values)
                    {
                        if (v < low || v - low > 1000) continue;
                        n++;
                        if (v > max) max = v;
                    }
                    if (n > best || (n == best && max > top))
                    {
                        best = n;
                        top = max;
                    }
                }

                AsoGate.ResolveDuration(bag);
                if (best >= 2 && best >= (viewers + 1) / 2)
                {
                    Assert.AreEqual(top / 1000.0, Duration(bag), 1e-9, "round " + round);
                    Assert.AreEqual(AsoK.SRC_REPORTS, Source(bag), "round " + round);
                }
                else
                {
                    Assert.AreEqual(0.0, Duration(bag), "round " + round);
                    Assert.AreEqual(AsoK.SRC_NONE, Source(bag), "round " + round);
                }
            }
        }

        [Test]
        public void SetDurationWritesOnlyAChange()
        {
            object[] bag = Instance(Me);
            AsoGate.SetDuration(bag, 120.0, AsoK.SRC_OWN);
            Assert.AreNotEqual(0, C2Bag.I(bag)[AsoK.I_CORE_CHANGED]);
            C2Bag.I(bag)[AsoK.I_CORE_CHANGED] = 0;
            int disc = C2Bag.I(bag)[AsoK.I_DISC_SEQ];

            AsoGate.SetDuration(bag, 120.0, AsoK.SRC_OWN);
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_CORE_CHANGED]);

            AsoGate.SetDuration(bag, 120.0, AsoK.SRC_REPORTS);
            Assert.AreNotEqual(0, C2Bag.I(bag)[AsoK.I_CORE_CHANGED]);
            Assert.AreEqual(AsoK.SRC_REPORTS, Source(bag));
            Assert.AreEqual(disc, C2Bag.I(bag)[AsoK.I_DISC_SEQ], "a duration change is no discontinuity");
        }

        [Test]
        public void DurationConfirmed_TheAuthoritysOwnValueMustBeStable()
        {
            object[] bag = Instance(Me, A);
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 120000);
            AsoGate.ResolveDuration(bag);
            Assert.IsFalse(AsoGate.DurationConfirmed(bag));
            C2Bag.Pass(bag, AsoK.DEF_DURATION_STABLE - 0.1);
            Assert.IsFalse(AsoGate.DurationConfirmed(bag));
            C2Bag.Pass(bag, 0.2);
            Assert.IsTrue(AsoGate.DurationConfirmed(bag));

            // A corrected duration restarts the wait.
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 120700);
            Assert.IsFalse(AsoGate.DurationConfirmed(bag));
            C2Bag.Pass(bag, AsoK.DEF_DURATION_STABLE + 0.1);
            Assert.IsTrue(AsoGate.DurationConfirmed(bag));
        }

        [Test]
        public void DurationConfirmed_NotWhileAReadyClientReportsALongerFile()
        {
            object[] bag = Instance(Me, A, B);
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 120000);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 120000);
            AsoGate.ResolveDuration(bag);
            C2Bag.Pass(bag, AsoK.DEF_DURATION_STABLE);
            Assert.IsTrue(AsoGate.DurationConfirmed(bag));
            C2Bag.Tally(bag, B, AsoK.REP_READY, 122001);
            Assert.IsFalse(AsoGate.DurationConfirmed(bag));
            C2Bag.Tally(bag, B, AsoK.REP_READY, 121999);
            Assert.IsTrue(AsoGate.DurationConfirmed(bag));
        }

        [Test]
        public void DurationConfirmed_NotWhenTheOwnValueLeftTheSharedOne()
        {
            object[] bag = Instance(Me);
            Known(bag, 600.0, AsoK.SRC_OWN);
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 30000);
            AsoGate.ResolveDuration(bag);
            C2Bag.Pass(bag, AsoK.DEF_DURATION_STABLE);
            Assert.AreEqual(600.0, Duration(bag));
            Assert.IsFalse(AsoGate.DurationConfirmed(bag));
            C2Bag.Tally(bag, Me, AsoK.REP_TRYING, 0);
            Assert.IsFalse(AsoGate.DurationConfirmed(bag));
        }

        [Test]
        public void DurationConfirmed_ReportsNeedAStrictMajorityAndNoLiveObserver()
        {
            object[] bag = Instance(Me, A, B, C);
            Known(bag, 300.0, AsoK.SRC_REPORTS);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 300000);
            C2Bag.Tally(bag, B, AsoK.REP_READY, 300000);
            Assert.IsTrue(AsoGate.DurationConfirmed(bag));
            C2Bag.Tally(bag, C, AsoK.REP_READY, -1);
            Assert.IsFalse(AsoGate.DurationConfirmed(bag));
            C2Bag.Tally(bag, C, AsoK.REP_READY, 0);
            Assert.IsTrue(AsoGate.DurationConfirmed(bag));
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 0);
            Assert.IsFalse(AsoGate.DurationConfirmed(bag), "two of four is no strict majority");
        }

        [TestCase(0.0, AsoK.SRC_NONE)]
        [TestCase(-1.0, AsoK.SRC_REPORTS)]
        [TestCase(300.0, AsoK.SRC_SINGLE)]
        [TestCase(300.0, AsoK.SRC_HINT)]
        public void DurationConfirmed_NeverForAnUnknownLiveOrSingleValue(double duration, int src)
        {
            object[] bag = Instance(Me, A);
            Known(bag, duration, src);
            C2Bag.Tally(bag, Me, AsoK.REP_READY, 300000);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 300000);
            C2Bag.D(bag)[AsoK.D_OWN_DUR_STABLE_SINCE] = 0.0;
            C2Bag.I(bag)[AsoK.I_OWN_DUR_MS] = 300000;
            Assert.IsFalse(AsoGate.DurationConfirmed(bag));
        }

        [Test]
        public void NoDurationIsConfirmedWhileTheTalliesAreRebuilt()
        {
            object[] bag = Instance(Me, A, B);
            Known(bag, 300.0, AsoK.SRC_REPORTS);
            C2Bag.Tally(bag, A, AsoK.REP_READY, 300000);
            C2Bag.Tally(bag, B, AsoK.REP_READY, 300000);
            C2Bag.D(bag)[AsoK.D_BECAME_AT] = C2Bag.Local - 1.0;
            Assert.IsFalse(AsoGate.DurationConfirmed(bag));
            C2Bag.Pass(bag, AsoK.DEF_TALLY_REBUILD);
            Assert.IsTrue(AsoGate.DurationConfirmed(bag));
        }

        [Test]
        public void AReportIsIgnoredByAClientThatIsNotActingAsAuthority()
        {
            foreach (int role in new[] { AsoK.R_VIEWER, AsoK.R_CLAIM, AsoK.R_PASSIVE })
            {
                object[] bag = Instance(Me, A);
                C2Bag.I(bag)[AsoK.I_ROLE] = role;
                AsoGate.OnReport(bag, A, Media, Disc, AsoK.REP_READY, 60000);
                Assert.AreEqual(AsoK.REP_NONE, C2Bag.Rs(bag, A, AsoK.RS_TALLY_STATE), "role " + role);
                Assert.AreEqual(AsoK.NO_TIME, C2Bag.D(bag)[AsoK.D_LAST_REPORT_CHANGE]);
            }
        }

        [Test]
        public void SkipCapIsNeverShorterThanTheConfiguredCap()
        {
            object[] bag = Instance(Me);
            Assert.GreaterOrEqual(AsoGate.SkipCap(bag), AsoK.DEF_FAIL_SKIP_CAP);
            C2Bag.CfgD(bag)[AsoK.CD_FAIL_SKIP_CAP] = 900.0;
            Assert.AreEqual(900.0, AsoGate.SkipCap(bag));
        }
    }
}
