using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoLivenessTests
    {
        private const int Me = 5;
        private const int Owner = 2;

        private static bool Took(AsoRoleRig rig)
        {
            bool took = rig.bd[AsoK.D_TOOK_AT] == rig.now;
            Assert.AreEqual(took ? 1 : 0, rig.Commands(AsoK.CMD_TAKE_OWNERSHIP).Count);
            return took;
        }

        // Runs ticks until this client asks for the ownership and returns how long that took, or -1.
        // A hollow owner repeats its beat every BEAT_INTERVAL.
        private static double TimeToTake(AsoRoleRig rig, double limit, int hollowOwner = 0)
        {
            double start = rig.now;
            double beatAt = rig.now + rig.cd[AsoK.CD_BEAT_INTERVAL];
            while (rig.now - start < limit)
            {
                if (hollowOwner != 0 && rig.now >= beatAt)
                {
                    AsoRole.OnBeat(rig.bag, hollowOwner, 0, 0, 0, 0);
                    beatAt += rig.cd[AsoK.CD_BEAT_INTERVAL];
                }
                rig.Tick(0.25, 0.25);
                if (Took(rig)) return rig.now - start;
            }
            return -1.0;
        }

        // ---- transfer rule

        [TestCase(5, 5, AsoK.TRANSFER_OPEN, false, true)]
        [TestCase(5, 5, AsoK.TRANSFER_OPEN, true, true)]
        [TestCase(5, 7, AsoK.TRANSFER_OPEN, false, false)]
        [TestCase(5, 7, AsoK.TRANSFER_OPEN, true, false)]
        [TestCase(7, 5, AsoK.TRANSFER_OPEN, true, false)]
        [TestCase(5, 5, AsoK.TRANSFER_STRICT, false, false)]
        [TestCase(5, 5, AsoK.TRANSFER_STRICT, true, true)]
        [TestCase(5, 7, AsoK.TRANSFER_STRICT, true, false)]
        [TestCase(5, 7, AsoK.TRANSFER_STRICT, false, false)]
        [TestCase(-1, -1, AsoK.TRANSFER_OPEN, false, true)]
        [TestCase(5, 5, 99, false, true)]
        public void TheTransferRuleIsAPureFunctionOfItsArguments(int requester, int requested, int mode, bool ownerGone, bool allowed)
        {
            Assert.AreEqual(allowed, AsoLiveness.AllowTransfer(requester, requested, mode, ownerGone));
        }

        // ---- wake

        [Test]
        public void AViewerThatWokeTakesNoOwnershipBeforeTheWakeHoldHasPassed()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, Me, 7);
            rig.Run(2.0);
            // It slept for a minute. The owner left meanwhile, and the ownership view still names it.
            rig.Players(Me, 7);
            rig.Step(60.0);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_WOKE_AT]);
            double took = TimeToTake(rig, 30.0);
            Assert.GreaterOrEqual(took, rig.cd[AsoK.CD_WAKE_HOLD], "the view of the owner had the hold to catch up");
            Assert.Less(took, rig.cd[AsoK.CD_WAKE_HOLD] + rig.cd[AsoK.CD_OWNER_MISSING_HOLD] + 1.0, "an owner that is really gone is still replaced");
        }

        [Test]
        public void AHitchShorterThanATakeoverIsNoWake()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, Me, 7);
            rig.Run(2.0);
            rig.Players(Me, 7);
            rig.Step(rig.cd[AsoK.CD_LOCAL_GAP] + 0.6);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_WOKE_AT]);
            Assert.Less(TimeToTake(rig, 30.0), rig.cd[AsoK.CD_WAKE_HOLD]);
        }

        [Test]
        public void AViewerThatWokeAndIsHandedTheOwnershipIsPassiveForTheRestOfTheHold()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, Me, 7);
            rig.Run(2.0);
            rig.Step(60.0);
            double woke = rig.now;
            rig.Run(1.0);
            rig.owner = Me;
            rig.Tick();
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role);
            Assert.AreEqual(AsoK.PASSIVE_WOKE, rig.bi[AsoK.I_PASSIVE_REASON]);
            while (rig.Role != AsoK.R_AUTHORITY && rig.now < woke + 30.0) rig.Tick(0.25, 0.25);
            Assert.GreaterOrEqual(rig.now - woke, rig.cd[AsoK.CD_WAKE_HOLD] + rig.cd[AsoK.CD_CLAIM_CONFIRM]);
            Assert.Less(rig.now - woke, rig.cd[AsoK.CD_WAKE_HOLD] + rig.cd[AsoK.CD_CLAIM_CONFIRM] + 1.0);
            Assert.IsFalse(rig.Confirmed, "it is unconfirmed like an owner that woke");
        }

        // ---- ranking

        [TestCase(new[] { 2, 0, 5, 0 }, 0)]
        [TestCase(new[] { 2, 0, 3, 0, 5, 0 }, 1)]
        [TestCase(new[] { 5, 0, 3, 0, 2, 0, 4, 0, 1, 0 }, 3)]
        [TestCase(new[] { 1, 0, 2, 0, 3, 0, 4, 0, 5, 0, 6, 0, 7, 0 }, 3)]
        [TestCase(new[] { 2, 0, 3, AsoK.RF_SUSPENDED, 4, AsoK.RF_SUSPENDED | AsoK.RF_MASTER, 5, 0 }, 0)]
        [TestCase(new[] { 2, 0, 5, AsoK.RF_SUSPENDED }, -1)]
        [TestCase(new[] { 2, 0, 3, 0 }, -1)]
        [TestCase(new[] { 5, 0 }, 0)]
        [TestCase(new int[0], -1)]
        public void RankCountsOnlyPlayersThatCanAct(int[] roster, int rank)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Owner;
            rig.Step();
            rig.Roster(roster);
            Assert.AreEqual(rank, AsoLiveness.Rank(rig.bag));
        }

        [Test]
        public void NewlyJoinedPlayersAreNoCandidatesYet()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, Me);
            rig.Step(1.0);
            rig.Players(Owner, Me, 3, 4);
            Assert.AreEqual(0, AsoLiveness.Rank(rig.bag));
            rig.Step(rig.cd[AsoK.CD_ELIGIBLE_AGE] - 0.01);
            Assert.AreEqual(0, AsoLiveness.Rank(rig.bag));
            rig.Step(0.01);
            Assert.AreEqual(2, AsoLiveness.Rank(rig.bag));
        }

        [Test]
        public void TheLocalPlayerIsACandidateFromTheRosterThatFirstListsIt()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Owner;
            rig.Step();
            rig.Players(Owner, 3);
            Assert.AreEqual(-1, AsoLiveness.Rank(rig.bag), "not listed yet");
            rig.Step(1.0);
            rig.Players(Owner, 3, Me);
            Assert.AreEqual(1, AsoLiveness.Rank(rig.bag), "no ELIGIBLE_AGE for the local player or for those it found here");
            rig.Step(1.0);
            rig.Players(Owner, 3, 4, Me);
            Assert.AreEqual(1, AsoLiveness.Rank(rig.bag), "a player who joined afterwards waits");
        }

        [Test]
        public void Rank_TheOwnerIsNeverACandidate()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, 3, 3, 4, Me);
            Assert.AreEqual(1, AsoLiveness.Rank(rig.bag));
            rig.owner = 4;
            rig.Step();
            Assert.AreEqual(1, AsoLiveness.Rank(rig.bag));
            rig.owner = -1;
            rig.Step();
            Assert.AreEqual(2, AsoLiveness.Rank(rig.bag));
        }

        // ---- dead owner

        [Test]
        public void OwnerDead_AnOwnerThatWasHeardFromIsAlive()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, Me);
            Assert.IsFalse(AsoLiveness.OwnerDead(rig.bag));
            rig.Step(rig.cd[AsoK.CD_OWNER_SILENT]);
            Assert.IsFalse(AsoLiveness.OwnerDead(rig.bag));
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_OWNER_MISSING_SINCE]);
        }

        [Test]
        public void OwnerDead_NothingReceivedFromTheOwnerForOwnerSilent()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, Me);
            rig.Step(rig.cd[AsoK.CD_OWNER_SILENT] + 0.01);
            Assert.IsTrue(AsoLiveness.OwnerDead(rig.bag));
            AsoRole.OnBeat(rig.bag, Owner, AsoRoleRig.Stamp(Owner, 1), 0, 0, 0);
            Assert.IsFalse(AsoLiveness.OwnerDead(rig.bag), "any heartbeat from the owner is a sign of life");
        }

        [TestCase(Owner, new[] { 5, 0, 7, 0 })]
        [TestCase(-1, new[] { 2, 0, 5, 0 })]
        [TestCase(-1, new int[0])]
        [TestCase(0, new[] { 5, 0 })]
        public void OwnerDead_AnOwnerMissingFromTheRosterForTheHold(int ownerId, int[] roster)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = ownerId;
            rig.Step();
            rig.Roster(roster);
            Assert.IsFalse(AsoLiveness.OwnerDead(rig.bag));
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_OWNER_MISSING_SINCE], "the hold starts");
            rig.Step(rig.cd[AsoK.CD_OWNER_MISSING_HOLD] - 0.01);
            Assert.IsFalse(AsoLiveness.OwnerDead(rig.bag));
            rig.Step(0.01);
            Assert.IsTrue(AsoLiveness.OwnerDead(rig.bag));
        }

        [Test]
        public void OwnerDead_TheHoldEndsWhenTheOwnerIsListedAgain()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Me);
            Assert.IsFalse(AsoLiveness.OwnerDead(rig.bag));
            rig.Step(0.9);
            rig.Players(Me, Owner);
            Assert.IsFalse(AsoLiveness.OwnerDead(rig.bag));
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_OWNER_MISSING_SINCE]);
            rig.Step(0.9);
            rig.Players(Me);
            Assert.IsFalse(AsoLiveness.OwnerDead(rig.bag), "a new absence starts a new hold");
        }

        [Test]
        public void OwnerDead_ASuspendedOwnerAfterTheDebounce()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, Me);
            rig.Step(1.0);
            rig.Roster(Owner, AsoK.RF_SUSPENDED, Me, 0);
            Assert.IsFalse(AsoLiveness.OwnerDead(rig.bag));
            rig.Step(rig.cd[AsoK.CD_SUSPEND_DEBOUNCE]);
            Assert.IsFalse(AsoLiveness.OwnerDead(rig.bag));
            rig.Step(0.01);
            Assert.IsTrue(AsoLiveness.OwnerDead(rig.bag));
            rig.Roster(Owner, 0, Me, 0);
            Assert.IsFalse(AsoLiveness.OwnerDead(rig.bag), "it woke up");
        }

        [Test]
        public void OwnerDead_AnOwnerThatSaysItHoldsNoState()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, Me);
            rig.Step(1.0);
            AsoRole.OnBeat(rig.bag, Owner, 0, 0, 0, 0);
            Assert.IsTrue(AsoLiveness.OwnerDead(rig.bag));
            rig.Step(rig.cd[AsoK.CD_BEAT_INTERVAL] + 1.99);
            Assert.IsTrue(AsoLiveness.OwnerDead(rig.bag));
            rig.Step(0.01);
            Assert.IsFalse(AsoLiveness.OwnerDead(rig.bag), "one hollow beat does not speak for ever");
        }

        // ---- takeover

        [TestCase(new[] { 2, 0, 5, 0, 7, 0 }, 0.0)]
        [TestCase(new[] { 2, 0, 3, 0, 5, 0 }, 3.0)]
        [TestCase(new[] { 2, 0, 3, 0, 4, 0, 5, 0 }, 6.0)]
        [TestCase(new[] { 2, 0, 3, AsoK.RF_SUSPENDED, 4, AsoK.RF_SUSPENDED, 5, 0 }, 0.0)]
        public void ATakeoverIsStaggeredByRank(int[] roster, double delay)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Owner;
            rig.Step();
            rig.Roster(roster);
            rig.HoldAll();
            rig.Tick(0.0, 0.25);
            Assert.IsFalse(Took(rig));
            rig.Step(0.25);
            AsoRole.OnBeat(rig.bag, Owner, 0, 0, 0, 0);
            Assert.AreEqual(delay, TimeToTake(rig, 30.0, Owner) - 0.25, 1e-9);
            Assert.AreEqual(rig.now + 3 * rig.cd[AsoK.CD_RANK_STAGGER], rig.bd[AsoK.D_TAKEOVER_AT], "re-armed");
        }

        [Test]
        public void RanksThreeAndAboveAreSpreadAndDoNotActTogether()
        {
            double first = -1.0;
            bool differs = false;
            for (int local = 5; local <= 12; local++)
            {
                AsoRoleRig rig = new AsoRoleRig(local);
                rig.owner = 1;
                rig.Step();
                rig.Players(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12);
                rig.HoldAll();
                rig.bi[AsoK.I_RNG] = AsoNum.Seed(local, 3.0 * local);
                rig.Tick(0.0, 0.25);
                rig.Step(0.25);
                AsoRole.OnBeat(rig.bag, 1, 0, 0, 0, 0);
                rig.Tick(0.25, 0.25);
                double wait = rig.bd[AsoK.D_TAKEOVER_AT] - rig.now;
                Assert.GreaterOrEqual(wait, 3 * rig.cd[AsoK.CD_RANK_STAGGER]);
                Assert.Less(wait, 3 * rig.cd[AsoK.CD_RANK_STAGGER] + rig.cd[AsoK.CD_RANK_SPREAD]);
                Assert.IsFalse(Took(rig));
                if (first < 0.0) first = wait;
                else if (wait != first) differs = true;
            }
            Assert.IsTrue(differs);
        }

        [Test]
        public void Liveness_ALivingOwnerClearsAnArmedTakeover()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, 3, Me);
            rig.Tick(0.0, 0.5);
            rig.Step(0.5);
            AsoRole.OnBeat(rig.bag, Owner, 0, 0, 0, 0);
            rig.Tick();
            Assert.AreEqual(rig.now + rig.cd[AsoK.CD_RANK_STAGGER], rig.bd[AsoK.D_TAKEOVER_AT]);
            rig.bd[AsoK.D_HOLLOW_AT] = AsoK.NO_TIME;
            rig.Tick();
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TAKEOVER_AT]);
            rig.Run(10.0);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TOOK_AT]);
        }

        [Test]
        public void Liveness_TheConditionIsTestedAgainWhenTheTimeComes()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, 3, 4, Me);
            rig.Tick(0.0, 0.5);
            rig.Step(0.5);
            AsoRole.OnBeat(rig.bag, Owner, 0, 0, 0, 0);
            rig.Run(2.0);
            Assert.AreNotEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TAKEOVER_AT]);
            rig.owner = 3;
            rig.Run(14.0);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TOOK_AT], "a lower rank took over first: this client stands down");
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TAKEOVER_AT]);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_HOLLOW_AT]);
        }

        [Test]
        public void ATakeoverThatDoesNotCompleteIsRepeatedWithARestAndNeverMakesAnAuthority()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, Me, 7);
            rig.Tick(0.0, 0.25);
            rig.Roster(Owner, AsoK.RF_SUSPENDED, Me, 0, 7, 0);
            double first = TimeToTake(rig, 10.0);
            Assert.AreEqual(rig.cd[AsoK.CD_SUSPEND_DEBOUNCE] + 0.25, first, 1e-9);
            for (int round = 0; round < 3; round++)
            {
                Assert.AreEqual(3 * rig.cd[AsoK.CD_RANK_STAGGER], TimeToTake(rig, 30.0), 1e-9, "round " + round);
                Assert.AreEqual(AsoK.R_VIEWER, rig.Role, "SetOwner never resolved: nothing changed");
            }
            Assert.AreEqual(0, rig.bi[AsoK.I_AUTH_SEQ]);
        }

        [Test]
        public void AClientWithoutStateTakesNothing()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Owner;
            rig.Step();
            rig.Players(Owner, Me, 7);
            rig.bi[AsoK.I_CORE_EVER_RECEIVED] = 1;
            rig.Tick(0.0, 0.5);
            rig.Step(0.5);
            AsoRole.OnBeat(rig.bag, Owner, 0, 0, 0, 0);
            rig.Run(4.0);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TOOK_AT]);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TAKEOVER_AT]);
        }

        [Test]
        public void ACandidateInDoubtGoesAfterTheOnesWithAFullCopy()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Owner;
            rig.Step();
            rig.Players(Owner, Me, 7);
            rig.bi[AsoK.I_CORE_EVER_RECEIVED] = 1;
            rig.Tick(0.0, 0.5);
            double doubtAt = rig.now;
            while (rig.bd[AsoK.D_TOOK_AT] == AsoK.NO_TIME && rig.now < doubtAt + 60.0)
            {
                rig.Step(0.25);
                AsoRole.OnBeat(rig.bag, Owner, 0, 0, 0, 0);
                rig.Tick(0.25);
            }
            Assert.AreEqual(doubtAt + rig.cd[AsoK.CD_PARTIAL_FALLBACK], rig.bd[AsoK.D_TOOK_AT], 0.5);
        }

        [TestCase(AsoK.R_CLAIM)]
        [TestCase(AsoK.R_PASSIVE)]
        [TestCase(AsoK.R_AUTHORITY)]
        public void Liveness_RunsOnAViewerOnly(int role)
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Me);
            rig.Step(5.0);
            rig.bi[AsoK.I_ROLE] = role;
            AsoLiveness.Tick(rig.bag);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TOOK_AT]);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_OWNER_MISSING_SINCE]);
        }

        [TestCase(AsoK.R_VIEWER, false)]
        [TestCase(AsoK.R_CLAIM, true)]
        [TestCase(AsoK.R_PASSIVE, true)]
        [TestCase(AsoK.R_AUTHORITY, true)]
        public void Liveness_ATickThatDoesNotRunLeavesNoTimerArmed(int role, bool holdsState)
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, Me);
            if (!holdsState) rig.bi[AsoK.I_QUEUE_EVER_RECEIVED] = 0;
            rig.Players(Owner, Me, 7);
            rig.Step(5.0);
            rig.bi[AsoK.I_ROLE] = role;
            rig.bd[AsoK.D_TAKEOVER_AT] = rig.now - 1.0;
            rig.bd[AsoK.D_OWNER_MISSING_SINCE] = rig.now - 3.0;
            AsoLiveness.Tick(rig.bag);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TAKEOVER_AT]);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_OWNER_MISSING_SINCE]);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TOOK_AT]);
        }

        [Test]
        public void ATakeoverTimerArmedBeforeADoubtDoesNotSkipTheStagger()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, 3, Me);
            rig.ReceiveAll(Owner, AsoRoleRig.Stamp(Owner, 1), AsoRoleRig.Stamp(Owner, 2), AsoRoleRig.Stamp(Owner, 3), AsoRoleRig.Stamp(Owner, 4));
            rig.Tick(0.0, 0.25);
            rig.Roster(Owner, AsoK.RF_SUSPENDED, 3, 0, Me, 0);
            rig.Run(rig.cd[AsoK.CD_SUSPEND_DEBOUNCE] + 0.5, 0.25);
            Assert.AreNotEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TAKEOVER_AT], "rank 1 is waiting its turn");
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TOOK_AT]);

            rig.Roster(Owner, 0, 3, 0, Me, 0);
            AsoRole.OnBeat(rig.bag, Owner, AsoRoleRig.Stamp(Owner, 1), AsoRoleRig.Stamp(Owner, 9), AsoRoleRig.Stamp(Owner, 3), AsoRoleRig.Stamp(Owner, 4));
            rig.Tick(0.25, 0.25);
            double doubtAt = rig.now;
            Assert.AreEqual(doubtAt, rig.bd[AsoK.D_DOUBT_SINCE], "the owner woke and named a core this client lacks");
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TAKEOVER_AT]);

            while (rig.bd[AsoK.D_TOOK_AT] == AsoK.NO_TIME && rig.now < doubtAt + 60.0) rig.Tick(0.25, 0.25);
            Assert.AreEqual(doubtAt + rig.cd[AsoK.CD_PARTIAL_FALLBACK] + rig.cd[AsoK.CD_RANK_STAGGER], rig.bd[AsoK.D_TOOK_AT], 1e-9,
                "the owner went silent: rank 1 still gives rank 0 its turn once it counts as holding state");
        }

        [Test]
        public void TheHoldStartsAnewAfterThisClientWasTheOwner()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(1, Owner, 1, Owner, 3);
            rig.Tick(0.0, 0.5);
            rig.Players(1, 3);
            rig.Tick();
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_OWNER_MISSING_SINCE]);
            rig.owner = 1;
            rig.Run(300.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_OWNER_MISSING_SINCE]);

            rig.owner = -1;
            Assert.AreEqual(rig.cd[AsoK.CD_OWNER_MISSING_HOLD] + 0.25, TimeToTake(rig, 10.0), 1e-9,
                "an absence measured against the previous owner says nothing about this one");
        }

        [Test]
        public void AfterBeingTheOwnerTheHoldStillLetsVRChatNameTheNextOne()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(1, Owner, 1, Owner, 3);
            rig.Tick(0.0, 0.5);
            rig.Players(1, 3);
            rig.Tick();
            rig.owner = 1;
            rig.Run(300.0);
            rig.owner = -1;
            rig.Tick(0.25, 0.25);
            Assert.AreEqual(AsoK.R_VIEWER, rig.Role);
            Assert.IsFalse(Took(rig));
            rig.owner = 3;
            rig.Run(14.0, 0.25);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TOOK_AT]);
        }

        [Test]
        public void Liveness_AClientThatIsNoCandidateWaits()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, Me);
            rig.Roster(Owner, 0, Me, AsoK.RF_SUSPENDED);
            rig.Tick(0.0, 0.5);
            rig.Step(0.5);
            AsoRole.OnBeat(rig.bag, Owner, 0, 0, 0, 0);
            rig.Run(5.0);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TOOK_AT]);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TAKEOVER_AT]);
        }

        // ---- scenarios

        [Test]
        public void OwnerLeft_TheHoldLetsVRChatNameTheNextOwner()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, Me, 7);
            rig.Tick(0.0, 0.5);
            rig.owner = -1;
            rig.Players(Me, 7);
            rig.Tick();
            Assert.AreEqual(AsoK.R_VIEWER, rig.Role);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_OWNER_MISSING_SINCE]);
            Assert.IsFalse(Took(rig));
            rig.owner = 7;
            rig.Run(14.0);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TOOK_AT], "the lowest id does not take the ownership away from the player VRChat chose");
        }

        [Test]
        public void OwnerLeft_WithNoNewOwnerTheLowestCandidateTakesOverAfterTheHold()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, Me, 7);
            rig.Tick(0.0, 0.25);
            rig.owner = -1;
            rig.Players(Me, 7);
            Assert.AreEqual(rig.cd[AsoK.CD_OWNER_MISSING_HOLD] + 0.25, TimeToTake(rig, 10.0), 1e-9);

            rig.owner = Me;
            rig.Tick(0.25, 0.25);
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
            Assert.AreEqual(1, rig.bi[AsoK.I_NEED_CONFIRM], "this client asked for the ownership itself");
            rig.Run(1.0, 0.25);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.IsFalse(rig.Confirmed);
            AsoRole.OnSyncPlease(rig.bag, 7, AsoK.SYNC_ALL);
            Assert.IsTrue(rig.Confirmed);
        }

        [Test]
        public void SuspendedOwner_IsReplacedByTheLowestAwakeCandidate()
        {
            AsoRoleRig low = AsoRoleRig.Viewer(3, Owner, Owner, 3, Me);
            AsoRoleRig high = AsoRoleRig.Viewer(Me, Owner, Owner, 3, Me);
            foreach (AsoRoleRig rig in new[] { low, high })
            {
                rig.Tick(0.0, 0.25);
                rig.Roster(Owner, AsoK.RF_SUSPENDED, 3, 0, Me, 0);
            }
            double lowTook = TimeToTake(low, 30.0);
            Assert.AreEqual(SuspendedTakeover(low), lowTook, 1e-9);
            high.Run(lowTook, 0.25);
            Assert.AreEqual(AsoK.NO_TIME, high.bd[AsoK.D_TOOK_AT]);
            high.owner = 3;
            high.Run(14.0, 0.25);
            Assert.AreEqual(AsoK.NO_TIME, high.bd[AsoK.D_TOOK_AT], "one authority at most");
        }

        private static double SuspendedTakeover(AsoRoleRig rig)
        {
            return rig.cd[AsoK.CD_SUSPEND_DEBOUNCE] + 0.25;
        }

        [Test]
        public void HollowOwner_IsReplacedByAClientThatHoldsState()
        {
            const int Joiner = 9;
            AsoRoleRig hollow = new AsoRoleRig(Joiner);
            hollow.Players(Me, Joiner);
            hollow.Tick(0.0, 0.5);
            hollow.Run(5.0);
            Assert.AreEqual(AsoK.R_PASSIVE, hollow.Role);
            Assert.AreEqual(0, hollow.bi[AsoK.I_SELF_BOOT], "an older player is present: no fresh-instance boot");

            AsoRoleRig holder = AsoRoleRig.Viewer(Me, 1, 1, Me);
            holder.Tick(0.0, 0.25);
            holder.owner = Joiner;
            holder.Players(Me, Joiner);
            holder.Step();
            AsoRole.OnBeat(holder.bag, Joiner, 0, 0, 0, 0);
            Assert.AreEqual(0.25, TimeToTake(holder, 5.0), 1e-9);
            holder.owner = Me;
            holder.Run(1.25, 0.25);
            Assert.AreEqual(AsoK.R_AUTHORITY, holder.Role);

            hollow.owner = Me;
            hollow.Tick();
            Assert.AreEqual(AsoK.R_VIEWER, hollow.Role);
            Assert.AreEqual(0, hollow.bi[AsoK.I_AUTH_SEQ], "it serialised nothing");
        }

        [Test]
        public void SilentOwner_IsReplacedAfterOwnerSilentAndABeatPreventsIt()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Owner, Owner, Me);
            rig.Tick(0.0, 0.5);
            for (int i = 0; i < 10; i++)
            {
                rig.Run(4.0);
                AsoRole.OnBeat(rig.bag, Owner, AsoRoleRig.Stamp(Owner, 1), 0, 0, 0);
            }
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TOOK_AT]);
            double silentFrom = rig.now;
            while (rig.bd[AsoK.D_TOOK_AT] == AsoK.NO_TIME && rig.now < silentFrom + 60.0) rig.Tick();
            Assert.AreEqual(silentFrom + rig.cd[AsoK.CD_OWNER_SILENT] + 0.5, rig.bd[AsoK.D_TOOK_AT], 1e-9);
        }
    }
}
