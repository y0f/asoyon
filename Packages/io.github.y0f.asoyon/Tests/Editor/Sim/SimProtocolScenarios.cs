using System;
using Asoyon.Core;
using NUnit.Framework;

namespace Asoyon.Tests.Sim
{
    // What the protocol review found against 5.6, 5.10, 5.11 and 5.12.
    public class SimProtocolScenarios : SimScenario
    {
        private const string ENTRY_FILE = "https://media.example/entry.mp4";

        private static double Miss(string name)
        {
            return name == "NetBeat" ? -1.0 : 0.0;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void MissedQueueWriteIsRepairedAfterACandidateWentBackToTheClaim(bool another)
        {
            Start(another ? 3 : 2, SimProfile.HungNever());
            Check.StrictStarts = true;
            W.Media[ENTRY_FILE] = SimMedia.File(20.0);
            SimClient old = Auth, candidate = Viewers[0], next = Viewers[Viewers.Count - 1];
            PlayAll(SHORT);
            int first = Enqueue(old, ENTRY_FILE), second = Enqueue(old, A), third = Enqueue(old, B);
            Until(() => old.I(AsoK.I_ENTRY_ID) == first && AllOn(ENTRY_FILE), 60.0, "the first entry plays");
            NearEnd(old);
            foreach (SimClient c in Viewers)
            {
                c.StateFault = snap => (snap.Which & AsoK.SYNC_QUEUE) != 0 ? -1.0 : 0.0;
                c.EventFault = Miss;
            }
            Until(() => old.I(AsoK.I_ENTRY_ID) == second && Viewers.TrueForAll(c => c.I(AsoK.I_ENTRY_ID) == second), 40.0, "the second entry starts");
            Run(1.5);
            W.Freeze(old, 10000.0);
            foreach (SimClient c in Viewers)
            {
                c.StateFault = null;
                c.EventFault = null;
                Assert.AreEqual(first, c.I(AsoK.I_QPLAYING_ID), "the queue write of the start is missing");
            }
            JoinWithout(AsoK.SYNC_ALL);
            SimClient claimant = null;
            Until(() => (claimant = W.AwakeClients().Find(c => c.IsAuthority)) != null, 60.0, "a candidate takes the ownership for itself");
            int epoch = claimant.I(AsoK.I_AUTH_SEQ);
            Until(() => claimant.IsAuthority && claimant.I(AsoK.I_AUTH_SEQ) != epoch, 60.0, "it went back to the claim and returned");
            Assert.IsFalse(claimant.Acting);
            W.Net.ForcedNextOwner = (another ? (claimant == candidate ? next : candidate) : claimant).Id;
            W.Leave(old);
            Until(() => W.Authority() != null, 60.0, "one client acts");
            Until(() => Auth.I(AsoK.I_ENTRY_ID) == third, 200.0, "the third entry follows");
            Assert.AreEqual(1, Array.FindAll(Auth.HistoryIds(), id => id == first).Length, "the first entry was played once");
            Assert.AreEqual(1, Array.FindAll(Auth.HistoryIds(), id => id == second).Length, "the second entry was played once");
            Holds(2);
        }

        [Test]
        public void RequestsThatArriveInReverse_TheResendOfTheOlderOneChangesNothing()
        {
            Start(3);
            PlayAll(LONG);
            SimClient viewer = Viewers[0], other = Viewers[1], auth = Auth;
            auth.EventFault = Faults("NetReq" + AsoK.REQ_SET_REPEAT, 1, 1.0);
            int repeat = viewer.SetRepeat(AsoK.REPEAT_ALL), title = viewer.SetTitle("title");
            Ok(viewer, title);
            viewer.EventFault = Faults("NetAck", 1, -1.0);
            Until(() => Repeat(auth) == AsoK.REPEAT_ALL, 2.0, "the older request arrives last");
            Ok(other, other.SetRepeat(AsoK.REPEAT_NONE));
            Ok(viewer, repeat);
            Assert.AreEqual(AsoK.REPEAT_NONE, Repeat(auth), "the resend undid what another user did since");
            Holds(13);
        }

        [Test]
        public void MediaIsNotSkippedForErrorsDuringALongPause()
        {
            Start(3);
            int media = PlayAll(LONG), next = Queued(B);
            Ok(Auth, Auth.SetPaused(true));
            for (int i = 0; i < 6; i++)
            {
                Run(360.0);
                foreach (SimClient c in W.Clients) c.Backend.Fail(SimMedia.ERR_PLAYER);
            }
            Run(60.0);
            NoAdvance(media, next, "paused media stays");
            Assert.IsTrue(Flag(Auth, AsoK.F_PAUSED));
            Assert.IsTrue(All(AsoK.L_HOLD), "every reload worked, so none of them is the last of its plan");
            Ok(Auth, Auth.SetPaused(false));
            Until(() => AllOn(LONG), 30.0, "it goes on");
            NoAdvance(media, next);
            Holds(6, 8);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void MediaThatNobodyCanPlayDuringAPauseIsTriedAgainOnTheResume(bool recovers)
        {
            Start(3);
            int media = PlayAll(LONG), next = Queued(B);
            Ok(Auth, Auth.SetPaused(true));
            W.Media[LONG] = SimMedia.Dead(SimMedia.ERR_PLAYER);
            foreach (SimClient c in W.Clients) c.Backend.Fail(SimMedia.ERR_PLAYER);
            Until(() => All(AsoK.L_STOPPED), 200.0, "every client gave up");
            Run(AsoK.DEF_FAIL_SKIP_CAP + 60.0);
            NoAdvance(media, next, "no advance while paused");
            if (recovers) W.Media[LONG] = SimMedia.File(600.0);
            Ok(Auth, Auth.SetPaused(false));
            Run(3.0);
            NoAdvance(media, next, "not skipped for the failures of the pause");
            if (recovers)
            {
                Until(() => AllOn(LONG), 60.0, "it goes on");
                NoAdvance(media, next);
            }
            else Until(() => Auth.I(AsoK.I_ENTRY_ID) == next, AsoK.DEF_FAIL_SKIP_CAP + 30.0, "dead media is skipped once it is wanted");
            Holds(6, 8);
        }

        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void AuthorityThatPullsTheStartInWhileItTakesOverAppliesItItself(int seed)
        {
            Start(3, null, seed);
            W.Media[LONG] = new SimMedia { Duration = 600.0, LoadDelay = 1.0 };
            SimClient old = Auth, next = Viewers[1];
            old.Backend.Overrides[LONG] = new SimMedia { Duration = 600.0, LoadDelay = 8.0 };
            // Ready reports that reach nobody: the start is still at its deadline when the ownership changes.
            old.EventFault = name => name == "NetReport" ? -1.0 : 0.0;
            Ok(old, old.PlayUrl(LONG));
            Until(() => next.LocalState == AsoK.L_HOLD, 8.0, "the next authority is ready before the start");
            Assert.IsTrue(Flag(next, AsoK.F_START_PENDING));
            Takeover(next);
            Assert.IsFalse(Flag(next, AsoK.F_START_PENDING), "it is start evidence itself");
            Assert.AreEqual(next.I(AsoK.I_DISC_SEQ), next.I(AsoK.I_APPLIED_DISC_SEQ));
            double start = next.NowLocal + AsoSync.LocalDelay(next.Bag);
            if (next.LocalState == AsoK.L_HOLD) Assert.AreEqual(start, next.D(AsoK.D_TIMER_DUE + AsoK.T_HOLD), 0.1, "the hold ends at the new start");
            double since = W.Now;
            Until(() => W.AwakeClients().TrueForAll(c => c.LocalState == AsoK.L_PLAYING), 5.0, "both play");
            Run(6.0);
            Assert.AreEqual(0, next.Backend.SeeksSince(since), "nobody started late");
            Holds(7);
        }

        [Test]
        public void EveryRequestTheOwnerMadeWhileNotActingCompletesWithGuards()
        {
            Start(3);
            PlayAll(LONG);
            SimClient owner = Auth;
            ((int[])owner.Bag[AsoK.BAG_I])[AsoK.I_GUARDS] = 1;
            W.Freeze(owner, 6.0);
            Until(() => owner.Awake && owner.IsAuthority && !owner.Acting, 6.1 + AsoK.DEF_WAKE_HOLD + 2.0, "authority again, not yet confirmed");
            int[] requests = new int[AsoK.PENDING_CAP];
            for (int i = 0; i < requests.Length; i++) requests[i] = owner.Enqueue(B, "entry " + i);
            foreach (int reqId in requests) Ok(owner, reqId, 15.0);
            Assert.AreEqual(requests.Length, owner.QueueIds().Length);
            Holds(2, 13);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OwnRequestIsConfirmedWhileOthersKeepEditingTheQueue(bool remove)
        {
            Start(3);
            PlayAll(LONG);
            SimClient a = Viewers[0], b = Viewers[1], auth = Auth;
            int first = Enqueue(a, A), second = Enqueue(a, B);
            int entry = remove ? Enqueue(auth, B) : 0;
            // Two viewers in turn, so that each stays under the authority's limit per caller.
            for (int i = 0; i < 60; i++)
            {
                SimClient mover = i % 2 == 0 ? a : b;
                int moved = i % 2 == 0 ? first : second, before = i % 2 == 0 ? second : first;
                W.At(W.Now + 0.55 * i, () => mover.QueueMove(moved, before));
            }
            Run(2.0);
            int reqId = remove ? auth.QueueRemove(entry) : auth.Enqueue(B, "late");
            Ok(auth, reqId, 6.0);
            Run(30.0);
            Holds(2, 13);
        }

        private static int Repeat(SimClient c)
        {
            return (c.I(AsoK.I_FLAGS) & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT;
        }
    }
}
