using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    public class AsoInboxTests
    {
        private static object[] NewBag()
        {
            object[] bag = new object[AsoK.BAG_COUNT];
            AsoKernel.Init(bag, 1, 1);
            return bag;
        }

        private static bool Post(object[] bag, int ev, int tag, bool front = false)
        {
            int[] argI = new int[AsoK.ARG_I];
            double[] argD = new double[AsoK.ARG_D];
            object[] argO = new object[AsoK.ARG_O];
            for (int i = 0; i < AsoK.ARG_I; i++) argI[i] = tag * 10 + i;
            for (int i = 0; i < AsoK.ARG_D; i++) argD[i] = tag + i / 10.0;
            for (int i = 0; i < AsoK.ARG_O; i++) argO[i] = "o" + tag + i;
            return AsoInbox.Post(bag, ev, argI, argD, argO, front);
        }

        private static void AssertTakes(object[] bag, int ev, int tag)
        {
            int[] argI = new int[AsoK.ARG_I];
            double[] argD = new double[AsoK.ARG_D];
            object[] argO = new object[AsoK.ARG_O];
            Assert.AreEqual(ev, AsoInbox.PeekEvent(bag));
            Assert.AreEqual(tag * 10 + 3, AsoInbox.PeekArg(bag, 3));
            Assert.AreEqual(tag + 0.2, AsoInbox.PeekArgD(bag, 2));
            Assert.AreEqual("o" + tag + 5, AsoInbox.PeekArgO(bag, 5));
            Assert.AreEqual(ev, AsoInbox.Take(bag, argI, argD, argO));
            for (int i = 0; i < AsoK.ARG_I; i++) Assert.AreEqual(tag * 10 + i, argI[i]);
            for (int i = 0; i < AsoK.ARG_D; i++) Assert.AreEqual(tag + i / 10.0, argD[i]);
            for (int i = 0; i < AsoK.ARG_O; i++) Assert.AreEqual("o" + tag + i, argO[i]);
        }

        [Test]
        public void EventsAreTakenInTheOrderTheyWerePosted()
        {
            object[] bag = NewBag();
            Assert.AreEqual(0, AsoInbox.Count(bag));
            Assert.IsTrue(Post(bag, AsoK.EV_ACK, 1));
            Assert.IsTrue(Post(bag, AsoK.EV_NET_BEAT, 2));
            Assert.IsTrue(Post(bag, AsoK.EV_USER, 3));
            Assert.AreEqual(3, AsoInbox.Count(bag));
            AssertTakes(bag, AsoK.EV_ACK, 1);
            AssertTakes(bag, AsoK.EV_NET_BEAT, 2);
            AssertTakes(bag, AsoK.EV_USER, 3);
            Assert.AreEqual(0, AsoInbox.Count(bag));
        }

        [Test]
        public void PostCopiesTheArgumentsSoTheCallerCanReuseItsArrays()
        {
            object[] bag = NewBag();
            int[] argI = new int[AsoK.ARG_I];
            double[] argD = new double[AsoK.ARG_D];
            object[] argO = new object[AsoK.ARG_O];
            argI[0] = 11;
            argD[0] = 1.5;
            argO[0] = "first";
            AsoInbox.Post(bag, AsoK.EV_ACK, argI, argD, argO, false);
            argI[0] = 22;
            argD[0] = 2.5;
            argO[0] = "second";
            AsoInbox.Post(bag, AsoK.EV_ACK, argI, argD, argO, false);
            AsoInbox.Take(bag, argI, argD, argO);
            Assert.AreEqual(11, argI[0]);
            Assert.AreEqual(1.5, argD[0]);
            Assert.AreEqual("first", argO[0]);
            AsoInbox.Take(bag, argI, argD, argO);
            Assert.AreEqual(22, argI[0]);
            Assert.AreEqual(2.5, argD[0]);
            Assert.AreEqual("second", argO[0]);
        }

        [Test]
        public void AnEventPostedToTheFrontIsTheNextOneTaken()
        {
            object[] bag = NewBag();
            Post(bag, AsoK.EV_ACK, 1);
            Post(bag, AsoK.EV_NET_BEAT, 2);
            Assert.IsTrue(Post(bag, AsoK.EV_VERDICT, 3, true));
            Assert.AreEqual(3, AsoInbox.Count(bag));
            AssertTakes(bag, AsoK.EV_VERDICT, 3);
            AssertTakes(bag, AsoK.EV_ACK, 1);
            AssertTakes(bag, AsoK.EV_NET_BEAT, 2);
        }

        [Test]
        public void TakeFromAnEmptyInboxReturnsNoEvent()
        {
            object[] bag = NewBag();
            int[] argI = { 5, 5, 5, 5, 5, 5, 5, 5 };
            Assert.AreEqual(0, AsoInbox.Take(bag, argI, new double[AsoK.ARG_D], new object[AsoK.ARG_O]));
            Assert.AreEqual(5, argI[0]);
            Assert.AreEqual(0, AsoInbox.PeekEvent(bag));
            Assert.AreEqual(0, AsoInbox.PeekArg(bag, 0));
            Assert.AreEqual(0.0, AsoInbox.PeekArgD(bag, 0));
            Assert.IsNull(AsoInbox.PeekArgO(bag, 0));
            Assert.AreEqual(0, AsoInbox.Count(bag));
        }

        [Test]
        public void TakeReleasesTheObjectsOfTheRecord()
        {
            object[] bag = NewBag();
            Post(bag, AsoK.EV_ROSTER, 1);
            AsoInbox.Take(bag, null, null, null);
            foreach (object held in (object[])bag[AsoK.BAG_INBOX_O]) Assert.IsNull(held);
        }

        [Test]
        public void ShortAndMissingArgumentArraysReadAsZero()
        {
            object[] bag = NewBag();
            Assert.IsTrue(AsoInbox.Post(bag, AsoK.EV_ACK, new[] { 7 }, null, null, false));
            int[] argI = { 9, 9, 9, 9, 9, 9, 9, 9 };
            double[] argD = { 9.0, 9.0, 9.0, 9.0 };
            object[] argO = { "x", "x", "x", "x", "x", "x" };
            Assert.AreEqual(AsoK.EV_ACK, AsoInbox.Take(bag, argI, argD, argO));
            CollectionAssert.AreEqual(new[] { 7, 0, 0, 0, 0, 0, 0, 0 }, argI);
            CollectionAssert.AreEqual(new[] { 0.0, 0.0, 0.0, 0.0 }, argD);
            CollectionAssert.AreEqual(new object[6], argO);
        }

        [Test]
        public void TheRingWrapsWithoutLosingOrder()
        {
            object[] bag = NewBag();
            int next = 1, expect = 1;
            for (int round = 0; round < 40; round++)
            {
                for (int i = 0; i < 7; i++) Assert.IsTrue(Post(bag, AsoK.EV_ACK, next++));
                for (int i = 0; i < 5; i++) AssertTakes(bag, AsoK.EV_ACK, expect++);
                if (AsoInbox.Count(bag) > 16)
                {
                    while (AsoInbox.Count(bag) > 0) AssertTakes(bag, AsoK.EV_ACK, expect++);
                }
            }
            Assert.IsTrue(Post(bag, AsoK.EV_VERDICT, 999, true));
            AssertTakes(bag, AsoK.EV_VERDICT, 999);
            while (AsoInbox.Count(bag) > 0) AssertTakes(bag, AsoK.EV_ACK, expect++);
            Assert.AreEqual(next, expect);
        }

        [TestCase(AsoK.EV_CORE_RECEIVED)]
        [TestCase(AsoK.EV_QUEUE_RECEIVED)]
        [TestCase(AsoK.EV_HISTORY_RECEIVED)]
        [TestCase(AsoK.EV_ROSTER)]
        [TestCase(AsoK.EV_LOCAL_RESUME)]
        [TestCase(AsoK.EV_LOCAL_REQUEST)]
        [TestCase(AsoK.EV_REQUEST)]
        [TestCase(AsoK.EV_SEND_DEFERRED)]
        [TestCase(AsoK.EV_ACK)]
        [TestCase(AsoK.EV_NET_REPORT)]
        [TestCase(AsoK.EV_NET_BEAT)]
        [TestCase(AsoK.EV_NET_SYNC_PLEASE)]
        public void AnEventThatIsSentAgainIsRefusedOnceTheSharedPartIsFull(int ev)
        {
            object[] bag = NewBag();
            int shared = AsoK.INBOX_CAP - AsoK.INBOX_RESERVE;
            for (int i = 0; i < shared; i++) Assert.IsTrue(Post(bag, ev, i + 1), "event " + i);
            Assert.IsFalse(Post(bag, ev, 100));
            Assert.IsFalse(Post(bag, ev, 101, true));
            Assert.AreEqual(shared, AsoInbox.Count(bag));
            Assert.AreEqual(2, ((int[])bag[AsoK.BAG_I])[AsoK.I_INBOX_DROPPED]);
            for (int i = 0; i < shared; i++) AssertTakes(bag, ev, i + 1);
        }

        [TestCase(AsoK.EV_INIT)]
        [TestCase(AsoK.EV_ENABLE)]
        [TestCase(AsoK.EV_TIMER)]
        [TestCase(AsoK.EV_SLOT_GRANTED)]
        [TestCase(AsoK.EV_BACKEND_READY)]
        [TestCase(AsoK.EV_BACKEND_START)]
        [TestCase(AsoK.EV_BACKEND_ERROR)]
        [TestCase(AsoK.EV_BACKEND_END)]
        [TestCase(AsoK.EV_BACKEND_LOOP)]
        [TestCase(AsoK.EV_BACKEND_TEXTURE)]
        [TestCase(AsoK.EV_VERDICT)]
        [TestCase(AsoK.EV_POST_SERIALIZE)]
        [TestCase(AsoK.EV_USER)]
        public void AnEventThatNothingSendsAgainUsesTheReserve(int ev)
        {
            object[] bag = NewBag();
            int shared = AsoK.INBOX_CAP - AsoK.INBOX_RESERVE;
            for (int i = 0; i < shared; i++) Assert.IsTrue(Post(bag, AsoK.EV_ACK, i + 1));
            for (int i = 0; i < AsoK.INBOX_RESERVE; i++) Assert.IsTrue(Post(bag, ev, 50 + i), "reserved " + i);
            Assert.AreEqual(AsoK.INBOX_CAP, AsoInbox.Count(bag));
            Assert.IsFalse(Post(bag, ev, 99), "more than INBOX_RESERVE local events in one frame");
            Assert.AreEqual(AsoK.INBOX_CAP, AsoInbox.Count(bag));
            for (int i = 0; i < shared; i++) AssertTakes(bag, AsoK.EV_ACK, i + 1);
            for (int i = 0; i < AsoK.INBOX_RESERVE; i++) AssertTakes(bag, ev, 50 + i);
        }

        [Test]
        public void AFrontPostIntoAFullRingIsRefusedAndMovesNothing()
        {
            object[] bag = NewBag();
            for (int i = 0; i < AsoK.INBOX_CAP; i++) Assert.IsTrue(Post(bag, AsoK.EV_USER, i + 1));
            Assert.IsFalse(Post(bag, AsoK.EV_VERDICT, 77, true));
            for (int i = 0; i < AsoK.INBOX_CAP; i++) AssertTakes(bag, AsoK.EV_USER, i + 1);
        }

        private static bool PostTimer(object[] bag, int id)
        {
            return AsoInbox.Post(bag, AsoK.EV_TIMER, new[] { id }, new[] { 0.5 }, null, false);
        }

        [Test]
        public void TheTickWaitsInTheInboxAtMostOnce()
        {
            object[] bag = NewBag();
            Assert.IsTrue(PostTimer(bag, AsoK.T_TICK));
            Assert.IsTrue(PostTimer(bag, AsoK.T_TICK), "a second tick is accepted and not added");
            Assert.IsTrue(PostTimer(bag, AsoK.T_TICK));
            Assert.AreEqual(1, AsoInbox.Count(bag));
            Assert.IsTrue(PostTimer(bag, AsoK.T_HOLD));
            Assert.IsTrue(PostTimer(bag, AsoK.T_HOLD), "other timers are not merged");
            Assert.AreEqual(3, AsoInbox.Count(bag));
            Assert.AreEqual(AsoK.EV_TIMER, AsoInbox.Take(bag, null, null, null));
            Assert.IsTrue(PostTimer(bag, AsoK.T_TICK));
            Assert.AreEqual(3, AsoInbox.Count(bag), "the tick that was taken makes room for the next");
        }

        [Test]
        public void ADroppedEventIsLoggedByTheNextStep()
        {
            KernelRig rig = new KernelRig();
            rig.Send(AsoK.EV_INIT);
            int shared = AsoK.INBOX_CAP - AsoK.INBOX_RESERVE;
            for (int i = 0; i < shared; i++) Assert.IsTrue(rig.Post(AsoK.EV_ACK, 1));
            for (int i = 0; i < 3; i++) Assert.IsFalse(rig.Post(AsoK.EV_NET_BEAT, 1, 5));
            rig.Step();
            Assert.AreEqual(1, rig.Last(AsoK.CMD_LOG).Count);
            CollectionAssert.AreEqual(new[] { AsoK.LOG_WARN, AsoK.LC_KERNEL_INBOX_FULL, 3 }, rig.Last(AsoK.CMD_LOG)[0]);
            rig.Step();
            Assert.AreEqual(0, rig.Last(AsoK.CMD_LOG).Count, "once");
        }
    }
}
