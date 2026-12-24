using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests
{
    // ReconcileQueue. What is started is asserted on ReconcilePlan, and the queue edits on the bag after Reconcile.
    public class AsoQueueReconcileTests
    {
        private const int D = 101;
        private const int E = 102;
        private const int F = 103;
        private const int Media = 900;

        private static object[] Pair(int[] queue, int mark, int entryId, int phase, bool consistent)
        {
            object[] bag = QueueBag.With(queue);
            QueueBag.Mark(bag, mark);
            QueueBag.Play(bag, phase == AsoK.PHASE_IDLE ? 0 : Media, entryId, phase);
            int[] bagI = QueueBag.I(bag);
            bagI[AsoK.I_REV] = 11;
            bagI[AsoK.I_QREV] = 21;
            bagI[AsoK.I_QREV_SEEN] = consistent ? 21 : 20;
            bagI[AsoK.I_REV_SEEN] = consistent ? 11 : 10;
            return bag;
        }

        private static void LeaveInHistory(object[] bag, int mediaId, int entryId)
        {
            int[] bagI = QueueBag.I(bag);
            int media = bagI[AsoK.I_MEDIA_ID];
            int entry = bagI[AsoK.I_ENTRY_ID];
            int phase = bagI[AsoK.I_PHASE];
            QueueBag.Play(bag, mediaId, entryId, AsoK.PHASE_PLAYING);
            AsoQueue.PushHistory(bag, false);
            QueueBag.Play(bag, media, entry, phase);
        }

        private static void AssertQueue(object[] bag, int mark, params int[] ids)
        {
            CollectionAssert.AreEqual(ids, QueueBag.Ids(bag));
            Assert.AreEqual(mark, QueueBag.I(bag)[AsoK.I_QPLAYING_ID], "qPlayingId");
            QueueBag.AssertAligned(bag, AsoK.BAG_Q_ID);
        }

        private const int None = AsoK.RECON_NONE;
        private const int Start = AsoK.RECON_START;
        private const int Advance = AsoK.RECON_ADVANCE;
        private const int MarkCurrent = AsoK.RECON_MARK_CURRENT;
        private const int Release = AsoK.RECON_RELEASE;
        private const int NoHistory = 0;
        private const int NewHistory = 1;
        private const int OldHistory = 2;
        private const int MarkInHistory = 3;

        private static object[] Held(int[] queue, int mark, int entryId, int phase, bool consistent, int history)
        {
            object[] bag = Pair(queue, mark, entryId, phase, consistent);
            if (history == NewHistory) LeaveInHistory(bag, QueueBag.I(bag)[AsoK.I_MEDIA_ID], entryId);
            if (history == OldHistory) LeaveInHistory(bag, 800, 55);
            if (history == MarkInHistory) LeaveInHistory(bag, 800, mark);
            return bag;
        }

        // The table of 5.12, row by row.
        [TestCase(new[] { D, E, F }, D, E, AsoK.PHASE_PLAYING, true, NoHistory, None, TestName = "Plan_SameMoment_Nothing")]
        [TestCase(new[] { E, F }, E, E, AsoK.PHASE_PLAYING, true, NewHistory, None, TestName = "Plan_SameMomentWithTheMediaInTheHistory_Nothing")]
        [TestCase(new[] { D, E, F }, D, E, AsoK.PHASE_PLAYING, false, NoHistory, MarkCurrent, TestName = "Plan_NewCoreOldQueue_MarksTheCurrentEntry")]
        [TestCase(new[] { D, E, F }, D, E, AsoK.PHASE_LOADING, false, NewHistory, MarkCurrent, TestName = "Plan_NewCoreOldQueue_WinsOverTheHistory")]
        [TestCase(new[] { E, F }, E, D, AsoK.PHASE_PLAYING, false, NewHistory, Start | (0 << AsoK.RECON_INDEX_SHIFT), TestName = "Plan_V03_OldCoreNewQueueNewHistory_StartsTheMarkedEntry")]
        [TestCase(new[] { F, 77, E }, E, D, AsoK.PHASE_LOADING, false, NewHistory, Start | (2 << AsoK.RECON_INDEX_SHIFT), TestName = "Plan_V03_OldCoreNewQueueNewHistory_StartsTheMarkedEntryWhereItIs")]
        [TestCase(new[] { E, F }, 0, D, AsoK.PHASE_PLAYING, false, NewHistory, Advance, TestName = "Plan_OldCoreNewQueueNewHistory_WithoutAMarkAdvances")]
        [TestCase(new[] { F }, 555, D, AsoK.PHASE_PLAYING, false, NewHistory, Advance, TestName = "Plan_OldCoreNewQueueNewHistory_AMarkOnNoEntryAdvances")]
        [TestCase(new int[0], 0, D, AsoK.PHASE_PLAYING, false, NewHistory, Advance, TestName = "Plan_OldCoreNewHistory_AnEmptyQueueAdvances")]
        [TestCase(new[] { E, F }, E, D, AsoK.PHASE_PLAYING, false, OldHistory, None, TestName = "Plan_V03_OldCoreNewQueueOldHistory_Nothing")]
        [TestCase(new[] { E, F }, 0, D, AsoK.PHASE_PLAYING, false, OldHistory, None, TestName = "Plan_PlayingWithWaitingEntries_Nothing")]
        [TestCase(new[] { E, F }, E, D, AsoK.PHASE_PLAYING, true, NewHistory, None, TestName = "Plan_AConsistentPairIsNotJudgedByTheHistory")]
        [TestCase(new[] { D, F }, D, 0, AsoK.PHASE_PLAYING, false, MarkInHistory, Release, TestName = "Plan_V03_TheMarkedEntryIsInTheHistory_Released")]
        [TestCase(new[] { D, F }, D, 77, AsoK.PHASE_ENDED, false, MarkInHistory, Release | Advance, TestName = "Plan_TheMarkedEntryIsInTheHistoryAndTheCoreEnded_ReleasedAndAdvances")]
        [TestCase(new[] { D }, D, 77, AsoK.PHASE_ENDED, false, MarkInHistory, Release, TestName = "Plan_TheMarkedEntryIsInTheHistoryAndNothingWaits_ReleasedOnly")]
        [TestCase(new[] { D, F }, D, 0, AsoK.PHASE_IDLE, false, MarkInHistory, Release, TestName = "Plan_TheMarkedEntryIsInTheHistoryFromIdle_ReleasedOnly")]
        [TestCase(new[] { E, F }, E, 0, AsoK.PHASE_IDLE, false, NoHistory, Advance, TestName = "Plan_V03_AMarkFromIdle_Advances")]
        [TestCase(new[] { E, F }, E, D, AsoK.PHASE_ENDED, false, NoHistory, Advance, TestName = "Plan_V03_AMarkFromEnded_Advances")]
        [TestCase(new[] { E, F }, E, D, AsoK.PHASE_FAILED, false, NoHistory, Advance, TestName = "Plan_V03_AMarkFromFailed_Advances")]
        [TestCase(new[] { E, F }, E, D, AsoK.PHASE_ENDED, false, NewHistory, Advance, TestName = "Plan_AMarkFromEndedIsNotStartedByTheHistoryRule")]
        [TestCase(new[] { E, F }, E, 0, AsoK.PHASE_IDLE, true, NoHistory, Advance, TestName = "Plan_I5_AMarkFromIdleInAConsistentPair_Advances")]
        [TestCase(new[] { E, F }, E, D, AsoK.PHASE_ENDED, true, NoHistory, Advance, TestName = "Plan_I5_AMarkFromEndedInAConsistentPair_Advances")]
        [TestCase(new[] { F }, 555, 0, AsoK.PHASE_IDLE, true, NoHistory, Advance, TestName = "Plan_AMarkOnNoEntryFromIdle_Advances")]
        [TestCase(new[] { E, F }, 0, 0, AsoK.PHASE_IDLE, false, NoHistory, None, TestName = "Plan_IdleWithWaitingEntriesOnly_Nothing")]
        [TestCase(new[] { E, F }, 0, 0, AsoK.PHASE_IDLE, true, NoHistory, None, TestName = "Plan_IdleWithWaitingEntriesOnlyInAConsistentPair_Nothing")]
        [TestCase(new[] { E, F }, 0, D, AsoK.PHASE_ENDED, false, NoHistory, Advance, TestName = "Plan_EndedWithWaitingEntries_Advances")]
        [TestCase(new[] { E, F }, 0, D, AsoK.PHASE_FAILED, false, NoHistory, Advance, TestName = "Plan_FailedWithWaitingEntries_Advances")]
        [TestCase(new[] { E, F }, 0, D, AsoK.PHASE_ENDED, true, NoHistory, Advance, TestName = "Plan_EndedWithWaitingEntriesInAConsistentPair_Advances")]
        [TestCase(new[] { E }, E, E, AsoK.PHASE_ENDED, false, NoHistory, MarkCurrent | Release, TestName = "Plan_NewCoreEndedOldQueueMarksIt_ReleasedAndNothingStarts")]
        [TestCase(new[] { E }, E, E, AsoK.PHASE_FAILED, true, NoHistory, Release, TestName = "Plan_AFailedEntryThatIsStillMarked_ReleasedAndNothingStarts")]
        [TestCase(new[] { D, E }, D, E, AsoK.PHASE_ENDED, false, NoHistory, MarkCurrent | Release, TestName = "Plan_NewCoreEndedOldQueueListsItAsWaiting_BothReleasedAndNothingStarts")]
        [TestCase(new[] { D, E, F }, D, E, AsoK.PHASE_ENDED, false, NoHistory, MarkCurrent | Release | Advance, TestName = "Plan_NewCoreEndedOldQueueWithAnotherWaitingEntry_Advances")]
        [TestCase(new[] { E, F }, E, E, AsoK.PHASE_ENDED, true, NoHistory, Release | Advance, TestName = "Plan_AnEndedEntryThatIsStillMarkedWithAWaitingEntry_Advances")]
        [TestCase(new int[0], 0, 0, AsoK.PHASE_IDLE, false, NoHistory, None, TestName = "Plan_EmptyQueueIdle_Nothing")]
        [TestCase(new int[0], 0, D, AsoK.PHASE_ENDED, false, NoHistory, None, TestName = "Plan_EmptyQueueEnded_Nothing")]
        [TestCase(new int[0], 0, D, AsoK.PHASE_PLAYING, false, NoHistory, None, TestName = "Plan_EmptyQueuePlaying_Nothing")]
        public void ReconcilePlanFollowsTheTable(int[] queue, int mark, int entryId, int phase, bool consistent, int history, int expected)
        {
            object[] bag = Held(queue, mark, entryId, phase, consistent, history);
            Assert.AreEqual(expected, AsoQueue.ReconcilePlan(bag));
            AssertQueue(bag, mark, queue);
        }

        [Test]
        public void ReconcileEditsTheQueueExactlyAsThePlanSays()
        {
            int[] phases = { AsoK.PHASE_IDLE, AsoK.PHASE_LOADING, AsoK.PHASE_PLAYING, AsoK.PHASE_ENDED, AsoK.PHASE_FAILED };
            foreach (int phase in phases)
            foreach (int mark in new[] { 0, D, E, 555 })
            foreach (int entry in new[] { 0, D, E, 77 })
            foreach (int history in new[] { NoHistory, NewHistory, OldHistory, MarkInHistory })
            foreach (bool consistent in new[] { false, true })
            {
                object[] bag = Held(new[] { D, E, F }, mark, entry, phase, consistent, history);
                string label = "phase " + phase + " mark " + mark + " entry " + entry + " history " + history + " consistent " + consistent;
                int plan = AsoQueue.ReconcilePlan(bag);
                AsoQueue.Reconcile(bag);

                int nowMarked = mark;
                var left = new System.Collections.Generic.List<int> { D, E, F };
                if ((plan & MarkCurrent) != 0)
                {
                    if (mark != entry) left.Remove(mark);
                    nowMarked = entry;
                }
                if ((plan & Release) != 0)
                {
                    left.Remove(nowMarked);
                    nowMarked = 0;
                }
                CollectionAssert.AreEqual(left, QueueBag.Ids(bag), label);
                // An effect hands over to the authority, which marks the entry it starts (PickNext).
                int[] after = QueueBag.I(bag);
                if ((plan & AsoK.RECON_EFFECT_MASK) == None) Assert.AreEqual(nowMarked, after[AsoK.I_QPLAYING_ID], label);
                else Assert.That(after[AsoK.I_QPLAYING_ID], Is.EqualTo(nowMarked).Or.EqualTo(after[AsoK.I_ENTRY_ID]), label);
                if ((plan & AsoK.RECON_EFFECT_MASK) == Start)
                {
                    Assert.AreEqual(0, plan & (MarkCurrent | Release), label);
                    Assert.AreEqual(mark, QueueBag.Ids(bag)[plan >> AsoK.RECON_INDEX_SHIFT], label);
                }
                Assert.AreNotEqual(AsoK.RECON_EFFECT_MASK, plan & AsoK.RECON_EFFECT_MASK, label);
            }
        }

        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void AConsistentPairIsLeftAsItIs(bool coreKnowsQueue, bool queueKnowsCore)
        {
            object[] bag = Pair(new[] { D, E, F }, D, E, AsoK.PHASE_PLAYING, false);
            int[] bagI = QueueBag.I(bag);
            if (coreKnowsQueue) bagI[AsoK.I_QREV_SEEN] = bagI[AsoK.I_QREV];
            if (queueKnowsCore) bagI[AsoK.I_REV_SEEN] = bagI[AsoK.I_REV];
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, D, D, E, F);
        }

        [Test]
        public void AConsistentPairWithThePlayingEntryMarkedKeepsIt()
        {
            object[] bag = Pair(new[] { E, F }, E, E, AsoK.PHASE_PLAYING, true);
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, E, E, F);
        }

        [Test]
        public void NewCoreOldQueue_ThePlayedEntryGoesAndTheCurrentOneIsMarked()
        {
            object[] bag = Pair(new[] { D, E, F }, D, E, AsoK.PHASE_PLAYING, false);
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, E, E, F);
        }

        [Test]
        public void NewCoreOldQueue_WithoutAMarkTheCurrentEntryIsMarked()
        {
            object[] bag = Pair(new[] { D, E }, 0, E, AsoK.PHASE_LOADING, false);
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, E, D, E);
        }

        [Test]
        public void NewCoreOldQueue_AMarkThatNamesNoEntryIsReplaced()
        {
            object[] bag = Pair(new[] { E, F }, 555, E, AsoK.PHASE_PLAYING, false);
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, E, E, F);
        }

        [Test]
        public void AnInconsistentPairThatAgreesOnThePlayingEntryKeepsIt()
        {
            object[] bag = Pair(new[] { E, F }, E, E, AsoK.PHASE_PLAYING, false);
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, E, E, F);
        }

        [Test]
        public void TheHistoryShowsTheMarkedEntryWasPlayedAndLeft()
        {
            object[] bag = Pair(new[] { D, F }, D, 0, AsoK.PHASE_PLAYING, false);
            LeaveInHistory(bag, 800, D);
            QueueBag.I(bag)[AsoK.I_HLAST_MEDIA_ID] = 800;
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, 0, F);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void AnOldQueueLosesTheWaitingEntriesTheHistoryLists(bool consistent)
        {
            // Core and queue of one moment say nothing about the history: a client that missed later writes of both holds just that pair.
            object[] bag = Pair(new[] { D, E, F }, 0, 0, AsoK.PHASE_PLAYING, consistent);
            LeaveInHistory(bag, 800, D);
            LeaveInHistory(bag, 801, F);
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, 0, E);
            Assert.AreEqual(AsoK.CH_STAMP | AsoK.CH_SEND, QueueBag.I(bag)[AsoK.I_QUEUE_CHANGED]);
        }

        [Test]
        public void AWaitingEntryWhoseIdTheHistoryListsWithAnotherUrlStays()
        {
            // A rejoined player's ids may repeat: the one that was played is another entry.
            object[] bag = Pair(new[] { D, E }, 0, 0, AsoK.PHASE_PLAYING, true);
            LeaveInHistory(bag, 800, D);
            ((VRC.SDKBase.VRCUrl[])bag[AsoK.BAG_H_MAIN])[0] = new VRC.SDKBase.VRCUrl("https://example.com/other.mp4");
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, 0, D, E);
        }

        [Test]
        public void AnEntryThatOnlyAnEarlierCorePlayedLeavesTheQueue()
        {
            object[] bag = Pair(new[] { D, E, F }, 0, E, AsoK.PHASE_PLAYING, false);
            QueueBag.I(bag)[AsoK.I_LEFT_ENTRY + AsoK.LEFT_CAP - 1] = D;
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, E, E, F);
        }

        [Test]
        public void AnOldQueueWhoseEntriesWerePlayedStartsNoneOfThemAfterTheEnd()
        {
            object[] bag = Pair(new[] { D }, 0, F, AsoK.PHASE_ENDED, false);
            LeaveInHistory(bag, 800, D);
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, 0);
            Assert.AreEqual(AsoK.PHASE_ENDED, QueueBag.I(bag)[AsoK.I_PHASE]);
        }

        [Test]
        public void OldCoreNewQueueNewHistory_TheMarkedEntryStaysToBeStarted()
        {
            object[] bag = Pair(new[] { E, F }, E, D, AsoK.PHASE_PLAYING, false);
            LeaveInHistory(bag, Media, D);
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, E, E, F);
            CollectionAssert.AreEqual(new[] { D }, QueueBag.HistoryIds(bag), "D must not be pushed twice");
        }

        [Test]
        public void OldCoreNewQueueNewHistory_WithoutAMarkNoWaitingEntryIsLost()
        {
            object[] bag = Pair(new[] { E, F }, 0, D, AsoK.PHASE_PLAYING, false);
            LeaveInHistory(bag, Media, D);
            AsoQueue.Reconcile(bag);
            CollectionAssert.AreEqual(new[] { E, F }, QueueBag.Ids(bag));
        }

        [Test]
        public void OldCoreNewQueueNewHistory_AMarkThatNamesNoEntryStartsNothingFromIt()
        {
            object[] bag = Pair(new[] { F }, 555, D, AsoK.PHASE_PLAYING, false);
            LeaveInHistory(bag, Media, D);
            AsoQueue.Reconcile(bag);
            CollectionAssert.AreEqual(new[] { F }, QueueBag.Ids(bag));
        }

        [Test]
        public void OldCoreNewQueueOldHistory_TheMarkOnAnotherEntrySurvives()
        {
            object[] bag = Pair(new[] { E, F }, E, D, AsoK.PHASE_PLAYING, false);
            LeaveInHistory(bag, 800, 55);
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, E, E, F);
            Assert.AreEqual(Media, QueueBag.I(bag)[AsoK.I_MEDIA_ID], "D keeps playing");
            Assert.AreEqual(AsoK.PHASE_PLAYING, QueueBag.I(bag)[AsoK.I_PHASE]);
        }

        [TestCase(AsoK.PHASE_IDLE)]
        [TestCase(AsoK.PHASE_ENDED)]
        [TestCase(AsoK.PHASE_FAILED)]
        public void NothingPlaysAndTheQueueMarksAnEntry_ItIsKeptToBeStarted(int phase)
        {
            object[] bag = Pair(new[] { E, F }, E, phase == AsoK.PHASE_IDLE ? 0 : D, phase, false);
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, E, E, F);
        }

        [TestCase(AsoK.PHASE_IDLE)]
        [TestCase(AsoK.PHASE_ENDED)]
        [TestCase(AsoK.PHASE_FAILED)]
        public void AMarkedEntryIsOwedAlsoInAConsistentPair(int phase)
        {
            object[] bag = Pair(new[] { E, F }, E, phase == AsoK.PHASE_IDLE ? 0 : D, phase, true);
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, E, E, F);
        }

        [TestCase(AsoK.PHASE_ENDED)]
        [TestCase(AsoK.PHASE_FAILED)]
        public void NewCoreHasEndedOldQueueStillMarksIt_TheEntryIsRemoved(int phase)
        {
            object[] bag = Pair(new[] { E }, E, E, phase, false);
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, 0);
        }

        [Test]
        public void NewCoreHasEndedOldQueueListsItAsWaiting_BothOldEntriesAreRemoved()
        {
            object[] bag = Pair(new[] { D, E }, D, E, AsoK.PHASE_ENDED, false);
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, 0);
        }

        [TestCase(AsoK.PHASE_ENDED, true)]
        [TestCase(AsoK.PHASE_FAILED, true)]
        [TestCase(AsoK.PHASE_ENDED, false)]
        public void AnEndedEntryThatIsStillMarkedIsRemovedButWaitingEntriesStay(int phase, bool consistent)
        {
            object[] bag = Pair(new[] { E, F }, E, E, phase, consistent);
            AsoQueue.Reconcile(bag);
            CollectionAssert.AreEqual(new[] { F }, QueueBag.Ids(bag));
            Assert.AreNotEqual(E, QueueBag.I(bag)[AsoK.I_QPLAYING_ID]);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void WaitingEntriesAloneStartNothingFromIdle(bool consistent)
        {
            object[] bag = Pair(new[] { E, F }, 0, 0, AsoK.PHASE_IDLE, consistent);
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, 0, E, F);
            Assert.AreEqual(AsoK.PHASE_IDLE, QueueBag.I(bag)[AsoK.I_PHASE]);
            Assert.AreEqual(0, QueueBag.I(bag)[AsoK.I_MEDIA_ID]);
        }

        [TestCase(AsoK.PHASE_ENDED)]
        [TestCase(AsoK.PHASE_FAILED)]
        public void WaitingEntriesAfterTheEndAreKept(int phase)
        {
            object[] bag = Pair(new[] { E, F }, 0, D, phase, false);
            AsoQueue.Reconcile(bag);
            CollectionAssert.AreEqual(new[] { E, F }, QueueBag.Ids(bag));
        }

        [TestCase(AsoK.PHASE_IDLE)]
        [TestCase(AsoK.PHASE_ENDED)]
        [TestCase(AsoK.PHASE_PLAYING)]
        public void AnEmptyQueueStaysEmpty(int phase)
        {
            object[] bag = Pair(new int[0], 0, phase == AsoK.PHASE_IDLE ? 0 : D, phase, false);
            AsoQueue.Reconcile(bag);
            AssertQueue(bag, 0);
        }

        [Test]
        public void NoBranchDropsAWaitingEntry()
        {
            int[] phases = { AsoK.PHASE_IDLE, AsoK.PHASE_LOADING, AsoK.PHASE_PLAYING, AsoK.PHASE_ENDED, AsoK.PHASE_FAILED };
            int[] marks = { 0, D, E, 555 };
            int[] entries = { 0, D, E, 77 };
            foreach (int phase in phases)
            foreach (int mark in marks)
            foreach (int entry in entries)
            for (int variant = 0; variant < 8; variant++)
            {
                object[] bag = Pair(new[] { D, E, F }, mark, entry, phase, (variant & 1) != 0);
                if ((variant & 2) != 0) LeaveInHistory(bag, QueueBag.I(bag)[AsoK.I_MEDIA_ID], entry);
                if ((variant & 4) != 0) LeaveInHistory(bag, 800, D);
                string label = "phase " + phase + " mark " + mark + " entry " + entry + " variant " + variant;
                AsoQueue.Reconcile(bag);
                Assert.IsTrue(AsoQueue.Contains(bag, F), label);
                foreach (int id in new[] { D, E })
                {
                    bool played = id == mark || id == entry || (id == D && (variant & 4) != 0);
                    if (!played) Assert.IsTrue(AsoQueue.Contains(bag, id), label + " lost " + id);
                }
                int now = QueueBag.I(bag)[AsoK.I_QPLAYING_ID];
                QueueBag.AssertAligned(bag, AsoK.BAG_Q_ID);
                if (now != 0 && now != 555) Assert.IsTrue(AsoQueue.Contains(bag, now), label + " marks an absent entry");
            }
        }
    }
}
