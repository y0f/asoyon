using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using Asoyon.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VRC.Udon;

namespace Asoyon.Tests
{
    // Runs the C# class, where a delayed event does nothing, so each test calls _T_Pump itself.
    // The clock is Time.realtimeSinceStartupAsDouble, so tests that cross a debounce or an interval must sleep.
    public class AsoLoadSchedulerTests
    {
        private const float INTERVAL = 5.25f;
        private const float SLACK = 0.2f;

        private readonly List<GameObject> _objects = new List<GameObject>();
        private AsoLoadScheduler _scheduler;
        private AsoSchedClientSim _journal;

        [SetUp]
        public void SetUp()
        {
            _scheduler = New("AsoyonScheduler").AddComponent<AsoLoadScheduler>();
            _journal = New("Journal").AddComponent<AsoSchedClientSim>();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject o in _objects)
            {
                if (o != null) Object.DestroyImmediate(o);
            }
            _objects.Clear();
        }

        private GameObject New(string name)
        {
            GameObject o = new GameObject(name);
            _objects.Add(o);
            return o;
        }

        private AsoSchedClientSim Client(string name, int onGrant = AsoSchedClientSim.KEEP)
        {
            AsoSchedClientSim client = New(name).AddComponent<AsoSchedClientSim>();
            client.scheduler = _scheduler;
            client.journal = _journal;
            client.onGrant = onGrant;
            return client;
        }

        private string[] Log()
        {
            string[] log = new string[_journal.entryCount];
            if (log.Length > 0) System.Array.Copy(_journal.entries, log, log.Length);
            return log;
        }

        private void Ask(AsoSchedClientSim client, int key = AsoK.BACKEND_UNITY, int priority = AsoK.PRIO_USER, float sortKey = 0f)
        {
            _scheduler._Request(client, key, priority, sortKey, 0, false, 0f);
        }

        [Test]
        public void ARequestIsGrantedByThePumpWithItsBackendKey()
        {
            AsoSchedClientSim a = Client("A");
            Ask(a, AsoK.BACKEND_AVPRO);
            Assert.AreEqual(1, _scheduler.PendingCount);
            Assert.AreEqual(0, a.grantCount, "a grant never runs inside _Request");

            _scheduler._T_Pump();
            CollectionAssert.AreEqual(new[] { "A:2" }, Log());
            Assert.AreEqual(AsoK.BACKEND_AVPRO, a.asoGrantBackendKey);
            Assert.AreEqual(0, _scheduler.PendingCount);
            Assert.AreEqual(1, _scheduler._CountInFlight());
            Assert.AreEqual(INTERVAL, _scheduler._PeekDelay(), SLACK);
        }

        [Test]
        public void TheSecondGrantComesOneIntervalAfterTheFirst()
        {
            AsoSchedClientSim a = Client("A");
            AsoSchedClientSim b = Client("B");
            Ask(a);
            Ask(b);
            _scheduler._T_Pump();
            double first = Time.realtimeSinceStartupAsDouble;
            _scheduler._T_Pump();
            Assert.AreEqual(1, _journal.entryCount);
            Assert.AreEqual(1, _scheduler.PendingCount);

            Thread.Sleep(5000);
            _scheduler._T_Pump();
            Assert.AreEqual(1, _journal.entryCount, "5.0 s is inside the limit");

            while (_scheduler._PeekDelay() > 0f) Thread.Sleep(20);
            _scheduler._T_Pump();
            CollectionAssert.AreEqual(new[] { "A:1", "B:1" }, Log());
            Assert.GreaterOrEqual(Time.realtimeSinceStartupAsDouble - first, 5.25 - 0.02);
            Assert.AreEqual(0, _scheduler.PendingCount);
        }

        [Test]
        public void ADeclinedGrantGivesTheSlotToTheNextRequestInTheSamePump()
        {
            AsoSchedClientSim a = Client("A", AsoSchedClientSim.DECLINE);
            AsoSchedClientSim b = Client("B");
            Ask(a);
            Ask(b);
            _scheduler._T_Pump();
            CollectionAssert.AreEqual(new[] { "A:1", "B:1" }, Log());
            Assert.AreEqual(0, _scheduler.PendingCount);
            Assert.AreEqual(1, _scheduler._CountInFlight());
            Assert.AreEqual(INTERVAL, _scheduler._PeekDelay(), SLACK);
        }

        [Test]
        public void AClientThatAsksAgainInEveryDeclinedGrantDoesNotHangThePump()
        {
            AsoSchedClientSim a = Client("A", AsoSchedClientSim.DECLINE_AND_ASK_AGAIN);
            Ask(a);
            _scheduler._T_Pump();
            Assert.AreEqual(AsoSchedCore.TABLE, a.grantCount);
            Assert.AreEqual(1, _scheduler.PendingCount);
        }

        [Test]
        public void GrantsFollowPriorityThenSortKey()
        {
            AsoSchedClientSim far = Client("Far", AsoSchedClientSim.DECLINE);
            AsoSchedClientSim near = Client("Near", AsoSchedClientSim.DECLINE);
            AsoSchedClientSim background = Client("Background", AsoSchedClientSim.DECLINE);
            AsoSchedClientSim user = Client("User", AsoSchedClientSim.DECLINE);
            Ask(background, priority: AsoK.PRIO_BACKGROUND, sortKey: 1f);
            Ask(far, priority: AsoK.PRIO_ACTIVE, sortKey: 12f);
            Ask(near, priority: AsoK.PRIO_ACTIVE, sortKey: 3f);
            Ask(user);

            _scheduler._T_Pump();
            CollectionAssert.AreEqual(new[] { "User:1" }, Log(), "a media-change request waits for the debounce");
            Assert.AreEqual(2, _scheduler._CountPending(AsoK.PRIO_ACTIVE));
            Assert.AreEqual(1, _scheduler._CountPending(AsoK.PRIO_BACKGROUND));

            Thread.Sleep(350);
            _scheduler._T_Pump();
            CollectionAssert.AreEqual(new[] { "User:1", "Near:1", "Far:1", "Background:1" }, Log());
        }

        [Test]
        public void APriorityOutsideTheRangeIsClamped()
        {
            AsoSchedClientSim a = Client("A");
            AsoSchedClientSim b = Client("B");
            Ask(a, priority: -7);
            Ask(b, priority: 99);
            Assert.AreEqual(1, _scheduler._CountPending(AsoK.PRIO_USER));
            Assert.AreEqual(1, _scheduler._CountPending(AsoK.PRIO_BACKGROUND));
        }

        [Test]
        public void EnsureLeavesAWaitingRequestAloneAndAddsAMissingOne()
        {
            AsoSchedClientSim a = Client("A");
            Ask(a, priority: AsoK.PRIO_BACKGROUND);
            _scheduler._Ensure(a, AsoK.BACKEND_UNITY, AsoK.PRIO_USER, 0f, 0, false);
            Assert.AreEqual(1, _scheduler.PendingCount);
            Assert.AreEqual(1, _scheduler._CountPending(AsoK.PRIO_BACKGROUND));

            Ask(a, priority: AsoK.PRIO_USER);
            Assert.AreEqual(1, _scheduler.PendingCount);
            Assert.AreEqual(1, _scheduler._CountPending(AsoK.PRIO_USER), "a request replaces the waiting one");

            _scheduler._Ensure(a, AsoK.BACKEND_AVPRO, AsoK.PRIO_RETRY, 0f, 0, true);
            Assert.AreEqual(2, _scheduler.PendingCount);
        }

        [Test]
        public void CancelRemovesOnlyThatClientAndKey()
        {
            AsoSchedClientSim a = Client("A");
            AsoSchedClientSim b = Client("B");
            AsoSchedClientSim stranger = Client("Stranger");
            Ask(a, AsoK.BACKEND_UNITY);
            Ask(a, AsoK.BACKEND_AVPRO);
            Ask(b, AsoK.BACKEND_UNITY);

            _scheduler._Cancel(stranger, AsoK.BACKEND_UNITY);
            _scheduler._Cancel(null, AsoK.BACKEND_UNITY);
            Assert.AreEqual(3, _scheduler.PendingCount);

            _scheduler._Cancel(a, AsoK.BACKEND_UNITY);
            Assert.AreEqual(2, _scheduler.PendingCount);
            _scheduler._T_Pump();
            CollectionAssert.AreEqual(new[] { "A:2" }, Log());
        }

        [Test]
        public void AMissingClientIsIgnored()
        {
            _scheduler._Request(null, AsoK.BACKEND_UNITY, AsoK.PRIO_USER, 0f, 0, false, 0f);
            _scheduler._Ensure(null, AsoK.BACKEND_UNITY, AsoK.PRIO_USER, 0f, 0, false);
            _scheduler._RequestFromVariables();
            _scheduler._CancelFromVariables();
            _scheduler._T_Pump();
            Assert.AreEqual(0, _scheduler.PendingCount);
            Assert.AreEqual(0f, _scheduler._PeekDelay());
        }

        [Test]
        public void ADestroyedClientDoesNotSpendTheSlot()
        {
            AsoSchedClientSim gone = Client("Gone");
            AsoSchedClientSim b = Client("B");
            Ask(gone);
            Thread.Sleep(5);
            Ask(b);
            Object.DestroyImmediate(gone.gameObject);

            _scheduler._T_Pump();
            CollectionAssert.AreEqual(new[] { "B:1" }, Log());
            Assert.AreEqual(0, _scheduler.PendingCount);
            Assert.AreEqual(1, _scheduler._CountInFlight());
        }

        [Test]
        public void ThePumpBeforeAnyRequestDoesNothing()
        {
            _scheduler._T_Pump();
            Assert.AreEqual(0, _scheduler.PendingCount);
        }

        [Test]
        public void SafeLoadUrlDelayReservesOneSlotPerCallAndPeekReservesNone()
        {
            Assert.AreEqual(0f, _scheduler._PeekDelay());
            Assert.AreEqual(0f, _scheduler._PeekDelay());
            Assert.AreEqual(0f, _scheduler._GetSafeLoadUrlDelay());
            Assert.AreEqual(INTERVAL, _scheduler._GetSafeLoadUrlDelay(), SLACK);
            Assert.AreEqual(2 * INTERVAL, _scheduler._GetSafeLoadUrlDelay(), SLACK);
            Assert.AreEqual(3 * INTERVAL, _scheduler._PeekDelay(), SLACK);

            AsoSchedClientSim a = Client("A");
            Ask(a);
            _scheduler._T_Pump();
            Assert.AreEqual(0, a.grantCount, "a request waits behind the reserved slots");
        }

        [Test]
        public void AnExternalLoadAndARateLimitErrorMoveTheNextSlot()
        {
            _scheduler._ReportExternalLoad();
            Assert.AreEqual(INTERVAL, _scheduler._PeekDelay(), SLACK);

            Thread.Sleep(300);
            _scheduler._ReportResult(Client("Stranger"), AsoK.BACKEND_UNITY, AsoK.SLOT_RATE_LIMITED);
            Assert.AreEqual(INTERVAL, _scheduler._PeekDelay(), 0.1f);
            _scheduler._ReportResult(null, AsoK.BACKEND_UNITY, AsoK.SLOT_RATE_LIMITED);
            Assert.AreEqual(INTERVAL, _scheduler._PeekDelay(), 0.1f);
        }

        [Test]
        public void AResultEndsTheLoadInFlight()
        {
            AsoSchedClientSim a = Client("A");
            Ask(a);
            _scheduler._T_Pump();
            Assert.AreEqual(1, _scheduler._CountInFlight());

            _scheduler._ReportResult(a, AsoK.BACKEND_AVPRO, AsoK.SLOT_READY);
            Assert.AreEqual(1, _scheduler._CountInFlight(), "another backend key");
            _scheduler._ReportResult(a, AsoK.BACKEND_UNITY, AsoK.SLOT_READY);
            Assert.AreEqual(0, _scheduler._CountInFlight());
            Assert.AreEqual(INTERVAL, _scheduler._PeekDelay(), SLACK, "a finished load does not give the slot back");
        }

        [Test]
        public void MoreClientsThanTheFirstRegistrySize()
        {
            for (int i = 0; i < 20; i++) Ask(Client("C" + i, AsoSchedClientSim.DECLINE), key: 100 + i);
            Assert.AreEqual(20, _scheduler.PendingCount);
            _scheduler._T_Pump();
            string[] log = Log();
            Assert.AreEqual(20, log.Length);
            for (int i = 0; i < 20; i++) Assert.AreEqual("C" + i + ":" + (100 + i), log[i]);
        }

        [Test]
        public void AFullTableDropsARequestAndLogsIt()
        {
            AsoSchedClientSim a = Client("Client A");
            for (int key = 0; key < AsoSchedCore.TABLE; key++) Ask(a, key, AsoK.PRIO_BACKGROUND);
            Assert.AreEqual(AsoSchedCore.TABLE, _scheduler.PendingCount);

            LogAssert.Expect(LogType.Warning, new Regex(@"^\[asoyon\] W LOAD\.DROP t=0 p=Client_A key=77 dropped=1$"));
            Ask(a, 77, AsoK.PRIO_BACKGROUND);
            Assert.AreEqual(AsoSchedCore.TABLE, _scheduler.PendingCount);

            LogAssert.Expect(LogType.Warning, new Regex(@"^\[asoyon\] W LOAD\.DROP t=0 p=Client_A key=\d+ dropped=2$"));
            Ask(a, 78, AsoK.PRIO_USER);
            Assert.AreEqual(1, _scheduler._CountPending(AsoK.PRIO_USER));
            Assert.AreEqual(AsoSchedCore.TABLE, _scheduler.PendingCount);
        }

        [Test]
        public void TheGraphEntryPointsTakeTheirArgumentsFromTheVariables()
        {
            UdonBehaviour graph = New("Graph").AddComponent<UdonBehaviour>();
            _scheduler.asoArgClient = graph;
            _scheduler.asoArgBackendKey = 7;
            _scheduler.asoArgPriority = AsoK.PRIO_RETRY;
            _scheduler._RequestFromVariables();
            Assert.AreEqual(1, _scheduler.PendingCount);
            Assert.AreEqual(1, _scheduler._CountPending(AsoK.PRIO_RETRY));

            _scheduler.asoArgBackendKey = 8;
            _scheduler._CancelFromVariables();
            Assert.AreEqual(1, _scheduler.PendingCount);
            _scheduler.asoArgBackendKey = 7;
            _scheduler._CancelFromVariables();
            Assert.AreEqual(0, _scheduler.PendingCount);

            _scheduler.asoArgPriority = AsoK.PRIO_USER;
            _scheduler._RequestFromVariables();
            _scheduler._T_Pump();
            Assert.AreEqual(0, _scheduler.PendingCount);
            Assert.AreEqual(1, _scheduler._CountInFlight());
        }

        [Test]
        public void TheContractNamesAreTheOnesOfTheSpec()
        {
            Assert.AreEqual("asoGrantBackendKey", AsoLoadScheduler.GRANT_VARIABLE);
            Assert.AreEqual("_AsoLoadSlotGranted", AsoLoadScheduler.GRANT_EVENT);
            Assert.IsNotNull(typeof(AsoSchedClientSim).GetField(AsoLoadScheduler.GRANT_VARIABLE));
            Assert.IsNotNull(typeof(AsoSchedClientSim).GetMethod(AsoLoadScheduler.GRANT_EVENT));
            Assert.IsNotNull(typeof(AsoPlayer).GetField("scheduler"));
        }
    }
}
