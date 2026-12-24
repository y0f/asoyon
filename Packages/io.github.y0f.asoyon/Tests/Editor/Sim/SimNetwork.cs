using System;
using System.Collections.Generic;
using Asoyon.Core;

namespace Asoyon.Tests.Sim
{
    public sealed class SimNetwork
    {
        public const int TO_OWNER = -1;
        public const int TO_ALL = -2;
        public const int TO_OTHERS = -3;

        public readonly SimSnapshot[] Latest = new SimSnapshot[AsoK.SYNC_HISTORY + 1];
        public int TrueOwner = -1;
        public int ForcedNextOwner;
        public int EventsSent;
        public int EventsLost;
        public int EventsDelivered;
        public int StatesSent;
        public int StatesLost;
        public int StatesSkipped;
        public int StatesDelivered;
        public int Transfers;

        private readonly SimWorld world;
        private readonly Dictionary<string, double> lastDelivery = new Dictionary<string, double>();
        private readonly Dictionary<string, List<double>> sendTimes = new Dictionary<string, List<double>>();
        private readonly Dictionary<long, long> newest = new Dictionary<long, long>();
        private readonly List<KeyValuePair<SimClient, long>> hungTakes = new List<KeyValuePair<SimClient, long>>();
        private long ownerGen;
        private long serial;

        public SimNetwork(SimWorld world)
        {
            this.world = world;
        }

        private SimProfile Profile { get { return world.Profile; } }

        private double OwnerDelay()
        {
            return world.Rng.Range(Profile.OwnerDelayMin, Profile.OwnerDelayMax);
        }

        public void Joined(SimClient c)
        {
            if (TrueOwner == -1 && world.Present() == 1)
            {
                TrueOwner = c.Id;
                ownerGen++;
                c.OwnerView = c.Id;
            }
            else if (Profile.JoinerSelfOwner > 0.0)
            {
                c.OwnerView = c.Id;
                c.StaleViewUntil = world.Now + world.Rng.Range(0.0, Profile.JoinerSelfOwner);
                world.At(c.StaleViewUntil, () => SyncView(c));
            }
            else
            {
                c.OwnerView = TrueOwner;
            }
            for (int which = AsoK.SYNC_CORE; which <= AsoK.SYNC_HISTORY; which <<= 1)
            {
                SimSnapshot snap = Latest[which];
                if (snap == null && Profile.JoinStateUnwritten && TrueOwner != c.Id) snap = SimBag.Blank(which);
                if (snap == null) continue;
                if (world.FaultRng.Chance(Profile.JoinStateLoss))
                {
                    StatesLost++;
                    continue;
                }
                world.At(world.Now + world.Rng.Range(0.1, Profile.JoinStateDelayMax), () => DeliverState(c, snap));
            }
        }

        public void OwnerLeft()
        {
            TrueOwner = -1;
            ownerGen++;
            hungTakes.Clear();
            foreach (SimClient c in world.Clients)
            {
                if (!c.Left && !c.Suspended) SetView(c, -1);
            }
            world.At(world.Now + world.Rng.Range(Profile.NoOwnerMin, Profile.NoOwnerMax), () =>
            {
                if (TrueOwner != -1) return;
                List<SimClient> present = world.Clients.FindAll(c => !c.Left);
                if (present.Count == 0) return;
                SimClient forced = present.Find(c => c.Id == ForcedNextOwner);
                Transfer(forced != null ? forced.Id : present[world.Rng.Int(present.Count)].Id);
            });
        }

        public void Take(SimClient c)
        {
            if (c.Left || (TrueOwner == c.Id && c.OwnerView == c.Id)) return;
            c.OwnerView = c.Id;
            long gen = ownerGen;
            world.At(world.Now + OwnerDelay(), () => ResolveTake(c, gen));
        }

        public void Transfer(int id)
        {
            TrueOwner = id;
            ownerGen++;
            hungTakes.Clear();
            Transfers++;
            foreach (SimClient c in world.Clients)
            {
                if (c.Left) continue;
                SimClient target = c;
                if (c.Id == id && !c.Suspended) SetView(c, id);
                else world.At(world.Now + OwnerDelay(), () => SyncView(target));
            }
        }

        public void SyncView(SimClient c)
        {
            // A sleeping client keeps the view it fell asleep with; Wake brings it up to date after the stale time.
            if (c.Left || c.Suspended || world.Now < c.StaleViewUntil) return;
            SetView(c, TrueOwner);
        }

        public void SendEvent(SimClient from, int target, string name, int bytes, Action<SimClient> deliver)
        {
            EventsSent++;
            double leaves = world.Now + (from.Clogged ? Profile.SendQueueDelay : 0.0);
            if (leaves > world.Now) from.Outbox.Add(new KeyValuePair<string, double>(name, leaves));
            // A sender that routes at send time knows only its own view of the owner; at delivery the network knows the real one.
            int owner = Profile.OwnerRoutedAtSend ? from.OwnerView : TrueOwner;
            bool ownerIsSelf = target == TO_OWNER && owner == from.Id;
            if (target == from.Id || target == TO_ALL || ownerIsSelf) deliver(from);
            if (target == from.Id || ownerIsSelf) return;

            // Order holds per sender and receiver, except that past the rate limit it holds only among events of one name.
            bool over = Profile.Reorder && Recent(from.Id + "/" + name) > Profile.ReorderThreshold;
            List<SimClient> carriers = new List<SimClient>();
            if (target == TO_OWNER)
            {
                // An event to Owner travels once: to the owner the sender sees, or to whoever owns the object when it arrives.
                SimClient carrier = Profile.OwnerRoutedAtSend ? world.Find(owner) : from;
                if (carrier != null) carriers.Add(carrier);
                else EventsLost++;
            }
            else
            {
                carriers = world.Clients.FindAll(c => !c.Left && c != from && (target < 0 || c.Id == target));
            }
            foreach (SimClient candidate in carriers)
            {
                if (world.FaultRng.Chance(Profile.EventLoss))
                {
                    EventsLost++;
                    continue;
                }
                double t = leaves + world.Rng.Range(Profile.EventDelayMin, Profile.EventDelayMax);
                if (bytes > Profile.LargeEventBytes) t += world.Rng.Range(0.0, Profile.LargeEventExtra);
                if (over) t += world.Rng.Range(0.0, Profile.ReorderExtra);
                // An event routed at delivery may land on any receiver, so it keeps its place among all events of its sender.
                bool roaming = target == TO_OWNER && !Profile.OwnerRoutedAtSend;
                string sender = from.Id.ToString(), lane = sender + ">" + (roaming ? "owner" : candidate.Id.ToString());
                foreach (string key in roaming ? new[] { sender } : new[] { lane, sender + ">owner" })
                {
                    t = NotBefore(t, key + "/" + name);
                    if (!over) t = NotBefore(t, key);
                }
                foreach (string key in new[] { lane, sender })
                {
                    Delivered(key + "/" + name, t);
                    Delivered(key, t);
                }
                SimClient fixedReceiver = candidate;
                world.At(t, () =>
                {
                    SimClient receiver = target == TO_OWNER && !Profile.OwnerRoutedAtSend ? world.Find(TrueOwner) : fixedReceiver;
                    if (receiver == null || receiver.Left)
                    {
                        EventsLost++;
                        return;
                    }
                    Arrive(receiver, name, deliver);
                });
            }
        }

        private double NotBefore(double t, string key)
        {
            double last;
            return lastDelivery.TryGetValue(key, out last) && t <= last ? last + 1e-6 : t;
        }

        private void Delivered(string key, double t)
        {
            double last;
            if (!lastDelivery.TryGetValue(key, out last) || t > last) lastDelivery[key] = t;
        }

        // A scripted fault of the receiver: negative loses the event, positive holds it back that long.
        private void Arrive(SimClient receiver, string name, Action<SimClient> deliver)
        {
            double fault = receiver.EventFault == null ? 0.0 : receiver.EventFault(name);
            if (fault < 0.0 || receiver.Left)
            {
                EventsLost++;
                return;
            }
            if (fault > 0.0)
            {
                world.At(world.Now + fault, () =>
                {
                    EventsDelivered++;
                    receiver.Gate(() => deliver(receiver), true);
                });
                return;
            }
            EventsDelivered++;
            receiver.Gate(() => deliver(receiver), true);
        }

        public int Queued(SimClient from, string name)
        {
            from.Outbox.RemoveAll(e => e.Value <= world.Now);
            int n = 0;
            foreach (KeyValuePair<string, double> e in from.Outbox) if (e.Key == name) n++;
            return n;
        }

        // Who does not hold the state every client converges on, null when every awake client does: by its stamps, because a copy that arrives
        // can be turned away and the same state sent again has another serial. The reference is the acting owner, or what went out last when
        // there is none: an owner whose write was refused while its take was open acts on a state that is newer than the last one sent.
        public string Undelivered()
        {
            SimClient owner = world.Find(TrueOwner);
            bool acting = owner != null && owner.Awake && owner.Role == AsoK.R_AUTHORITY;
            foreach (SimClient c in world.AwakeClients())
            {
                if (acting && c == owner) continue;
                for (int which = AsoK.SYNC_CORE; which <= AsoK.SYNC_HISTORY; which <<= 1)
                {
                    SimSnapshot snap = Latest[which];
                    if (!acting && (snap == null || snap.Writer == c.Id)) continue;
                    int[] truth = acting ? (int[])owner.Bag[AsoK.BAG_I] : snap.I;
                    int stamp = which == AsoK.SYNC_CORE ? AsoK.I_REV : which == AsoK.SYNC_QUEUE ? AsoK.I_QREV : AsoK.I_HREV;
                    if (c.I(stamp) != truth[stamp] || (which == AsoK.SYNC_CORE && c.I(AsoK.I_AUTH_SEQ) != truth[AsoK.I_AUTH_SEQ]))
                        return "client " + c.Id + " lacks object " + which + " of client " + (acting ? owner.Id : snap.Writer);
                }
            }
            return null;
        }

        public void Serialize(SimClient c, int which)
        {
            SimSnapshot snap = SimBag.Capture(c.Bag, which, c.Id, ++serial, world.Now);
            bool sees = c.OwnerView == c.Id;
            bool ok = sees;
            if (sees && c.FailSerialisations[which] > 0)
            {
                c.FailSerialisations[which]--;
                ok = false;
            }
            bool sent = ok && TrueOwner == c.Id;
            // Commands run after the step. An authority that was challenged by the event of the step that serialised reads as a claimant by then.
            bool steppedBack = c.Role == AsoK.R_CLAIM && c.D(AsoK.D_CLAIM_AT) == c.D(AsoK.D_NOW_LOCAL);
            // A step decides its role before it handles its event: a roster that names a joiner in that same step comes after the decision.
            int active = c.ActiveBefore == 1 ? 1 : SimBag.Active(c.Bag);
            // What a client holds is what the network gave it, not the flags the kernel keeps about it, and how long it has been in doubt is
            // the simulator's own time. A client that writes after the fallback of 5.12, or alone, proceeds with the copy it has: all three
            // objects are its own from then on.
            double doubtFor = c.DoubtBefore;
            bool certain = doubtFor < 0.0 || doubtFor >= world.CfgD[AsoK.CD_PARTIAL_FALLBACK] || active == 1;
            bool state = (c.HeldObjects & AsoK.SYNC_CORE) != 0 && certain;
            if (doubtFor >= 0.0 && certain && c.Role == AsoK.R_AUTHORITY) c.HeldObjects |= AsoK.SYNC_ALL;
            bool held = (c.HeldObjects & which) != 0;
            c.Trace.Serials.Add(new SimSerial
            {
                At = world.Now, Which = which, Snapshot = snap, Role = steppedBack ? AsoK.R_AUTHORITY : c.Role, Confirmed = c.I(AsoK.I_CONFIRMED) != 0, HasState = state,
                EverHeld = held, SeesSelfAsOwner = sees, Sent = sent, Active = active, DoubtFor = doubtFor
            });
            // RequestSerialization on an object this client does not own, or that is off, does nothing, and no OnPostSerialization follows.
            if (!sees || c.Off) return;
            if (Profile.SerializesAlone || world.Present() > 1) world.At(world.Now + SimClient.FRAME, () => c.Local(AsoK.EV_POST_SERIALIZE, which, ok ? 1 : 0, snap.Bytes));
            if (!sent) return;
            Latest[which] = snap;
            if (which == AsoK.SYNC_QUEUE) SentEntries.UnionWith(c.QueueIds());
            else if (which == AsoK.SYNC_CORE) SentMedia.Add(c.MediaId);
            newest[c.Id * 8L + which] = snap.Serial;
            StatesSent++;
            foreach (SimClient r in world.Clients)
            {
                if (r.Left || r == c) continue;
                SendState(r, snap);
            }
        }

        // Every queue entry that left its writer in a serialisation of the real owner.
        public readonly HashSet<int> SentEntries = new HashSet<int>();
        // Every media that did.
        public readonly HashSet<int> SentMedia = new HashSet<int>();

        public void Redeliver(SimClient c)
        {
            for (int which = AsoK.SYNC_CORE; which <= AsoK.SYNC_HISTORY; which <<= 1)
            {
                SimSnapshot snap = Latest[which];
                if (snap != null && snap.Serial > c.MaxSerial[which]) SendState(c, snap);
            }
        }

        private void ResolveTake(SimClient c, long gen)
        {
            if (c.Left || TrueOwner == c.Id) return;
            if (gen != ownerGen)
            {
                Revert(c, OwnerDelay());
                return;
            }
            SimClient owner = world.Find(TrueOwner);
            if (owner != null && (owner.Frozen || owner.Suspended))
            {
                if (Profile.HungTake == SimProfile.HUNG_SUCCEEDS) Transfer(c.Id);
                else if (Profile.HungTake == SimProfile.HUNG_REVERTED) Revert(c, Profile.HungRevertDelay);
                else hungTakes.Add(new KeyValuePair<SimClient, long>(c, gen));
                return;
            }
            if (world.TransferAllowed(c, owner)) Transfer(c.Id);
            else Revert(c, OwnerDelay());
        }

        // A take that hung with its owner is answered when the owner runs again: ownership settles, as I5 and I14 assume.
        public void Roused(SimClient owner)
        {
            if (TrueOwner != owner.Id || !owner.Awake) return;
            List<KeyValuePair<SimClient, long>> waiting = new List<KeyValuePair<SimClient, long>>(hungTakes);
            hungTakes.Clear();
            foreach (KeyValuePair<SimClient, long> take in waiting) ResolveTake(take.Key, take.Value);
        }

        private void Revert(SimClient c, double delay)
        {
            world.At(world.Now + delay, () =>
            {
                if (!c.Left && TrueOwner != c.Id) SetView(c, TrueOwner);
            });
        }

        private void SetView(SimClient c, int owner)
        {
            if (c.OwnerView == owner) return;
            c.OwnerView = owner;
            c.NotifyRoster();
        }

        private int Recent(string key)
        {
            List<double> times;
            if (!sendTimes.TryGetValue(key, out times)) sendTimes[key] = times = new List<double>();
            times.RemoveAll(t => t < world.Now - 1.0);
            times.Add(world.Now);
            return times.Count;
        }

        private void SendState(SimClient r, SimSnapshot snap)
        {
            if (world.FaultRng.Chance(Profile.SyncLoss))
            {
                StatesLost++;
                return;
            }
            world.At(world.Now + world.Rng.Range(Profile.SyncDelayMin, Profile.SyncDelayMax), () => DeliverState(r, snap));
        }

        private void DeliverState(SimClient r, SimSnapshot snap)
        {
            // A suspended client gets the latest state when it wakes, not the ones it slept through.
            if (r.Left || r.Suspended) return;
            double fault = r.StateFault == null ? 0.0 : r.StateFault(snap);
            if (fault < 0.0)
            {
                StatesLost++;
                return;
            }
            if (fault > 0.0)
            {
                Func<SimSnapshot, double> restore = r.StateFault;
                world.At(world.Now + fault, () =>
                {
                    r.StateFault = null;
                    DeliverState(r, snap);
                    r.StateFault = restore;
                });
                return;
            }
            if (snap.Writer == 0)
            {
                if (r.MaxSerial[snap.Which] == 0) r.Gate(() => r.ReceiveState(snap), true);
                return;
            }
            long key = snap.Writer * 8L + snap.Which;
            long seen;
            r.SerialFrom.TryGetValue(key, out seen);
            bool stale = snap.Serial <= seen || (!Profile.StaleOwnerSerialisation && snap.Serial < r.MaxSerial[snap.Which]);
            long last;
            bool intermediate = newest.TryGetValue(key, out last) && last != snap.Serial;
            if (stale || (intermediate && world.Rng.Chance(Profile.SkipIntermediate)))
            {
                StatesSkipped++;
                return;
            }
            r.SerialFrom[key] = snap.Serial;
            if (snap.Serial > r.MaxSerial[snap.Which]) r.MaxSerial[snap.Which] = snap.Serial;
            StatesDelivered++;
            r.Gate(() => r.ReceiveState(snap), true);
        }
    }
}
