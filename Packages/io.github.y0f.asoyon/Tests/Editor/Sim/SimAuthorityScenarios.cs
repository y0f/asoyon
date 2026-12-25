using System;
using System.Collections.Generic;
using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests.Sim
{
    public class SimAuthorityScenarios : SimScenario
    {
        [TestCase(true)]
        [TestCase(false)]
        public void AloneInTheInstance_QueueEditsEndWell(bool networkAnswers)
        {
            SimProfile profile = SimProfile.Ordered();
            profile.SerializesAlone = networkAnswers;
            Start(1, profile);
            PlayAll(LONG);
            int entryId = Queued(B);
            Ok(Auth, Auth.QueueRemove(entryId));
            for (int i = 0; i < 2 * AsoK.PENDING_CAP; i++) Enqueue(Auth, A);
            Holds(2, 13);
        }

        [Test]
        public void OwnerSwitchesThePlayerOff_AnotherClientActs()
        {
            Start(4);
            PlayAll(LONG);
            SimClient off = Auth, viewer = Viewer;
            off.Switch(false);
            int reqId = viewer.Enqueue(B, "added while nobody serialises");
            Until(() => W.Authority() != null && W.Authority() != off, 6.0, "another client takes over");
            Result(viewer, reqId, AsoK.RES_OK);
            Ok(Viewer, Viewer.SetPaused(true));
            Until(() => W.Clients.TrueForAll(c => c == off || c.Paused), 3.0, "the others hold what it wrote");
            off.Switch(true);
            Run(20.0);
            Assert.AreEqual(1, W.ActingAuthorities().Count);
            Assert.AreNotSame(off, Auth, "it does not take the player back");
            Assert.IsTrue(off.Paused);
            Quiet(1, 2, 10, 14);
        }

        [Test]
        public void OwnerThatIsOffAndCannotBeReplacedSendsItsStateWhenItIsBack()
        {
            Start(2);
            PlayAll(LONG);
            SimClient off = Auth, viewer = Viewer;
            W.CfgI[AsoK.CI_TRANSFER_RULE] = AsoK.TRANSFER_STRICT;
            off.Switch(false);
            Run(1.0);
            Assert.IsNull(W.Authority(), "an owner that is off does not act for others");
            int reqId = viewer.SetPaused(true);
            Run(1.0);
            Assert.AreEqual(0, viewer.Trace.ResultsOf(reqId).Count, "and grants nothing");
            off.Switch(true);
            Until(() => W.Authority() == off, 4.0, "it acts again");
            Ok(viewer, reqId, 10.0);
            Until(() => viewer.Paused, 3.0, "and the viewer holds what it wrote");
            Quiet(1, 14);
        }

        [Test]
        public void AloneAndSwitchedOff_ThePlayerGoesOnAndAJoinerTakesOver()
        {
            Start(1);
            PlayAll(LONG);
            SimClient off = Auth;
            off.Switch(false);
            Run(20.0);
            Assert.AreSame(off, Auth, "there is nobody to hand over to");
            SimClient joiner = W.Join();
            Until(() => W.Authority() == joiner, 30.0, "the joiner acts");
            Assert.AreEqual(off.MediaId, joiner.MediaId);
            Ok(joiner, joiner.SetPaused(true));
            Quiet(1, 14);
        }

        [Test]
        public void JoinerIntoAnInstanceThatHasNotBootedKeepsItsDefaults()
        {
            SimProfile profile = SimProfile.Ordered();
            profile.JoinStateUnwritten = true;
            W = new SimWorld(profile, 1) { Mutation = Mutation };
            SimScript.Catalog(W);
            W.CfgI[AsoK.CI_DEFAULT_LOCKED] = 1;
            W.CfgI[AsoK.CI_DEFAULT_REPEAT] = AsoK.REPEAT_ALL;
            W.CfgI[AsoK.CI_DEFAULT_SHUFFLE] = 1;
            Check = new SimChecker(W);
            SimClient first = W.Join();
            Run(2.0);
            SimClient second = W.Join();
            P = new[] { first, second };
            Run(20.0);
            foreach (SimClient c in W.Clients)
            {
                Assert.AreEqual(1.0, c.D(AsoK.D_SPEED), "client " + c.Id);
                Assert.IsTrue(Flag(c, AsoK.F_LOCKED), "client " + c.Id);
                Assert.IsTrue(Flag(c, AsoK.F_SHUFFLE), "client " + c.Id);
                Assert.AreEqual(AsoK.REPEAT_ALL, (c.I(AsoK.I_FLAGS) & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT, "client " + c.Id);
            }
            Assert.AreSame(first, Auth, "nobody takes over from an owner that is still booting");
            Holds(1, 10, 14);
        }

        private SimClient Stateless()
        {
            SimClient c = JoinWithout(AsoK.SYNC_ALL);
            c.EventFault = name => name == "NetBeat" ? -1.0 : 0.0;
            Run(3.0);
            Assert.IsFalse(c.HasState);
            return c;
        }

        [Test]
        public void OwnerLeaves_OwnershipLandsOnAClientWithoutState()
        {
            Start(3);
            int media = PlayAll(LONG);
            int entry = Enqueue(Viewer, B);
            Ok(Auth, Auth.Advance(1));
            Ok(Auth, Auth.PlayUrl(LONG));
            Until(() => AllOn(LONG), 30.0, "playing again");
            int[] queue = Auth.QueueIds(), history = Auth.HistoryIds();
            media = Auth.MediaId;
            SimClient empty = Stateless();
            W.Net.ForcedNextOwner = empty.Id;
            W.Leave(Auth);
            Until(() => W.Authority() != null, 45.0, "a client with state takes over");
            Assert.AreNotSame(empty, Auth);
            Assert.AreEqual(0, Serials(empty));
            Assert.AreEqual(media, Auth.MediaId);
            Assert.AreEqual(queue, Auth.QueueIds());
            Assert.AreEqual(history, Auth.HistoryIds());
            Assert.AreNotEqual(0, entry);
            Holds(1, 22);
        }

        [Test]
        public void JoinerWithoutState_InASmallInstanceNeverTakesOwnership()
        {
            Start(2);
            PlayAll(LONG);
            SimClient empty = Stateless();
            Run(120.0);
            Assert.AreEqual(0, empty.Trace.Count(AsoK.CMD_TAKE_OWNERSHIP));
            Assert.AreEqual(AsoK.R_VIEWER, empty.Role);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Wake_CausesNoSyncedChange(bool clockStops)
        {
            SimProfile profile = SimProfile.Ordered();
            profile.SuspendClockStops = clockStops;
            profile.StaleOwnerViewMax = clockStops ? 0.5 : 5.0;
            Start(3, profile);
            PlayAll(LONG);
            SimClient old = Auth;
            int serials = Serials(old);
            W.Suspend(old);
            Until(() => W.Authority() != null && W.Authority() != old, 40.0, "a takeover");
            Ok(Auth, Auth.Seek(300.0));
            Run(20.0);
            int rev = Auth.I(AsoK.I_REV);
            W.Wake(old);
            // It sees itself as the owner for the whole stale time, whatever the wake drew, so the copies it missed arrive while it does.
            old.StaleViewUntil = W.Now + profile.StaleOwnerViewMax;
            W.At(old.StaleViewUntil, () => W.Net.SyncView(old));
            Run(AsoK.DEF_WAKE_HOLD + 8.0);
            Assert.AreEqual(serials, Serials(old));
            Assert.AreEqual(rev, Auth.I(AsoK.I_REV), "nothing the woken client did changed the state");
            Holds(10);
            Quiet(1, 14);
        }

        [Test]
        public void WokenViewerWithAStaleOwnershipView_TakesNothingFromTheNewAuthority()
        {
            Start(3);
            PlayAll(LONG);
            SimClient old = Auth, sleeper = Viewers[0], next = Viewers[1];
            W.Suspend(sleeper);
            Run(5.0);
            Enqueue(next, B);
            Takeover(next);
            Run(5.0);
            int serials = Serials(sleeper);
            int[] queue = next.QueueIds();
            W.Wake(sleeper);
            // For some seconds the woken client still sees the departed owner, which is in no roster.
            double until = W.Now + 4.0;
            while (W.Now < until)
            {
                if (sleeper.OwnerView == next.Id) sleeper.OwnerView = old.Id;
                Run(0.1);
            }
            if (sleeper.OwnerView == old.Id) sleeper.OwnerView = W.Net.TrueOwner;
            Run(AsoK.DEF_WAKE_HOLD + 8.0);
            Assert.AreSame(next, Auth);
            Assert.AreEqual(serials, Serials(sleeper), "the woken client wrote nothing");
            Assert.AreEqual(queue, Auth.QueueIds(), "the entry it slept through is still there");
            Holds(10);
            Quiet(1, 2, 14);
        }

        [Test]
        public void OldOwnersLastSerialisation_ArrivesAfterTheNewOwnersFirst()
        {
            Start(3);
            PlayAll(LONG);
            SimClient old = Auth, next = Viewers[0], third = Viewers[1];
            third.StateFault = snap => snap.Writer == old.Id ? 6.0 : 0.0;
            Ok(old, old.Seek(100.0));
            W.Net.ForcedNextOwner = next.Id;
            W.Leave(old);
            Until(() => W.Authority() == next, 30.0, "the takeover");
            Run(8.0);
            Assert.AreEqual(next.Id, third.I(AsoK.I_AUTH_ID), "the late state of the old owner was not applied");
            Assert.AreEqual(next.I(AsoK.I_REV), third.I(AsoK.I_REV));
            Quiet(1);
        }

        [Test]
        public void TakeoverByAClientWithOlderState_ThenPause()
        {
            Start(3);
            PlayAll(LONG);
            SimClient behind = Viewers[0], other = Viewers[1];
            behind.StateFault = snap => -1.0;
            behind.EventFault = name => name == "NetBeat" ? -1.0 : 0.0;
            Ok(other, other.Seek(300.0));
            Run(1.0);
            behind.StateFault = null;
            behind.EventFault = null;
            Takeover(behind);
            // A pause issued against a discSeq that the new authority never held would be refused as stale.
            Until(() => other.I(AsoK.I_REV) == behind.I(AsoK.I_REV), 10.0, "the other client holds the core of the new authority");
            Ok(other, other.SetPaused(true));
            Run(3.0);
            Assert.IsTrue(other.Paused);
            Assert.AreEqual(behind.I(AsoK.I_DISC_SEQ), other.I(AsoK.I_APPLIED_DISC_SEQ));
            Assert.AreEqual(AsoK.L_HOLD, other.LocalState);
            Position(other, behind.D(AsoK.D_ANCHOR_MEDIA), 0.5);
        }

        [Test]
        public void AuthorityLeavesBetweenAcknowledgingAnEnqueueAndSerialisingTheQueue()
        {
            Start(3);
            PlayAll(LONG);
            SimClient old = Auth, viewer = Viewers[1];
            foreach (SimClient c in Viewers) c.StateFault = snap => snap.Which == AsoK.SYNC_QUEUE && snap.Writer == old.Id ? -1.0 : 0.0;
            int reqId = viewer.Enqueue(B, "late");
            int entry = viewer.Trace.Requests[viewer.Trace.Requests.Count - 1].Arg;
            Until(() => old.Trace.Acks.Exists(a => a[1] == reqId), 3.0, "the old authority acknowledged");
            W.Net.ForcedNextOwner = Viewers[0].Id;
            W.Leave(old);
            Until(() => W.Authority() != null && Array.IndexOf(Auth.QueueIds(), entry) >= 0, 40.0, "the next authority adds the entry");
            Ok(viewer, reqId, 30.0);
            Quiet(2);
        }

        [Test]
        public void SeekResentAfterAnAuthorityHitch_IsAppliedOnce()
        {
            Start(3);
            PlayAll(LONG);
            SimClient viewer = Viewer;
            W.Freeze(Auth, AsoK.DEF_ACK_TIMEOUT + 1.0);
            double asked = W.Now;
            int reqId = viewer.Seek(200.0);
            Ok(viewer, reqId, 15.0);
            Assert.GreaterOrEqual(viewer.Trace.RequestsSent, 2);
            Run(5.0);
            Assert.AreEqual(1, Auth.Trace.Raises.FindAll(r => r.Kind == AsoK.RAISE_SEEK && r.At >= asked).Count);
            foreach (SimClient c in W.Clients) Assert.LessOrEqual(c.Backend.SeeksSince(asked), 1);
        }

        [Test]
        public void QueueClearResentAfterEntriesWereAdded_ClearsOnce()
        {
            Start(3);
            PlayAll(LONG);
            SimClient clearer = Viewers[0], adder = Viewers[1];
            Enqueue(adder, A);
            clearer.EventFault = Faults("NetAck", 1, -1.0);
            int reqId = clearer.QueueClear();
            Until(() => Auth.QueueIds().Length == 0, 3.0, "the clear is applied");
            int kept = Enqueue(adder, B);
            Ok(clearer, reqId, 15.0);
            Run(5.0);
            Assert.AreEqual(new[] { kept }, Auth.QueueIds(), "the resend did not clear the newer entry");
        }

        [Test]
        public void ResumeResentAfterAnotherUsersPause_IsAppliedOnce()
        {
            Start(3);
            PlayAll(LONG);
            SimClient resumer = Viewers[0], pauser = Viewers[1];
            Ok(pauser, pauser.SetPaused(true));
            Run(2.0);
            resumer.EventFault = Faults("NetAck", 1, -1.0);
            int reqId = resumer.SetPaused(false);
            Until(() => !Auth.Paused, 3.0, "resumed");
            Ok(pauser, pauser.SetPaused(true));
            Ok(resumer, reqId, 15.0);
            Run(5.0);
            Assert.IsTrue(Auth.Paused, "the resend did not undo the newer pause");
        }

        [Test]
        public void RequestSentDuringTheClaimSecond_CompletesWhenTheAuthorityActs()
        {
            Start(3);
            PlayAll(LONG);
            SimClient next = Viewers[0], viewer = Viewers[1];
            W.Net.ForcedNextOwner = next.Id;
            W.Leave(Auth);
            Until(() => next.Role == AsoK.R_CLAIM, 5.0, "the claim second");
            int reqId = viewer.Seek(250.0);
            Ok(viewer, reqId, AsoK.DEF_REQ_EXPIRY);
            Assert.AreSame(next, Auth);
            Holds(13);
        }

        [Test]
        public void RequestSentDuringAWakeHold_CompletesWhenTheAuthorityActs()
        {
            SimProfile profile = SimProfile.Ordered();
            profile.HungTake = SimProfile.HUNG_REVERTED;
            Start(3, profile);
            PlayAll(LONG);
            SimClient auth = Auth;
            W.Freeze(auth, 5.0);
            Run(5.1);
            Assert.AreEqual(AsoK.R_PASSIVE, auth.Role);
            int reqId = Viewer.Seek(250.0);
            Ok(Viewer, reqId, AsoK.DEF_REQ_EXPIRY);
            Holds(13);
        }

        [Test]
        public void RanksZeroToTwoCannotAct_OneTakeoverOneStart()
        {
            Start(6);
            Check.StrictStarts = true;
            PlayAll(SHORT);
            int entry = Enqueue(Viewer, A);
            Run(12.0);
            SimClient old = Auth;
            List<SimClient> stuck = Viewers.GetRange(0, 3);
            foreach (SimClient c in stuck) W.Freeze(c, 60.0);
            W.Net.ForcedNextOwner = stuck[0].Id;
            W.Leave(old);
            Until(() => W.Authority() != null && Auth.I(AsoK.I_ENTRY_ID) == entry, 60.0, "the entry starts");
            Run(70.0);
            int takes = 0;
            foreach (SimClient c in W.Clients) takes += c.Trace.Count(AsoK.CMD_TAKE_OWNERSHIP);
            Assert.AreEqual(1, takes);
            Quiet(1, 2, 14);
        }

        [Test]
        public void NextInEndedTwice_ThenPreviousTwice()
        {
            Start(3);
            int first = Enqueue(Auth, SHORT), second = Enqueue(Auth, A), third = Enqueue(Auth, B);
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == first, 10.0, "the queue starts");
            Ok(Auth, Auth.QueueRemove(second));
            Ok(Auth, Auth.QueueRemove(third));
            Until(() => Auth.Phase == AsoK.PHASE_ENDED, 40.0, "the only entry ends");
            SimClient viewer = Viewer;
            Result(viewer, viewer.Advance(1), AsoK.RES_OK);
            Run(1.0);
            viewer.Advance(1);
            Run(3.0);
            Assert.AreEqual(1, Array.FindAll(Auth.HistoryIds(), id => id == first).Length);
            Ok(viewer, viewer.PlayUrl(A));
            // The next request names the media it replaces (expectMediaId), so the viewer has to hold A first.
            Until(() => viewer.MediaId == Auth.MediaId, 5.0, "the viewer sees A");
            Ok(viewer, viewer.PlayUrl(B));
            Run(3.0);
            Ok(viewer, viewer.Advance(-1));
            Run(2.0);
            int cursor = Auth.I(AsoK.I_HIST_CURSOR);
            string once = Auth.UrlText(AsoK.U_MAIN);
            Ok(viewer, viewer.Advance(-1));
            Run(2.0);
            Assert.AreEqual(cursor + 1, Auth.I(AsoK.I_HIST_CURSOR));
            Assert.AreNotEqual(once, Auth.UrlText(AsoK.U_MAIN));
        }

        private int StartFromQueueThenMiss(SimClient next, int missed, out int second)
        {
            PlayAll(SHORT);
            int first = Enqueue(Auth, A);
            second = Enqueue(Auth, B);
            Run(1.0);
            SimClient old = Auth;
            NearEnd(old);
            next.StateFault = snap => (snap.Which & missed) != 0 ? -1.0 : 0.0;
            next.EventFault = name => name == "NetBeat" ? -1.0 : 0.0;
            Until(() => old.I(AsoK.I_ENTRY_ID) == first, 40.0, "the first entry starts");
            Run(1.5);
            next.StateFault = null;
            next.EventFault = null;
            return first;
        }

        [TestCase(AsoK.SYNC_CORE)]
        [TestCase(AsoK.SYNC_QUEUE)]
        public void NewAuthorityMissedOneOfCoreAndQueue_NoEntryLostNoneReplayed(int missed)
        {
            Start(3);
            Check.StrictStarts = true;
            SimClient next = Viewer;
            int second, first = StartFromQueueThenMiss(next, missed, out second);
            Takeover(next);
            Until(() => AllOn(A), 60.0, "the first entry plays");
            Assert.AreEqual(first, Auth.I(AsoK.I_ENTRY_ID));
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == second, 200.0, "the second entry follows");
            Assert.AreEqual(1, Array.FindAll(Auth.HistoryIds(), id => id == first).Length);
            Holds(2);
        }

        [TestCase(AsoK.PHASE_ENDED)]
        [TestCase(AsoK.PHASE_FAILED)]
        [TestCase(AsoK.PHASE_IDLE)]
        public void NewAuthorityHoldsTheNewQueueAndAnOldCoreThatPlaysNothing(int oldPhase)
        {
            Start(3);
            Check.StrictStarts = true;
            SimClient next = Viewer, old = Auth;
            if (oldPhase == AsoK.PHASE_ENDED) PlayAll(SHORT);
            if (oldPhase == AsoK.PHASE_FAILED) old.PlayUrl(DEAD);
            if (oldPhase != AsoK.PHASE_IDLE) Until(() => old.Phase == oldPhase && next.Phase == oldPhase, AsoK.DEF_FAIL_SKIP_CAP + 60.0, "the old core");
            next.StateFault = snap => snap.Which == AsoK.SYNC_CORE ? -1.0 : 0.0;
            next.EventFault = name => name == "NetBeat" ? -1.0 : 0.0;
            int entry = Enqueue(old, A);
            Until(() => next.I(AsoK.I_QPLAYING_ID) == entry, 10.0, "the next owner sees the mark");
            Assert.AreEqual(oldPhase, next.Phase);
            next.StateFault = null;
            next.EventFault = null;
            Takeover(next);
            Until(() => next.I(AsoK.I_ENTRY_ID) == entry && next.Phase != oldPhase, 60.0, "the marked entry starts once the authority is confirmed");
            Until(() => AllOn(A), 30.0, "and plays");
            Holds(2, 5);
        }

        [Test]
        public void CoreSerialisationFailsAndTheOwnerLeavesASecondLater()
        {
            Start(3);
            PlayAll(SHORT);
            int entry = Enqueue(Auth, A);
            SimClient old = Auth;
            old.FailSerialisations[AsoK.SYNC_CORE] = 5;
            Until(() => old.I(AsoK.I_ENTRY_ID) == entry, 40.0, "the old authority advances");
            Run(1.0);
            foreach (SimClient c in Viewers)
            {
                bool newQueue = c.I(AsoK.I_QPLAYING_ID) == entry, oldCore = c.I(AsoK.I_ENTRY_ID) != entry;
                Assert.IsFalse(newQueue && oldCore, "client " + c.Id + " holds the new queue with the old core");
            }
            W.Leave(old);
            Until(() => W.Authority() != null && AllOn(A), 90.0, "the entry plays under the next authority");
            Holds(2);
        }

        [Test]
        public void OldCoreNewQueueOldHistory_TwoMissedWrites()
        {
            Start(3);
            PlayAll(LONG);
            int entry = Enqueue(Auth, A);
            SimClient next = Viewer, old = Auth;
            Ok(old, old.Seek(560.0));
            Run(2.0);
            NearEnd(old);
            next.StateFault = snap => snap.Which != AsoK.SYNC_QUEUE ? -1.0 : 0.0;
            next.EventFault = name => name == "NetBeat" ? -1.0 : 0.0;
            Until(() => old.I(AsoK.I_ENTRY_ID) == entry, 60.0, "the old authority advances");
            Run(1.0);
            next.StateFault = null;
            next.EventFault = null;
            Takeover(next);
            Assert.AreEqual(LONG, next.UrlText(AsoK.U_MAIN), "it still holds the old core");
            Until(() => next.I(AsoK.I_ENTRY_ID) == entry, 120.0, "the old media plays to its end, then the marked entry");
            Assert.IsTrue(next.HistoryIds().Length >= 1);
            Quiet(1, 2);
        }

        [TestCase(AsoK.SYNC_QUEUE)]
        [TestCase(AsoK.SYNC_HISTORY)]
        public void OwnershipLandsOnAClientWithTheCoreButWithoutOneStore(int missing)
        {
            Start(3);
            PlayAll(LONG);
            int entry = Enqueue(Viewer, B);
            int[] history = Auth.HistoryIds();
            SimClient partial = JoinWithout(missing);
            partial.EventFault = name => name == "NetBeat" ? -1.0 : 0.0;
            Run(3.0);
            W.Net.ForcedNextOwner = partial.Id;
            W.Leave(Auth);
            Until(() => W.Authority() != null, 45.0, "a client with all three objects takes over");
            Assert.AreNotSame(partial, Auth);
            Assert.AreEqual(0, Serials(partial));
            Assert.Contains(entry, Auth.QueueIds());
            Assert.AreEqual(history, Auth.HistoryIds());
            Holds(22);
        }

        [TestCase(2)]
        [TestCase(1)]
        public void PartialClientWithNobodyToReplaceIt_ProceedsAfterTheFallback(int remaining)
        {
            Start(2);
            PlayAll(LONG);
            SimClient partial = JoinWithout(AsoK.SYNC_QUEUE);
            partial.EventFault = name => name == "NetBeat" || name == "NetAck" ? -1.0 : 0.0;
            Run(3.0);
            SimClient other = Viewers.Find(c => c != partial);
            if (remaining == 2) other.StateFault = snap => -1.0;
            else W.Leave(other);
            if (remaining == 2) W.Profile.JoinStateLoss = 1.0;
            SimClient empty = remaining == 2 ? W.Join() : null;
            if (remaining == 2) W.Leave(other);
            W.Net.ForcedNextOwner = partial.Id;
            double left = W.Now;
            W.Leave(Auth);
            Until(() => W.Authority() == partial, AsoK.DEF_PARTIAL_FALLBACK + 20.0, "the partial client proceeds");
            if (remaining == 1) Assert.Less(W.Now - left, AsoK.DEF_PARTIAL_FALLBACK, "at once when it is alone");
            else Assert.GreaterOrEqual(W.Now - left, AsoK.DEF_PARTIAL_FALLBACK - 1.0);
            Assert.IsTrue(empty == null || !empty.Acting);
            Holds(22);
        }

        [Test]
        public void NextOwnerMissedAQueueWriteButHeardTheHeartbeat()
        {
            Start(3);
            PlayAll(LONG);
            SimClient behind = Viewers[0], current = Viewers[1], old = Auth;
            behind.StateFault = snap => snap.Which == AsoK.SYNC_QUEUE ? -1.0 : 0.0;
            behind.EventFault = name => name == "NetAck" ? -1.0 : 0.0;
            int entry = Enqueue(current, B);
            Until(() => behind.I(AsoK.I_BEAT_QREV) == old.I(AsoK.I_QREV), 6.0, "the heartbeat names the new queue");
            W.Net.ForcedNextOwner = behind.Id;
            W.Leave(old);
            Until(() => W.Authority() != null, 45.0, "a takeover");
            Assert.AreSame(current, Auth, "the client with the new queue acts");
            Assert.AreEqual(0, Serials(behind));
            Assert.Contains(entry, Auth.QueueIds());
            Holds(2, 22);
        }

        [Test]
        public void FiveSeeks_TheAcknowledgementOfTheFirstIsDelayed()
        {
            Start(3);
            PlayAll(LONG);
            SimClient viewer = Viewer;
            viewer.EventFault = Faults("NetAck", 1, AsoK.DEF_ACK_TIMEOUT + 1.5);
            double from = W.Now;
            int[] ids = new int[5];
            for (int i = 0; i < 5; i++)
            {
                ids[i] = viewer.Seek(100.0 + 50.0 * i);
                Run(0.7);
            }
            foreach (int id in ids) Ok(viewer, id, 20.0);
            Run(5.0);
            Assert.AreEqual(5, Auth.Trace.Raises.FindAll(r => r.Kind == AsoK.RAISE_SEEK && r.At >= from).Count);
            Assert.That(AsoSync.SharedTarget(Auth.Bag), Is.InRange(300.0, 320.0), "the last seek stands");
        }

        [Test]
        public void EightRequestsReorderedSoThatTheOldestArrivesLast_ThenItsResend()
        {
            Start(3);
            PlayAll(LONG);
            SimClient viewer = Viewer, auth = Auth;
            bool first = true;
            auth.EventFault = name =>
            {
                if (!name.StartsWith("NetReq", StringComparison.Ordinal) || !first) return 0.0;
                first = false;
                return 2.0;
            };
            double from = W.Now;
            int oldest = viewer.Seek(400.0);
            int[] ids = new int[7];
            for (int i = 0; i < ids.Length; i++) ids[i] = viewer.SetTitle("title " + i);
            Ok(viewer, oldest, 15.0);
            foreach (int id in ids) Ok(viewer, id, 15.0);
            Run(AsoK.DEF_ACK_TIMEOUT + 3.0);
            Assert.AreEqual(1, auth.Trace.Raises.FindAll(r => r.Kind == AsoK.RAISE_SEEK && r.At >= from).Count);
            Holds(13);
        }

        [Test]
        public void TheTitleOfAWaitingEntryReachesEveryoneAndGoesAlongWhenItPlays()
        {
            Start(4);
            PlayAll(LONG);
            SimClient adder = Viewers[0], other = Viewers[1];
            Ok(adder, adder.Enqueue(B));
            int entryId = adder.Trace.Requests[adder.Trace.Requests.Count - 1].Arg;
            Until(() => W.Clients.TrueForAll(c => AsoQueue.Contains(c.Bag, entryId)), 5.0, "everyone sees the entry");
            foreach (SimClient c in W.Clients) ((int[])c.Bag[AsoK.BAG_CFG_TIERS])[AsoK.ACT_TITLE] = AsoK.TIER_INSTANCE_OWNER;
            Assert.AreEqual(-1, other.SetQueueTitle(entryId, "not yours"));
            Assert.AreEqual(AsoK.RES_PERMISSION, other.I(AsoK.I_LAST_REFUSAL));
            Ok(adder, adder.SetQueueTitle(entryId, "found"));
            Until(() => W.Clients.TrueForAll(c => TitleOf(c, entryId) == "found"), 5.0, "everyone sees the title");
            Result(adder, adder.SetQueueTitle(entryId, "again"), AsoK.RES_DUPLICATE);
            Ok(Auth, Auth.Advance(1));
            Until(() => AllOn(B), 45.0, "the entry plays");
            Assert.IsTrue(W.Clients.TrueForAll(c => ((string[])c.Bag[AsoK.BAG_S])[AsoK.S_TITLE] == "found"));
            Result(adder, adder.SetQueueTitle(entryId, "late"), AsoK.RES_STALE);
            Holds(2, 13);
        }

        private static string TitleOf(SimClient c, int entryId)
        {
            return ((string[])c.Bag[AsoK.BAG_Q_TITLE])[AsoQueue.IndexOf(c.Bag, entryId)];
        }

        [Test]
        public void SubtitleRemoveResentAfterATakeoverThatShiftedTheTracks()
        {
            Start(3);
            PlayAll(LONG);
            SimClient viewer = Viewers[1];
            Ok(viewer, viewer.AddSubtitle("https://subs.example/en.vtt", "en"));
            Ok(viewer, viewer.AddSubtitle("https://subs.example/ja.vtt", "ja"));
            Run(2.0);
            viewer.EventFault = Faults("NetAck", 1, -1.0);
            int remove = viewer.RemoveSubtitle(0);
            Run(0.5);
            Takeover(Viewers[0]);
            // The first copy was applied, so the resend finds another URL at that index: RES_STALE.
            Result(viewer, remove, AsoK.RES_STALE, AsoK.DEF_REQ_EXPIRY);
            VRC.SDKBase.VRCUrl[] left = (VRC.SDKBase.VRCUrl[])Auth.Bag[AsoK.BAG_SUB_URL];
            Assert.AreEqual(1, left.Length);
            Assert.AreEqual("https://subs.example/ja.vtt", left[0].Get());
        }

        [Test]
        public void SubtitleAddResent_GivesOneTrack()
        {
            Start(3);
            PlayAll(LONG);
            SimClient viewer = Viewer;
            viewer.EventFault = Faults("NetAck", 2, -1.0);
            Ok(viewer, viewer.AddSubtitle("https://subs.example/en.vtt", "en"), AsoK.DEF_REQ_EXPIRY);
            Run(3.0);
            Assert.AreEqual(1, ((VRC.SDKBase.VRCUrl[])Auth.Bag[AsoK.BAG_SUB_URL]).Length);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void RequestByTheOwnerWhileItIsNotActing(int situation)
        {
            SimProfile profile = SimProfile.Ordered();
            profile.HungTake = SimProfile.HUNG_REVERTED;
            Start(3, profile);
            PlayAll(LONG);
            SimClient owner;
            if (situation == 0)
            {
                owner = Viewer;
                W.Net.ForcedNextOwner = owner.Id;
                W.Leave(Auth);
                Until(() => owner.Role == AsoK.R_CLAIM, 5.0, "the claim second");
            }
            else if (situation == 1)
            {
                owner = Auth;
                W.Freeze(owner, 6.0);
                Run(6.1);
                Assert.AreEqual(AsoK.R_PASSIVE, owner.Role);
            }
            else
            {
                owner = Auth;
                W.Freeze(owner, 6.0);
                Until(() => owner.Awake && owner.IsAuthority && !owner.Acting, 6.1 + AsoK.DEF_WAKE_HOLD + 2.0, "authority again, not yet confirmed");
            }
            int sent = owner.Trace.RequestsSent;
            int reqId = owner.Seek(250.0);
            Assert.Greater(reqId, 0);
            Until(() => owner.Acting, AsoK.DEF_CONFIRM_TIMEOUT + AsoK.DEF_WAKE_HOLD + 5.0, "the owner acts");
            double acting = W.Now;
            Ok(owner, reqId, Tick + 0.5);
            Assert.Less(W.Now - acting, Tick + 0.5);
            Assert.AreEqual(sent, owner.Trace.RequestsSent);
            Holds(13, 25);
        }

        [Test]
        public void JoinerSeesItselfAsOwnerBeforeItIsSettled()
        {
            SimProfile profile = SimProfile.Ordered();
            profile.JoinerSelfOwner = 1.0;
            profile.SettleMin = 1.5;
            Start(3, profile);
            PlayAll(LONG);
            SimClient auth = Auth;
            int seq = auth.I(AsoK.I_AUTH_SEQ);
            for (int i = 0; i < 5; i++)
            {
                SimClient joiner = W.Join();
                Run(4.0);
                Assert.AreEqual(0, joiner.Trace.FullBeats + joiner.Trace.HollowBeats, "no beat before it is settled");
                Assert.AreEqual(0, Serials(joiner));
            }
            Assert.AreSame(auth, Auth);
            Assert.AreEqual(seq, auth.I(AsoK.I_AUTH_SEQ), "the authority was not disturbed");
        }

        [Test]
        public void StaleExOwnerRepeatsAFullBeatForAMinute()
        {
            Start(3);
            PlayAll(LONG);
            int next = Queued(B);
            Ok(Auth, Auth.Seek(520.0));
            Run(5.0);
            SimClient auth = Auth;
            int seq = auth.I(AsoK.I_AUTH_SEQ);
            int ex = Viewer.Id;
            int steppedBack = 0;
            for (int i = 0; i < 15; i++)
            {
                auth.Net(AsoK.EV_NET_BEAT, ex, 4242, 1, 2, 3);
                if (auth.Role == AsoK.R_CLAIM) steppedBack++;
                Run(AsoK.DEF_BEAT_INTERVAL);
            }
            Assert.AreEqual(1, steppedBack, "one challenge per foreign epoch");
            Assert.AreEqual(3, Tallies()[1], "the tallies were kept");
            Assert.AreNotEqual(seq, auth.I(AsoK.I_AUTH_SEQ));
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, 40.0, "the end rule fires on time");
            Holds(14);
        }

        [Test]
        public void FourSecondFreezeOfTheAuthorityWhilePlaying()
        {
            SimProfile profile = SimProfile.Ordered();
            profile.HungTake = SimProfile.HUNG_REVERTED;
            Start(3, profile);
            int media = PlayAll(LONG);
            SimClient auth = Auth;
            W.Freeze(auth, 4.0);
            Run(4.05);
            Assert.AreEqual(AsoK.R_PASSIVE, auth.Role);
            Assert.AreEqual(AsoK.DEF_CLAIM_CONFIRM, auth.D(AsoK.D_PASSIVE_HOLD), 1e-6, "too short for a takeover to have completed");
            double woke = W.Now;
            // The passive owner counts as a viewer by its role: the request has to come from another client.
            SimClient viewer = Viewers.Find(c => c != auth);
            int reqId = viewer.Seek(100.0);
            Until(() => auth.IsAuthority, AsoK.DEF_CLAIM_CONFIRM + Tick + 0.5, "it resumes");
            Ok(viewer, reqId, AsoK.DEF_ACK_TIMEOUT + 3.0);
            Assert.Less(W.Now - woke, AsoK.DEF_ACK_TIMEOUT + 3.0);
            Assert.AreEqual(media, Auth.MediaId);
        }

        [Test]
        public void HungOwner_SetOwnerNeverResolvesForThreeCandidates()
        {
            Start(4, SimProfile.HungNever());
            PlayAll(SHORT);
            int entry = Enqueue(Viewer, A);
            SimClient hung = Auth;
            int media = hung.MediaId;
            int[] queue = hung.QueueIds();
            W.Freeze(hung, 10000.0);
            double from = W.Now;
            Run(200.0);
            List<double> waits = new List<double>();
            foreach (SimClient c in W.Clients)
            {
                if (c == hung) continue;
                Assert.AreEqual(media, c.MediaId);
                // A claimant that becomes an unconfirmed authority restamps its copy without changing the queue.
                Assert.AreEqual(queue, c.QueueIds());
                Assert.IsFalse(c.Acting);
                Assert.IsFalse(c.Trace.Serials.Exists(s => s.Sent), "client " + c.Id + " wrote synced state");
                Assert.Less(c.Trace.Serials.FindAll(s => s.At >= from).Count, 60, "client " + c.Id + " retries with a growing wait, not once a second");
                waits.Add(c.D(AsoK.D_CONFIRM_WAIT));
            }
            Assert.IsTrue(waits.Exists(w => w > AsoK.DEF_CONFIRM_TIMEOUT), "the wait grows");
            W.Leave(hung);
            Until(() => W.Authority() != null && Auth.I(AsoK.I_ENTRY_ID) == entry, 90.0, "one authority continues the playlist");
            Quiet(1, 14, 25);
        }

        [Test]
        public void HungOwner_SetOwnerIsReverted()
        {
            Start(3, SimProfile.HungReverted());
            int media = PlayAll(LONG);
            SimClient hung = Auth;
            W.Freeze(hung, 40.0);
            Until(() => Viewers.Exists(c => c.Trace.Count(AsoK.CMD_TAKE_OWNERSHIP) > 0), 30.0, "a candidate tries");
            SimClient candidate = W.Clients.Find(c => c.Trace.Count(AsoK.CMD_TAKE_OWNERSHIP) > 0);
            Until(() => candidate.OwnerView == hung.Id && candidate.Role == AsoK.R_VIEWER, 6.0, "the take is reverted");
            // Until the revert it sees itself as owner and serialises unconfirmed, but nothing of it is sent.
            Assert.IsFalse(candidate.Trace.Serials.Exists(s => s.Sent));
            Assert.IsFalse(candidate.Trace.Serials.Exists(s => s.Confirmed));
            Assert.AreEqual(media, candidate.MediaId);
            foreach (SimClient c in W.Clients)
            {
                if (c != candidate) Assert.AreEqual(hung.I(AsoK.I_AUTH_SEQ), c.I(AsoK.I_AUTH_SEQ), "client " + c.Id + " holds the epoch of the hung owner");
            }
        }

        [Test]
        public void SelfTakenOwnershipWithEveryOtherClientFrozen()
        {
            Start(3);
            PlayAll(SHORT);
            int entry = Enqueue(Auth, A);
            SimClient lone = Viewers[0], old = Auth;
            foreach (SimClient c in Viewers) if (c != lone) c.MarksSuspended = false;
            old.MarksSuspended = false;
            W.Freeze(Viewers.Find(c => c != lone), 10000.0);
            W.Freeze(old, 10000.0);
            Until(() => lone.IsAuthority, AsoK.DEF_OWNER_SILENT + 20.0, "the lone client takes the ownership");
            double took = W.Now;
            Assert.IsFalse(lone.Acting);
            Until(() => lone.Acting, AsoK.DEF_CONFIRM_TIMEOUT + 2.0, "it proceeds after hearing from nobody");
            Assert.GreaterOrEqual(W.Now - took, AsoK.DEF_CONFIRM_TIMEOUT - 1.5);
            Until(() => lone.I(AsoK.I_ENTRY_ID) == entry, 60.0, "and continues the playlist");
            Holds(25);
        }

        [Test]
        public void StepWithNoOwnerAnEmptyRosterAndANaNSample()
        {
            Start(3);
            PlayAll(LONG);
            SimClient viewer = Viewer;
            viewer.OwnerView = -1;
            viewer.PostRoster(new int[0], new int[0]);
            viewer.ForcedSamplePos = double.NaN;
            viewer.ForcedSampleDur = double.NegativeInfinity;
            Run(2.0);
            Assert.AreEqual(AsoK.R_VIEWER, viewer.Role);
            Assert.AreNotEqual(AsoK.NO_TIME, viewer.D(AsoK.D_OWNER_MISSING_SINCE));
            viewer.ForcedSamplePos = -5.0;
            viewer.ForcedSampleDur = double.NaN;
            SimClient auth = Auth;
            auth.ForcedSamplePos = double.PositiveInfinity;
            auth.ForcedSampleDur = double.NaN;
            auth.PostRoster(new int[0], new int[0]);
            auth.PostRoster(new[] { 77 }, new[] { 0 });
            Run(2.0);
            viewer.ForcedSamplePos = viewer.ForcedSampleDur = null;
            auth.ForcedSamplePos = auth.ForcedSampleDur = null;
            viewer.OwnerView = W.Net.TrueOwner;
            Quiet(14, 23);
        }

        [Test]
        public void QueueStaysInsideItsByteBudget()
        {
            Start(3);
            PlayAll(LONG);
            SimClient viewer = Viewer;
            int refused = 0;
            for (int i = 0; i < 24; i++)
            {
                int reqId = viewer.Enqueue("https://media.example/" + new string('q', 300) + i + ".mp4", "entry " + i);
                Assert.Greater(reqId, 0, "refused locally with " + viewer.I(AsoK.I_LAST_REFUSAL));
                Until(() => viewer.Trace.ResultOf(reqId) >= 0, 15.0, "a result for enqueue " + i);
                if (viewer.Trace.ResultOf(reqId) == AsoK.RES_QUEUE_BYTES) refused++;
                Run(1.0);
            }
            Holds(11);
            Assert.Greater(refused, 0, "the byte budget refuses before the entry cap does");
        }

        [Test]
        public void QueueClearResentToANewAuthority_DoesNotClearAgain()
        {
            Start(4);
            PlayAll(LONG);
            SimClient clearer = Viewers[0], adder = Viewers[1], next = Viewers[2];
            Enqueue(adder, A);
            clearer.EventFault = name => name == "NetAck" ? -1.0 : 0.0;
            int reqId = clearer.QueueClear();
            Until(() => Auth.QueueIds().Length == 0, 3.0, "the clear is applied");
            int kept = Enqueue(adder, B);
            Until(() => Array.IndexOf(next.QueueIds(), kept) >= 0, 5.0, "the next authority holds the newer entry");
            // The new authority has no dedupe table from the old one: the queue stamp in the request is what refuses the resend.
            Takeover(next);
            clearer.EventFault = null;
            Until(() => clearer.Trace.ResultOf(reqId) >= 0, 25.0, "a result for the clear");
            Run(5.0);
            Assert.AreEqual(new[] { kept }, Auth.QueueIds(), "the resend did not clear the newer entry");
        }

        [Test]
        public void HungOwner_AViewerThatSeesTheHungOwnerKeepsTheCandidateUnconfirmed()
        {
            Start(2, SimProfile.HungNever());
            int media = PlayAll(LONG);
            SimClient hung = Auth, candidate = Viewer;
            W.Freeze(hung, 10000.0);
            // It has no state, so it cannot take over, but it tells whoever sends it a full beat that the hung client is the owner.
            SimClient late = JoinWithout(AsoK.SYNC_ALL);
            Until(() => candidate.IsAuthority, 60.0, "the candidate takes the ownership for itself");
            double until = W.Now + 3.0 * AsoK.DEF_CONFIRM_TIMEOUT;
            while (W.Now < until)
            {
                Run(0.25);
                Assert.IsFalse(candidate.Acting, "the candidate acts although an awake client sees another owner");
            }
            Assert.IsFalse(late.HasState);
            Assert.AreEqual(media, candidate.MediaId);
            Holds(25);
        }

        // The core and the queue of the next owner agree with each other, but both are older than its history.
        [Test]
        public void NextOwnerMissedCoreAndQueueButHoldsTheNewHistory_NothingIsPlayedTwice()
        {
            SimClient next;
            int first = PlayTwoEntriesUnseen(AsoK.SYNC_CORE | AsoK.SYNC_QUEUE, out next);
            Assert.AreEqual(next.I(AsoK.I_REV), next.I(AsoK.I_REV_SEEN), "its core and its queue agree");
            Assert.Contains(first, next.HistoryIds(), "and its history is newer than both");
            Assert.Contains(first, next.QueueIds());
            Takeover(next);
            Until(() => Array.IndexOf(next.QueueIds(), first) < 0, 10.0, "the played entry leaves the queue");
            Ok(next, next.Advance(1));
            Run(10.0);
            Quiet(1, 2);
        }

        // Only the cores of the two starts reached the next owner.
        [Test]
        public void NextOwnerMissedQueueAndHistoryOfTwoStarts_TheFirstEntryIsNotStartedAgain()
        {
            SimClient next;
            int first = PlayTwoEntriesUnseen(AsoK.SYNC_QUEUE | AsoK.SYNC_HISTORY, out next);
            Check.StrictStarts = true;
            Assert.Contains(first, next.QueueIds());
            Assert.IsFalse(Array.IndexOf(next.HistoryIds(), first) >= 0, "nothing it holds now says the first entry was played");
            Takeover(next);
            Until(() => Array.IndexOf(next.QueueIds(), first) < 0, 10.0, "the played entry leaves the queue");
            Ok(next, next.Advance(1));
            Run(10.0);
            Quiet(1, 2);
        }

        private int PlayTwoEntriesUnseen(int missed, out SimClient next)
        {
            Start(3);
            PlayAll(LONG);
            int first = Queued(A), second = Queued(B);
            SimClient old = Auth, nextOwner = Viewer;
            next = nextOwner;
            Until(() => nextOwner.QueueIds().Length == 2, 5.0, "the next owner holds both entries");
            nextOwner.StateFault = snap => (snap.Which & missed) != 0 ? -1.0 : 0.0;
            nextOwner.EventFault = name => name == "NetBeat" ? -1.0 : 0.0;
            Ok(old, old.Advance(1));
            Assert.AreEqual(first, old.I(AsoK.I_ENTRY_ID));
            Run(2.0);
            Ok(old, old.Advance(1));
            Assert.AreEqual(second, old.I(AsoK.I_ENTRY_ID));
            Run(2.0);
            Assert.AreEqual((missed & AsoK.SYNC_CORE) != 0 ? 0 : second, nextOwner.I(AsoK.I_ENTRY_ID), "the core it holds");
            nextOwner.StateFault = null;
            nextOwner.EventFault = null;
            return first;
        }

        // State written under an ownership that VRChat never granted is stamped above all other writes, but reached nobody.
        [TestCase(SimProfile.HUNG_REVERTED)]
        [TestCase(SimProfile.HUNG_NEVER)]
        public void ClientThatActedForItselfWakesAsOwner_TakesTheStateThatWentOut(int hungTake)
        {
            SimProfile profile = SimProfile.Ordered();
            profile.HungTake = hungTake;
            profile.NoOwnerMin = profile.NoOwnerMax = 1.0;
            profile.StaleOwnerViewMax = 0.0;
            Start(4, profile);
            PlayAll(LONG);
            SimClient hung = Auth, sleeper = Viewers[0], writer = Viewers[1], witness = Viewers[2];
            W.Suspend(hung);
            W.Suspend(writer);
            W.Suspend(witness);
            Until(() => sleeper.Acting, 60.0, "the client that is alone acts for itself");
            for (int i = 0; i < 6; i++)
            {
                Until(() => sleeper.Acting, 20.0, "it acts again");
                sleeper.Enqueue(B);
                Run(3.0);
            }
            Assert.IsFalse(sleeper.Trace.Serials.Exists(s => s.Sent), "nothing it wrote went out");
            W.Suspend(sleeper);
            W.Net.ForcedNextOwner = writer.Id;
            W.Leave(hung);
            W.Wake(writer);
            W.Wake(witness);
            Until(() => W.Authority() == writer, 45.0, "the client that slept takes over");
            int entry = Enqueue(writer, A);
            Until(() => Array.IndexOf(witness.QueueIds(), entry) >= 0, 10.0, "the entry went out");
            Assert.Less(writer.I(AsoK.I_QREV) & 0xFFFFF, sleeper.I(AsoK.I_QREV) & 0xFFFFF, "the unsent writes count higher");
            W.Net.ForcedNextOwner = sleeper.Id;
            W.Leave(writer);
            W.Wake(sleeper);
            Until(() => W.Authority() != null, 45.0, "an authority");
            Assert.Contains(entry, Auth.QueueIds(), "the accepted entry is still there");
            Quiet(1, 2, 14);
        }

        // An authority that comes back with its own copy must still know the requests applied in it.
        [Test]
        public void AuthorityComesBackWithItsOwnCopy_ARequestWhoseAnswerWasLostIsNotAppliedAgain()
        {
            SimProfile profile = SimProfile.Ordered();
            profile.HungTake = SimProfile.HUNG_REVERTED;
            profile.SuspendDeliversOnWake = false;
            Start(3, profile);
            PlayAll(LONG);
            SimClient auth = Auth, requester = Viewers[0], other = Viewers[1];
            int before = auth.I(AsoK.I_REV);
            requester.SetRepeat(AsoK.REPEAT_ONE);
            // It sleeps before the answer has crossed the network.
            bool slept = false;
            W.AfterStep += c =>
            {
                if (slept || auth.I(AsoK.I_REV) == before) return;
                slept = true;
                W.Suspend(requester);
            };
            Until(() => slept, 2.0, "the request is applied");
            Ok(auth, auth.SetRepeat(AsoK.REPEAT_NONE));
            W.Suspend(auth);
            Until(() => other.Trace.FullBeats > 0, 45.0, "another client acts for itself");
            W.Wake(auth);
            W.Wake(requester);
            Until(() => W.Authority() == auth, 60.0, "it is the authority again");
            Run(20.0);
            Assert.AreEqual(0, auth.I(AsoK.I_FLAGS) & AsoK.F_REPEAT_MASK, "the older request did not come back over the newer one");
            Quiet(1, 13, 14);
        }

        // The second doubt begins before a tick has seen the first one end.
        [Test]
        public void NewEpochEndsOneDoubtAndBeginsAnother_TheWaitStartsAgain()
        {
            SimProfile profile = SimProfile.Ordered();
            profile.SyncDelayMax = 0.06;
            profile.EventDelayMax = 0.05;
            Start(3, profile);
            PlayAll(LONG);
            SimClient behind = Viewer, old = Auth;
            behind.StateFault = snap => snap.Which == AsoK.SYNC_HISTORY ? -1.0 : 0.0;
            Ok(old, old.PlayUrl(A));
            Run(AsoK.DEF_PARTIAL_FALLBACK + 6.0);
            Assert.IsTrue(behind.HasState, "nobody answered the first doubt for PARTIAL_FALLBACK");
            int epoch = old.I(AsoK.I_AUTH_SEQ);
            // An owner whose tick was late by more than LOCAL_GAP comes back with a new epoch.
            W.Freeze(old, 4.0);
            Until(() => behind.I(AsoK.I_AUTH_SEQ) != epoch, 20.0, "the core of the new epoch");
            Run(2.0);
            Assert.AreNotEqual(old.I(AsoK.I_HREV), behind.I(AsoK.I_HREV));
            Assert.IsFalse(behind.HasState, "a second or two of the second doubt have passed");
            W.Net.ForcedNextOwner = behind.Id;
            W.Leave(old);
            Until(() => W.Authority() != null, 45.0, "an authority");
        }

        // The second doubt begins with a core held in the receive slots, applied before the end of the first doubt was seen.
        [Test]
        public void HeldCoreOfANewEpochBeginsAnotherDoubt_TheWaitStartsAgain()
        {
            SimProfile profile = SimProfile.Ordered();
            profile.SyncDelayMax = 0.06;
            profile.EventDelayMax = 0.05;
            profile.NoOwnerMin = profile.NoOwnerMax = 1.0;
            Start(3, profile);
            PlayAll(LONG);
            SimClient behind = Viewers[0], next = Viewers[1], old = Auth;
            behind.StateFault = snap => snap.Which == AsoK.SYNC_CORE ? -1.0 : 0.0;
            Ok(old, old.SetRepeat(AsoK.REPEAT_ONE));
            Run(AsoK.DEF_PARTIAL_FALLBACK - 4.0);
            Assert.IsFalse(behind.HasState, "in doubt about the core");
            behind.StateFault = snap => snap.Which == AsoK.SYNC_CORE && snap.Writer == old.Id ? 0.5 : snap.Which == AsoK.SYNC_HISTORY ? -1.0 : 0.0;
            Ok(old, old.SetRepeat(AsoK.REPEAT_NONE));
            Run(0.3);
            W.Net.ForcedNextOwner = next.Id;
            W.Leave(old);
            Until(() => behind.I(AsoK.I_RX_HELD) == AsoK.SYNC_CORE, 1.0, "the core arrives while nobody is the owner");
            // No tick comes between the heartbeat of the new authority and its core.
            bool dropped = false;
            W.AfterStep += c =>
            {
                if (dropped || !next.IsAuthority) return;
                dropped = true;
                behind.DropNext(AsoK.EV_TIMER, AsoK.T_TICK);
            };
            Until(() => behind.I(AsoK.I_AUTH_ID) == next.Id, 10.0, "the core of the new epoch");
            Run(6.0);
            Assert.AreNotEqual(next.I(AsoK.I_HREV), behind.I(AsoK.I_HREV));
            Assert.IsFalse(behind.HasState, "a few seconds of the second doubt have passed");
        }

        // A player who never received the state boots the instance anew, with stamps that count from one.
        [Test]
        public void SleeperHoldsAnOlderStateThatCountsHigher_TakesTheStateThatWentOut()
        {
            SimProfile profile = SimProfile.Ordered();
            Start(2, profile);
            PlayAll(LONG);
            SimClient first = Auth, sleeper = Viewer;
            for (int i = 0; i < 12; i++)
            {
                Ok(first, first.QueueRemove(Enqueue(first, B)));
                Run(1.0);
            }
            W.Suspend(sleeper);
            W.Leave(first);
            profile.JoinStateLoss = 1.0;
            SimClient fresh = W.Join();
            Until(() => fresh.Acting, 60.0, "the player who joined starts anew");
            Ok(fresh, fresh.PlayUrl(LONG));
            int entry = Enqueue(fresh, A);
            Run(3.0);
            Assert.Less(fresh.I(AsoK.I_QREV) & 0xFFFFF, sleeper.I(AsoK.I_QREV) & 0xFFFFF);
            W.Leave(fresh);
            // It wakes with the view it fell asleep with.
            profile.StaleOwnerViewMax = 2.0;
            W.Wake(sleeper);
            Until(() => W.Authority() == sleeper, 45.0, "the sleeper takes over");
            Assert.Contains(entry, sleeper.QueueIds(), "the accepted entry is still there");
            Quiet(1, 2, 14);
        }

        [Test]
        public void ReportToANewAuthorityIsLost_ItActsWithinThirtySeconds()
        {
            Start(3);
            PlayAll(LONG);
            SimClient next = Viewers[0];
            next.EventFault = name => name == "NetBeat" || name == "NetReport" ? -1.0 : 0.0;
            Until(() => next.IsAuthority, 45.0, "a viewer that hears nothing of the owner takes over");
            double since = W.Now;
            Run(3.0);
            next.EventFault = null;
            Assert.IsFalse(next.Acting, "nobody told it that it is the owner");
            Until(() => next.Acting, SimProperty.QUIET, "it acts");
            Assert.Less(W.Now - since, SimProperty.QUIET);
            Quiet(1, 14);
        }
    }
}
