using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoSchedCoreTests
    {
        private const double I = AsoSchedCore.INTERVAL;
        private const int USER = AsoK.PRIO_USER;
        private const int ACTIVE = AsoK.PRIO_ACTIVE;
        private const int RETRY = AsoK.PRIO_RETRY;
        private const int BACKGROUND = AsoK.PRIO_BACKGROUND;
        private const int UNITY = AsoK.BACKEND_UNITY;
        private const int AVPRO = AsoK.BACKEND_AVPRO;

        private static object[] New()
        {
            object[] sched = new object[AsoSchedCore.S_COUNT];
            AsoSchedCore.Init(sched);
            return sched;
        }

        private static double D(object[] sched, int index)
        {
            return ((double[])sched[AsoSchedCore.S_D])[index];
        }

        private static int N(object[] sched, int index)
        {
            return ((int[])sched[AsoSchedCore.S_I])[index];
        }

        private static double PumpAt(object[] sched)
        {
            return D(sched, AsoSchedCore.SD_NEXT_PUMP_AT);
        }

        private static int Client(object[] sched, int index)
        {
            return index < 0 ? -1 : ((int[])sched[AsoSchedCore.S_CLIENT])[index];
        }

        private static int Key(object[] sched, int index)
        {
            return index < 0 ? -1 : ((int[])sched[AsoSchedCore.S_KEY])[index];
        }

        private static void Ask(object[] sched, double now, int client, int prio)
        {
            AsoSchedCore.Request(sched, now, client, AVPRO, prio, 0.0, client, false, 0.0, false);
        }

        // Runs the pump the way the shell does: at the time the state names, until nothing is waiting.
        private static int[] Drain(object[] sched, double from, double[] times)
        {
            int[] order = new int[AsoSchedCore.TABLE];
            int count = 0;
            double now = from;
            while (N(sched, AsoSchedCore.SI_PENDING) > 0)
            {
                Assert.AreNotEqual(AsoSchedCore.NONE, PumpAt(sched));
                if (PumpAt(sched) > now) now = PumpAt(sched);
                int granted = AsoSchedCore.Pump(sched, now);
                Assert.GreaterOrEqual(granted, 0, "a pump at the scheduled time grants");
                if (times != null) times[count] = now;
                order[count++] = Client(sched, granted);
            }
            int[] result = new int[count];
            System.Array.Copy(order, result, count);
            return result;
        }

        [Test]
        public void Init_AllocatesEveryColumnAndStartsIdle()
        {
            object[] sched = New();
            for (int i = 0; i < AsoSchedCore.S_COUNT; i++) Assert.IsNotNull(sched[i], "column " + i);
            Assert.AreEqual(0, N(sched, AsoSchedCore.SI_PENDING));
            Assert.AreEqual(AsoSchedCore.NONE, PumpAt(sched));
            Assert.AreEqual(AsoK.DEF_LOAD_DEBOUNCE, D(sched, AsoSchedCore.SD_DEBOUNCE));
            Assert.AreEqual(AsoK.DEF_LOAD_TIMEOUT, D(sched, AsoSchedCore.SD_LOAD_TIMEOUT));
            Assert.AreEqual(0.0, AsoSchedCore.PeekDelay(sched, 3.0));
            Assert.AreEqual(-1, AsoSchedCore.Pump(sched, 3.0));
            Assert.AreEqual(AsoSchedCore.NONE, PumpAt(sched));
        }

        [Test]
        public void Request_A7_MediaChangeIsGrantedOnlyAfterTheDebounce()
        {
            object[] sched = New();
            Ask(sched, 10.0, 1, ACTIVE);
            Assert.AreEqual(10.3, PumpAt(sched), 1e-9);
            Assert.AreEqual(-1, AsoSchedCore.Pump(sched, 10.0));
            Assert.AreEqual(-1, AsoSchedCore.Pump(sched, 10.29));
            Assert.AreEqual(10.3, PumpAt(sched), 1e-9);
            int granted = AsoSchedCore.Pump(sched, PumpAt(sched));
            Assert.AreEqual(1, Client(sched, granted));
            Assert.AreEqual(AVPRO, Key(sched, granted));
            Assert.AreEqual(0, N(sched, AsoSchedCore.SI_PENDING));
            Assert.AreEqual(AsoSchedCore.NONE, PumpAt(sched));
        }

        [Test]
        public void Request_A7_TheLatestRequestReplacesThePendingOneAndSpendsOneSlot()
        {
            object[] sched = New();
            AsoSchedCore.Request(sched, 10.0, 1, AVPRO, ACTIVE, 0.0, 111, false, 0.0, false);
            AsoSchedCore.Request(sched, 10.2, 1, AVPRO, ACTIVE, 0.0, 222, false, 0.0, false);
            Assert.AreEqual(1, N(sched, AsoSchedCore.SI_PENDING));
            Assert.AreEqual(-1, AsoSchedCore.Pump(sched, 10.3), "the debounce restarts with the newer request");
            Assert.AreEqual(10.5, PumpAt(sched), 1e-9);
            int granted = AsoSchedCore.Pump(sched, 10.5);
            Assert.AreEqual(222, ((int[])sched[AsoSchedCore.S_HASH])[granted]);
            Assert.AreEqual(-1, AsoSchedCore.Pump(sched, 30.0));
            Assert.AreEqual(15.75, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9);
        }

        [TestCase(USER, false, 0.0, 10.0)]
        [TestCase(ACTIVE, false, 0.0, 10.3)]
        [TestCase(BACKGROUND, false, 0.0, 10.3)]
        [TestCase(RETRY, true, 0.0, 10.0)]
        [TestCase(ACTIVE, true, 0.0, 10.0)]
        [TestCase(USER, false, 2.0, 12.0)]
        [TestCase(ACTIVE, false, 2.0, 12.0)]
        [TestCase(ACTIVE, false, 0.1, 10.3)]
        [TestCase(RETRY, true, 4.5, 14.5)]
        [TestCase(ACTIVE, false, -3.0, 10.3)]
        [TestCase(USER, false, double.NaN, 10.0)]
        [TestCase(USER, false, double.PositiveInfinity, 10.0)]
        public void Request_EligibleFromDebounceAndNotBefore(int prio, bool isRetry, double notBefore, double expected)
        {
            object[] sched = New();
            AsoSchedCore.Request(sched, 10.0, 1, UNITY, prio, 0.0, 5, isRetry, notBefore, false);
            Assert.AreEqual(expected, PumpAt(sched), 1e-9);
            if (expected > 10.0) Assert.AreEqual(-1, AsoSchedCore.Pump(sched, expected - 0.01));
            Assert.GreaterOrEqual(AsoSchedCore.Pump(sched, PumpAt(sched)), 0);
        }

        [Test]
        public void Pump_I6_NoTwoGrantsWithinTheInterval()
        {
            object[] sched = New();
            for (int client = 1; client <= 7; client++) Ask(sched, 0.0, client, ACTIVE);
            double[] times = new double[AsoSchedCore.TABLE];
            int[] order = Drain(sched, 0.0, times);
            Assert.AreEqual(7, order.Length);
            for (int i = 1; i < order.Length; i++) Assert.GreaterOrEqual(times[i] - times[i - 1], 5.0, "grant " + i);
            Assert.AreEqual(0.3 + 6 * I, times[6], 1e-9);
        }

        [Test]
        public void Pump_BeforeTheNextSlot_GrantsNothingAndSchedulesItself()
        {
            object[] sched = New();
            Ask(sched, 0.0, 1, USER);
            Ask(sched, 0.0, 2, USER);
            Assert.AreEqual(1, Client(sched, AsoSchedCore.Pump(sched, 0.0)));
            Assert.AreEqual(I, PumpAt(sched), 1e-9);
            Assert.AreEqual(-1, AsoSchedCore.Pump(sched, 5.0));
            Assert.AreEqual(I, PumpAt(sched), 1e-9);
            Assert.AreEqual(2, Client(sched, AsoSchedCore.Pump(sched, I)));
            Assert.AreEqual(AsoSchedCore.NONE, PumpAt(sched), "the pump does not run while the table is empty");
        }

        [Test]
        public void Pump_PicksByPriorityThenSortKeyThenAge()
        {
            object[] sched = New();
            AsoSchedCore.Request(sched, 0.0, 1, AVPRO, BACKGROUND, 40.0, 1, false, 0.0, false);
            AsoSchedCore.Request(sched, 0.1, 2, AVPRO, RETRY, 0.0, 2, true, 0.0, false);
            AsoSchedCore.Request(sched, 0.2, 3, AVPRO, ACTIVE, 9.0, 3, false, 0.0, false);
            AsoSchedCore.Request(sched, 0.3, 4, AVPRO, ACTIVE, 2.0, 4, false, 0.0, false);
            AsoSchedCore.Request(sched, 0.4, 5, AVPRO, ACTIVE, 2.0, 5, false, 0.0, false);
            AsoSchedCore.Request(sched, 0.5, 6, AVPRO, USER, 99.0, 6, false, 0.0, false);
            AsoSchedCore.Request(sched, 0.6, 7, AVPRO, BACKGROUND, 20.0, 7, false, 0.0, false);
            CollectionAssert.AreEqual(new[] { 6, 4, 5, 3, 2, 7, 1 }, Drain(sched, 1.0, null));
        }

        [Test]
        public void Pump_Aging_RaisesAWaitingRequestOneClassEveryTwentySeconds()
        {
            object[] sched = New();
            Ask(sched, 0.0, 1, BACKGROUND);
            Ask(sched, 19.0, 2, RETRY);
            AsoSchedCore.ReportExternalLoad(sched, 14.7);
            Assert.AreEqual(2, Client(sched, AsoSchedCore.Pump(sched, 19.95)), "not aged yet: class 3 against class 2");

            sched = New();
            Ask(sched, 0.0, 1, BACKGROUND);
            Ask(sched, 19.0, 2, RETRY);
            AsoSchedCore.ReportExternalLoad(sched, 14.75);
            Assert.AreEqual(1, Client(sched, AsoSchedCore.Pump(sched, 20.0)), "aged to class 2, and older");

            sched = New();
            Ask(sched, 0.0, 1, BACKGROUND);
            Ask(sched, 59.0, 2, USER);
            AsoSchedCore.ReportExternalLoad(sched, 54.75);
            Assert.AreEqual(1, Client(sched, AsoSchedCore.Pump(sched, 60.0)), "class 0 after 60 s; the tie goes to the older");
        }

        [Test]
        public void Pump_Aging_AFarScreenIsNotStarvedByRetries()
        {
            object[] sched = New();
            Ask(sched, 0.0, 99, BACKGROUND);
            AsoSchedCore.ReportExternalLoad(sched, 0.0);
            double now = 0.0;
            int grants = 0;
            int granted = -1;
            while (granted != 99)
            {
                AsoSchedCore.Request(sched, now, 1, UNITY, RETRY, 0.0, grants, true, 0.0, false);
                now = PumpAt(sched);
                granted = Client(sched, AsoSchedCore.Pump(sched, now));
                grants++;
                Assert.Less(grants, 10);
            }
            Assert.LessOrEqual(now, 20.0 + I);
        }

        [Test]
        public void Request_EnsureOnly_V15_LeavesAWaitingRequestAlone()
        {
            object[] sched = New();
            AsoSchedCore.ReportExternalLoad(sched, 0.0);
            AsoSchedCore.Request(sched, 1.0, 1, AVPRO, ACTIVE, 0.0, 111, false, 0.0, false);
            Ask(sched, 2.0, 2, ACTIVE);
            AsoSchedCore.Request(sched, 4.0, 1, AVPRO, RETRY, 9.0, 999, true, 0.0, true);
            Assert.AreEqual(2, N(sched, AsoSchedCore.SI_PENDING));
            int granted = AsoSchedCore.Pump(sched, I);
            Assert.AreEqual(1, Client(sched, granted), "it kept its place and its age");
            Assert.AreEqual(111, ((int[])sched[AsoSchedCore.S_HASH])[granted]);
        }

        [Test]
        public void Request_EnsureOnly_V15_PutsALostRequestBack()
        {
            object[] sched = New();
            AsoSchedCore.Request(sched, 31.0, 1, AVPRO, RETRY, 0.0, 111, true, 0.0, true);
            Assert.AreEqual(1, N(sched, AsoSchedCore.SI_PENDING));
            Assert.AreEqual(1, Client(sched, AsoSchedCore.Pump(sched, 31.0)));
        }

        [Test]
        public void Request_OnePerClientAndBackendKey()
        {
            object[] sched = New();
            AsoSchedCore.Request(sched, 0.0, 1, UNITY, USER, 0.0, 1, false, 0.0, false);
            AsoSchedCore.Request(sched, 0.0, 1, AVPRO, USER, 0.0, 1, false, 0.0, false);
            AsoSchedCore.Request(sched, 0.0, 2, UNITY, USER, 0.0, 1, false, 0.0, false);
            Assert.AreEqual(3, N(sched, AsoSchedCore.SI_PENDING));
            AsoSchedCore.Cancel(sched, 1, AVPRO);
            Assert.AreEqual(2, N(sched, AsoSchedCore.SI_PENDING));
            int first = AsoSchedCore.Pump(sched, 0.0);
            Assert.AreEqual(1, Client(sched, first));
            Assert.AreEqual(UNITY, Key(sched, first));
            Assert.AreEqual(2, Client(sched, AsoSchedCore.Pump(sched, I)));
        }

        [Test]
        public void Cancel_RemovesTheRequestAndStopsThePump()
        {
            object[] sched = New();
            Ask(sched, 0.0, 1, ACTIVE);
            AsoSchedCore.Cancel(sched, 1, AVPRO);
            Assert.AreEqual(0, N(sched, AsoSchedCore.SI_PENDING));
            Assert.AreEqual(AsoSchedCore.NONE, PumpAt(sched));
            Assert.AreEqual(-1, AsoSchedCore.Pump(sched, 1.0));
            Assert.AreEqual(0.0, AsoSchedCore.PeekDelay(sched, 1.0), "no slot was spent");
            AsoSchedCore.Cancel(sched, 1, AVPRO);
            AsoSchedCore.Cancel(sched, 5, UNITY);
            Assert.AreEqual(0, N(sched, AsoSchedCore.SI_PENDING));
        }

        [Test]
        public void InFlight_A8_BlocksOnlyARetryOfTheSameUrlOnTheSameBackend()
        {
            object[] sched = New();
            AsoSchedCore.Request(sched, 0.0, 1, AVPRO, USER, 0.0, 111, false, 0.0, false);
            Assert.GreaterOrEqual(AsoSchedCore.Pump(sched, 0.0), 0);

            AsoSchedCore.Request(sched, 1.0, 1, AVPRO, RETRY, 0.0, 111, true, 0.0, false);
            Assert.AreEqual(30.0, PumpAt(sched), 1e-9, "until LOAD_TIMEOUT after the grant");
            Assert.AreEqual(-1, AsoSchedCore.Pump(sched, I));
            Assert.AreEqual(-1, AsoSchedCore.Pump(sched, 29.99));
            Assert.AreEqual(1, Client(sched, AsoSchedCore.Pump(sched, 30.0)));
        }

        [TestCase(1, AVPRO, 222, true, Description = "another URL on the same backend: the newer media wins")]
        [TestCase(1, UNITY, 111, true, Description = "the same URL on the other backend")]
        [TestCase(2, AVPRO, 111, true, Description = "another player")]
        [TestCase(1, AVPRO, 111, false, Description = "a load that is not a retry")]
        public void InFlight_A8_B11b_DoesNotBlock(int client, int key, int hash, bool isRetry)
        {
            object[] sched = New();
            AsoSchedCore.Request(sched, 0.0, 1, AVPRO, USER, 0.0, 111, false, 0.0, false);
            Assert.GreaterOrEqual(AsoSchedCore.Pump(sched, 0.0), 0);
            AsoSchedCore.Request(sched, 1.0, client, key, isRetry ? RETRY : USER, 0.0, hash, isRetry, 0.0, false);
            Assert.AreEqual(I, PumpAt(sched), 1e-9, "the budget is a point in time, not a hold");
            Assert.AreEqual(client, Client(sched, AsoSchedCore.Pump(sched, I)));
        }

        [TestCase(AsoK.SLOT_READY)]
        [TestCase(AsoK.SLOT_ERROR)]
        [TestCase(AsoK.SLOT_TIMEOUT)]
        [TestCase(AsoK.SLOT_ABANDONED)]
        public void ReportResult_ClearsInFlightAndLeavesTheSlotTime(int result)
        {
            object[] sched = New();
            AsoSchedCore.Request(sched, 0.0, 1, AVPRO, USER, 0.0, 111, false, 0.0, false);
            AsoSchedCore.Pump(sched, 0.0);
            AsoSchedCore.ReportResult(sched, 2.0, 1, AVPRO, result);
            Assert.AreEqual(I, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9);
            AsoSchedCore.Request(sched, 2.0, 1, AVPRO, RETRY, 0.0, 111, true, 0.0, false);
            Assert.AreEqual(1, Client(sched, AsoSchedCore.Pump(sched, I)));
        }

        [Test]
        public void ReportResult_OfAnotherBackend_KeepsTheLoadInFlight()
        {
            object[] sched = New();
            AsoSchedCore.Request(sched, 0.0, 1, AVPRO, USER, 0.0, 111, false, 0.0, false);
            AsoSchedCore.Pump(sched, 0.0);
            AsoSchedCore.ReportResult(sched, 2.0, 1, UNITY, AsoK.SLOT_READY);
            AsoSchedCore.ReportResult(sched, 2.0, 2, AVPRO, AsoK.SLOT_READY);
            AsoSchedCore.Request(sched, 2.0, 1, AVPRO, RETRY, 0.0, 111, true, 0.0, false);
            Assert.AreEqual(-1, AsoSchedCore.Pump(sched, I));
        }

        [Test]
        public void Cancel_EndsTheInFlightLoadOfThatBackend()
        {
            object[] sched = New();
            AsoSchedCore.Request(sched, 0.0, 1, AVPRO, USER, 0.0, 111, false, 0.0, false);
            AsoSchedCore.Pump(sched, 0.0);
            AsoSchedCore.Cancel(sched, 1, AVPRO);
            AsoSchedCore.Request(sched, 2.0, 1, AVPRO, RETRY, 0.0, 111, true, 0.0, false);
            Assert.AreEqual(1, Client(sched, AsoSchedCore.Pump(sched, I)));
        }

        [Test]
        public void ReportResult_A9_RateLimitedRephasesWithoutWideningThePeriod()
        {
            object[] sched = New();
            Ask(sched, 0.0, 1, USER);
            Ask(sched, 0.0, 2, USER);
            Ask(sched, 0.0, 3, USER);
            AsoSchedCore.Pump(sched, 0.0);
            AsoSchedCore.ReportResult(sched, 1.5, 1, AVPRO, AsoK.SLOT_RATE_LIMITED);
            Assert.AreEqual(1.5 + I, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9);
            Assert.AreEqual(1.5 + I, PumpAt(sched), 1e-9);
            Assert.AreEqual(-1, AsoSchedCore.Pump(sched, I));
            Assert.GreaterOrEqual(AsoSchedCore.Pump(sched, 1.5 + I), 0);
            Assert.AreEqual(1.5 + 2 * I, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9, "the period is still one interval");
        }

        [Test]
        public void ReportResult_A9_RateLimitedNeverMovesTheSlotEarlier()
        {
            object[] sched = New();
            Assert.AreEqual(0.0, AsoSchedCore.GetSafeLoadUrlDelay(sched, 0.0));
            Assert.AreEqual(I, AsoSchedCore.GetSafeLoadUrlDelay(sched, 0.0), 1e-9);
            AsoSchedCore.ReportResult(sched, 1.0, 1, AVPRO, AsoK.SLOT_RATE_LIMITED);
            Assert.AreEqual(2 * I, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9);
        }

        [Test]
        public void ReportResult_Declined_GivesTheSlotBack()
        {
            object[] sched = New();
            Ask(sched, 0.0, 1, USER);
            Ask(sched, 0.0, 2, USER);
            Assert.AreEqual(1, Client(sched, AsoSchedCore.Pump(sched, 0.0)));
            AsoSchedCore.ReportResult(sched, 0.0, 1, AVPRO, AsoK.SLOT_DECLINED);
            Assert.AreEqual(0.0, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9);
            Assert.AreEqual(0.0, PumpAt(sched), 1e-9);
            Assert.AreEqual(2, Client(sched, AsoSchedCore.Pump(sched, 0.0)));
        }

        [Test]
        public void ReportResult_Declined_KeepsALaterReservation()
        {
            object[] sched = New();
            Ask(sched, 0.0, 1, USER);
            AsoSchedCore.Pump(sched, 0.0);
            Assert.AreEqual(I, AsoSchedCore.GetSafeLoadUrlDelay(sched, 0.0), 1e-9);
            AsoSchedCore.ReportResult(sched, 0.0, 1, AVPRO, AsoK.SLOT_DECLINED);
            Assert.AreEqual(2 * I, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9, "the other script will load at 5.25 s");

            sched = New();
            Ask(sched, 0.0, 1, USER);
            AsoSchedCore.Pump(sched, 0.0);
            AsoSchedCore.ReportResult(sched, 1.0, 1, AVPRO, AsoK.SLOT_READY);
            AsoSchedCore.ReportResult(sched, 2.0, 1, AVPRO, AsoK.SLOT_DECLINED);
            Assert.AreEqual(I, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9, "a decline without a grant gives nothing back");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ReportResult_Declined_NextToTheResultOfAnEarlierLoad_StillGivesTheSlotBack(bool earlierResultFirst)
        {
            object[] sched = New();
            Ask(sched, 0.0, 1, USER);
            Assert.AreEqual(1, Client(sched, AsoSchedCore.Pump(sched, 0.0)));
            Ask(sched, 1.0, 2, USER);
            Ask(sched, 1.0, 3, USER);
            Assert.AreEqual(2, Client(sched, AsoSchedCore.Pump(sched, I)));

            // Client 1 was still resolving; its result and the decline of client 2 arrive in one frame.
            if (earlierResultFirst) AsoSchedCore.ReportResult(sched, I, 1, AVPRO, AsoK.SLOT_READY);
            AsoSchedCore.ReportResult(sched, I, 2, AVPRO, AsoK.SLOT_DECLINED);
            if (!earlierResultFirst) AsoSchedCore.ReportResult(sched, I, 1, AVPRO, AsoK.SLOT_READY);
            Assert.AreEqual(I, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9, "no load was issued at 5.25 s");
            Assert.AreEqual(3, Client(sched, AsoSchedCore.Pump(sched, I)));
        }

        [TestCase(2, AVPRO, Description = "another client")]
        [TestCase(1, UNITY, Description = "another key of the grantee")]
        public void ReportResult_Declined_FromAnyoneButTheGrantee_GivesNothingBack_I6(int client, int key)
        {
            object[] sched = New();
            Ask(sched, 0.0, 1, USER);
            Ask(sched, 0.0, 2, USER);
            Assert.AreEqual(1, Client(sched, AsoSchedCore.Pump(sched, 0.0)));
            AsoSchedCore.ReportResult(sched, 1.0, client, key, AsoK.SLOT_DECLINED);
            Assert.AreEqual(I, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9, "client 1 did call LoadURL");
            Assert.AreEqual(-1, AsoSchedCore.Pump(sched, 1.0));

            AsoSchedCore.ReportResult(sched, 2.0, 1, AVPRO, AsoK.SLOT_DECLINED);
            Assert.AreEqual(2.0, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9, "the grantee's own decline still counts");
        }

        [Test]
        public void ReportResult_Declined_AfterARateLimitedResult_GivesNothingBack()
        {
            object[] sched = New();
            Ask(sched, 0.0, 1, USER);
            AsoSchedCore.Pump(sched, 0.0);
            AsoSchedCore.ReportResult(sched, 0.0, 2, AVPRO, AsoK.SLOT_RATE_LIMITED);
            AsoSchedCore.ReportResult(sched, 0.0, 1, AVPRO, AsoK.SLOT_DECLINED);
            Assert.AreEqual(I, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9, "the re-phase stands");
        }

        [Test]
        public void ReportExternalLoad_MovesTheNextSlotOneIntervalOn()
        {
            object[] sched = New();
            Ask(sched, 9.0, 1, USER);
            AsoSchedCore.ReportExternalLoad(sched, 10.0);
            Assert.AreEqual(10.0 + I, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9);
            Assert.AreEqual(10.0 + I, PumpAt(sched), 1e-9);
            Assert.AreEqual(-1, AsoSchedCore.Pump(sched, 15.0));
            AsoSchedCore.ReportExternalLoad(sched, 9.0);
            Assert.AreEqual(10.0 + I, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9, "never earlier");
            Assert.AreEqual(1, Client(sched, AsoSchedCore.Pump(sched, 10.0 + I)));
        }

        [Test]
        public void GetSafeLoadUrlDelay_ReservesConsecutiveSlots()
        {
            object[] sched = New();
            Assert.AreEqual(0.0, AsoSchedCore.GetSafeLoadUrlDelay(sched, 100.0));
            Assert.AreEqual(I, AsoSchedCore.GetSafeLoadUrlDelay(sched, 100.0), 1e-9);
            Assert.AreEqual(2 * I - 1.0, AsoSchedCore.GetSafeLoadUrlDelay(sched, 101.0), 1e-9);
            Assert.AreEqual(100.0 + 3 * I, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9);
            Assert.AreEqual(0.0, AsoSchedCore.GetSafeLoadUrlDelay(sched, 500.0));
            Assert.AreEqual(500.0 + I, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9);
        }

        [Test]
        public void PeekDelay_ReservesNothing()
        {
            object[] sched = New();
            AsoSchedCore.ReportExternalLoad(sched, 10.0);
            Assert.AreEqual(I, AsoSchedCore.PeekDelay(sched, 10.0), 1e-9);
            Assert.AreEqual(I - 2.0, AsoSchedCore.PeekDelay(sched, 12.0), 1e-9);
            Assert.AreEqual(0.0, AsoSchedCore.PeekDelay(sched, 20.0));
            Assert.AreEqual(10.0 + I, D(sched, AsoSchedCore.SD_NEXT_SLOT_AT), 1e-9);
        }

        [Test]
        public void Request_FullTable_DropsTheWorstRequest()
        {
            object[] sched = New();
            for (int client = 0; client < AsoSchedCore.TABLE; client++) Ask(sched, client * 0.01, client, client == 20 ? BACKGROUND : ACTIVE);
            Assert.AreEqual(AsoSchedCore.TABLE, N(sched, AsoSchedCore.SI_PENDING));

            Ask(sched, 1.0, 100, ACTIVE);
            Assert.AreEqual(AsoSchedCore.TABLE, N(sched, AsoSchedCore.SI_PENDING));
            Assert.AreEqual(1, N(sched, AsoSchedCore.SI_DROPPED));
            Assert.AreEqual(20, N(sched, AsoSchedCore.SI_DROP_CLIENT));
            Assert.AreEqual(AVPRO, N(sched, AsoSchedCore.SI_DROP_KEY));

            Ask(sched, 1.1, 101, ACTIVE);
            Assert.AreEqual(2, N(sched, AsoSchedCore.SI_DROPPED));
            Assert.AreEqual(101, N(sched, AsoSchedCore.SI_DROP_CLIENT), "the newest of the lowest class is the incoming one");

            Ask(sched, 1.2, 102, USER);
            Assert.AreEqual(100, N(sched, AsoSchedCore.SI_DROP_CLIENT), "a higher class displaces the newest of the lowest");
            Assert.AreEqual(AsoSchedCore.TABLE, N(sched, AsoSchedCore.SI_PENDING));

            int[] order = Drain(sched, 2.0, null);
            Assert.AreEqual(AsoSchedCore.TABLE, order.Length);
            Assert.AreEqual(102, order[0]);
            CollectionAssert.DoesNotContain(order, 20);
            CollectionAssert.DoesNotContain(order, 100);
            CollectionAssert.DoesNotContain(order, 101);
        }

        [Test]
        public void Request_FullTable_ReplacingAnExistingRequestDropsNothing()
        {
            object[] sched = New();
            for (int client = 0; client < AsoSchedCore.TABLE; client++) Ask(sched, 0.0, client, ACTIVE);
            AsoSchedCore.Request(sched, 1.0, 5, AVPRO, USER, 0.0, 555, false, 0.0, false);
            AsoSchedCore.Request(sched, 1.0, 6, AVPRO, USER, 0.0, 666, false, 0.0, true);
            Assert.AreEqual(0, N(sched, AsoSchedCore.SI_DROPPED));
            Assert.AreEqual(AsoSchedCore.TABLE, N(sched, AsoSchedCore.SI_PENDING));
            Assert.AreEqual(5, Client(sched, AsoSchedCore.Pump(sched, 1.0)));
        }

        [Test]
        public void InFlight_MoreLoadsThanRows_EvictsTheOldest()
        {
            object[] sched = New();
            double now = 0.0;
            for (int client = 0; client <= AsoSchedCore.TABLE; client++)
            {
                AsoSchedCore.Request(sched, now, client, AVPRO, USER, 0.0, 1000 + client, false, 0.0, false);
                Assert.AreEqual(client, Client(sched, AsoSchedCore.Pump(sched, now)));
                now += 0.5;
                AsoSchedCore.ReportResult(sched, now, 999, UNITY, AsoK.SLOT_DECLINED);
                now = D(sched, AsoSchedCore.SD_NEXT_SLOT_AT);
            }
            ((double[])sched[AsoSchedCore.S_D])[AsoSchedCore.SD_LOAD_TIMEOUT] = 100000.0;
            AsoSchedCore.Request(sched, now, 0, AVPRO, RETRY, 0.0, 1000, true, 0.0, false);
            Assert.AreEqual(0, Client(sched, AsoSchedCore.Pump(sched, now)), "the oldest in-flight row was reused");
            now = D(sched, AsoSchedCore.SD_NEXT_SLOT_AT);
            AsoSchedCore.Request(sched, now, 5, AVPRO, RETRY, 0.0, 1005, true, 0.0, false);
            Assert.AreEqual(-1, AsoSchedCore.Pump(sched, now), "a newer one is still in flight");
        }

        [Test]
        public void Pump_AtTheScheduledTime_AlwaysGrants()
        {
            double[] starts = { 0.1, 0.7, 1.0 / 3.0, 12345.678, 99999.9, 1e-7 };
            foreach (double start in starts)
            {
                object[] sched = New();
                for (int client = 1; client <= 5; client++)
                {
                    AsoSchedCore.Request(sched, start + client * 0.07, client, UNITY, ACTIVE, client * 0.3, client, client % 2 == 0, client * 0.11, false);
                }
                Assert.AreEqual(5, Drain(sched, start, null).Length);
            }
        }

        [Test]
        public void Scenario_SevenPlayersChangeMediaTogether_NearestFirstAtIntervalSteps()
        {
            object[] sched = New();
            double[] distance = { 30.0, 2.0, 8.0, 50.0, 14.0, 21.0, 17.0 };
            for (int client = 0; client < 7; client++)
            {
                AsoSchedCore.Request(sched, 0.0, client, AVPRO, distance[client] <= 15.0 ? ACTIVE : BACKGROUND, distance[client], client, false, 0.0, false);
            }
            double[] times = new double[AsoSchedCore.TABLE];
            CollectionAssert.AreEqual(new[] { 1, 2, 4, 6, 5, 0, 3 }, Drain(sched, 0.0, times));
            Assert.Greater(times[6], 30.0, "6.5: the last one waits more than 30 s");
        }
    }
}
