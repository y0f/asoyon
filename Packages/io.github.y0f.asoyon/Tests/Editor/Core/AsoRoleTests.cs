using Asoyon.Core;
using NUnit.Framework;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    public class AsoRoleTests
    {
        private const int Me = 5;
        private const int Other = 7;
        private const int Third = 9;

        private static int S(int playerId, int counter)
        {
            return AsoRoleRig.Stamp(playerId, counter);
        }

        // ---- stamps

        [TestCase(5, 0, (5 << 20) | 1)]
        [TestCase(5, 41, (5 << 20) | 42)]
        [TestCase(1, 0xFFFFE, (1 << 20) | 0xFFFFF)]
        [TestCase(1, 0xFFFFF, (1 << 20) | 1)]
        [TestCase(2047, 0, (2047 << 20) | 1)]
        [TestCase(2048, 0, 1)]
        [TestCase(2049, 7, (1 << 20) | 8)]
        [TestCase(2048, 0xFFFFF, 1)]
        public void NewStamp_NamesTheClientAndIsNeverZero(int localId, int counter, int expected)
        {
            AsoRoleRig rig = new AsoRoleRig(localId);
            rig.bi[AsoK.I_STAMP_COUNTER + AsoK.STAMP_REV] = counter;
            int stamp = AsoRole.NewStamp(rig.bag, AsoK.STAMP_REV);
            Assert.AreEqual(expected, stamp);
            Assert.AreNotEqual(0, stamp);
            Assert.Greater(stamp, 0);
        }

        [Test]
        public void NewStamp_CountsEachKindOnItsOwn()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            for (int kind = 0; kind < AsoK.STAMP_KINDS; kind++)
            {
                for (int n = 1; n <= kind + 1; n++) Assert.AreEqual(S(Me, n), AsoRole.NewStamp(rig.bag, kind));
            }
            for (int kind = 0; kind < AsoK.STAMP_KINDS; kind++) Assert.AreEqual(kind + 1, rig.bi[AsoK.I_STAMP_COUNTER + kind]);
            Assert.AreEqual(0, rig.bi[AsoK.I_REQ_COUNTER]);
        }

        [TestCase(0, 500, 501)]
        [TestCase(600, 500, 601)]
        [TestCase(500, 500, 501)]
        [TestCase(0, 0, 1)]
        public void SeeStamp_RaisesTheCounterAboveEverySeenStamp(int counter, int seenLow, int nextLow)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.bi[AsoK.I_STAMP_COUNTER + AsoK.STAMP_DISC] = counter;
            AsoRole.SeeStamp(rig.bag, AsoK.STAMP_DISC, S(Other, seenLow));
            Assert.AreEqual(S(Me, nextLow), AsoRole.NewStamp(rig.bag, AsoK.STAMP_DISC));
            Assert.AreEqual(S(Me, 1), AsoRole.NewStamp(rig.bag, AsoK.STAMP_MEDIA));
        }

        [Test]
        public void ANewAuthorityNeverReissuesAStampItHasSeen()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other);
            rig.rx[AsoK.I_MEDIA_ID] = S(Other, 40);
            rig.rx[AsoK.I_DISC_SEQ] = S(Other, 41);
            rig.rx[AsoK.I_RELOAD_SEQ] = S(Other, 42);
            rig.rx[AsoK.I_AUTH_ID] = Other;
            rig.rx[AsoK.I_AUTH_SEQ] = S(Other, 43);
            rig.rx[AsoK.I_REV] = S(Other, 44);
            rig.rx[AsoK.I_QREV_SEEN] = S(Other, 45);
            AsoRole.OnCoreReceived(rig.bag);
            rig.rx[AsoK.I_QAUTH_ID] = Other;
            rig.rx[AsoK.I_QREV] = S(Other, 50);
            rig.rx[AsoK.I_REV_SEEN] = S(Other, 51);
            AsoRole.OnQueueReceived(rig.bag);
            rig.rx[AsoK.I_HAUTH_ID] = Other;
            rig.rx[AsoK.I_HREV] = S(Other, 60);
            rig.rx[AsoK.I_HLAST_MEDIA_ID] = S(Other, 61);
            AsoRole.OnHistoryReceived(rig.bag);
            AsoRole.OnBeat(rig.bag, Other, S(Other, 70), S(Other, 71), S(Other, 72), S(Other, 73));

            Assert.AreEqual(S(Me, 62), AsoRole.NewStamp(rig.bag, AsoK.STAMP_MEDIA));
            Assert.AreEqual(S(Me, 42), AsoRole.NewStamp(rig.bag, AsoK.STAMP_DISC));
            Assert.AreEqual(S(Me, 43), AsoRole.NewStamp(rig.bag, AsoK.STAMP_RELOAD));
            Assert.AreEqual(S(Me, 71), AsoRole.NewStamp(rig.bag, AsoK.STAMP_AUTH));
            Assert.AreEqual(S(Me, 72), AsoRole.NewStamp(rig.bag, AsoK.STAMP_REV));
            Assert.AreEqual(S(Me, 73), AsoRole.NewStamp(rig.bag, AsoK.STAMP_QREV));
            Assert.AreEqual(S(Me, 74), AsoRole.NewStamp(rig.bag, AsoK.STAMP_HREV));
        }

        // ---- roster

        [Test]
        public void Roster_AddsARecordPerPlayer()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Roster(Me, AsoK.RF_MASTER, Other, AsoK.RF_SUSPENDED | AsoK.RF_ALLOWLISTED, Third, 0);
            Assert.AreEqual(3, rig.bi[AsoK.I_ROSTER_COUNT]);
            Assert.AreEqual(0, AsoRole.RosterIndex(rig.bag, Me));
            Assert.AreEqual(1, AsoRole.RosterIndex(rig.bag, Other));
            Assert.AreEqual(2, AsoRole.RosterIndex(rig.bag, Third));
            Assert.AreEqual(-1, AsoRole.RosterIndex(rig.bag, 4));
            Assert.AreEqual(-1, AsoRole.RosterIndex(rig.bag, 0));
            Assert.AreEqual(-1, AsoRole.RosterIndex(rig.bag, -1));
            Assert.AreEqual(AsoK.RF_MASTER, rig.ri[AsoK.RS_FLAGS]);
            Assert.AreEqual(AsoK.RF_SUSPENDED | AsoK.RF_ALLOWLISTED, rig.ri[AsoK.RS_STRIDE + AsoK.RS_FLAGS]);
            Assert.AreEqual(2, AsoRole.ActiveCount(rig.bag));
        }

        [Test]
        public void Roster_KeepsTheRecordsOfPlayersThatStay()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(1, 2, 3, 4, Me);
            for (int i = 0; i < 5; i++)
            {
                rig.ri[i * AsoK.RS_STRIDE + AsoK.RS_TALLY_STATE] = 10 + i;
                rig.ri[i * AsoK.RS_STRIDE + AsoK.RS_REQ_ID + 7] = 20 + i;
                rig.ri[i * AsoK.RS_STRIDE + AsoK.RS_THROTTLE_ACKED] = 30 + i;
                rig.rd[i * AsoK.RD_STRIDE + AsoK.RD_THROTTLE_START] = 40 + i;
                rig.rd[i * AsoK.RD_STRIDE + AsoK.RD_ENDED_AT] = 50 + i;
            }
            rig.Players(1, 3, Me);

            Assert.AreEqual(3, rig.bi[AsoK.I_ROSTER_COUNT]);
            int[] ids = { 1, 3, Me };
            int[] was = { 0, 2, 4 };
            for (int i = 0; i < 3; i++)
            {
                Assert.AreEqual(i, AsoRole.RosterIndex(rig.bag, ids[i]));
                Assert.AreEqual(10 + was[i], rig.ri[i * AsoK.RS_STRIDE + AsoK.RS_TALLY_STATE]);
                Assert.AreEqual(20 + was[i], rig.ri[i * AsoK.RS_STRIDE + AsoK.RS_REQ_ID + 7]);
                Assert.AreEqual(30 + was[i], rig.ri[i * AsoK.RS_STRIDE + AsoK.RS_THROTTLE_ACKED]);
                Assert.AreEqual(40 + was[i], rig.rd[i * AsoK.RD_STRIDE + AsoK.RD_THROTTLE_START]);
                Assert.AreEqual(50 + was[i], rig.rd[i * AsoK.RD_STRIDE + AsoK.RD_ENDED_AT]);
            }
            Assert.AreEqual(-1, AsoRole.RosterIndex(rig.bag, 2));
            Assert.AreEqual(-1, AsoRole.RosterIndex(rig.bag, 4));
            for (int k = 3 * AsoK.RS_STRIDE; k < 5 * AsoK.RS_STRIDE; k++) Assert.AreEqual(0, rig.ri[k], "slot " + k);
        }

        [Test]
        public void Roster_APlayerWhoComesBackStartsEmpty()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other);
            rig.ri[AsoK.RS_STRIDE + AsoK.RS_TALLY_STATE] = AsoK.REP_READY;
            rig.ri[AsoK.RS_STRIDE + AsoK.RS_REQ_HIGH] = 9;
            rig.Players(Me);
            rig.Players(Me, Other);
            Assert.AreEqual(1, AsoRole.RosterIndex(rig.bag, Other));
            Assert.AreEqual(0, rig.ri[AsoK.RS_STRIDE + AsoK.RS_TALLY_STATE]);
            Assert.AreEqual(0, rig.ri[AsoK.RS_STRIDE + AsoK.RS_REQ_HIGH]);
            Assert.AreEqual(AsoK.NO_TIME, rig.rd[AsoK.RD_STRIDE + AsoK.RD_THROTTLE_START]);
            Assert.AreEqual(AsoK.NO_TIME, rig.rd[AsoK.RD_STRIDE + AsoK.RD_ENDED_AT]);
        }

        [Test]
        public void Roster_AReorderedListMovesNoData()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(1, 2, 3);
            rig.ri[AsoK.RS_STRIDE + AsoK.RS_TALLY_VALUE] = 77;
            rig.Roster(3, AsoK.RF_MASTER, 2, 0, 1, 0);
            Assert.AreEqual(3, rig.bi[AsoK.I_ROSTER_COUNT]);
            Assert.AreEqual(77, rig.ri[AsoRole.RosterIndex(rig.bag, 2) * AsoK.RS_STRIDE + AsoK.RS_TALLY_VALUE]);
            Assert.AreEqual(AsoK.RF_MASTER, rig.ri[AsoRole.RosterIndex(rig.bag, 3) * AsoK.RS_STRIDE + AsoK.RS_FLAGS]);
        }

        [Test]
        public void Roster_RemembersWhenAPlayerBecameSuspended()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Step();
            rig.Roster(Me, 0, Other, 0, Third, AsoK.RF_SUSPENDED);
            Assert.AreEqual(AsoK.NO_TIME, rig.rd[AsoK.RD_STRIDE + AsoK.RD_SUSPENDED_SINCE]);
            Assert.AreEqual(100.0, rig.rd[2 * AsoK.RD_STRIDE + AsoK.RD_SUSPENDED_SINCE]);

            rig.Step(3.0);
            rig.Roster(Me, 0, Other, AsoK.RF_SUSPENDED, Third, AsoK.RF_SUSPENDED);
            Assert.AreEqual(103.0, rig.rd[AsoK.RD_STRIDE + AsoK.RD_SUSPENDED_SINCE]);
            Assert.AreEqual(100.0, rig.rd[2 * AsoK.RD_STRIDE + AsoK.RD_SUSPENDED_SINCE], "still suspended: the time stands");

            rig.Step(2.0);
            rig.Roster(Me, 0, Other, AsoK.RF_SUSPENDED | AsoK.RF_MASTER, Third, 0);
            Assert.AreEqual(103.0, rig.rd[AsoK.RD_STRIDE + AsoK.RD_SUSPENDED_SINCE]);
            Assert.AreEqual(AsoK.NO_TIME, rig.rd[2 * AsoK.RD_STRIDE + AsoK.RD_SUSPENDED_SINCE]);
            Assert.AreEqual(2, AsoRole.ActiveCount(rig.bag));
        }

        [Test]
        public void Roster_PlayersPresentAtJoinAreOldAndLaterJoinersAreNew()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.settled = false;
            rig.Step();
            rig.Players(1);
            rig.Step(1.0);
            rig.Players(1, 2, Me);
            rig.settled = true;
            rig.Step(1.0);
            rig.Players(1, 2, Me, 11);
            double age = rig.cd[AsoK.CD_ELIGIBLE_AGE];
            Assert.AreEqual(100.0 - age, rig.rd[AsoK.RD_FIRST_SEEN]);
            Assert.AreEqual(101.0 - age, rig.rd[AsoK.RD_STRIDE + AsoK.RD_FIRST_SEEN]);
            Assert.AreEqual(101.0 - age, rig.rd[2 * AsoK.RD_STRIDE + AsoK.RD_FIRST_SEEN]);
            Assert.AreEqual(102.0, rig.rd[3 * AsoK.RD_STRIDE + AsoK.RD_FIRST_SEEN]);
        }

        [Test]
        public void Roster_ASettledClientThatIsNotListedYetStillCountsAsJoining()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Step();
            rig.Players(1, 2);
            rig.Step(1.0);
            rig.Players(1, 2, Me);
            rig.Step(1.0);
            rig.Players(1, 2, Me, 11);
            double age = rig.cd[AsoK.CD_ELIGIBLE_AGE];
            Assert.AreEqual(100.0 - age, rig.rd[AsoK.RD_FIRST_SEEN]);
            Assert.AreEqual(101.0 - age, rig.rd[2 * AsoK.RD_STRIDE + AsoK.RD_FIRST_SEEN]);
            Assert.AreEqual(102.0, rig.rd[3 * AsoK.RD_STRIDE + AsoK.RD_FIRST_SEEN]);
        }

        [Test]
        public void Roster_HoldsAtMostRosterCapPlayers()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            int[] ids = new int[AsoK.ROSTER_CAP + 10];
            for (int i = 0; i < ids.Length; i++) ids[i] = i + 1;
            rig.Players(ids);
            Assert.AreEqual(AsoK.ROSTER_CAP, rig.bi[AsoK.I_ROSTER_COUNT]);
            Assert.AreEqual(AsoK.ROSTER_CAP - 1, AsoRole.RosterIndex(rig.bag, AsoK.ROSTER_CAP));
            Assert.AreEqual(-1, AsoRole.RosterIndex(rig.bag, AsoK.ROSTER_CAP + 1));

            int[] rest = new int[ids.Length - 1];
            System.Array.Copy(ids, 1, rest, 0, rest.Length);
            rig.Players(rest);
            Assert.AreEqual(AsoK.ROSTER_CAP, rig.bi[AsoK.I_ROSTER_COUNT]);
            Assert.AreEqual(-1, AsoRole.RosterIndex(rig.bag, 1));
            Assert.AreEqual(AsoK.ROSTER_CAP - 1, AsoRole.RosterIndex(rig.bag, AsoK.ROSTER_CAP + 1));
        }

        [Test]
        public void Roster_AcceptsBadInput()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other);
            AsoRole.OnRoster(rig.bag, 5, new[] { Me, Other, Other }, new[] { 0, 0 });
            Assert.AreEqual(2, rig.bi[AsoK.I_ROSTER_COUNT]);
            AsoRole.OnRoster(rig.bag, 3, new[] { Me, Me, Me }, new[] { 0, 0, 0 });
            Assert.AreEqual(1, rig.bi[AsoK.I_ROSTER_COUNT]);
            AsoRole.OnRoster(rig.bag, -4, new[] { Me }, new[] { 0 });
            Assert.AreEqual(0, rig.bi[AsoK.I_ROSTER_COUNT]);
            rig.Players(Me, Other);
            AsoRole.OnRoster(rig.bag, 2, null, null);
            Assert.AreEqual(0, rig.bi[AsoK.I_ROSTER_COUNT]);
            Assert.AreEqual(0, AsoRole.ActiveCount(rig.bag));
            Assert.AreEqual(-1, AsoRole.RosterIndex(rig.bag, Me));
        }

        // ---- freeze detection

        [Test]
        public void ResumeAuthority_WritesTheOwnReportIntoTheOwnTallyEntry()
        {
            AsoRoleRig rig = AsoRoleRig.Authority(Me, Me, Other);
            int row = AsoRole.RosterIndex(rig.bag, Me) * AsoK.RS_STRIDE;
            rig.bi[AsoK.I_MEDIA_ID] = 77;
            rig.ri[row + AsoK.RS_TALLY_STATE] = AsoK.REP_READY;
            rig.ri[row + AsoK.RS_TALLY_VALUE] = -1;
            // It reloaded while it was passive: that report went to an owner that was not acting, itself.
            rig.bi[AsoK.I_REPORT_MEDIA_ID] = 77;
            rig.bi[AsoK.I_REPORT_STATE] = AsoK.REP_READY;
            rig.bi[AsoK.I_REPORT_VALUE] = 60000;
            rig.bi[AsoK.I_ROLE] = AsoK.R_PASSIVE;
            AsoRole.ResumeAuthority(rig.bag, true);
            Assert.AreEqual(AsoK.REP_READY, rig.ri[row + AsoK.RS_TALLY_STATE]);
            Assert.AreEqual(60000, rig.ri[row + AsoK.RS_TALLY_VALUE], "the tally holds what this client reports now");
        }

        [Test]
        public void DetectFreeze_TheFirstStepIsNeverAFreeze()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.bd[AsoK.D_TIMER_DUE + AsoK.T_TICK] = 10.0;
            Assert.AreEqual(0.0, AsoRole.DetectFreeze(rig.bag));
            Assert.AreEqual(100.0, rig.bd[AsoK.D_LAST_STEP_LOCAL]);
            Assert.AreEqual(100.0 + AsoRoleRig.ServerAhead, rig.bd[AsoK.D_LAST_STEP_SERVER]);
            Assert.AreEqual(10.0, rig.bd[AsoK.D_TIMER_DUE + AsoK.T_TICK]);
        }

        [TestCase(0.0, 0.0)]
        [TestCase(1.0, 0.0)]
        [TestCase(3.0, 0.0)]
        [TestCase(3.5, 3.5)]
        [TestCase(60.0, 60.0)]
        public void DetectFreeze_MeasuresHowLateTheTickIs(double late, double expected)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Tick(0.0, 0.5);
            rig.Step(0.5 + late);
            rig.bd[AsoK.D_TIMER_DUE + AsoK.T_TICK] = rig.now - late;
            rig.bd[AsoK.D_LAST_STEP_LOCAL] = rig.now - 0.5 - late;
            rig.bd[AsoK.D_LAST_STEP_SERVER] = rig.server - 0.5 - late;
            Assert.AreEqual(expected, AsoRole.DetectFreeze(rig.bag), 1e-9);
        }

        [Test]
        public void DetectFreeze_ReportsOneFreezeOnce()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Other;
            rig.Tick(0.0, 0.5);
            rig.now += 8.0;
            rig.server += 8.0;
            rig.bd[AsoK.D_NOW_LOCAL] = rig.now;
            rig.bd[AsoK.D_NOW_SERVER] = rig.server;
            Assert.AreEqual(7.5, AsoRole.DetectFreeze(rig.bag), 1e-9);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_TIMER_DUE + AsoK.T_TICK]);
            Assert.AreEqual(0.0, AsoRole.DetectFreeze(rig.bag));
            rig.bd[AsoK.D_NOW_LOCAL] = rig.now + 1.0;
            rig.bd[AsoK.D_NOW_SERVER] = rig.server + 1.0;
            Assert.AreEqual(0.0, AsoRole.DetectFreeze(rig.bag));
        }

        [Test]
        public void DetectFreeze_ATickThatWasNeverArmedIsNotLate()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other);
            rig.HoldAll();
            rig.Step();
            rig.Step(500.0);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TIMER_DUE + AsoK.T_TICK]);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            rig.bd[AsoK.D_TIMER_DUE + AsoK.T_TICK] = 0.0;
            rig.Step(500.0);
            Assert.AreEqual(0.0, rig.bd[AsoK.D_TIMER_DUE + AsoK.T_TICK]);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
        }

        [Test]
        public void AOneSecondHitchInAnIdlePhaseIsNoFreeze()
        {
            AsoRoleRig rig = AsoRoleRig.Authority(Me, Me, Other);
            int epoch = rig.bi[AsoK.I_AUTH_SEQ];
            rig.Tick(0.0, 2.0);
            rig.Tick(3.0, 2.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(epoch, rig.bi[AsoK.I_AUTH_SEQ]);
            Assert.IsTrue(rig.Confirmed);
            rig.Tick(4.9, 2.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role, "2.9 s late is inside LOCAL_GAP");
            rig.Tick(5.1, 2.0);
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role, "3.1 s late is a freeze");
            Assert.AreEqual(rig.cd[AsoK.CD_CLAIM_CONFIRM], rig.bd[AsoK.D_PASSIVE_HOLD], "and a short one");
        }

        [Test]
        public void DetectFreeze_TheLocalClockStoodStillWhileTheServerClockMoved()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Tick(0.0, 0.5);
            rig.now += 0.5;
            rig.server += 30.5;
            rig.bd[AsoK.D_NOW_LOCAL] = rig.now;
            rig.bd[AsoK.D_NOW_SERVER] = rig.server;
            Assert.AreEqual(30.0, AsoRole.DetectFreeze(rig.bag), 1e-6);
        }

        [Test]
        public void DetectFreeze_TheServerClockMayWrap()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.server = 2147483.5;
            rig.Tick(0.0, 0.5);
            rig.now += 0.5;
            rig.server = -2147483.648 + 0.352;
            rig.bd[AsoK.D_NOW_LOCAL] = rig.now;
            rig.bd[AsoK.D_NOW_SERVER] = rig.server;
            Assert.AreEqual(0.0, AsoRole.DetectFreeze(rig.bag));
        }

        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        [TestCase(double.NegativeInfinity)]
        public void DetectFreeze_SurvivesABrokenServerClock(double value)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Tick(0.0, 0.5);
            rig.server = value;
            Assert.DoesNotThrow(() => rig.Step(0.5));
            Assert.DoesNotThrow(() => rig.Step(0.1));
            Assert.AreNotEqual(AsoK.R_AUTHORITY, rig.Role);
        }

        // ---- role machine

        [Test]
        public void UpdateRole_TheFirstStepPreparesTheTimeSlots()
        {
            object[] bag = AsoRoleRig.NewBag(Me);
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            for (int i = AsoK.D_LAST_STEP_LOCAL; i <= AsoK.D_TOOK_AT; i++) bd[i] = 0.0;
            bi[AsoK.I_FIRST_STEP_DONE] = 0;
            bi[AsoK.I_OWNER_ID] = Other;
            bd[AsoK.D_NOW_LOCAL] = 50.0;
            AsoRole.UpdateRole(bag, false);
            Assert.AreEqual(1, bi[AsoK.I_FIRST_STEP_DONE]);
            Assert.AreEqual(50.0, bd[AsoK.D_LAST_STEP_LOCAL]);
            Assert.AreEqual(50.0, bd[AsoK.D_LAST_OWNER_SIGNAL]);
            foreach (int slot in new[]
            {
                AsoK.D_CLAIM_AT, AsoK.D_PASSIVE_SINCE, AsoK.D_BECAME_AT, AsoK.D_HOLLOW_AT, AsoK.D_TAKEOVER_AT, AsoK.D_SETTLED_AT,
                AsoK.D_SYNC_CHECK_AT, AsoK.D_LAST_SYNC_PLEASE, AsoK.D_LAST_BEAT_SENT, AsoK.D_OWNER_MISSING_SINCE, AsoK.D_DOUBT_SINCE,
                AsoK.D_UNCONFIRMED_SINCE, AsoK.D_TOOK_AT,
            })
            {
                Assert.AreEqual(AsoK.NO_TIME, bd[slot], "slot " + slot);
            }
            bd[AsoK.D_TOOK_AT] = 49.0;
            AsoRole.UpdateRole(bag, false);
            Assert.AreEqual(49.0, bd[AsoK.D_TOOK_AT], "prepared once");
        }

        [Test]
        public void UpdateRole_LatchesTheMomentTheNetworkSettled()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Other;
            rig.settled = false;
            rig.Step();
            Assert.AreEqual(0, rig.bi[AsoK.I_SETTLED]);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_SETTLED_AT]);
            rig.settled = true;
            rig.Step(2.0);
            Assert.AreEqual(1, rig.bi[AsoK.I_SETTLED]);
            Assert.AreEqual(102.0, rig.bd[AsoK.D_SETTLED_AT]);
            Assert.AreEqual(102.0, rig.bd[AsoK.D_LAST_OWNER_SIGNAL], "lastOwnerSignal starts at settledAt");
            rig.settled = false;
            rig.Step(1.0);
            Assert.AreEqual(0, rig.bi[AsoK.I_SETTLED]);
            rig.settled = true;
            rig.Step(1.0);
            Assert.AreEqual(102.0, rig.bd[AsoK.D_SETTLED_AT]);
            Assert.AreEqual(102.0, rig.bd[AsoK.D_LAST_OWNER_SIGNAL]);
        }

        [Test]
        public void UpdateRole_AChangeOfOwnerIsASignalAndDropsWhatWasHeldAgainstTheOldOne()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            rig.Step(5.0);
            rig.bd[AsoK.D_HOLLOW_AT] = rig.now;
            rig.bd[AsoK.D_TAKEOVER_AT] = rig.now + 3.0;
            rig.Step(1.0);
            Assert.AreEqual(100.0, rig.bd[AsoK.D_LAST_OWNER_SIGNAL]);
            Assert.AreEqual(105.0, rig.bd[AsoK.D_HOLLOW_AT]);
            rig.owner = Third;
            rig.Step(1.0);
            Assert.AreEqual(107.0, rig.bd[AsoK.D_LAST_OWNER_SIGNAL]);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_HOLLOW_AT]);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TAKEOVER_AT]);
            Assert.AreEqual(AsoK.R_VIEWER, rig.Role);
        }

        [TestCase(-1)]
        [TestCase(0)]
        [TestCase(Other)]
        [TestCase(int.MaxValue)]
        [TestCase(int.MinValue)]
        public void AStepWithoutAValidOwnerLeavesAViewer(int ownerId)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = ownerId;
            rig.HoldAll();
            Assert.DoesNotThrow(() => rig.Step());
            Assert.DoesNotThrow(() => rig.Run(20.0));
            Assert.AreEqual(AsoK.R_VIEWER, rig.Role);
            Assert.AreEqual(0, rig.Commands(AsoK.CMD_RAISE).Count);
            rig.bd[AsoK.D_SAMPLE_POS] = double.NaN;
            rig.bd[AsoK.D_SAMPLE_DUR] = double.PositiveInfinity;
            Assert.DoesNotThrow(() => rig.Tick());
            Assert.AreEqual(AsoK.R_VIEWER, rig.Role);
        }

        [Test]
        public void AnAuthorityStepsDownInTheStepThatNamesNoOwner()
        {
            AsoRoleRig rig = AsoRoleRig.Authority(Me, Me, Other);
            rig.owner = -1;
            rig.Step(0.1);
            Assert.AreEqual(AsoK.R_VIEWER, rig.Role);
            rig.owner = Me;
            rig.Step(0.1);
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role, "it claims again like any new owner");
        }

        [Test]
        public void UpdateRole_AnOwnerActsOnlyAfterClaimConfirm()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Other;
            rig.Players(Me, Other);
            rig.HoldAll();
            rig.Step();
            Assert.AreEqual(AsoK.R_VIEWER, rig.Role);

            rig.owner = Me;
            rig.Step(1.0);
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
            Assert.AreEqual(AsoK.CLAIM_NEW, rig.bi[AsoK.I_CLAIM_REASON]);
            Assert.AreEqual(101.0, rig.bd[AsoK.D_CLAIM_AT]);
            Assert.AreEqual(0, rig.bi[AsoK.I_NEED_CONFIRM]);
            Assert.AreEqual(0, rig.bi[AsoK.I_AUTH_SEQ]);
            Assert.AreEqual(AsoK.RAISE_AUTHORITY_CHANGED, rig.Commands(AsoK.CMD_RAISE)[0][0]);

            rig.Step(0.99);
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
            rig.Step(0.01);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(Me, rig.bi[AsoK.I_AUTH_ID]);
            Assert.AreEqual(S(Me, 1), rig.bi[AsoK.I_AUTH_SEQ]);
            Assert.AreEqual(Me, rig.bi[AsoK.I_KNOWN_AUTH_ID]);
            Assert.AreEqual(S(Me, 1), rig.bi[AsoK.I_KNOWN_AUTH_SEQ]);
            Assert.AreEqual(102.0, rig.bd[AsoK.D_BECAME_AT]);
            Assert.IsTrue(rig.Confirmed, "ownership that VRChat assigned needs no second opinion");
            Assert.AreEqual(1, rig.bi[AsoK.I_HAS_STATE]);
        }

        [Test]
        public void UpdateRole_LosingOwnershipMakesAViewerThatComparesWithTheNextBeat()
        {
            AsoRoleRig rig = AsoRoleRig.Authority(Me, Me, Other);
            rig.owner = Other;
            rig.Step(3.0);
            Assert.AreEqual(AsoK.R_VIEWER, rig.Role);
            Assert.GreaterOrEqual(rig.bd[AsoK.D_SYNC_CHECK_AT], rig.now);
            Assert.Less(rig.bd[AsoK.D_SYNC_CHECK_AT], rig.now + 1.0);
            Assert.AreEqual(1, rig.Commands(AsoK.CMD_RAISE).Count);
            rig.Step(0.1);
            Assert.AreEqual(0, rig.Commands(AsoK.CMD_RAISE).Count, "raised once");
        }

        [Test]
        public void UpdateRole_AClientWithoutACoreArmsNoComparisonWhenItLosesOwnership()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other);
            rig.Step();
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role);
            rig.owner = Other;
            rig.Step(1.0);
            Assert.AreEqual(AsoK.R_VIEWER, rig.Role);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_SYNC_CHECK_AT]);
        }

        [Test]
        public void AnOwnerThatHoldsOnlyTheCoreStaysPassive()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other, Third);
            rig.Step();
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role);
            Assert.AreEqual(AsoK.PASSIVE_NO_STATE, rig.bi[AsoK.I_PASSIVE_REASON]);

            rig.ReceiveCore(Other, S(Other, 1), S(Other, 2));
            for (int i = 0; i < 30; i++)
            {
                rig.Tick();
                Assert.AreEqual(AsoK.R_PASSIVE, rig.Role, "at " + rig.now);
                Assert.AreEqual(0, rig.bi[AsoK.I_HAS_STATE]);
                Assert.AreEqual(Other, rig.bi[AsoK.I_AUTH_ID], "it wrote nothing");
            }
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_BECAME_AT]);

            rig.ReceiveQueue(Other, S(Other, 3));
            rig.Tick();
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role, "the history is still missing");
            rig.ReceiveHistory(Other, S(Other, 4));
            rig.Tick();
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
            rig.Run(1.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
        }

        [Test]
        public void AnOwnerInDoubtDoesNotActBetweenTwoTicks()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other);
            rig.Step();
            rig.ReceiveCore(Other, S(Other, 1), S(Other, 2));
            for (int i = 0; i < 40; i++)
            {
                rig.Step(0.1);
                Assert.AreEqual(AsoK.R_PASSIVE, rig.Role, "no tick has run Doubt yet, at " + rig.now);
            }
        }

        [Test]
        public void AnOwnerNobodyCanReplaceProceedsAfterPartialFallback()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other);
            rig.Step();
            rig.ReceiveCore(Other, S(Other, 1), S(Other, 2));
            rig.Tick(0.5);
            double since = rig.bd[AsoK.D_DOUBT_SINCE];
            Assert.AreEqual(rig.now, since);
            rig.Run(rig.cd[AsoK.CD_PARTIAL_FALLBACK] - 0.5);
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role);
            rig.Tick(0.5);
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
            rig.Run(1.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(Me, rig.bi[AsoK.I_AUTH_ID]);
        }

        [Test]
        public void AnOwnerThatIsAloneProceedsAtOnce()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Roster(Me, 0, Other, AsoK.RF_SUSPENDED);
            rig.Step();
            rig.ReceiveCore(Other, S(Other, 1), S(Other, 2));
            rig.Step(0.1);
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
            rig.Step(1.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.IsTrue(rig.Confirmed);
        }

        [Test]
        public void AnAuthorityThatProceededWithAPartCountsAsCompleteFromThenOn()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me);
            rig.Step();
            rig.ReceiveCore(Other, S(Other, 1), S(Other, 2));
            rig.Step(0.1);
            rig.Step(1.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            rig.Players(Me, Other);
            rig.Tick();
            rig.Run(5.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role, "a joiner must not push the only holder of the state into the passive role");
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_DOUBT_SINCE]);
        }

        [Test]
        public void AnUnsettledOwnerTakesNoActingRole()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.settled = false;
            rig.Players(Me, Other);
            rig.HoldAll();
            rig.Run(30.0);
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_SETTLED_AT]);
            rig.settled = true;
            rig.Tick();
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
        }

        [Test]
        public void UpdateRole_AnAuthorityKeepsItsRoleWhenTheSettledBitFlickers()
        {
            AsoRoleRig rig = AsoRoleRig.Authority(Me, Me, Other);
            rig.settled = false;
            rig.Step(0.5);
            rig.Step(0.5);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(1, rig.bi[AsoK.I_HAS_STATE]);
        }

        // ---- freeze and wake

        private static AsoRoleRig Frozen(double tickLate, bool resume = false)
        {
            AsoRoleRig rig = AsoRoleRig.Authority(Me, Me, Other);
            rig.Tick(0.0, 0.5);
            rig.bi[AsoK.I_FOREIGN_SEEN] = 1;
            rig.Step(0.5 + tickLate, resume);
            return rig;
        }

        [TestCase(3.5, false, AsoK.DEF_CLAIM_CONFIRM)]
        [TestCase(4.0, false, AsoK.DEF_CLAIM_CONFIRM)]
        [TestCase(4.1, false, AsoK.DEF_WAKE_HOLD)]
        [TestCase(600.0, false, AsoK.DEF_WAKE_HOLD)]
        [TestCase(0.0, true, AsoK.DEF_WAKE_HOLD)]
        [TestCase(3.5, true, AsoK.DEF_WAKE_HOLD)]
        public void AFrozenOwnerIsPassiveForAHoldThatFollowsTheFreeze(double tickLate, bool resume, double hold)
        {
            AsoRoleRig rig = Frozen(tickLate, resume);
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role);
            Assert.AreEqual(AsoK.PASSIVE_WOKE, rig.bi[AsoK.I_PASSIVE_REASON]);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_PASSIVE_SINCE]);
            Assert.AreEqual(hold, rig.bd[AsoK.D_PASSIVE_HOLD]);
            Assert.AreEqual(0, rig.bi[AsoK.I_FOREIGN_SEEN]);
            Assert.AreEqual(1, rig.bi[AsoK.I_NEED_CONFIRM]);
        }

        [Test]
        public void AnOwnerThatWokeAloneResumesWithANewEpochAndARebuild()
        {
            AsoRoleRig rig = Frozen(10.0);
            int oldEpoch = rig.bi[AsoK.I_AUTH_SEQ];
            double became = rig.bd[AsoK.D_BECAME_AT];
            rig.ri[AsoK.RS_STRIDE + AsoK.RS_REQ_HIGH] = 4;
            rig.Run(rig.cd[AsoK.CD_WAKE_HOLD] - 0.5);
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role);
            Assert.AreEqual(oldEpoch, rig.bi[AsoK.I_AUTH_SEQ]);
            rig.Tick(0.5);

            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(Me, rig.bi[AsoK.I_AUTH_ID]);
            Assert.AreNotEqual(oldEpoch, rig.bi[AsoK.I_AUTH_SEQ]);
            Assert.AreEqual(rig.bi[AsoK.I_AUTH_SEQ], rig.bi[AsoK.I_KNOWN_AUTH_SEQ]);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_BECAME_AT], "the tallies are older than the freeze");
            Assert.Greater(rig.bd[AsoK.D_BECAME_AT], became);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_EMPTY_SINCE]);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_LAST_BEAT_SENT]);
            Assert.AreEqual(4, rig.ri[AsoK.RS_STRIDE + AsoK.RS_REQ_HIGH], "the dedupe table is kept");
            Assert.IsFalse(rig.Confirmed, "its view of the ownership may be the stale one");
            Assert.AreEqual(1, rig.Commands(AsoK.CMD_SEND_BEAT)[0][0]);
        }

        [Test]
        public void AWokenOwnerThatHearsAnotherAuthorityDoesNotResume()
        {
            AsoRoleRig rig = Frozen(10.0);
            int oldEpoch = rig.bi[AsoK.I_AUTH_SEQ];
            rig.ri[AsoK.RS_STRIDE + AsoK.RS_REQ_HIGH] = 4;
            rig.Run(4.0);
            AsoRole.OnBeat(rig.bag, Other, S(Other, 9), S(Other, 1), S(Other, 2), S(Other, 3));
            Assert.AreEqual(1, rig.bi[AsoK.I_FOREIGN_SEEN]);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_PASSIVE_SINCE], "a foreign sign restarts the hold");
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role);

            rig.Run(rig.cd[AsoK.CD_WAKE_HOLD] - 0.5);
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role);
            Assert.AreEqual(oldEpoch, rig.bi[AsoK.I_AUTH_SEQ], "no synced change while passive");
            rig.Tick(0.5);
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role, "still owner after the hold: it takes over like any new owner");
            Assert.AreEqual(AsoK.CLAIM_NEW, rig.bi[AsoK.I_CLAIM_REASON]);
            rig.Run(1.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(4, rig.ri[AsoK.RS_STRIDE + AsoK.RS_REQ_HIGH], "a new epoch, but still its own copy: the requests in the table are applied in it");
            Assert.IsFalse(rig.Confirmed);
        }

        [Test]
        public void AWokenOwnerThatReceivesAForeignCoreAppliesItAndClaims()
        {
            AsoRoleRig rig = Frozen(10.0);
            rig.Run(2.0);
            rig.ri[AsoK.RS_STRIDE + AsoK.RS_REQ_HIGH] = 4;
            rig.ReceiveCore(Other, S(Other, 9), S(Other, 10), S(Other, 11));
            Assert.AreEqual(1, rig.bi[AsoK.I_FOREIGN_SEEN]);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_PASSIVE_SINCE]);
            Assert.AreEqual(Other, rig.bi[AsoK.I_AUTH_ID]);
            Assert.AreEqual(S(Other, 11), rig.bi[AsoK.I_MEDIA_ID]);
            rig.Run(rig.cd[AsoK.CD_WAKE_HOLD]);
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
            rig.Run(1.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(S(Other, 11), rig.bi[AsoK.I_MEDIA_ID], "it acts on what it received, not on what it held");
            Assert.AreEqual(0, rig.ri[AsoK.RS_STRIDE + AsoK.RS_REQ_HIGH], "what it applied before may be missing from that copy");
        }

        [Test]
        public void AWokenOwnerWhoseOwnershipViewCatchesUpBecomesAViewer()
        {
            AsoRoleRig rig = Frozen(10.0);
            int oldEpoch = rig.bi[AsoK.I_AUTH_SEQ];
            rig.Run(1.0);
            rig.owner = Other;
            rig.Tick();
            Assert.AreEqual(AsoK.R_VIEWER, rig.Role);
            rig.Run(20.0, 2.0);
            Assert.AreEqual(AsoK.R_VIEWER, rig.Role);
            Assert.AreEqual(oldEpoch, rig.bi[AsoK.I_AUTH_SEQ]);
        }

        [Test]
        public void AFrozenClaimantClaimsAgainAfterTheHold()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other);
            rig.HoldAll();
            rig.bi[AsoK.I_AUTH_ID] = Other;
            rig.Tick(0.0, 0.5);
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
            rig.Step(4.0);
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role);
            rig.Run(1.0);
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role, "it was not the authority, so there is nothing to resume");
            rig.Run(1.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.IsFalse(rig.Confirmed);
        }

        [Test]
        public void ASecondFreezeDuringTheHoldStartsTheHoldAgain()
        {
            AsoRoleRig rig = Frozen(3.5);
            rig.Step(0.5);
            rig.Step(10.0);
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_PASSIVE_SINCE]);
            Assert.AreEqual(rig.cd[AsoK.CD_WAKE_HOLD], rig.bd[AsoK.D_PASSIVE_HOLD]);
        }

        [Test]
        public void AFrozenViewerDoesNotReadItsOwnHitchAsTheOwnersSilence()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other);
            rig.Tick(0.0, 0.5);
            rig.bd[AsoK.D_TAKEOVER_AT] = rig.now + 1.0;
            rig.bd[AsoK.D_OWNER_MISSING_SINCE] = rig.now;
            rig.Step(60.0);
            Assert.AreEqual(AsoK.R_VIEWER, rig.Role);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_LAST_OWNER_SIGNAL]);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TAKEOVER_AT]);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_OWNER_MISSING_SINCE]);
            rig.Tick(0.1);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_TOOK_AT]);
        }

        // ---- becoming authority

        [Test]
        public void BecomeAuthority_StartsANewEpochAndANewTallyPeriod()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other, Third);
            rig.HoldAll();
            rig.bi[AsoK.I_AUTH_ID] = Other;
            rig.bi[AsoK.I_AUTH_SEQ] = S(Other, 30);
            rig.bi[AsoK.I_COPY_REPLACED] = 1;
            AsoRole.SeeStamp(rig.bag, AsoK.STAMP_AUTH, S(Other, 30));
            for (int i = 0; i < 3; i++)
            {
                for (int k = AsoK.RS_REQ_HIGH; k < AsoK.RS_THROTTLE_COUNT; k++) rig.ri[i * AsoK.RS_STRIDE + k] = 5;
                rig.ri[i * AsoK.RS_STRIDE + AsoK.RS_THROTTLE_COUNT] = 6;
            }
            rig.bag[AsoK.BAG_GRANTS] = new[] { 3, Other, 12, Me, 4 };
            rig.Step();
            rig.Step(1.0);

            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(Me, rig.bi[AsoK.I_AUTH_ID]);
            Assert.AreEqual(S(Me, 31), rig.bi[AsoK.I_AUTH_SEQ]);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_BECAME_AT]);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_LOAD_START_LOCAL]);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_LAST_BEAT_SENT]);
            for (int i = 0; i < 3; i++)
            {
                for (int k = AsoK.RS_REQ_HIGH; k < AsoK.RS_THROTTLE_COUNT; k++) Assert.AreEqual(0, rig.ri[i * AsoK.RS_STRIDE + k], "dedupe " + k);
                Assert.AreEqual(6, rig.ri[i * AsoK.RS_STRIDE + AsoK.RS_THROTTLE_COUNT], "the throttle is not part of the dedupe table");
                Assert.AreEqual(i == 0 ? Me : i == 1 ? Other : Third, rig.ri[i * AsoK.RS_STRIDE + AsoK.RS_ID]);
            }
            CollectionAssert.AreEqual(new[] { Other, Me }, (int[])rig.bag[AsoK.BAG_GRANTS]);
            Assert.AreEqual(1, rig.Commands(AsoK.CMD_SEND_BEAT).Count);
            Assert.AreEqual(1, rig.Commands(AsoK.CMD_SEND_BEAT)[0][0], "a full beat");
        }

        [Test]
        public void BecomeAuthority_LeavesGrantsOfPresentPlayersUntouched()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other);
            rig.HoldAll();
            int[] grants = { Other, Me };
            rig.bag[AsoK.BAG_GRANTS] = grants;
            rig.Step();
            rig.Step(1.0);
            Assert.AreSame(grants, rig.bag[AsoK.BAG_GRANTS]);
        }

        [TestCase(AsoK.PHASE_PLAYING, AsoK.SRC_OWN, true)]
        [TestCase(AsoK.PHASE_PLAYING, AsoK.SRC_REPORTS, true)]
        [TestCase(AsoK.PHASE_PLAYING, AsoK.SRC_HINT, true)]
        [TestCase(AsoK.PHASE_PLAYING, AsoK.SRC_NONE, false)]
        [TestCase(AsoK.PHASE_LOADING, AsoK.SRC_OWN, false)]
        [TestCase(AsoK.PHASE_ENDED, AsoK.SRC_OWN, false)]
        [TestCase(AsoK.PHASE_IDLE, AsoK.SRC_NONE, false)]
        public void AnInheritedDurationNeedsNoSecondOwnerWait(int phase, int durationSrc, bool setBack)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other);
            rig.HoldAll();
            rig.bi[AsoK.I_PHASE] = phase;
            rig.bi[AsoK.I_DURATION_SRC] = durationSrc;
            rig.bi[AsoK.I_FLAGS] = AsoK.F_BOOTED | AsoK.F_START_PENDING;
            rig.bd[AsoK.D_ANCHOR_SERVER] = rig.server + 1.0;
            rig.bd[AsoK.D_START_DELAY] = 0.0;
            rig.bd[AsoK.D_FIRST_READY_LOCAL] = AsoK.NO_TIME;
            rig.Step();
            rig.Step(1.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            double setBackTo = rig.now - rig.cd[AsoK.CD_DURATION_OWNER_WAIT];
            if (setBack) Assert.AreEqual(setBackTo, rig.bd[AsoK.D_FIRST_READY_LOCAL]);
            else Assert.AreNotEqual(setBackTo, rig.bd[AsoK.D_FIRST_READY_LOCAL]);
        }

        [Test]
        public void AStartDeadlineThatPassedWithoutAnAuthorityIsHonoured()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other, Third);
            rig.HoldAll();
            rig.bi[AsoK.I_MEDIA_ID] = S(Other, 3);
            rig.bi[AsoK.I_PHASE] = AsoK.PHASE_LOADING;
            rig.bi[AsoK.I_FLAGS] = AsoK.F_BOOTED | AsoK.F_START_PENDING | AsoK.F_LOCKED;
            rig.bd[AsoK.D_ANCHOR_SERVER] = rig.server - 30.0;
            rig.bd[AsoK.D_START_DELAY] = 10.0;
            rig.Step();
            rig.Step(1.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(AsoK.PHASE_PLAYING, rig.bi[AsoK.I_PHASE]);
            Assert.AreEqual(AsoK.F_BOOTED | AsoK.F_LOCKED, rig.bi[AsoK.I_FLAGS]);
        }

        [Test]
        public void AStartThatIsStillAheadStaysPending()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other, Third);
            rig.HoldAll();
            rig.bi[AsoK.I_MEDIA_ID] = S(Other, 3);
            rig.bi[AsoK.I_PHASE] = AsoK.PHASE_LOADING;
            rig.bi[AsoK.I_FLAGS] = AsoK.F_BOOTED | AsoK.F_START_PENDING;
            rig.bd[AsoK.D_ANCHOR_SERVER] = rig.server;
            rig.bd[AsoK.D_START_DELAY] = 10.0;
            rig.Step();
            rig.Step(1.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(AsoK.PHASE_LOADING, rig.bi[AsoK.I_PHASE]);
            Assert.AreNotEqual(0, rig.bi[AsoK.I_FLAGS] & AsoK.F_START_PENDING);
        }

        [Test]
        public void AStartWithEvidenceIsPulledInByTheNewAuthority()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other, Third);
            rig.HoldAll();
            int media = S(Other, 3);
            rig.bi[AsoK.I_MEDIA_ID] = media;
            rig.bi[AsoK.I_PHASE] = AsoK.PHASE_LOADING;
            rig.bi[AsoK.I_FLAGS] = AsoK.F_BOOTED | AsoK.F_START_PENDING;
            rig.bd[AsoK.D_ANCHOR_SERVER] = rig.server;
            rig.bd[AsoK.D_START_DELAY] = 10.0;
            rig.bi[AsoK.I_REPORT_MEDIA_ID] = media;
            rig.bi[AsoK.I_REPORT_STATE] = AsoK.REP_READY;
            rig.Step();
            rig.Step(1.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(AsoK.PHASE_PLAYING, rig.bi[AsoK.I_PHASE]);
            Assert.AreEqual(0, rig.bi[AsoK.I_FLAGS] & AsoK.F_START_PENDING);
            Assert.AreEqual(rig.cd[AsoK.CD_READY_GRACE], rig.bd[AsoK.D_START_DELAY]);
            Assert.AreEqual(rig.server, rig.bd[AsoK.D_ANCHOR_SERVER]);
        }

        [Test]
        public void SeveralClaimantsProduceOneAuthority()
        {
            AsoRoleRig winner = new AsoRoleRig(Me);
            AsoRoleRig loser = new AsoRoleRig(Other);
            foreach (AsoRoleRig rig in new[] { winner, loser })
            {
                rig.Players(Me, Other, Third);
                rig.HoldAll();
                rig.Step();
                Assert.AreEqual(AsoK.R_CLAIM, rig.Role, "each saw its own SetOwner at once");
            }
            loser.owner = Me;
            winner.Step(1.0);
            loser.Step(1.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, winner.Role);
            Assert.AreEqual(AsoK.R_VIEWER, loser.Role);
            Assert.AreEqual(0, loser.bi[AsoK.I_AUTH_SEQ], "the loser wrote nothing");
            Assert.AreEqual(AsoK.NO_TIME, loser.bd[AsoK.D_BECAME_AT]);
        }

        // ---- confirmation

        [TestCase(-1.0, 2, false, true)]
        [TestCase(0.0, 2, true, false)]
        [TestCase(9.9, 2, true, false)]
        [TestCase(10.0, 2, false, true)]
        [TestCase(500.0, 2, false, true)]
        [TestCase(0.0, 1, true, true)]
        public void OwnershipThisClientTookItselfNeedsASecondOpinion(double tookAgo, int players, bool need, bool confirmed)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Other;
            if (players == 2) rig.Players(Me, Other);
            else rig.Roster(Me, 0, Other, AsoK.RF_SUSPENDED);
            rig.HoldAll();
            rig.Step();
            if (tookAgo >= 0.0) rig.bd[AsoK.D_TOOK_AT] = rig.now + 0.5 - tookAgo;
            rig.owner = Me;
            rig.Step(0.5);
            Assert.AreEqual(need ? 1 : 0, rig.bi[AsoK.I_NEED_CONFIRM]);
            rig.Step(1.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(confirmed, rig.Confirmed);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_UNCONFIRMED_SINCE]);
        }

        private static AsoRoleRig Unconfirmed()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Other;
            rig.Players(Me, Other, Third);
            rig.HoldAll();
            rig.Step();
            rig.bd[AsoK.D_TOOK_AT] = rig.now;
            rig.owner = Me;
            rig.Tick(0.0, 0.5);
            rig.Run(1.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.IsFalse(rig.Confirmed);
            return rig;
        }

        [Test]
        public void Unconfirm_ForgetsWhatWasHeardBefore()
        {
            AsoRoleRig rig = AsoRoleRig.Authority(Me, Me, Other);
            rig.bi[AsoK.I_HEARD_OTHERS] = 1;
            rig.Step(2.0);
            AsoRole.Unconfirm(rig.bag, true);
            Assert.IsFalse(rig.Confirmed);
            Assert.AreEqual(0, rig.bi[AsoK.I_HEARD_OTHERS]);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_UNCONFIRMED_SINCE]);
            AsoRole.Unconfirm(rig.bag, false);
            Assert.IsTrue(rig.Confirmed);
        }

        [TestCase(AsoK.R_VIEWER)]
        [TestCase(AsoK.R_CLAIM)]
        [TestCase(AsoK.R_PASSIVE)]
        public void Confirm_OnlyAnAuthorityIsConfirmed(int role)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other);
            rig.bi[AsoK.I_ROLE] = role;
            AsoRole.Confirm(rig.bag);
            Assert.IsFalse(rig.Confirmed);
            Assert.AreEqual(0, rig.bi[AsoK.I_FLAGS]);
            AsoRole.ConfirmCheck(rig.bag);
            Assert.AreEqual(role, rig.Role);
        }

        [Test]
        public void Confirm_BootsAnIdleInstanceOnce()
        {
            AsoRoleRig rig = Unconfirmed();
            Assert.AreEqual(0, rig.bi[AsoK.I_FLAGS] & AsoK.F_BOOTED, "an unconfirmed authority runs no autoplay");
            rig.bd[AsoK.D_CONFIRM_WAIT] = 40.0;
            AsoRole.Confirm(rig.bag);
            Assert.IsTrue(rig.Confirmed);
            Assert.AreEqual(AsoK.F_BOOTED, rig.bi[AsoK.I_FLAGS] & AsoK.F_BOOTED);
            Assert.AreEqual(rig.cd[AsoK.CD_CONFIRM_TIMEOUT], rig.bd[AsoK.D_CONFIRM_WAIT], "the wait returns to its start on a confirmation");
        }

        [TestCase(AsoK.PHASE_LOADING)]
        [TestCase(AsoK.PHASE_PLAYING)]
        [TestCase(AsoK.PHASE_ENDED)]
        [TestCase(AsoK.PHASE_FAILED)]
        public void Confirm_BootsNothingWhileThePhaseIsNotIdle(int phase)
        {
            AsoRoleRig rig = Unconfirmed();
            rig.bi[AsoK.I_PHASE] = phase;
            AsoRole.Confirm(rig.bag);
            Assert.IsTrue(rig.Confirmed);
            Assert.AreEqual(0, rig.bi[AsoK.I_FLAGS] & AsoK.F_BOOTED);
        }

        [Test]
        public void Confirm_SkipsEverythingWhenAlreadyConfirmed()
        {
            AsoRoleRig rig = AsoRoleRig.Authority(Me, Me, Other);
            rig.bi[AsoK.I_FLAGS] = 0;
            rig.bd[AsoK.D_CONFIRM_WAIT] = 40.0;
            AsoRole.Confirm(rig.bag);
            Assert.AreEqual(0, rig.bi[AsoK.I_FLAGS]);
            Assert.AreEqual(40.0, rig.bd[AsoK.D_CONFIRM_WAIT]);
        }

        [Test]
        public void Confirm_HandsOwnPendingRequestsToTheLocalHandler()
        {
            AsoRoleRig rig = Unconfirmed();
            int[] pend = (int[])rig.bag[AsoK.BAG_PEND_I];
            pend[2 * AsoK.P_STRIDE + AsoK.P_REQ_ID] = 17;
            pend[2 * AsoK.P_STRIDE + AsoK.P_KIND] = AsoK.REQ_SET_REPEAT;
            pend[2 * AsoK.P_STRIDE + AsoK.P_NOT_OWNER] = 1;
            rig.bi[AsoK.I_PENDING_COUNT] = 1;
            AsoRole.Confirm(rig.bag);
            Assert.IsTrue(rig.Confirmed);
            Assert.AreEqual(17, rig.ri[AsoK.RS_REQ_HIGH], "the authority handled its own request as EV_REQUEST");
        }

        [Test]
        public void AnUnconfirmedAuthorityIsConfirmedByTheFirstClientThatAddressesIt()
        {
            AsoRoleRig rig = Unconfirmed();
            AsoRole.OnSyncPlease(rig.bag, Me, AsoK.SYNC_CORE);
            Assert.IsFalse(rig.Confirmed, "its own event proves nothing");
            AsoRole.OnSyncPlease(rig.bag, Other, AsoK.SYNC_QUEUE);
            Assert.IsTrue(rig.Confirmed);
            Assert.AreEqual(AsoK.SYNC_CORE | AsoK.SYNC_QUEUE, rig.bi[AsoK.I_SYNC_MASK] & AsoK.SYNC_ALL);
        }

        [Test]
        public void AnAuthorityThatOnlyAssumedItWasTheOwnerWritesItAllAgainForTheFirstWhoReturnsAndTheFirstWhoAddressesIt()
        {
            AsoRoleRig rig = Unconfirmed();
            int[] both = { Me, Other };
            AsoRole.OnRoster(rig.bag, 2, both, new[] { 0, AsoK.RF_SUSPENDED });
            AsoRole.ConfirmCheck(rig.bag);
            Assert.AreEqual(1, rig.bi[AsoK.I_CONFIRMED]);
            Assert.AreEqual(0, rig.bi[AsoK.I_SYNC_MASK]);
            AsoRole.OnRoster(rig.bag, 2, both, new[] { 0, 0 });
            Assert.AreEqual(AsoK.SYNC_ALL, rig.bi[AsoK.I_SYNC_MASK]);
            rig.bi[AsoK.I_SYNC_MASK] = 0;
            AsoRole.OnRoster(rig.bag, 2, both, new[] { 0, 0 });
            Assert.AreEqual(0, rig.bi[AsoK.I_SYNC_MASK], "the list came again");
            AsoRole.OnSyncPlease(rig.bag, Other, 0);
            Assert.AreEqual(AsoK.SYNC_ALL, rig.bi[AsoK.I_SYNC_MASK]);
            rig.bi[AsoK.I_SYNC_MASK] = 0;
            AsoRole.OnSyncPlease(rig.bag, Other, 0);
            Assert.AreEqual(0, rig.bi[AsoK.I_SYNC_MASK]);
        }

        [Test]
        public void ConfirmCheck_WaitsForConfirmTimeout()
        {
            AsoRoleRig rig = Unconfirmed();
            double since = rig.bd[AsoK.D_UNCONFIRMED_SINCE];
            rig.Run(rig.cd[AsoK.CD_CONFIRM_TIMEOUT] - 0.5);
            Assert.IsFalse(rig.Confirmed);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(since, rig.bd[AsoK.D_UNCONFIRMED_SINCE]);
        }

        [Test]
        public void ALoneAwakeClientProceedsAfterConfirmTimeoutOfSilence()
        {
            AsoRoleRig rig = Unconfirmed();
            rig.Run(rig.cd[AsoK.CD_CONFIRM_TIMEOUT]);
            Assert.IsTrue(rig.Confirmed);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(AsoK.F_BOOTED, rig.bi[AsoK.I_FLAGS] & AsoK.F_BOOTED);
        }

        [Test]
        public void ConfirmCheck_AnAuthorityLeftAloneIsConfirmedAtTheNextTick()
        {
            AsoRoleRig rig = Unconfirmed();
            rig.Roster(Me, 0, Other, AsoK.RF_SUSPENDED);
            rig.Tick();
            Assert.IsTrue(rig.Confirmed);
        }

        [Test]
        public void ATakeoverWithTheNewCoreAndTheOldQueueStillMarksThePlayingEntry()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            // The core plays entry 77 and was written knowing queue 6; this client holds queue 5, which lists 77 as waiting.
            rig.bi[AsoK.I_PHASE] = AsoK.PHASE_PLAYING;
            rig.bi[AsoK.I_MEDIA_ID] = S(Other, 9);
            rig.bi[AsoK.I_ENTRY_ID] = 77;
            rig.bi[AsoK.I_REV] = S(Other, 8);
            rig.bi[AsoK.I_QREV_SEEN] = S(Other, 6);
            rig.bi[AsoK.I_QREV] = S(Other, 5);
            rig.bi[AsoK.I_REV_SEEN] = S(Other, 7);
            rig.bag[AsoK.BAG_Q_ID] = new[] { 77, 78 };
            rig.bag[AsoK.BAG_Q_MAIN] = new VRCUrl[2];

            rig.owner = Me;
            rig.Run(2.0);

            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.IsTrue(rig.Confirmed);
            Assert.AreEqual(77, rig.bi[AsoK.I_QPLAYING_ID], "the writes of the takeover did not hide the missed queue write");
            Assert.AreEqual(0, rig.bi[AsoK.I_PAIR_SPLIT]);
        }

        [Test]
        public void TheSplitOutlivesTheWritesOfAnAuthorityThatIsNotConfirmed()
        {
            AsoRoleRig rig = Unconfirmed();
            rig.bi[AsoK.I_PHASE] = AsoK.PHASE_PLAYING;
            rig.bi[AsoK.I_MEDIA_ID] = S(Other, 9);
            rig.bi[AsoK.I_ENTRY_ID] = 77;
            rig.bi[AsoK.I_QREV_SEEN] = S(Other, 6);
            rig.bi[AsoK.I_REV_SEEN] = S(Other, 7);
            rig.bag[AsoK.BAG_Q_ID] = new[] { 77, 78 };
            rig.bag[AsoK.BAG_Q_MAIN] = new VRCUrl[2];
            for (int turn = 0; turn < 2; turn++)
            {
                AsoRole.EnterClaim(rig.bag, AsoK.CLAIM_NEW);
                rig.bi[AsoK.I_NEED_CONFIRM] = 1;
                AsoRole.BecomeAuthority(rig.bag);
                Assert.IsFalse(rig.Confirmed);
                Assert.AreNotEqual(rig.bi[AsoK.I_QREV], rig.bi[AsoK.I_QREV_SEEN], "whoever takes over from it sees the split too");
                Assert.AreNotEqual(rig.bi[AsoK.I_REV], rig.bi[AsoK.I_REV_SEEN]);
            }
            AsoRole.Confirm(rig.bag);
            AsoAuthority.FinishWrites(rig.bag);
            Assert.AreEqual(77, rig.bi[AsoK.I_QPLAYING_ID]);
            Assert.AreEqual(rig.bi[AsoK.I_QREV], rig.bi[AsoK.I_QREV_SEEN], "repaired");
            Assert.AreEqual(rig.bi[AsoK.I_REV], rig.bi[AsoK.I_REV_SEEN]);
        }

        [Test]
        public void TwoCandidatesOfAHungOwnerDoNotStepBackFromEachOtherOnceASecond()
        {
            AsoRoleRig rig = Unconfirmed();
            int epoch = rig.bi[AsoK.I_AUTH_SEQ];
            // The other candidate comes back with a new epoch every second: each is a foreign epoch this client has not been challenged by.
            for (int second = 1; second <= 8; second++)
            {
                AsoRole.OnBeat(rig.bag, Third, S(Third, 10 + second), S(Third, 2), S(Third, 3), S(Third, 4));
                Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role, "an unconfirmed authority has nothing to step back from");
                rig.Run(1.0);
            }
            Assert.AreEqual(epoch, rig.bi[AsoK.I_AUTH_SEQ], "no new epoch before the confirmation wait has passed");
            Assert.IsFalse(rig.Confirmed);
        }

        [Test]
        public void WithAHungOwnerNoCandidateActsAndTheWaitGrows()
        {
            AsoRoleRig rig = Unconfirmed();
            double[] waits = { 10.0, 20.0, 40.0, 60.0, 60.0 };
            int epoch = rig.bi[AsoK.I_AUTH_SEQ];
            for (int round = 0; round < waits.Length; round++)
            {
                double since = rig.bd[AsoK.D_UNCONFIRMED_SINCE];
                while (rig.Role == AsoK.R_AUTHORITY)
                {
                    // Another candidate that also took the ownership keeps beating: this client hears it and is never addressed.
                    AsoRole.OnBeat(rig.bag, Third, S(Third, 1), S(Third, 2), S(Third, 3), S(Third, 4));
                    if (rig.Role != AsoK.R_AUTHORITY) break;
                    Assert.IsFalse(rig.Confirmed);
                    Assert.AreEqual(0, rig.bi[AsoK.I_FLAGS] & AsoK.F_BOOTED, "no autoplay while unconfirmed");
                    rig.Tick();
                }
                Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
                Assert.AreEqual(AsoK.CLAIM_NEW, rig.bi[AsoK.I_CLAIM_REASON]);
                Assert.AreEqual(waits[round], rig.now - since, 0.5 + 1e-9, "round " + round);
                Assert.AreEqual(round + 1 < waits.Length ? waits[round + 1] : 60.0, rig.bd[AsoK.D_CONFIRM_WAIT]);
                rig.Run(1.0);
                Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
                Assert.IsFalse(rig.Confirmed);
                Assert.AreNotEqual(epoch, rig.bi[AsoK.I_AUTH_SEQ]);
            }
            AsoRole.OnSyncPlease(rig.bag, Other, AsoK.SYNC_ALL);
            Assert.IsTrue(rig.Confirmed);
            Assert.AreEqual(rig.cd[AsoK.CD_CONFIRM_TIMEOUT], rig.bd[AsoK.D_CONFIRM_WAIT]);
        }

        // ---- receiving state

        private static void FillCore(AsoRoleRig rig, int authId, int counter)
        {
            for (int i = AsoK.I_MEDIA_ID; i <= AsoK.I_QREV_SEEN; i++) rig.rx[i] = 1000 + i;
            rig.rx[AsoK.I_AUTH_ID] = authId;
            rig.rx[AsoK.I_AUTH_SEQ] = S(authId, counter);
            rig.rx[AsoK.I_REV] = S(authId, counter + 1);
            rig.rx[AsoK.I_PHASE] = AsoK.PHASE_IDLE;
            rig.rx[AsoK.I_MEDIA_ID] = 0;
            rig.rx[AsoK.I_FLAGS] = AsoK.F_BOOTED;
            double[] rxd = (double[])rig.bag[AsoK.BAG_RX_D];
            for (int i = AsoK.D_ANCHOR_SERVER; i <= AsoK.D_AB_END; i++) rxd[i] = 2000.5 + i;
            ((string[])rig.bag[AsoK.BAG_RX_S])[AsoK.S_TITLE] = "a title";
            VRCUrl[] rxu = (VRCUrl[])rig.bag[AsoK.BAG_RX_U];
            rxu[AsoK.U_MAIN] = new VRCUrl("https://example.com/a");
            rxu[AsoK.U_ALT] = new VRCUrl("https://example.com/b");
            object[] rxa = (object[])rig.bag[AsoK.BAG_RX_ARR];
            rxa[AsoK.BAG_SUB_URL - 4] = new[] { new VRCUrl("https://example.com/s") };
            rxa[AsoK.BAG_SUB_LANG - 4] = new[] { "en" };
            rxa[AsoK.BAG_SUB_BY - 4] = new[] { authId };
            rxa[AsoK.BAG_GRANTS - 4] = new[] { 3, 4 };
        }

        [Test]
        public void Receive_AViewerAppliesTheOwnersCore()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Other;
            rig.Players(Me, Other);
            rig.Step();
            rig.Step(4.0);
            for (int i = 17; i < 32; i++) rig.rx[i] = 555;
            FillCore(rig, Other, 8);
            rig.bi[AsoK.I_QREV] = 4242;
            AsoRole.OnCoreReceived(rig.bag);

            for (int i = AsoK.I_MEDIA_ID; i <= AsoK.I_QREV_SEEN; i++) Assert.AreEqual(rig.rx[i], rig.bi[i], "int " + i);
            Assert.AreEqual(4242, rig.bi[AsoK.I_QREV], "the queue's scalars belong to another object");
            Assert.AreEqual(0, rig.bi[AsoK.I_HREV]);
            Assert.AreEqual(Me, rig.bi[AsoK.I_LOCAL_ID]);
            double[] rxd = (double[])rig.bag[AsoK.BAG_RX_D];
            for (int i = AsoK.D_ANCHOR_SERVER; i <= AsoK.D_AB_END; i++) Assert.AreEqual(rxd[i], rig.bd[i], "double " + i);
            Assert.AreEqual("a title", ((string[])rig.bag[AsoK.BAG_S])[AsoK.S_TITLE]);
            Assert.AreEqual("https://example.com/a", ((VRCUrl[])rig.bag[AsoK.BAG_U])[AsoK.U_MAIN].Get());
            Assert.AreEqual("https://example.com/b", ((VRCUrl[])rig.bag[AsoK.BAG_U])[AsoK.U_ALT].Get());
            object[] rxa = (object[])rig.bag[AsoK.BAG_RX_ARR];
            for (int i = AsoK.BAG_SUB_URL; i <= AsoK.BAG_GRANTS; i++) Assert.AreSame(rxa[i - 4], rig.bag[i], "array " + i);

            Assert.AreEqual(1, rig.bi[AsoK.I_CORE_EVER_RECEIVED]);
            Assert.AreEqual(0, rig.bi[AsoK.I_QUEUE_EVER_RECEIVED]);
            Assert.AreEqual(S(Other, 9), rig.bi[AsoK.I_APPLIED_REV]);
            Assert.AreEqual(Other, rig.bi[AsoK.I_KNOWN_AUTH_ID]);
            Assert.AreEqual(S(Other, 8), rig.bi[AsoK.I_KNOWN_AUTH_SEQ]);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_LAST_OWNER_SIGNAL]);
            Assert.AreEqual(1, rig.bi[AsoK.I_HEARD_OTHERS]);
            Assert.IsTrue(AsoRole.HasCore(rig.bag));
            Assert.AreEqual(AsoK.RAISE_AUTHORITY_CHANGED, rig.Commands(AsoK.CMD_RAISE)[0][0]);
        }

        [Test]
        public void AWriteAheadOfTheHeldCopyFromAPlayerTheStaleViewDoesNotNameIsAppliedWhenThisClientIsTheOwner()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            rig.ReceiveAll(Other, S(Other, 1), S(Other, 2), S(Other, 2), S(Other, 2));
            rig.Step(5.0);
            // Third took over and left while this client slept: its last queue arrives under a view that still names Other.
            rig.ReceiveQueue(Third, S(Third, 5), 4711);
            Assert.AreEqual(S(Other, 2), rig.bi[AsoK.I_QREV], "not applied under this view");

            rig.owner = Me;
            rig.Step(0.5);
            AsoRole.ApplyHeld(rig.bag);

            Assert.AreEqual(S(Third, 5), rig.bi[AsoK.I_QREV], "the view was the stale thing, not the packet");
            Assert.AreEqual(4711, rig.bi[AsoK.I_QPLAYING_ID]);
            Assert.AreEqual(0, rig.bi[AsoK.I_RX_HELD]);
            Assert.AreNotEqual(AsoK.R_AUTHORITY, rig.Role);
        }

        [Test]
        public void Receive_ALatePacketOfAPreviousOwnerIsNotHeld()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            rig.ReceiveAll(Other, S(Other, 4), S(Other, 5), S(Other, 5), S(Other, 5));
            rig.Step(1.0);
            rig.ReceiveQueue(Third, S(Third, 5), 4711);
            rig.ReceiveHistory(Third, S(Third, 3));
            Assert.AreEqual(0, rig.bi[AsoK.I_RX_HELD], "a write that does not count above the held copy is the older one");

            rig.owner = Me;
            rig.Step(0.5);
            AsoRole.ApplyHeld(rig.bag);
            Assert.AreEqual(S(Other, 5), rig.bi[AsoK.I_QREV]);
            Assert.AreEqual(S(Other, 5), rig.bi[AsoK.I_HREV]);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AfterAWakeTheStateThatWentOutGoesBeforeTheUnsentWritesOfThisClient(bool woke)
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            rig.ReceiveAll(Other, S(Other, 1), S(Other, 2), S(Other, 2), S(Other, 2));
            // Under a view that VRChat reverted it took over and wrote for itself: its stamps count on.
            rig.bi[AsoK.I_QREV] = S(Me, 20);
            rig.bi[AsoK.I_QAUTH_ID] = Me;
            rig.Run(1.0);
            if (woke) rig.Step(60.0);
            rig.ReceiveQueue(Third, S(Third, 5), 4711);
            Assert.AreEqual(S(Me, 20), rig.bi[AsoK.I_QREV], "not applied under this view");
            Assert.AreEqual(woke ? AsoK.SYNC_QUEUE : 0, rig.bi[AsoK.I_RX_HELD]);

            rig.owner = Me;
            rig.Step(0.5);
            AsoRole.ApplyHeld(rig.bag);
            Assert.AreEqual(woke ? S(Third, 5) : S(Me, 20), rig.bi[AsoK.I_QREV]);
        }

        [Test]
        public void AnAuthorityAnswersAHeldWriteOnce()
        {
            AsoRoleRig rig = AsoRoleRig.Authority(Me, Me, Other);
            rig.ReceiveHistory(Me, S(Me, 5));
            AsoAuthority.Flush(rig.bag);
            rig.bi[AsoK.I_RX_HELD] = AsoK.SYNC_ALL;
            AsoRole.ApplyHeld(rig.bag);
            Assert.AreNotEqual(0, rig.bi[AsoK.I_HISTORY_CHANGED]);
            Assert.AreEqual(0, rig.bi[AsoK.I_RX_HELD] & AsoK.SYNC_HISTORY);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AfterAWakeOnlyTheFirstWriteOfAnotherPlayerIsHeldWhateverItCounts(bool heardTheOwner)
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            rig.ReceiveAll(Other, S(Other, 20), S(Other, 20), S(Other, 20), S(Other, 20));
            rig.Run(1.0);
            rig.Step(60.0);
            if (heardTheOwner) rig.ReceiveQueue(Other, S(Other, 21), 4700);
            rig.ReceiveQueue(Third, S(Third, 5), 4711);
            Assert.AreEqual(heardTheOwner ? 0 : AsoK.SYNC_QUEUE, rig.bi[AsoK.I_RX_HELD]);

            rig.owner = Me;
            rig.Step(0.5);
            AsoRole.ApplyHeld(rig.bag);
            Assert.AreEqual(heardTheOwner ? S(Other, 21) : S(Third, 5), rig.bi[AsoK.I_QREV]);
        }

        [Test]
        public void AnOwnerThatWokeLosesTheOwnershipAndGetsItBackIsStillPassiveForTheHold()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            rig.owner = Me;
            rig.Run(5.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            // It slept for a minute with a view of itself as owner; the view catches up, and the client it names leaves at once.
            rig.Step(60.0);
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role);
            rig.owner = -1;
            rig.Tick();
            Assert.AreEqual(AsoK.R_VIEWER, rig.Role);
            rig.owner = Me;
            rig.Tick();
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role);
            Assert.AreEqual(AsoK.PASSIVE_WOKE, rig.bi[AsoK.I_PASSIVE_REASON]);
        }

        // The core is written before the queue: revSeen of a queue tells which cores its writer knew.
        [TestCase(2, true)]
        [TestCase(8, false)]
        public void ACoreThatReplacesTheStartOfAnEntryLeavesANoteUntilAQueueWrittenAfterIt(int queueSaw, bool noted)
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            rig.ReceiveAll(Other, S(Other, 1), S(Other, 2), S(Other, 2), S(Other, 2));
            rig.bi[AsoK.I_REV_SEEN] = S(Other, 2);
            rig.ReceiveCore(Other, S(Other, 1), S(Other, 3), S(Other, 5));
            rig.bi[AsoK.I_ENTRY_ID] = 77;
            rig.ReceiveCore(Other, S(Other, 1), S(Other, 4), S(Other, 6));
            Assert.AreEqual(77, rig.bi[AsoK.I_LEFT_ENTRY]);
            Assert.AreEqual(S(Other, 3), rig.bi[AsoK.I_LEFT_REV]);

            System.Array.Clear(rig.rx, 0, rig.rx.Length);
            rig.rx[AsoK.I_QAUTH_ID] = Other;
            rig.rx[AsoK.I_QREV] = S(Other, 3);
            rig.rx[AsoK.I_REV_SEEN] = S(Other, queueSaw);
            AsoRole.OnQueueReceived(rig.bag);
            Assert.AreEqual(noted ? 77 : 0, rig.bi[AsoK.I_LEFT_ENTRY], "a queue whose writer knew of the start says itself what waits");
        }

        [Test]
        public void ACoreThatGoesOnWithTheSameEntryLeavesNoNote()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            rig.ReceiveAll(Other, S(Other, 1), S(Other, 2), S(Other, 2), S(Other, 2));
            rig.ReceiveCore(Other, S(Other, 1), S(Other, 3), S(Other, 5));
            Assert.AreEqual(0, rig.bi[AsoK.I_LEFT_ENTRY], "media without an entry");
            rig.bi[AsoK.I_ENTRY_ID] = 77;
            System.Array.Clear(rig.rx, 0, rig.rx.Length);
            rig.rx[AsoK.I_AUTH_ID] = Other;
            rig.rx[AsoK.I_AUTH_SEQ] = S(Other, 1);
            rig.rx[AsoK.I_REV] = S(Other, 4);
            rig.rx[AsoK.I_ENTRY_ID] = 77;
            AsoRole.OnCoreReceived(rig.bag);
            Assert.AreEqual(0, rig.bi[AsoK.I_LEFT_ENTRY]);
        }

        [Test]
        public void Receive_AHeldWriteIsAppliedWhenTheViewNamesItsWriter()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            rig.ReceiveAll(Other, S(Other, 1), S(Other, 2), S(Other, 2), S(Other, 2));
            rig.Step(5.0);
            rig.ReceiveCore(Third, S(Third, 3), S(Third, 4), S(Third, 9));
            Assert.AreEqual(Other, rig.bi[AsoK.I_AUTH_ID]);

            rig.owner = Third;
            rig.Step(0.5);
            AsoRole.ApplyHeld(rig.bag);

            Assert.AreEqual(Third, rig.bi[AsoK.I_AUTH_ID]);
            Assert.AreEqual(S(Third, 9), rig.bi[AsoK.I_MEDIA_ID]);
            Assert.AreEqual(Third, rig.bi[AsoK.I_KNOWN_AUTH_ID]);
        }

        [Test]
        public void Receive_AViewerThatHoldsTheCoreIgnoresOneFromAPlayerWhoIsNotTheOwner()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            rig.ReceiveCore(Other, S(Other, 1), S(Other, 2), S(Other, 3));
            rig.Step(5.0);
            rig.ReceiveCore(Third, S(Third, 1), S(Third, 2), S(Third, 3));

            Assert.AreEqual(Other, rig.bi[AsoK.I_AUTH_ID]);
            Assert.AreEqual(S(Other, 3), rig.bi[AsoK.I_MEDIA_ID]);
            Assert.AreEqual(S(Other, 2), rig.bi[AsoK.I_APPLIED_REV]);
            Assert.AreEqual(Other, rig.bi[AsoK.I_KNOWN_AUTH_ID]);
            Assert.AreEqual(100.0, rig.bd[AsoK.D_LAST_OWNER_SIGNAL]);
            Assert.AreEqual(rig.now + rig.cd[AsoK.CD_SYNC_CHECK_DELAY], rig.bd[AsoK.D_SYNC_CHECK_AT], "the heartbeat decides");

            double armed = rig.bd[AsoK.D_SYNC_CHECK_AT];
            rig.Step(1.0);
            rig.ReceiveCore(Third, S(Third, 5), S(Third, 6));
            Assert.AreEqual(armed, rig.bd[AsoK.D_SYNC_CHECK_AT], "an armed check is not pushed back");
            Assert.AreEqual(S(Me, 7), AsoRole.NewStamp(rig.bag, AsoK.STAMP_REV), "its stamps were seen all the same");
        }

        [Test]
        public void Receive_FieldsNobodyHasWrittenAreNoState()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Other;
            rig.Players(Me, Other);
            rig.Step();
            rig.bi[AsoK.I_FLAGS] = AsoK.F_LOCKED;
            rig.ReceiveCore(0, 0, 0);
            rig.ReceiveQueue(0, 0);
            rig.ReceiveHistory(0, 0);

            Assert.AreEqual(1.0, rig.bd[AsoK.D_SPEED]);
            Assert.AreEqual(AsoK.F_LOCKED, rig.bi[AsoK.I_FLAGS]);
            Assert.AreEqual(0, rig.bi[AsoK.I_CORE_EVER_RECEIVED] + rig.bi[AsoK.I_QUEUE_EVER_RECEIVED] + rig.bi[AsoK.I_HISTORY_EVER_RECEIVED]);
            Assert.AreEqual(0, rig.bi[AsoK.I_RX_HELD]);
        }

        [Test]
        public void AClientThatNeverHeldAnObjectAppliesWhateverArrives()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Other;
            rig.Players(Me, Other, Third);
            rig.Step();
            rig.ReceiveCore(Third, S(Third, 1), S(Third, 2), S(Third, 3));
            rig.ReceiveQueue(Third, S(Third, 4), 77);
            rig.ReceiveHistory(Third, S(Third, 5), S(Third, 3));
            Assert.AreEqual(Third, rig.bi[AsoK.I_AUTH_ID]);
            Assert.AreEqual(77, rig.bi[AsoK.I_QPLAYING_ID]);
            Assert.AreEqual(S(Third, 3), rig.bi[AsoK.I_HLAST_MEDIA_ID]);
            Assert.AreEqual(100.0, rig.bd[AsoK.D_LAST_OWNER_SIGNAL], "a late packet of a former owner is no sign of the owner");
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_SYNC_CHECK_AT]);
        }

        public static readonly int[][] Orders =
        {
            new[] { 1, 2, 4 }, new[] { 1, 4, 2 }, new[] { 2, 1, 4 }, new[] { 2, 4, 1 }, new[] { 4, 1, 2 }, new[] { 4, 2, 1 },
        };

        [TestCaseSource(nameof(Orders))]
        public void TheThreeObjectsMayArriveInAnyOrder(int[] order)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Other;
            rig.Players(Me, Other);
            rig.Step();
            for (int i = 0; i < 3; i++)
            {
                Assert.IsFalse(AsoRole.HasState(rig.bag), "after " + i + " objects");
                if (order[i] == AsoK.SYNC_CORE) rig.ReceiveCore(Other, S(Other, 1), S(Other, 2));
                else if (order[i] == AsoK.SYNC_QUEUE) rig.ReceiveQueue(Other, S(Other, 3));
                else rig.ReceiveHistory(Other, S(Other, 4));
                rig.Tick();
            }
            Assert.IsTrue(AsoRole.HasState(rig.bag));
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_DOUBT_SINCE]);
            Assert.AreEqual(S(Other, 2), rig.bi[AsoK.I_APPLIED_REV]);
            Assert.AreEqual(S(Other, 3), rig.bi[AsoK.I_APPLIED_QREV]);
            Assert.AreEqual(S(Other, 4), rig.bi[AsoK.I_APPLIED_HREV]);
        }

        [Test]
        public void AnAuthorityThatReceivesAForeignCoreStopsActingAndAppliesNothing()
        {
            AsoRoleRig rig = AsoRoleRig.Authority(Me, Me, Other);
            int epoch = rig.bi[AsoK.I_AUTH_SEQ];
            int applied = rig.bi[AsoK.I_APPLIED_REV];
            rig.Step(3.0);
            rig.ReceiveCore(Other, S(Other, 5), S(Other, 6), S(Other, 7));
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
            Assert.AreEqual(AsoK.CLAIM_CHALLENGED, rig.bi[AsoK.I_CLAIM_REASON]);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_CLAIM_AT]);
            Assert.AreEqual(1, rig.bi[AsoK.I_NEED_CONFIRM]);
            Assert.AreEqual(1, rig.bi[AsoK.I_HEARD_OTHERS]);
            Assert.AreEqual(Me, rig.bi[AsoK.I_AUTH_ID]);
            Assert.AreEqual(epoch, rig.bi[AsoK.I_AUTH_SEQ]);
            Assert.AreEqual(0, rig.bi[AsoK.I_MEDIA_ID]);
            Assert.AreEqual(0, rig.bi[AsoK.I_FOREIGN_APPLIED]);
            Assert.AreEqual(applied, rig.bi[AsoK.I_APPLIED_REV]);
        }

        [TestCase(AsoK.SYNC_QUEUE)]
        [TestCase(AsoK.SYNC_HISTORY)]
        public void AForeignQueueOrHistoryChallengesAnAuthorityToo(int which)
        {
            AsoRoleRig rig = AsoRoleRig.Authority(Me, Me, Other);
            if (which == AsoK.SYNC_QUEUE) rig.ReceiveQueue(Other, S(Other, 5), 9);
            else rig.ReceiveHistory(Other, S(Other, 5), 9);
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
            Assert.AreEqual(AsoK.CLAIM_CHALLENGED, rig.bi[AsoK.I_CLAIM_REASON]);
            Assert.AreEqual(0, rig.bi[AsoK.I_QPLAYING_ID]);
            Assert.AreEqual(0, rig.bi[AsoK.I_HLAST_MEDIA_ID]);
        }

        [Test]
        public void Receive_AnAuthorityKeepsItsRoleWhenItsOwnStateComesBack()
        {
            AsoRoleRig rig = AsoRoleRig.Authority(Me, Me, Other);
            rig.bi[AsoK.I_HEARD_OTHERS] = 0;
            rig.ReceiveCore(Me, S(Me, 90), S(Me, 91), S(Me, 92));
            rig.ReceiveQueue(Me, S(Me, 93));
            rig.ReceiveHistory(Me, S(Me, 94));
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(0, rig.bi[AsoK.I_HEARD_OTHERS]);
            Assert.AreEqual(0, rig.bi[AsoK.I_MEDIA_ID]);
            Assert.AreNotEqual(S(Me, 90), rig.bi[AsoK.I_AUTH_SEQ]);
        }

        [TestCase(AsoK.SYNC_CORE)]
        [TestCase(AsoK.SYNC_QUEUE)]
        [TestCase(AsoK.SYNC_HISTORY)]
        public void Receive_AClaimantThatAppliesForeignStateStartsItsClaimAgain(int which)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other);
            rig.HoldAll();
            rig.Step();
            rig.Step(0.9);
            if (which == AsoK.SYNC_CORE) rig.ReceiveCore(Other, S(Other, 5), S(Other, 6), S(Other, 7));
            else if (which == AsoK.SYNC_QUEUE) rig.ReceiveQueue(Other, S(Other, 6), 7);
            else rig.ReceiveHistory(Other, S(Other, 6), 7);
            Assert.AreEqual(1, rig.bi[AsoK.I_FOREIGN_SEEN]);
            Assert.AreEqual(1, rig.bi[AsoK.I_FOREIGN_APPLIED]);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_CLAIM_AT]);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_PASSIVE_SINCE]);
            Assert.AreEqual(100.0, rig.bd[AsoK.D_LAST_OWNER_SIGNAL], "the writer is not the owner");
            rig.Step(0.5);
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
            rig.Step(0.5);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
        }

        [Test]
        public void Receive_AViewerAppliesTheOwnersQueueAndHistory()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other);
            object[] rxa = (object[])rig.bag[AsoK.BAG_RX_ARR];
            for (int i = AsoK.BAG_Q_ID; i <= AsoK.BAG_H_SUBLANG; i++) rxa[i - 4] = new object[0];
            object coreArray = rig.bag[AsoK.BAG_GRANTS];
            object historyArray = rig.bag[AsoK.BAG_H_ID];
            rig.Step(2.0);

            rig.rx[AsoK.I_REV] = 31337;
            rig.rx[AsoK.I_QREV] = S(Other, 6);
            rig.rx[AsoK.I_QAUTH_ID] = Other;
            rig.rx[AsoK.I_REV_SEEN] = S(Other, 5);
            rig.rx[AsoK.I_QPLAYING_ID] = 70001;
            AsoRole.OnQueueReceived(rig.bag);
            Assert.AreEqual(S(Other, 6), rig.bi[AsoK.I_QREV]);
            Assert.AreEqual(Other, rig.bi[AsoK.I_QAUTH_ID]);
            Assert.AreEqual(S(Other, 5), rig.bi[AsoK.I_REV_SEEN]);
            Assert.AreEqual(70001, rig.bi[AsoK.I_QPLAYING_ID]);
            Assert.AreEqual(S(Other, 6), rig.bi[AsoK.I_APPLIED_QREV]);
            Assert.AreEqual(0, rig.bi[AsoK.I_REV], "the core's scalars belong to another object");
            for (int i = AsoK.BAG_Q_ID; i <= AsoK.BAG_Q_SUBLANG; i++) Assert.AreSame(rxa[i - 4], rig.bag[i], "array " + i);
            Assert.AreSame(coreArray, rig.bag[AsoK.BAG_GRANTS]);
            Assert.AreSame(historyArray, rig.bag[AsoK.BAG_H_ID]);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_LAST_OWNER_SIGNAL]);
            Assert.AreEqual(AsoK.RAISE_QUEUE_CHANGED, rig.Commands(AsoK.CMD_RAISE)[0][0]);

            rig.Step(1.0);
            rig.rx[AsoK.I_HREV] = S(Other, 8);
            rig.rx[AsoK.I_HAUTH_ID] = Other;
            rig.rx[AsoK.I_HLAST_MEDIA_ID] = S(Other, 2);
            AsoRole.OnHistoryReceived(rig.bag);
            Assert.AreEqual(S(Other, 8), rig.bi[AsoK.I_HREV]);
            Assert.AreEqual(Other, rig.bi[AsoK.I_HAUTH_ID]);
            Assert.AreEqual(S(Other, 2), rig.bi[AsoK.I_HLAST_MEDIA_ID]);
            Assert.AreEqual(S(Other, 8), rig.bi[AsoK.I_APPLIED_HREV]);
            Assert.AreEqual(S(Other, 6), rig.bi[AsoK.I_QREV]);
            for (int i = AsoK.BAG_H_ID; i <= AsoK.BAG_H_SUBLANG; i++) Assert.AreSame(rxa[i - 4], rig.bag[i], "array " + i);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_LAST_OWNER_SIGNAL]);
            Assert.AreEqual(AsoK.RAISE_QUEUE_CHANGED, rig.Commands(AsoK.CMD_RAISE)[0][0]);
            Assert.AreEqual(0, rig.bi[AsoK.I_KNOWN_AUTH_ID], "only a core or a beat names an epoch");
        }

        [TestCase(AsoK.SYNC_QUEUE)]
        [TestCase(AsoK.SYNC_HISTORY)]
        public void Receive_AViewerIgnoresAQueueOrHistoryFromAPlayerWhoIsNotTheOwner(int which)
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            if (which == AsoK.SYNC_QUEUE) rig.ReceiveQueue(Third, S(Third, 6), 7);
            else rig.ReceiveHistory(Third, S(Third, 6), 7);
            Assert.AreEqual(0, rig.bi[AsoK.I_QREV]);
            Assert.AreEqual(0, rig.bi[AsoK.I_QPLAYING_ID]);
            Assert.AreEqual(0, rig.bi[AsoK.I_HREV]);
            Assert.AreEqual(0, rig.bi[AsoK.I_HLAST_MEDIA_ID]);
            Assert.AreEqual(rig.now + rig.cd[AsoK.CD_SYNC_CHECK_DELAY], rig.bd[AsoK.D_SYNC_CHECK_AT]);
        }

        [TestCase(AsoK.SYNC_CORE)]
        [TestCase(AsoK.SYNC_QUEUE)]
        [TestCase(AsoK.SYNC_HISTORY)]
        public void Receive_AWokenOwnerKeepsWhatItWroteAfterTheStateItIsGivenBack(int which)
        {
            AsoRoleRig rig = AsoRoleRig.Authority(Me, Me, Other);
            int slot = which == AsoK.SYNC_CORE ? AsoK.I_REV : which == AsoK.SYNC_QUEUE ? AsoK.I_QREV : AsoK.I_HREV;
            rig.Step(5.0, true);
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role);
            rig.bi[slot] = S(Me, 9);
            Receive(rig, which, S(Me, 8));
            Assert.AreEqual(S(Me, 9), rig.bi[slot], "its own write from before is no news");
            Receive(rig, which, S(Other, 8));
            Assert.AreEqual(S(Other, 8), rig.bi[slot], "another authority took over while it slept");
        }

        private static void Receive(AsoRoleRig rig, int which, int stamp)
        {
            int writer = stamp >> 20;
            if (which == AsoK.SYNC_CORE) rig.ReceiveCore(writer, S(writer, 1), stamp);
            else if (which == AsoK.SYNC_QUEUE) rig.ReceiveQueue(writer, stamp);
            else rig.ReceiveHistory(writer, stamp);
        }

        [Test]
        public void Receive_AMissingReceiveArrayKeepsTheOneInTheBag()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other);
            object grants = rig.bag[AsoK.BAG_GRANTS];
            object ids = rig.bag[AsoK.BAG_Q_ID];
            rig.ReceiveCore(Other, S(Other, 1), S(Other, 2));
            rig.ReceiveQueue(Other, S(Other, 3));
            Assert.AreSame(grants, rig.bag[AsoK.BAG_GRANTS]);
            Assert.AreSame(ids, rig.bag[AsoK.BAG_Q_ID]);
        }

        [Test]
        public void NoteEpoch_IsTrueOnceForEachNewEpoch()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other);
            Assert.IsTrue(AsoRole.NoteEpoch(rig.bag, Other, S(Other, 1)));
            Assert.AreEqual(Other, rig.bi[AsoK.I_KNOWN_AUTH_ID]);
            Assert.AreEqual(S(Other, 1), rig.bi[AsoK.I_KNOWN_AUTH_SEQ]);
            Assert.AreEqual(1, rig.Commands(AsoK.CMD_RAISE).Count);
            Assert.AreEqual(AsoK.T_REPORT, rig.Commands(AsoK.CMD_TIMER)[0][0], "the report is resent with jitter");
            Assert.IsFalse(AsoRole.NoteEpoch(rig.bag, Other, S(Other, 1)));
            Assert.IsTrue(AsoRole.NoteEpoch(rig.bag, Other, S(Other, 2)), "the same player, a new stamp");
            Assert.IsTrue(AsoRole.NoteEpoch(rig.bag, Third, S(Other, 2)), "the same stamp, another player");
            Assert.IsFalse(AsoRole.NoteEpoch(rig.bag, Third, S(Other, 2)));
            Assert.AreEqual(3, rig.Commands(AsoK.CMD_RAISE).Count);
        }

        // ---- heartbeat

        [Test]
        public void Beat_TheOwnersFullBeatIsASignalAnEpochAndAComparison()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other);
            rig.ReceiveAll(Other, S(Other, 1), S(Other, 2), S(Other, 3), S(Other, 4));
            rig.Step(3.0);
            AsoRole.OnBeat(rig.bag, Other, S(Other, 1), S(Other, 2), S(Other, 3), S(Other, 4));
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_LAST_OWNER_SIGNAL]);
            Assert.AreEqual(Other, rig.bi[AsoK.I_BEAT_AUTH_ID]);
            Assert.AreEqual(S(Other, 1), rig.bi[AsoK.I_BEAT_AUTH_SEQ]);
            Assert.AreEqual(S(Other, 2), rig.bi[AsoK.I_BEAT_REV]);
            Assert.AreEqual(S(Other, 3), rig.bi[AsoK.I_BEAT_QREV]);
            Assert.AreEqual(S(Other, 4), rig.bi[AsoK.I_BEAT_HREV]);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_SYNC_CHECK_AT], "every stamp matches");
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_HOLLOW_AT]);
            Assert.AreEqual(1, rig.bi[AsoK.I_HEARD_OTHERS]);
            Assert.AreEqual(0, rig.Commands(AsoK.CMD_SEND_ACK).Count);

            rig.Step(4.0);
            AsoRole.OnBeat(rig.bag, Other, S(Other, 5), S(Other, 2), S(Other, 3), S(Other, 4));
            Assert.AreEqual(S(Other, 5), rig.bi[AsoK.I_KNOWN_AUTH_SEQ], "a beat announces a new epoch");
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_SYNC_CHECK_AT]);
        }

        [TestCase(1, 0, 0)]
        [TestCase(0, 1, 0)]
        [TestCase(0, 0, 1)]
        public void Beat_AStampThatDiffersArmsTheSyncCheck(int dRev, int dQRev, int dHRev)
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other);
            rig.ReceiveAll(Other, S(Other, 1), S(Other, 2), S(Other, 3), S(Other, 4));
            rig.Step(3.0);
            AsoRole.OnBeat(rig.bag, Other, S(Other, 1), S(Other, 2 + 10 * dRev), S(Other, 3 + 10 * dQRev), S(Other, 4 + 10 * dHRev));
            double armed = rig.now + rig.cd[AsoK.CD_SYNC_CHECK_DELAY];
            Assert.AreEqual(armed, rig.bd[AsoK.D_SYNC_CHECK_AT]);
            rig.Step(1.0);
            AsoRole.OnBeat(rig.bag, Other, S(Other, 1), S(Other, 2 + 10 * dRev), S(Other, 3 + 10 * dQRev), S(Other, 4 + 10 * dHRev));
            Assert.AreEqual(armed, rig.bd[AsoK.D_SYNC_CHECK_AT], "the mismatch must persist from its first sighting");
        }

        [Test]
        public void Beat_TheOwnersHollowBeatSaysItHoldsNoState()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other);
            rig.Step(3.0);
            AsoRole.OnBeat(rig.bag, Other, 0, 0, 0, 0);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_HOLLOW_AT]);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_LAST_OWNER_SIGNAL]);
            Assert.AreEqual(0, rig.bi[AsoK.I_KNOWN_AUTH_ID]);
            Assert.AreEqual(0, rig.bi[AsoK.I_BEAT_AUTH_ID]);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_SYNC_CHECK_AT]);
            Assert.AreEqual(1, rig.bi[AsoK.I_HEARD_OTHERS]);
        }

        [Test]
        public void AHollowBeatChallengesNobody()
        {
            AsoRoleRig authority = AsoRoleRig.Authority(Me, Me, Other);
            int epoch = authority.bi[AsoK.I_AUTH_SEQ];
            double became = authority.bd[AsoK.D_BECAME_AT];
            for (int i = 0; i < 5; i++)
            {
                authority.Step(4.0);
                AsoRole.OnBeat(authority.bag, Other, 0, 0, 0, 0);
                Assert.AreEqual(AsoK.R_AUTHORITY, authority.Role);
            }
            Assert.AreEqual(epoch, authority.bi[AsoK.I_AUTH_SEQ]);
            Assert.AreEqual(became, authority.bd[AsoK.D_BECAME_AT]);
            Assert.AreEqual(0, authority.bi[AsoK.I_FOREIGN_SEEN]);
            Assert.AreEqual(0, authority.bi[AsoK.I_CHALLENGE_ID]);
            Assert.IsTrue(authority.Confirmed);

            AsoRoleRig viewer = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            AsoRole.OnBeat(viewer.bag, Third, 0, 0, 0, 0);
            Assert.AreEqual(AsoK.NO_TIME, viewer.bd[AsoK.D_HOLLOW_AT], "acted on only by clients for whom its sender is the owner");
            Assert.AreEqual(0, viewer.bi[AsoK.I_DENIED_ID]);
            Assert.AreEqual(0, viewer.Commands(AsoK.CMD_SEND_ACK).Count);
        }

        [Test]
        public void AStaleExOwnersRepeatedBeatCostsOneStepBackAndKeepsTheTallies()
        {
            AsoRoleRig rig = AsoRoleRig.Authority(Me, Me, Other, Third);
            double became = rig.bd[AsoK.D_BECAME_AT];
            int firstEpoch = rig.bi[AsoK.I_AUTH_SEQ];
            rig.ri[AsoK.RS_STRIDE + AsoK.RS_REQ_HIGH] = 4;
            rig.ri[AsoK.RS_STRIDE + AsoK.RS_TALLY_STATE] = AsoK.REP_READY;
            rig.Tick(0.0, 0.5);
            int stale = S(Other, 3);
            int resumedEpoch = 0;

            for (int beat = 0; beat < 15; beat++)
            {
                AsoRole.OnBeat(rig.bag, Other, stale, S(Other, 4), S(Other, 5), S(Other, 6));
                if (beat == 0)
                {
                    Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
                    Assert.AreEqual(AsoK.CLAIM_CHALLENGED, rig.bi[AsoK.I_CLAIM_REASON]);
                    Assert.AreEqual(Other, rig.bi[AsoK.I_CHALLENGE_ID]);
                    Assert.AreEqual(stale, rig.bi[AsoK.I_CHALLENGE_SEQ]);
                    rig.Run(0.5);
                    Assert.AreEqual(AsoK.R_CLAIM, rig.Role, "it steps back for CLAIM_CONFIRM");
                    rig.Run(0.5);
                    Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
                    resumedEpoch = rig.bi[AsoK.I_AUTH_SEQ];
                    Assert.AreNotEqual(firstEpoch, resumedEpoch, "a new epoch: clients resend their reports");
                    Assert.IsFalse(rig.Confirmed);
                    AsoRole.OnSyncPlease(rig.bag, Third, 0);
                    Assert.IsTrue(rig.Confirmed);
                    rig.Run(3.0);
                }
                else
                {
                    Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role, "beat " + beat);
                    rig.Run(4.0);
                }
            }
            Assert.AreEqual(resumedEpoch, rig.bi[AsoK.I_AUTH_SEQ]);
            Assert.AreEqual(became, rig.bd[AsoK.D_BECAME_AT], "the end and failure rules are not suspended");
            Assert.AreEqual(4, rig.ri[AsoK.RS_STRIDE + AsoK.RS_REQ_HIGH], "same dedupe table");
            Assert.AreEqual(AsoK.REP_READY, rig.ri[AsoK.RS_STRIDE + AsoK.RS_TALLY_STATE], "same tallies");
            Assert.IsTrue(rig.Confirmed);

            AsoRole.OnBeat(rig.bag, Other, S(Other, 9), S(Other, 4), S(Other, 5), S(Other, 6));
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role, "a new foreign epoch challenges once more");
        }

        [Test]
        public void AChallengedAuthorityThatAppliedForeignStateTakesOverAnew()
        {
            AsoRoleRig rig = AsoRoleRig.Authority(Me, Me, Other);
            rig.ri[AsoK.RS_STRIDE + AsoK.RS_REQ_HIGH] = 4;
            rig.Step(5.0);
            double became = rig.bd[AsoK.D_BECAME_AT];
            AsoRole.OnBeat(rig.bag, Other, S(Other, 3), S(Other, 4), S(Other, 5), S(Other, 6));
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
            rig.Step(0.5);
            rig.ReceiveCore(Other, S(Other, 3), S(Other, 4), S(Other, 7));
            Assert.AreEqual(1, rig.bi[AsoK.I_FOREIGN_APPLIED]);
            rig.Step(0.9);
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role, "the applied core restarted the claim");
            rig.Step(0.1);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.Greater(rig.bd[AsoK.D_BECAME_AT], became);
            Assert.AreEqual(0, rig.ri[AsoK.RS_STRIDE + AsoK.RS_REQ_HIGH]);
            Assert.AreEqual(S(Other, 7), rig.bi[AsoK.I_MEDIA_ID]);
            Assert.AreEqual(Me, rig.bi[AsoK.I_AUTH_ID]);
        }

        [Test]
        public void AViewerTellsAForeignAuthorityOncePerEpochThatItSeesAnotherOwner()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            rig.Step(3.0);
            AsoRole.OnBeat(rig.bag, Third, S(Third, 1), S(Third, 2), S(Third, 3), S(Third, 4));
            Assert.AreEqual(Third, rig.bi[AsoK.I_DENIED_ID]);
            Assert.AreEqual(S(Third, 1), rig.bi[AsoK.I_DENIED_SEQ]);
            Assert.AreEqual(100.0, rig.bd[AsoK.D_LAST_OWNER_SIGNAL], "no sign of the owner");
            Assert.AreEqual(0, rig.bi[AsoK.I_KNOWN_AUTH_ID]);
            Assert.AreEqual(0, rig.bi[AsoK.I_BEAT_AUTH_ID]);
            Assert.AreEqual(0, rig.bi[AsoK.I_FOREIGN_SEEN]);
            Assert.AreEqual(AsoK.R_VIEWER, rig.Role);
            CollectionAssert.AreEqual(new[] { Third, 0, AsoK.RES_NOT_OWNER }, rig.Commands(AsoK.CMD_SEND_ACK)[0]);
            Assert.AreEqual(1, rig.Commands(AsoK.CMD_SEND_ACK).Count);

            AsoRole.OnBeat(rig.bag, Third, S(Third, 1), S(Third, 2), S(Third, 3), S(Third, 4));
            Assert.AreEqual(1, rig.Commands(AsoK.CMD_SEND_ACK).Count, "once per foreign epoch");
            AsoRole.OnBeat(rig.bag, Third, S(Third, 8), S(Third, 2), S(Third, 3), S(Third, 4));
            Assert.AreEqual(S(Third, 8), rig.bi[AsoK.I_DENIED_SEQ]);
            Assert.AreEqual(2, rig.Commands(AsoK.CMD_SEND_ACK).Count);
            AsoRole.OnBeat(rig.bag, 11, S(Third, 8), 0, 0, 0);
            Assert.AreEqual(11, rig.bi[AsoK.I_DENIED_ID], "the same stamp from another player is another epoch");
        }

        [TestCase(AsoK.R_CLAIM)]
        [TestCase(AsoK.R_PASSIVE)]
        public void Beat_AnOwnerThatIsNotActingNotesAForeignAuthorityWithoutAChallenge(int role)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other);
            rig.HoldAll();
            rig.Step();
            rig.Step(0.5);
            rig.bi[AsoK.I_ROLE] = role;
            AsoRole.OnBeat(rig.bag, Other, S(Other, 1), S(Other, 2), S(Other, 3), S(Other, 4));
            Assert.AreEqual(role, rig.Role);
            Assert.AreEqual(1, rig.bi[AsoK.I_FOREIGN_SEEN]);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_PASSIVE_SINCE]);
            Assert.AreEqual(0, rig.bi[AsoK.I_CHALLENGE_ID]);
            Assert.AreEqual(0, rig.bi[AsoK.I_DENIED_ID]);
            Assert.AreEqual(0, rig.Commands(AsoK.CMD_SEND_ACK).Count);
        }

        // ---- anti-entropy

        [TestCase(0, 0, 0, 0, AsoK.SYNC_ALL)]
        [TestCase(1, 0, 0, 0, AsoK.SYNC_QUEUE | AsoK.SYNC_HISTORY)]
        [TestCase(1, 1, 0, 0, AsoK.SYNC_HISTORY)]
        [TestCase(1, 0, 1, 0, AsoK.SYNC_QUEUE)]
        [TestCase(0, 1, 1, 0, AsoK.SYNC_CORE)]
        [TestCase(1, 1, 1, 0, 0)]
        [TestCase(0, 0, 0, 1, 0)]
        public void AViewerAsksForEveryObjectItNeverApplied(int core, int queue, int history, int selfBoot, int mask)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Other;
            rig.Players(Me, Other);
            rig.bi[AsoK.I_CORE_EVER_RECEIVED] = core;
            rig.bi[AsoK.I_QUEUE_EVER_RECEIVED] = queue;
            rig.bi[AsoK.I_HISTORY_EVER_RECEIVED] = history;
            rig.bi[AsoK.I_SELF_BOOT] = selfBoot;
            rig.Step();
            rig.Step(2.0);
            AsoRole.AntiEntropy(rig.bag);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_LAST_SYNC_PLEASE], "not within 2 s of settling");

            rig.Step(0.1);
            AsoRole.AntiEntropy(rig.bag);
            if (mask == 0)
            {
                Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_LAST_SYNC_PLEASE]);
                Assert.AreEqual(0, rig.Commands(AsoK.CMD_SEND_SYNC_PLEASE).Count);
                return;
            }
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_LAST_SYNC_PLEASE]);
            Assert.AreEqual(mask, rig.Commands(AsoK.CMD_SEND_SYNC_PLEASE)[0][0]);

            double asked = rig.now;
            rig.Step(3.0);
            AsoRole.AntiEntropy(rig.bag);
            Assert.AreEqual(asked, rig.bd[AsoK.D_LAST_SYNC_PLEASE], "at most one request every 3 s");
            rig.Step(0.1);
            AsoRole.AntiEntropy(rig.bag);
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_LAST_SYNC_PLEASE]);
            Assert.AreEqual(1, rig.Commands(AsoK.CMD_SEND_SYNC_PLEASE).Count);
        }

        [Test]
        public void AntiEntropy_AnUnsettledClientAsksForNothing()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Other;
            rig.settled = false;
            rig.Players(Me, Other);
            rig.Run(20.0);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_LAST_SYNC_PLEASE]);
            rig.settled = true;
            rig.Step(0.1);
            rig.settled = false;
            rig.Run(20.0);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_LAST_SYNC_PLEASE], "the live bit, not only the latched time");
        }

        [TestCase(AsoK.R_CLAIM)]
        [TestCase(AsoK.R_PASSIVE)]
        [TestCase(AsoK.R_AUTHORITY)]
        public void AntiEntropy_RunsOnAViewerOnly(int role)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me, Other);
            rig.Step();
            rig.Step(10.0);
            rig.bi[AsoK.I_ROLE] = role;
            rig.bd[AsoK.D_SYNC_CHECK_AT] = rig.now - 1.0;
            AsoRole.AntiEntropy(rig.bag);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_LAST_SYNC_PLEASE]);
            Assert.AreEqual(rig.now - 1.0, rig.bd[AsoK.D_SYNC_CHECK_AT]);
        }

        [TestCase(0, 0, 0, 0)]
        [TestCase(1, 0, 0, AsoK.SYNC_CORE)]
        [TestCase(0, 1, 0, AsoK.SYNC_QUEUE)]
        [TestCase(0, 0, 1, AsoK.SYNC_HISTORY)]
        [TestCase(1, 1, 1, AsoK.SYNC_ALL)]
        public void AMismatchWithTheBeatThatPersistsIsRepaired(int dRev, int dQRev, int dHRev, int mask)
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other);
            rig.ReceiveAll(Other, S(Other, 1), S(Other, 2), S(Other, 3), S(Other, 4));
            rig.bi[AsoK.I_BEAT_AUTH_ID] = Other;
            rig.bi[AsoK.I_BEAT_AUTH_SEQ] = S(Other, 1);
            rig.bi[AsoK.I_BEAT_REV] = S(Other, 2 + 10 * dRev);
            rig.bi[AsoK.I_BEAT_QREV] = S(Other, 3 + 10 * dQRev);
            rig.bi[AsoK.I_BEAT_HREV] = S(Other, 4 + 10 * dHRev);
            rig.bd[AsoK.D_SYNC_CHECK_AT] = rig.now + 2.0;

            rig.Step(1.9);
            AsoRole.AntiEntropy(rig.bag);
            Assert.AreEqual(100.0 + 2.0, rig.bd[AsoK.D_SYNC_CHECK_AT], "not due yet");
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_LAST_SYNC_PLEASE]);

            rig.Step(0.1);
            AsoRole.AntiEntropy(rig.bag);
            if (mask == 0)
            {
                Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_SYNC_CHECK_AT], "the object arrived in the meantime");
                Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_LAST_SYNC_PLEASE]);
                Assert.AreEqual(0, rig.Commands(AsoK.CMD_SEND_SYNC_PLEASE).Count);
                return;
            }
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_LAST_SYNC_PLEASE]);
            Assert.AreEqual(rig.now + rig.cd[AsoK.CD_SYNC_PLEASE_MIN] + 1.0, rig.bd[AsoK.D_SYNC_CHECK_AT], "and it looks again");
            Assert.AreEqual(1, rig.Commands(AsoK.CMD_SEND_SYNC_PLEASE).Count);
            Assert.AreEqual(mask, rig.Commands(AsoK.CMD_SEND_SYNC_PLEASE)[0][0]);
        }

        [Test]
        public void AntiEntropy_WithoutABeatThereIsNothingToCompare()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other);
            rig.bi[AsoK.I_APPLIED_REV] = S(Other, 2);
            rig.bd[AsoK.D_SYNC_CHECK_AT] = rig.now;
            AsoRole.AntiEntropy(rig.bag);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_SYNC_CHECK_AT]);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_LAST_SYNC_PLEASE]);
        }

        [Test]
        public void AViewerThatMissedASerialisationGetsItAgain()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other);
            rig.ReceiveAll(Other, S(Other, 1), S(Other, 2), S(Other, 3), S(Other, 4));
            rig.Tick(0.0, 0.5);
            rig.Run(1.0);
            AsoRole.OnBeat(rig.bag, Other, S(Other, 1), S(Other, 2), S(Other, 9), S(Other, 4));
            double beatAt = rig.now;
            rig.Run(1.5);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_LAST_SYNC_PLEASE]);
            rig.Run(0.5);
            Assert.AreEqual(beatAt + 2.0, rig.bd[AsoK.D_LAST_SYNC_PLEASE]);
            rig.ReceiveQueue(Other, S(Other, 9));
            rig.Run(10.0);
            Assert.AreEqual(beatAt + 2.0, rig.bd[AsoK.D_LAST_SYNC_PLEASE], "repaired: nothing more is asked");
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_SYNC_CHECK_AT]);
        }

        [Test]
        public void AWriteOfItsOwnThatReplacedACopyIsRepairedLikeAMissedOne()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other);
            rig.ReceiveAll(Other, S(Other, 1), S(Other, 2), S(Other, 3), S(Other, 4));
            AsoRole.OnBeat(rig.bag, Other, S(Other, 1), S(Other, 2), S(Other, 3), S(Other, 4));
            rig.owner = Me;
            rig.Run(5.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            rig.owner = Other;
            rig.Step();
            rig.ReceiveCore(Other, S(Other, 5), S(Other, 6));
            AsoRole.OnBeat(rig.bag, Other, S(Other, 5), S(Other, 6), S(Other, 3), S(Other, 4));
            int asked = 0;
            for (int i = 0; i < 6; i++)
            {
                rig.Tick();
                foreach (int[] ask in rig.Commands(AsoK.CMD_SEND_SYNC_PLEASE)) asked |= ask[0];
            }
            Assert.AreEqual(AsoK.SYNC_QUEUE | AsoK.SYNC_HISTORY, asked);
        }

        [Test]
        public void SyncPlease_IsServedByAnAuthorityOnly()
        {
            foreach (int role in new[] { AsoK.R_VIEWER, AsoK.R_CLAIM, AsoK.R_PASSIVE })
            {
                AsoRoleRig idle = new AsoRoleRig(Me);
                idle.bi[AsoK.I_ROLE] = role;
                AsoRole.OnSyncPlease(idle.bag, Other, AsoK.SYNC_ALL);
                Assert.AreEqual(0, idle.bi[AsoK.I_SYNC_MASK]);
                Assert.IsFalse(idle.Confirmed);
            }
            AsoRoleRig rig = AsoRoleRig.Authority(Me, Me, Other);
            rig.bi[AsoK.I_SYNC_MASK] = 0;
            AsoRole.OnSyncPlease(rig.bag, Other, AsoK.SYNC_QUEUE);
            AsoRole.OnSyncPlease(rig.bag, Third, AsoK.SYNC_CORE | 0x7F00);
            Assert.AreEqual(AsoK.SYNC_QUEUE | AsoK.SYNC_CORE, rig.bi[AsoK.I_SYNC_MASK], "never dropped, and only the three known bits");
        }

        // ---- holding state

        [TestCase(false, 1, 1, 1, 0, false)]
        [TestCase(true, 0, 0, 0, 0, false)]
        [TestCase(true, 0, 1, 1, 0, false)]
        [TestCase(true, 1, 1, 1, 0, true)]
        [TestCase(true, 0, 0, 0, 1, true)]
        [TestCase(true, 1, 0, 0, 1, true)]
        [TestCase(true, 1, 0, 1, 0, false)]
        [TestCase(true, 1, 1, 0, 0, false)]
        public void HasStateNeedsASettledNetworkAndAllThreeObjects(bool settled, int core, int queue, int history, int selfBoot, bool expected)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Other;
            rig.settled = settled;
            rig.Players(Me, Other);
            rig.bi[AsoK.I_CORE_EVER_RECEIVED] = core;
            rig.bi[AsoK.I_QUEUE_EVER_RECEIVED] = queue;
            rig.bi[AsoK.I_HISTORY_EVER_RECEIVED] = history;
            rig.bi[AsoK.I_SELF_BOOT] = selfBoot;
            rig.Tick();
            Assert.AreEqual(expected, AsoRole.HasState(rig.bag));
            Assert.AreEqual(expected ? 1 : 0, rig.bi[AsoK.I_HAS_STATE]);
            Assert.AreEqual(core != 0 || selfBoot != 0, AsoRole.HasCore(rig.bag));
        }

        [Test]
        public void Doubt_StartsOnceAndEndsWhenTheCopyIsWhole()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Other;
            rig.Players(Me, Other);
            rig.Step();
            AsoRole.Doubt(rig.bag);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_DOUBT_SINCE], "without a core there is nothing to doubt");
            rig.bi[AsoK.I_CORE_EVER_RECEIVED] = 1;
            rig.Step(1.0);
            AsoRole.Doubt(rig.bag);
            Assert.AreEqual(101.0, rig.bd[AsoK.D_DOUBT_SINCE]);
            rig.Step(1.0);
            AsoRole.Doubt(rig.bag);
            Assert.AreEqual(101.0, rig.bd[AsoK.D_DOUBT_SINCE]);
            rig.HoldAll();
            AsoRole.Doubt(rig.bag);
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_DOUBT_SINCE]);
        }

        [Test]
        public void AClientThatKnowsItIsBehindTheLastBeatDoesNotHoldState()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            rig.ReceiveAll(Other, S(Other, 1), S(Other, 2), S(Other, 3), S(Other, 4));
            AsoRole.OnBeat(rig.bag, Other, S(Other, 1), S(Other, 2), S(Other, 3), S(Other, 4));
            rig.Tick();
            Assert.IsTrue(AsoRole.HasState(rig.bag));

            AsoRole.OnBeat(rig.bag, Other, S(Other, 1), S(Other, 2), S(Other, 30), S(Other, 4));
            Assert.IsFalse(AsoRole.HasState(rig.bag), "at once, not at the next tick");
            rig.Tick();
            Assert.AreEqual(rig.now, rig.bd[AsoK.D_DOUBT_SINCE]);

            rig.owner = Me;
            rig.Run(10.0);
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role, "the authority left before its queue arrived here: wait for a client with a full copy");
            Assert.AreEqual(AsoK.PASSIVE_NO_STATE, rig.bi[AsoK.I_PASSIVE_REASON]);

            rig.ReceiveQueue(Other, S(Other, 30));
            rig.Tick();
            Assert.IsTrue(AsoRole.HasState(rig.bag));
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_DOUBT_SINCE]);
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
        }

        [Test]
        public void ADoubtThatBeginsBetweenTwoTicksDoesNotInheritTheWaitOfTheOneBefore()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            rig.ReceiveAll(Other, S(Other, 1), S(Other, 2), S(Other, 3), S(Other, 4));
            AsoRole.OnBeat(rig.bag, Other, S(Other, 1), S(Other, 2), S(Other, 3), S(Other, 5));
            rig.Tick();
            rig.Run(rig.cd[AsoK.CD_PARTIAL_FALLBACK] - 0.6);
            Assert.IsFalse(AsoRole.HasState(rig.bag));

            // The beat of a new epoch, then its core and its queue, but not its history.
            rig.Step(0.1);
            AsoRole.OnBeat(rig.bag, Other, S(Other, 6), S(Other, 7), S(Other, 8), S(Other, 9));
            rig.Step(0.1);
            Assert.IsTrue(AsoRole.HasState(rig.bag));
            rig.ReceiveCore(Other, S(Other, 6), S(Other, 7));
            rig.ReceiveQueue(Other, S(Other, 8));
            rig.Tick(0.5);
            Assert.IsFalse(AsoRole.HasState(rig.bag), "this copy has been behind for a moment only");
        }

        [Test]
        public void ABeatOfAnEpochThisClientHasNotAppliedIsNoReasonForDoubt()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            rig.ReceiveAll(Other, S(Other, 1), S(Other, 2), S(Other, 3), S(Other, 4));
            AsoRole.OnBeat(rig.bag, Other, S(Other, 7), S(Other, 8), S(Other, 9), S(Other, 10));
            rig.Tick();
            Assert.IsTrue(AsoRole.HasState(rig.bag), "AntiEntropy asks for the objects; the copy is not known to be behind its own epoch");
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_DOUBT_SINCE]);
            Assert.AreNotEqual(AsoK.NO_TIME, rig.bd[AsoK.D_SYNC_CHECK_AT]);
        }

        [TestCase(15.9, 2, false)]
        [TestCase(16.0, 2, true)]
        [TestCase(0.0, 1, true)]
        public void ACopyInDoubtCountsAfterPartialFallbackOrWhenAlone(double doubtFor, int active, bool expected)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Other;
            rig.Roster(Me, 0, Other, active == 2 ? 0 : AsoK.RF_SUSPENDED);
            rig.bi[AsoK.I_CORE_EVER_RECEIVED] = 1;
            rig.Step();
            AsoRole.Doubt(rig.bag);
            rig.Step(doubtFor);
            Assert.AreEqual(expected, AsoRole.HasState(rig.bag));
        }

        [TestCase(5.0, true, new[] { 5, 0, 7, 0 }, 0, 0, true)]
        [TestCase(4.9, true, new[] { 5, 0, 7, 0 }, 0, 0, false)]
        [TestCase(60.0, true, new[] { 3, 0, 5, 0 }, 0, 0, false)]
        [TestCase(60.0, true, new[] { 3, AsoK.RF_SUSPENDED, 5, 0 }, 0, 0, true)]
        [TestCase(60.0, true, new[] { 7, 0, 9, 0 }, 0, 0, false)]
        [TestCase(60.0, true, new int[0], 0, 0, false)]
        [TestCase(60.0, false, new[] { 5, 0 }, 0, 0, false)]
        [TestCase(60.0, true, new[] { 5, 0 }, 1, 0, false)]
        [TestCase(60.0, true, new[] { 5, 0 }, 0, 1, false)]
        [TestCase(60.0, true, new[] { 5, 0 }, 0, 0, true)]
        public void BootCheck_TheLowestAwakeIdStartsAFreshInstance(double settledFor, bool settledNow, int[] roster, int queueEver, int historyEver, bool boots)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Other;
            rig.Step();
            rig.Roster(roster);
            rig.bi[AsoK.I_QUEUE_EVER_RECEIVED] = queueEver;
            rig.bi[AsoK.I_HISTORY_EVER_RECEIVED] = historyEver;
            rig.settled = settledNow;
            rig.Step(settledFor);
            AsoRole.BootCheck(rig.bag);
            Assert.AreEqual(boots ? 1 : 0, rig.bi[AsoK.I_SELF_BOOT]);
            Assert.AreEqual(boots, AsoRole.HasCore(rig.bag));
            Assert.AreEqual(boots, AsoRole.HasState(rig.bag));
        }

        [TestCase(Me, AsoK.R_AUTHORITY)]
        [TestCase(Other, AsoK.R_VIEWER)]
        public void BootCheck_AnOwnerWithoutACoreThatNobodyReplacesStartsWithWhatItHolds(int owner, int role)
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = owner;
            rig.Players(Me, Other);
            rig.ReceiveQueue(Other, S(Other, 3), 7);
            rig.Run(rig.cd[AsoK.CD_PARTIAL_FALLBACK] - 1.0);
            Assert.AreEqual(0, rig.bi[AsoK.I_SELF_BOOT], "a client that holds the state may still take over");
            rig.Run(20.0);
            Assert.AreEqual(role == AsoK.R_AUTHORITY ? 1 : 0, rig.bi[AsoK.I_SELF_BOOT]);
            Assert.AreEqual(role, rig.Role);
        }

        [Test]
        public void BootCheck_AClientThatHoldsACoreBootsNothing()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.owner = Other;
            rig.Players(Me);
            rig.bi[AsoK.I_CORE_EVER_RECEIVED] = 1;
            rig.Run(30.0);
            Assert.AreEqual(0, rig.bi[AsoK.I_SELF_BOOT]);
        }

        [Test]
        public void FreshInstance_TheFirstPlayerBootsClaimsAndRunsAutoplayOnce()
        {
            AsoRoleRig rig = new AsoRoleRig(Me);
            rig.Players(Me);
            rig.Tick(0.0, 2.0);
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role);
            rig.Run(4.0, 2.0);
            Assert.AreEqual(AsoK.R_PASSIVE, rig.Role);
            Assert.AreEqual(0, rig.bi[AsoK.I_FLAGS] & AsoK.F_BOOTED);
            rig.Run(2.0, 2.0);
            Assert.AreEqual(1, rig.bi[AsoK.I_SELF_BOOT]);
            rig.Run(4.0, 2.0);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.IsTrue(rig.Confirmed);
            Assert.AreEqual(AsoK.F_BOOTED, rig.bi[AsoK.I_FLAGS] & AsoK.F_BOOTED);
            Assert.AreEqual(Me, rig.bi[AsoK.I_AUTH_ID]);
        }

        // ---- state applied after a heartbeat

        private static AsoRoleRig InSync()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, 2, 2, Me, Other);
            rig.ReceiveAll(2, S(2, 1), S(2, 2), S(2, 3), S(2, 4));
            AsoRole.OnBeat(rig.bag, 2, S(2, 1), S(2, 2), S(2, 3), S(2, 4));
            rig.Tick(0.0, 0.25);
            Assert.IsTrue(AsoRole.HasState(rig.bag));
            return rig;
        }

        private static void ReceiveNewer(AsoRoleRig rig, int which, int stamp)
        {
            if (which == AsoK.SYNC_CORE) rig.ReceiveCore(2, S(2, 1), stamp);
            else if (which == AsoK.SYNC_QUEUE) rig.ReceiveQueue(2, stamp);
            else rig.ReceiveHistory(2, stamp);
        }

        [TestCase(AsoK.SYNC_CORE)]
        [TestCase(AsoK.SYNC_QUEUE)]
        [TestCase(AsoK.SYNC_HISTORY)]
        public void AWriteAppliedAfterTheLastBeatLeavesNoDoubt(int which)
        {
            AsoRoleRig rig = InSync();
            rig.Step(0.25);
            ReceiveNewer(rig, which, S(2, 9));
            Assert.IsTrue(AsoRole.HasState(rig.bag), "this client is ahead of the beat, not behind it");

            rig.owner = Me;
            rig.Players(Me, Other);
            rig.Step();
            Assert.AreEqual(AsoK.R_CLAIM, rig.Role);
            rig.Run(rig.cd[AsoK.CD_CLAIM_CONFIRM], 0.25);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role, "the owner left before its next beat: no wait for PARTIAL_FALLBACK");
            Assert.AreEqual(AsoK.NO_TIME, rig.bd[AsoK.D_DOUBT_SINCE]);
        }

        [TestCase(AsoK.SYNC_CORE)]
        [TestCase(AsoK.SYNC_QUEUE)]
        [TestCase(AsoK.SYNC_HISTORY)]
        public void ABeatThatNamesANewerStampStillRaisesDoubt(int which)
        {
            AsoRoleRig rig = InSync();
            rig.Step(0.25);
            ReceiveNewer(rig, which, S(2, 9));
            int rev = which == AsoK.SYNC_CORE ? S(2, 12) : S(2, 9);
            int qRev = which == AsoK.SYNC_QUEUE ? S(2, 12) : which == AsoK.SYNC_CORE ? S(2, 3) : S(2, 3);
            int hRev = which == AsoK.SYNC_HISTORY ? S(2, 12) : S(2, 4);
            if (which != AsoK.SYNC_CORE) rev = S(2, 2);
            AsoRole.OnBeat(rig.bag, 2, S(2, 1), rev, qRev, hRev);
            Assert.IsFalse(AsoRole.HasState(rig.bag));
            Assert.AreEqual(rig.now + rig.cd[AsoK.CD_SYNC_CHECK_DELAY], rig.bd[AsoK.D_SYNC_CHECK_AT]);
        }

        [TestCase(AsoK.SYNC_CORE)]
        [TestCase(AsoK.SYNC_QUEUE)]
        [TestCase(AsoK.SYNC_HISTORY)]
        public void AnOlderWriteThatArrivesAfterTheBeatDoesNotAnswerIt(int which)
        {
            AsoRoleRig rig = InSync();
            rig.Step(0.25);
            AsoRole.OnBeat(rig.bag, 2, S(2, 1),
                which == AsoK.SYNC_CORE ? S(2, 12) : S(2, 2),
                which == AsoK.SYNC_QUEUE ? S(2, 12) : S(2, 3),
                which == AsoK.SYNC_HISTORY ? S(2, 12) : S(2, 4));
            Assert.IsFalse(AsoRole.HasState(rig.bag));
            ReceiveNewer(rig, which, S(2, 9));
            Assert.IsFalse(AsoRole.HasState(rig.bag), "the beat named a later write than this one");
            ReceiveNewer(rig, which, S(2, 12));
            Assert.IsTrue(AsoRole.HasState(rig.bag));
        }

        [Test]
        public void AWriteOfAnotherEpochDoesNotTouchTheStoredBeat()
        {
            AsoRoleRig rig = InSync();
            rig.Step(0.25);
            rig.ReceiveCore(2, S(2, 20), S(2, 21));
            Assert.AreEqual(S(2, 2), rig.bi[AsoK.I_BEAT_REV]);
            Assert.AreEqual(S(2, 1), rig.bi[AsoK.I_BEAT_AUTH_SEQ]);
            Assert.IsTrue(AsoRole.HasState(rig.bag), "a beat of an older epoch says nothing about this core");
        }

        // ---- forced re-apply on a new epoch (I1)

        [Test]
        public void ACoreOfANewEpochIsForcedAlsoWhenItsBeatCameFirst()
        {
            AsoRoleRig rig = InSync();
            Assert.AreEqual(1, rig.bi[AsoK.I_CORE_FORCED]);
            rig.Step(0.25);
            rig.ReceiveCore(2, S(2, 1), S(2, 9));
            Assert.AreEqual(0, rig.bi[AsoK.I_CORE_FORCED], "the same epoch");

            rig.owner = Other;
            rig.Step(0.25);
            AsoRole.OnBeat(rig.bag, Other, S(Other, 30), S(Other, 31), S(2, 3), S(2, 4));
            Assert.AreEqual(S(Other, 30), rig.bi[AsoK.I_KNOWN_AUTH_SEQ], "the beat made the epoch known");
            rig.ReceiveCore(Other, S(Other, 30), S(Other, 31));
            Assert.AreEqual(1, rig.bi[AsoK.I_CORE_FORCED], "a takeover keeps discSeq, so only the flag re-applies the anchor");
            rig.ReceiveCore(Other, S(Other, 30), S(Other, 32));
            Assert.AreEqual(0, rig.bi[AsoK.I_CORE_FORCED]);
        }

        [Test]
        public void ACoreOfANewEpochIsForcedWhenItComesBeforeItsBeat()
        {
            AsoRoleRig rig = InSync();
            rig.owner = Other;
            rig.Step(0.25);
            rig.ReceiveCore(Other, S(Other, 30), S(Other, 31));
            Assert.AreEqual(1, rig.bi[AsoK.I_CORE_FORCED]);
            AsoRole.OnBeat(rig.bag, Other, S(Other, 30), S(Other, 31), S(2, 3), S(2, 4));
            rig.ReceiveCore(Other, S(Other, 30), S(Other, 32));
            Assert.AreEqual(0, rig.bi[AsoK.I_CORE_FORCED]);
        }

        // ---- commands: one test per kind

        [Test]
        public void Commands_ATakeoverAsksForTheOwnership()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Third);
            rig.Tick(0.0, 0.25);
            rig.Run(rig.cd[AsoK.CD_OWNER_MISSING_HOLD] - 0.25, 0.25);
            Assert.AreEqual(0, rig.Commands(AsoK.CMD_TAKE_OWNERSHIP).Count);
            rig.Tick(0.25, 0.25);
            Assert.AreEqual(1, rig.Commands(AsoK.CMD_TAKE_OWNERSHIP).Count);
            rig.Tick(0.25, 0.25);
            Assert.AreEqual(0, rig.Commands(AsoK.CMD_TAKE_OWNERSHIP).Count, "once, then the rest of three staggers");
        }

        [Test]
        public void Commands_ANewAuthoritySendsOneFullBeatAndRaisesTheChange()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other);
            rig.owner = Me;
            rig.Step();
            CollectionAssert.AreEqual(new[] { AsoK.RAISE_AUTHORITY_CHANGED, 0, 0 }, rig.Commands(AsoK.CMD_RAISE)[0]);
            Assert.AreEqual(0, rig.Commands(AsoK.CMD_SEND_BEAT).Count, "a claim is silent");
            rig.Step(rig.cd[AsoK.CD_CLAIM_CONFIRM]);
            Assert.AreEqual(AsoK.R_AUTHORITY, rig.Role);
            Assert.AreEqual(1, rig.Commands(AsoK.CMD_SEND_BEAT).Count);
            Assert.AreEqual(1, rig.Commands(AsoK.CMD_SEND_BEAT)[0][0]);
            rig.Step(0.25);
            Assert.AreEqual(0, rig.Commands(AsoK.CMD_SEND_BEAT).Count);
        }

        [Test]
        public void Commands_V18_AViewerAnswersAForeignBeatWithNotOwnerOncePerEpoch()
        {
            AsoRoleRig rig = AsoRoleRig.Viewer(Me, Other, Me, Other, Third);
            AsoRole.OnBeat(rig.bag, Third, S(Third, 1), 0, 0, 0);
            AsoRole.OnBeat(rig.bag, Third, S(Third, 1), 0, 0, 0);
            Assert.AreEqual(1, rig.Commands(AsoK.CMD_SEND_ACK).Count);
            CollectionAssert.AreEqual(new[] { Third, 0, AsoK.RES_NOT_OWNER }, rig.Commands(AsoK.CMD_SEND_ACK)[0]);
            AsoRole.OnBeat(rig.bag, Other, S(Other, 1), 0, 0, 0);
            Assert.AreEqual(1, rig.Commands(AsoK.CMD_SEND_ACK).Count, "the owner's beat is not answered");
        }

        [Test]
        public void Commands_AViewerThatIsBehindAsksForExactlyWhatItLacks()
        {
            AsoRoleRig rig = InSync();
            rig.Step(0.25);
            AsoRole.OnBeat(rig.bag, 2, S(2, 1), S(2, 2), S(2, 12), S(2, 4));
            rig.Run(rig.cd[AsoK.CD_SYNC_CHECK_DELAY] - 0.25, 0.25);
            Assert.AreEqual(0, rig.Commands(AsoK.CMD_SEND_SYNC_PLEASE).Count);
            rig.Tick(0.25, 0.25);
            CollectionAssert.AreEqual(new[] { AsoK.SYNC_QUEUE, 0, 0 }, rig.Commands(AsoK.CMD_SEND_SYNC_PLEASE)[0]);
            Assert.AreEqual(1, rig.Commands(AsoK.CMD_SEND_SYNC_PLEASE).Count);
        }

        [Test]
        public void Commands_AnAppliedQueueOrHistoryRaisesQueueChanged()
        {
            AsoRoleRig rig = InSync();
            rig.Step(0.25);
            rig.ReceiveQueue(2, S(2, 9));
            CollectionAssert.AreEqual(new[] { AsoK.RAISE_QUEUE_CHANGED, 0, 0 }, rig.Commands(AsoK.CMD_RAISE)[0]);
            rig.Step(0.25);
            rig.ReceiveHistory(2, S(2, 10));
            CollectionAssert.AreEqual(new[] { AsoK.RAISE_QUEUE_CHANGED, 0, 0 }, rig.Commands(AsoK.CMD_RAISE)[0]);
            rig.Step(0.25);
            rig.ReceiveQueue(Third, S(Third, 11));
            Assert.AreEqual(0, rig.Commands(AsoK.CMD_RAISE).Count, "not applied: not the owner's");
        }
    }
}
