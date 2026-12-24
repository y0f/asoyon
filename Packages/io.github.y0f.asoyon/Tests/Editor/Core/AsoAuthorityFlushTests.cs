using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    // FinishWrites, Flush and EV_POST_SERIALIZE.
    public class AsoAuthorityFlushTests
    {
        private const int Me = C2Bag.Me;
        private const int Media = 77;

        private static object[] Instance()
        {
            object[] bag = C2Bag.New();
            C2Bag.Roster(bag, Me, 6);
            C2Bag.Authority(bag);
            C2Bag.Playing(bag, Media, 600.0, 30.0);
            int[] bi = C2Bag.I(bag);
            bi[AsoK.I_REV] = 11;
            bi[AsoK.I_QREV] = 12;
            bi[AsoK.I_HREV] = 13;
            bi[AsoK.I_QREV_SEEN] = 12;
            bi[AsoK.I_REV_SEEN] = 11;
            bi[AsoK.I_QAUTH_ID] = 3;
            bi[AsoK.I_HAUTH_ID] = 3;
            C2Bag.D(bag)[AsoK.D_LAST_BEAT_SENT] = C2Bag.Local;
            return bag;
        }

        private static int Sent(object[] bag, int code) { return C2Bag.Commands(bag, code).Count; }

        private static void Flush(object[] bag)
        {
            C2Bag.ClearCommands(bag);
            AsoAuthority.Flush(bag);
        }

        [Test]
        public void FinishWrites_StampsOnlyTheObjectsThatChanged()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            AsoAuthority.FinishWrites(bag);
            Assert.AreEqual(11, bi[AsoK.I_REV]);
            Assert.AreEqual(12, bi[AsoK.I_QREV]);
            Assert.AreEqual(13, bi[AsoK.I_HREV]);

            AsoAuthority.Touch(bag);
            AsoAuthority.FinishWrites(bag);
            Assert.AreNotEqual(11, bi[AsoK.I_REV]);
            Assert.AreNotEqual(0, bi[AsoK.I_REV]);
            Assert.AreEqual(12, bi[AsoK.I_QREV]);
            Assert.AreEqual(13, bi[AsoK.I_HREV]);
            Assert.AreEqual(12, bi[AsoK.I_QREV_SEEN], "the core was written knowing this queue");
            Assert.AreEqual(11, bi[AsoK.I_REV_SEEN], "the queue was not written: its cross-stamp keeps the older core");
            Assert.AreEqual(3, bi[AsoK.I_QAUTH_ID]);
        }

        [Test]
        public void FinishWrites_AStepThatChangesBothObjectsCrossStampsBothWithTheNewValues()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            AsoAuthority.Touch(bag);
            AsoAuthority.TouchQueue(bag);
            AsoAuthority.TouchHistory(bag);
            AsoAuthority.FinishWrites(bag);
            Assert.AreNotEqual(11, bi[AsoK.I_REV]);
            Assert.AreNotEqual(12, bi[AsoK.I_QREV]);
            Assert.AreNotEqual(13, bi[AsoK.I_HREV]);
            Assert.AreEqual(bi[AsoK.I_QREV], bi[AsoK.I_QREV_SEEN]);
            Assert.AreEqual(bi[AsoK.I_REV], bi[AsoK.I_REV_SEEN]);
            Assert.AreEqual(Me, bi[AsoK.I_QAUTH_ID]);
            Assert.AreEqual(Me, bi[AsoK.I_HAUTH_ID]);
        }

        [Test]
        public void FinishWrites_AQueueWriteAloneLeavesTheCoresCrossStampBehind()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            AsoAuthority.TouchQueue(bag);
            AsoAuthority.FinishWrites(bag);
            Assert.AreEqual(11, bi[AsoK.I_REV]);
            Assert.AreEqual(11, bi[AsoK.I_REV_SEEN]);
            Assert.AreEqual(12, bi[AsoK.I_QREV_SEEN]);
            Assert.AreNotEqual(12, bi[AsoK.I_QREV]);
        }

        [Test]
        public void FinishWrites_StampsAChangeOnce()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            AsoAuthority.TouchQueue(bag);
            AsoAuthority.FinishWrites(bag);
            int stamp = bi[AsoK.I_QREV];
            AsoAuthority.FinishWrites(bag);
            Assert.AreEqual(stamp, bi[AsoK.I_QREV], "a queue that still waits to be sent is not written again");
            Assert.AreNotEqual(0, bi[AsoK.I_QUEUE_CHANGED], "it still has to be sent");
        }

        [Test]
        public void Flush_WithNothingChangedSendsNothing()
        {
            object[] bag = Instance();
            Flush(bag);
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_CMD_COUNT]);
            Assert.AreEqual(C2Bag.Local, C2Bag.D(bag)[AsoK.D_LAST_BEAT_SENT]);
        }

        [Test]
        public void Flush_AllEditsOfOneStepAreOneSerialisation()
        {
            object[] bag = Instance();
            AsoAuthority.EditSeek(bag, 10.0);
            AsoAuthority.EditSpeed(bag, 1.5);
            AsoAuthority.EditPause(bag);
            Flush(bag);
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_SERIALIZE_CORE));
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_SERIALIZE_QUEUE));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_CORE_CHANGED]);
            Flush(bag);
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_SERIALIZE_CORE), "no periodic serialisation");
        }

        [Test]
        public void Flush_TheBeatThatAnnouncesTheNewStampsFollowsWithinASecond()
        {
            object[] bag = Instance();
            AsoAuthority.Touch(bag);
            Flush(bag);
            Assert.AreEqual(C2Bag.Local - AsoK.DEF_BEAT_INTERVAL + 1.0, C2Bag.D(bag)[AsoK.D_LAST_BEAT_SENT], 1e-9);

            object[] old = Instance();
            C2Bag.D(old)[AsoK.D_LAST_BEAT_SENT] = C2Bag.Local - 3.9;
            AsoAuthority.Touch(old);
            Flush(old);
            Assert.AreEqual(C2Bag.Local - 3.9, C2Bag.D(old)[AsoK.D_LAST_BEAT_SENT], "a beat that is already due is not pushed back");
        }

        [Test]
        public void Flush_TheQueueWaitsForTheCoreItRefersTo()
        {
            object[] bag = Instance();
            AsoAuthority.Touch(bag);
            AsoAuthority.TouchQueue(bag);
            AsoAuthority.TouchHistory(bag);
            Flush(bag);
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_SERIALIZE_CORE));
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_SERIALIZE_QUEUE));
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_SERIALIZE_HISTORY));
            Assert.AreEqual(AsoK.T_FLUSH, C2Bag.Single(bag, AsoK.CMD_TIMER)[0], "something is still waiting");

            C2Bag.Pass(bag, 0.3);
            Flush(bag);
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_SERIALIZE_QUEUE), "the core is still on its way");

            AsoAuthority.OnPostSerialize(bag, AsoK.SYNC_CORE, true, 300);
            Flush(bag);
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_SERIALIZE_CORE));
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_SERIALIZE_QUEUE));
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_SERIALIZE_HISTORY));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_QUEUE_CHANGED]);
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_HISTORY_CHANGED]);
        }

        [Test]
        public void Flush_AFailedCoreSerialisationKeepsTheQueueBackUntilItsRetrySucceeded()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            AsoAuthority.Touch(bag);
            AsoAuthority.TouchQueue(bag);
            Flush(bag);
            int announced = bi[AsoK.I_REV];

            C2Bag.Pass(bag, 0.2);
            C2Bag.ClearCommands(bag);
            AsoAuthority.OnPostSerialize(bag, AsoK.SYNC_CORE, false, 0);
            Assert.AreEqual(AsoK.T_FLUSH, C2Bag.Single(bag, AsoK.CMD_TIMER)[0]);
            Flush(bag);
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_SERIALIZE_CORE), "the retry waits a second");
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_SERIALIZE_QUEUE));
            Assert.AreNotEqual(announced, bi[AsoK.I_REV], "the object counts as changed again");

            // The owner could leave now: nobody holds the new queue with the old core.
            C2Bag.Pass(bag, 0.9);
            Flush(bag);
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_SERIALIZE_CORE));
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_SERIALIZE_QUEUE));

            C2Bag.Pass(bag, 0.2);
            Flush(bag);
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_SERIALIZE_CORE));
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_SERIALIZE_QUEUE), "its retry sets the time again");

            AsoAuthority.OnPostSerialize(bag, AsoK.SYNC_CORE, true, 300);
            Flush(bag);
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_SERIALIZE_QUEUE));
        }

        [Test]
        public void Flush_ALostPostSerializeEventDoesNotHoldTheQueueForEver()
        {
            object[] bag = Instance();
            AsoAuthority.Touch(bag);
            AsoAuthority.TouchQueue(bag);
            Flush(bag);
            C2Bag.Pass(bag, 1.9);
            Flush(bag);
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_SERIALIZE_QUEUE));
            C2Bag.Pass(bag, 0.2);
            Flush(bag);
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_SERIALIZE_QUEUE));
        }

        [Test]
        public void Flush_ABurstOfQueueWritesIsOneSerialisationPerSecond()
        {
            object[] bag = Instance();
            AsoAuthority.TouchQueue(bag);
            Flush(bag);
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_SERIALIZE_QUEUE));
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_TIMER));

            for (int i = 0; i < 5; i++)
            {
                C2Bag.Pass(bag, 0.1);
                AsoAuthority.TouchQueue(bag);
                Flush(bag);
                Assert.AreEqual(0, Sent(bag, AsoK.CMD_SERIALIZE_QUEUE));
            }
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_TIMER_ARMED + AsoK.T_FLUSH]);
            Assert.AreEqual(C2Bag.Local + AsoK.DEF_QUEUE_SER_MIN, C2Bag.D(bag)[AsoK.D_TIMER_DUE + AsoK.T_FLUSH], 0.05);

            C2Bag.Pass(bag, 0.6);
            Flush(bag);
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_SERIALIZE_QUEUE));
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_SERIALIZE_CORE), "a queue write does not resend the core");
        }

        [Test]
        public void Flush_TheWaitingTimerIsArmedOnceNotOnEveryStep()
        {
            object[] bag = Instance();
            AsoAuthority.TouchQueue(bag);
            Flush(bag);
            C2Bag.Pass(bag, 0.1);
            AsoAuthority.TouchQueue(bag);
            Flush(bag);
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_TIMER));
            C2Bag.Pass(bag, 0.1);
            Flush(bag);
            C2Bag.Pass(bag, 0.1);
            Flush(bag);
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_TIMER));
        }

        [Test]
        public void Flush_ARepairRequestIsServedAndNeverDropped()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            int rev = bi[AsoK.I_REV];
            bi[AsoK.I_SYNC_MASK] = AsoK.SYNC_ALL;
            Flush(bag);
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_SERIALIZE_CORE));
            Assert.AreEqual(rev, bi[AsoK.I_REV], "a repair sends the object as it is");
            Assert.AreEqual(AsoK.SYNC_QUEUE | AsoK.SYNC_HISTORY, bi[AsoK.I_SYNC_MASK], "the stores wait behind the core");

            AsoAuthority.OnPostSerialize(bag, AsoK.SYNC_CORE, true, 300);
            Flush(bag);
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_SERIALIZE_QUEUE));
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_SERIALIZE_HISTORY));
            Assert.AreEqual(0, bi[AsoK.I_SYNC_MASK]);
        }

        [Test]
        public void Flush_RepairSerialisationsOfTheCoreAreSpacedBySyncPleaseMin()
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            bi[AsoK.I_SYNC_MASK] = AsoK.SYNC_CORE;
            Flush(bag);
            AsoAuthority.OnPostSerialize(bag, AsoK.SYNC_CORE, true, 300);

            C2Bag.Pass(bag, 0.5);
            bi[AsoK.I_SYNC_MASK] = AsoK.SYNC_CORE;
            Flush(bag);
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_SERIALIZE_CORE));
            Assert.AreEqual(AsoK.SYNC_CORE, bi[AsoK.I_SYNC_MASK], "kept until it is allowed");
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_TIMER));

            // A real change is never held back by the repair spacing.
            AsoAuthority.Touch(bag);
            Flush(bag);
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_SERIALIZE_CORE));
            Assert.AreEqual(0, bi[AsoK.I_SYNC_MASK]);

            AsoAuthority.OnPostSerialize(bag, AsoK.SYNC_CORE, true, 300);
            bi[AsoK.I_SYNC_MASK] = AsoK.SYNC_CORE;
            C2Bag.Pass(bag, AsoK.DEF_SYNC_PLEASE_MIN + 0.1);
            Flush(bag);
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_SERIALIZE_CORE));
        }

        [TestCase(AsoK.R_VIEWER)]
        [TestCase(AsoK.R_CLAIM)]
        [TestCase(AsoK.R_PASSIVE)]
        public void Flush_OnlyAnActingAuthoritySerialises(int role)
        {
            object[] bag = Instance();
            int[] bi = C2Bag.I(bag);
            bi[AsoK.I_ROLE] = role;
            AsoAuthority.Touch(bag);
            AsoAuthority.TouchQueue(bag);
            bi[AsoK.I_SYNC_MASK] = AsoK.SYNC_ALL;
            Flush(bag);
            Assert.AreEqual(0, bi[AsoK.I_CMD_COUNT]);
            Assert.AreEqual(11, bi[AsoK.I_REV], "nothing is stamped either");
            Assert.AreNotEqual(0, bi[AsoK.I_CORE_CHANGED], "the change is written when it acts again");
        }

        [TestCase(AsoK.SYNC_CORE)]
        [TestCase(AsoK.SYNC_QUEUE)]
        [TestCase(AsoK.SYNC_HISTORY)]
        public void OnPostSerialize_LogsTheByteCountAndTheObject(int which)
        {
            object[] bag = Instance();
            AsoAuthority.OnPostSerialize(bag, which, true, 1234);
            Assert.AreEqual(new[] { AsoK.LOG_INFO, AsoK.LC_NET_BYTES, 1234 }, C2Bag.Single(bag, AsoK.CMD_LOG));
            Assert.AreEqual((double)which, ((double[])bag[AsoK.BAG_CMD_D])[0]);
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_TIMER));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_QUEUE_CHANGED]);
        }

        [TestCase(AsoK.SYNC_QUEUE, AsoK.I_QUEUE_CHANGED)]
        [TestCase(AsoK.SYNC_HISTORY, AsoK.I_HISTORY_CHANGED)]
        public void OnPostSerialize_AFailedStoreIsSentAgain(int which, int changedSlot)
        {
            object[] bag = Instance();
            AsoAuthority.TouchQueue(bag);
            AsoAuthority.TouchHistory(bag);
            Flush(bag);
            Assert.AreEqual(0, C2Bag.I(bag)[changedSlot]);
            C2Bag.ClearCommands(bag);

            AsoAuthority.OnPostSerialize(bag, which, false, 0);
            Assert.AreNotEqual(0, C2Bag.I(bag)[changedSlot]);
            Assert.AreEqual(1, Sent(bag, AsoK.CMD_TIMER));
            Assert.AreEqual(0, C2Bag.I(bag)[AsoK.I_CORE_CHANGED]);

            C2Bag.Pass(bag, AsoK.DEF_QUEUE_SER_MIN + 0.1);
            Flush(bag);
            Assert.AreEqual(1, C2Bag.I(bag)[AsoK.I_CMD_COUNT]);
            Assert.AreEqual(1, Sent(bag, which == AsoK.SYNC_QUEUE ? AsoK.CMD_SERIALIZE_QUEUE : AsoK.CMD_SERIALIZE_HISTORY));
        }

        [Test]
        public void OnPostSerialize_OnlyTheCoresSuccessReleasesTheStores()
        {
            object[] bag = Instance();
            AsoAuthority.Touch(bag);
            AsoAuthority.TouchQueue(bag);
            Flush(bag);
            AsoAuthority.OnPostSerialize(bag, AsoK.SYNC_HISTORY, true, 10);
            Flush(bag);
            Assert.AreEqual(0, Sent(bag, AsoK.CMD_SERIALIZE_QUEUE));
            AsoAuthority.OnPostSerialize(bag, AsoK.SYNC_CORE, true, 10);
            Assert.AreEqual(AsoK.NO_TIME, C2Bag.D(bag)[AsoK.D_CORE_OUTSTANDING]);
        }
    }
}
