using System;
using System.Collections.Generic;
using Asoyon.Core;

namespace Asoyon.Tests.Sim
{
    public sealed class SimViolation
    {
        public int Invariant;
        public double At;
        public int Client;
        public string Text;

        public override string ToString()
        {
            return "I" + Invariant + " at " + At.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture) + " client " + Client + ": " + Text;
        }
    }

    // Reads what the clients did and hold, and never decides protocol behaviour.
    public sealed class SimChecker
    {
        public const int COUNT = 25;
        public const double SLACK = 1.0;

        public readonly HashSet<int> Denied = new HashSet<int>();
        // For a scenario in which nobody plays an entry again and nothing repeats: any second start is a violation.
        public bool StrictStarts;

        private const double ROUSED = 1.0;
        private const double SETTLE = 5.0;
        // A wrap seek this many seconds after its wrap was not made by its timer.
        private const double WRAP_LATE = 0.5;
        // A start is at most START_MAX_WAIT ahead, extended once, plus the user offset.
        private const double HOLD_MAX = 2.0 * AsoK.DEF_START_MAX_WAIT + 10.0;

        private sealed class Sample
        {
            public int Role, MediaId, Phase, Flags, Local, EarlyTicks, EndTicks, FailStreak, Rev, QRev, HRev, Rouses, EntryId, QPlayingId, KnownSeq, Serials;
            public bool Confirmed, Parked;
            // The longest tick interval since the local state began, and the ticks the simulator had dropped by then.
            public double SlowestTick, TickNow;
            public int DroppedTicks, DroppedGrants;
            public double Duration, AbStart, AbEnd, AnchorServer, StartDelay, LocalSince, EmptySince, SkipCap, ParkedSince, KnownSince;
            // The roster of an authority as the step left it: player ids, each tally state or -1 for a suspended player,
            // and the states whether suspended or not.
            public int[] Ids, Tallies, States;
            public int[] Queue;
            public int SentEntries;
            // Whether the client knew before the step that the entry of its core was started.
            public bool KnewEntry;
        }

        private readonly SimWorld world;
        private readonly List<SimViolation> stepped = new List<SimViolation>();
        private readonly Dictionary<int, Sample> samples = new Dictionary<int, Sample>();
        // Media ids per entry, whatever started it.
        private readonly Dictionary<int, HashSet<int>> starts = new Dictionary<int, HashSet<int>>();
        // Media ids per entry that the queue itself started, since the entry was last queued.
        private readonly Dictionary<int, HashSet<int>> queueStarts = new Dictionary<int, HashSet<int>>();
        // Requests last applied by a client that the network did not see as owner.
        private readonly HashSet<string> appliedApart = new HashSet<string>();
        // Entries each client knows were started: from a core that played one, a mark, or a history.
        private readonly Dictionary<int, HashSet<int>> played = new Dictionary<int, HashSet<int>>();
        private readonly Dictionary<int, double> waitingSince = new Dictionary<int, double>();
        private readonly Dictionary<int, Dictionary<int, int>> skips = new Dictionary<int, Dictionary<int, int>>();
        private readonly Dictionary<int, HashSet<string>> applied = new Dictionary<int, HashSet<string>>();
        private readonly HashSet<int> missed = new HashSet<int>();
        // When an authority last cleared the tally of a client by itself, by authority and client.
        private readonly Dictionary<long, double> forgot = new Dictionary<long, double>();
        private List<SimViolation> all = new List<SimViolation>();

        public SimChecker(SimWorld world)
        {
            this.world = world;
            world.AfterStep += OnStep;
        }

        public List<SimViolation> Violations { get { return all; } }
        public bool EverActed { get; private set; }
        public bool EverApplied { get; private set; }
        // When a client last wrote or resent an object, or gained or lost authority.
        public double LastWrite { get; private set; }

        public string First(int invariant)
        {
            SimViolation found = all.Find(v => invariant == 0 || v.Invariant == invariant);
            return found == null ? null : found.ToString();
        }

        public List<SimViolation> Finish(bool quiescent)
        {
            all = new List<SimViolation>(stepped);
            foreach (SimClient c in world.Clients) Scan(c, quiescent);
            if (quiescent) Quiescence();
            return all;
        }

        private void Fail(List<SimViolation> into, int invariant, SimClient c, string text)
        {
            into.Add(new SimViolation { Invariant = invariant, At = world.Now, Client = c == null ? 0 : c.Id, Text = text });
        }

        private double Cfg(int index)
        {
            return world.CfgD[index];
        }

        private static bool LoopOn(int flags, double abStart, double abEnd)
        {
            return abEnd > abStart || ((flags & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT) == AsoK.REPEAT_ONE;
        }

        private static bool Wanted(int phase)
        {
            return phase == AsoK.PHASE_LOADING || phase == AsoK.PHASE_PLAYING;
        }

        private void OnStep(SimClient c)
        {
            Sample now = new Sample
            {
                Role = c.Role, Confirmed = c.I(AsoK.I_CONFIRMED) != 0, MediaId = c.MediaId, Phase = c.Phase, Flags = c.I(AsoK.I_FLAGS),
                Local = c.LocalState, Duration = c.D(AsoK.D_DURATION), AbStart = c.D(AsoK.D_AB_START), AbEnd = c.D(AsoK.D_AB_END),
                AnchorServer = c.D(AsoK.D_ANCHOR_SERVER), StartDelay = c.D(AsoK.D_START_DELAY), LocalSince = c.NowLocal,
                FailStreak = c.I(AsoK.I_FAIL_STREAK), Rev = c.I(AsoK.I_REV), QRev = c.I(AsoK.I_QREV), HRev = c.I(AsoK.I_HREV),
                EmptySince = c.D(AsoK.D_EMPTY_SINCE), SkipCap = AsoGate.SkipCap(c.Bag), Rouses = c.Rouses, EntryId = c.I(AsoK.I_ENTRY_ID), QPlayingId = c.I(AsoK.I_QPLAYING_ID),
                KnownSeq = c.I(AsoK.I_KNOWN_AUTH_SEQ), KnownSince = world.Now, Serials = c.Trace.Serials.Count,
                Queue = c.QueueIds(), SentEntries = world.Net.SentEntries.Count
            };
            Sample prev;
            bool had = samples.TryGetValue(c.Id, out prev);
            if (had && prev.KnownSeq == now.KnownSeq) now.KnownSince = prev.KnownSince;
            // The loop and stuck-state invariants bound the time in which a client could act, so hold times restart when it wakes.
            now.SlowestTick = Math.Max(c.TickInterval, had ? prev.TickNow : 0.0);
            now.TickNow = c.TickInterval;
            now.DroppedTicks = c.Trace.DroppedTicks;
            now.DroppedGrants = c.Trace.DroppedGrants;
            if (had && prev.Local == now.Local)
            {
                now.LocalSince = Math.Max(prev.LocalSince, c.LastAwakeLocal);
                now.SlowestTick = Math.Max(prev.SlowestTick, c.TickInterval);
                now.DroppedTicks = prev.DroppedTicks;
                now.DroppedGrants = prev.DroppedGrants;
            }
            if (now.Role == AsoK.R_AUTHORITY) Roster(c, now);
            if (now.Role == AsoK.R_AUTHORITY && had && prev.States != null) Forgotten(c, now, prev);
            // Another writer's copy replaced its own and may lack a request it applied, so that request may be applied again.
            if (HoldsAnothersWrite(c))
            {
                AppliedRequests(c).Clear();
                skips.Remove(c.Id);
            }
            bool wrote = had && now.Role == AsoK.R_AUTHORITY && (now.Rev != prev.Rev || now.QRev != prev.QRev || now.HRev != prev.HRev);
            // Resending a write to a client that asked for it is a repair in progress: states are compared only after it.
            bool resent = had && now.Serials != prev.Serials;
            if (wrote || resent || (had && (now.Role == AsoK.R_AUTHORITY) != (prev.Role == AsoK.R_AUTHORITY))) LastWrite = world.Now;
            samples[c.Id] = now;
            now.KnewEntry = Played(c).Contains(now.EntryId);
            Learn(c, now, had ? prev : null);
            // An authority that never learned of a start writes a queue in which the entry still waits, and every client converges on it.
            if (wrote && now.QRev != prev.QRev && world.Net.TrueOwner == c.Id)
            {
                foreach (int id in now.Queue) if (!Played(c).Contains(id)) queueStarts.Remove(id);
            }
            if (now.Role == AsoK.R_AUTHORITY && now.Confirmed) EverActed = true;
            // An entry may be lost when a client that never held it starts to act after its write went out,
            // or already acts at that moment (a split view).
            if (now.Role == AsoK.R_AUTHORITY && (!(had && prev.Role == AsoK.R_AUTHORITY) || prev.SentEntries != now.SentEntries))
            {
                foreach (int id in world.Net.SentEntries) if (!c.HeldEntries.Contains(id)) missed.Add(id);
            }

            if (now.Role == AsoK.R_AUTHORITY && c.OwnerView != c.Id) Fail(stepped, 23, c, "authority while the owner is " + c.OwnerView);
            StepLocal(c, now, had ? prev : null);
            if (now.Role != AsoK.R_AUTHORITY) return;

            if (now.Confirmed && now.AbEnd > now.AbStart && (c.D(AsoK.D_ANCHOR_MEDIA) < now.AbStart || c.D(AsoK.D_ANCHOR_MEDIA) >= now.AbEnd))
                Fail(stepped, 18, c, "anchorMedia outside the A-B range");
            if (now.Confirmed) TrackStarts(c, now, had ? prev : null);
            if (!had || prev.Role != AsoK.R_AUTHORITY) return;

            bool sameMedia = now.MediaId == prev.MediaId;
            if (!prev.Confirmed && !now.Confirmed)
            {
                // A pending start that is pulled in or passes its deadline is no new media, and is allowed while unconfirmed.
                bool started = prev.Phase == AsoK.PHASE_LOADING && now.Phase == AsoK.PHASE_PLAYING;
                if (!sameMedia || (now.Phase != prev.Phase && !started)) Fail(stepped, 25, c, "an unconfirmed authority changed what plays");
                if (now.Duration != prev.Duration) Fail(stepped, 25, c, "an unconfirmed authority changed the duration");
                if (now.StartDelay > prev.StartDelay && now.AnchorServer != prev.AnchorServer && (now.Flags & AsoK.F_START_PENDING) != 0)
                    Fail(stepped, 25, c, "an unconfirmed authority extended the start");
            }
            if (!prev.Confirmed) return;

            if (c.CauseKind != 0 && wrote)
            {
                EverApplied = true;
                if (c.OwnerView == c.Id && world.Net.TrueOwner != c.Id) appliedApart.Add(c.CauseCaller + ":" + c.CauseReqId);
                else appliedApart.Remove(c.CauseCaller + ":" + c.CauseReqId);
                if (!AppliedRequests(c).Add(c.CauseCaller + ":" + c.CauseReqId))
                    Fail(stepped, 13, c, "request " + c.CauseReqId + " of client " + c.CauseCaller + " was applied twice");
                if (Denied.Contains(c.CauseCaller)) Fail(stepped, 9, c, "request " + c.CauseReqId + " of the denied client " + c.CauseCaller + " was applied");
            }
            if (c.CauseKind == AsoK.REQ_ADVANCE && !sameMedia && now.MediaId != 0) StepSkip(c, prev);

            bool left = !sameMedia || (Wanted(prev.Phase) && (now.Phase == AsoK.PHASE_ENDED || now.Phase == AsoK.PHASE_FAILED));
            bool rebuilding = c.NowLocal - c.D(AsoK.D_BECAME_AT) < Cfg(AsoK.CD_TALLY_REBUILD);
            if (left && !c.CausedByRequest && prev.MediaId != 0)
            {
                if (rebuilding) Fail(stepped, 8, c, "advance inside TALLY_REBUILD");
                if ((prev.Flags & AsoK.F_PAUSED) != 0) Fail(stepped, 8, c, "advance while paused");
                // FailSkip runs before the loop and live checks of AuthorityDuties, so those apply only to an end.
                if (now.FailStreak > prev.FailStreak || now.Phase == AsoK.PHASE_FAILED) StepFailSkip(c, prev);
                else
                {
                    if (LoopOn(prev.Flags, prev.AbStart, prev.AbEnd)) Fail(stepped, 8, c, "advance while looping");
                    if ((prev.Flags & AsoK.F_LIVE_HINT) != 0) Fail(stepped, 8, c, "advance of media with a live hint");
                    if ((prev.Flags & AsoK.F_LIVE_HINT) != 0 && sameMedia && now.Phase == AsoK.PHASE_ENDED) Fail(stepped, 17, c, "media with a live hint ended");
                }
            }
            if (sameMedia && now.MediaId != 0 && now.Duration != prev.Duration) StepDuration(c, now, prev, rebuilding);
        }

        private HashSet<int> Played(SimClient c)
        {
            HashSet<int> ids;
            if (!played.TryGetValue(c.Id, out ids)) played[c.Id] = ids = new HashSet<int>();
            return ids;
        }

        private void Learn(SimClient c, Sample now, Sample prev)
        {
            HashSet<int> ids = Played(c);
            ids.Add(now.EntryId);
            ids.Add(now.QPlayingId);
            if (prev == null || now.HRev != prev.HRev) ids.UnionWith(c.HistoryIds());
        }

        // Requests each client applied to the copy it still has.
        private HashSet<string> AppliedRequests(SimClient c)
        {
            HashSet<string> found;
            if (!applied.TryGetValue(c.Id, out found)) applied[c.Id] = found = new HashSet<string>();
            return found;
        }

        private static bool HoldsAnothersWrite(SimClient c)
        {
            foreach (int slot in new[] { AsoK.I_AUTH_ID, AsoK.I_QAUTH_ID, AsoK.I_HAUTH_ID })
            {
                if (c.I(slot) != 0 && c.I(slot) != c.Id) return true;
            }
            return false;
        }

        private static void Roster(SimClient c, Sample now)
        {
            int[] roster = (int[])c.Bag[AsoK.BAG_ROSTER_I];
            int count = c.I(AsoK.I_ROSTER_COUNT);
            now.Ids = new int[count];
            now.Tallies = new int[count];
            now.States = new int[count];
            for (int i = 0; i < count; i++)
            {
                now.Ids[i] = roster[i * AsoK.RS_STRIDE + AsoK.RS_ID];
                bool suspended = (roster[i * AsoK.RS_STRIDE + AsoK.RS_FLAGS] & AsoK.RF_SUSPENDED) != 0;
                now.States[i] = roster[i * AsoK.RS_STRIDE + AsoK.RS_TALLY_STATE];
                now.Tallies[i] = suspended ? -1 : now.States[i];
            }
        }

        // The authority clears tallies by itself before a new start, on a resume and for new media. A report of the client is not that.
        private void Forgotten(SimClient c, Sample now, Sample prev)
        {
            int reporter = c.LastCauseEv == AsoK.EV_NET_REPORT ? c.LastCauseArg : 0;
            for (int i = 0; i < now.Ids.Length; i++)
            {
                int at = Array.IndexOf(prev.Ids, now.Ids[i]);
                if (at < 0 || now.Ids[i] == reporter || prev.States[at] == AsoK.REP_NONE || now.States[i] != AsoK.REP_NONE) continue;
                forgot[Pair(c.Id, now.Ids[i])] = world.Now;
            }
        }

        private static long Pair(int authority, int client)
        {
            return ((long)authority << 32) | (uint)client;
        }

        // Counts the new media that skips against one media caused, not the skips answered RES_OK.
        private void StepSkip(SimClient c, Sample prev)
        {
            SimClient caller = world.Clients.Find(x => x.Id == c.CauseCaller);
            SimRequest request = caller == null ? null : caller.Trace.Requests.Find(r => r.ReqId == c.CauseReqId);
            int against = request == null ? prev.MediaId : request.MediaId;
            Dictionary<int, int> made;
            if (!skips.TryGetValue(c.Id, out made)) skips[c.Id] = made = new Dictionary<int, int>();
            int n;
            made.TryGetValue(against, out n);
            made[against] = ++n;
            if (n > 1) Fail(stepped, 3, c, n + " skips against media " + against + " each started new media");
        }

        // Uses the tallies from before the step, without the player whose report or roster change the step handled.
        private void StepFailSkip(SimClient c, Sample prev)
        {
            Sample now = samples[c.Id];
            int reporter = c.LastCauseEv == AsoK.EV_NET_REPORT ? c.LastCauseArg : 0;
            bool trying = false;
            for (int i = 0; i < prev.Ids.Length; i++)
            {
                int at = Array.IndexOf(now.Ids, prev.Ids[i]);
                if (prev.Ids[i] == reporter || at < 0 || now.Tallies[at] < 0) continue;
                if (prev.Tallies[i] == AsoK.REP_READY)
                {
                    Fail(stepped, 8, c, "skipped as failed while client " + prev.Ids[i] + " is ready");
                    return;
                }
                if (prev.Tallies[i] == AsoK.REP_TRYING) trying = true;
            }
            if (trying && (prev.EmptySince == AsoK.NO_TIME || c.NowLocal - prev.EmptySince <= prev.SkipCap))
                Fail(stepped, 8, c, "skipped as failed while a client is still trying, before SkipCap has passed");
        }

        private void StepDuration(SimClient c, Sample now, Sample prev, bool rebuilding)
        {
            if (now.Duration == 0.0 && prev.Duration > 0.0) Fail(stepped, 19, c, "a known duration became unknown");
            if (rebuilding && !(prev.Duration == 0.0 && SimBag.Active(c.Bag) == 1)) Fail(stepped, 19, c, "duration changed inside TALLY_REBUILD");
            if (!(now.Duration > 0.0 && now.Duration < prev.Duration)) return;
            int[] roster = (int[])c.Bag[AsoK.BAG_ROSTER_I];
            int ready = 0, agree = 0;
            for (int i = 0; i < c.I(AsoK.I_ROSTER_COUNT); i++)
            {
                int state = roster[i * AsoK.RS_STRIDE + AsoK.RS_TALLY_STATE];
                if (state != AsoK.REP_READY && state != AsoK.REP_ENDED) continue;
                ready++;
                if (Math.Abs(roster[i * AsoK.RS_STRIDE + AsoK.RS_TALLY_VALUE] - now.Duration * 1000.0) <= 500.0) agree++;
            }
            if (agree < 2 || 2 * agree <= ready) Fail(stepped, 19, c, "duration lowered to " + now.Duration + " by " + agree + " of " + ready);
        }

        private void StepLocal(SimClient c, Sample now, Sample prev)
        {
            double held = c.NowLocal - now.LocalSince;
            double tick = Cfg(AsoK.CD_TICK_ACTIVE);
            // The watchdogs run in the tick, so each tick event the simulator dropped allows one more interval.
            double watch = (2.0 + c.Trace.DroppedTicks - now.DroppedTicks) * Math.Max(now.SlowestTick, tick) + Cfg(AsoK.CD_TIMER_LATE) + SLACK;
            if (now.Local == AsoK.L_LOADING && held > Cfg(AsoK.CD_LOAD_TIMEOUT) + watch)
                Fail(stepped, 20, c, "L_LOADING for " + held);
            if (now.Local == AsoK.L_RETRY_WAIT && held > AsoRetry.BACKOFF_MAX * (1.0 + AsoRetry.BACKOFF_JITTER) + watch)
                Fail(stepped, 20, c, "L_RETRY_WAIT for " + held);
            // The watchdog asks again SLOT_WATCHDOG after a grant that never came, so the limit stands for three lost grants.
            // Each grant event the simulator dropped beyond those allows one more period.
            int periods = Math.Max(4, 1 + c.Trace.DroppedGrants - now.DroppedGrants);
            if (now.Local == AsoK.L_WAIT_SLOT && held > periods * Cfg(AsoK.CD_SLOT_WATCHDOG)) Fail(stepped, 20, c, "L_WAIT_SLOT for " + held);

            bool following = c.Follows && (now.Flags & AsoK.F_PAUSED) == 0;
            double loop = AsoSync.LoopLength(c.Bag);
            // A file that ends before A, or within a frame after it, has nothing to show in the range (the wrap timer comes a frame late):
            // its client keeps the last frame.
            double localDuration = c.D(AsoK.D_LOCAL_DURATION);
            bool covers = !(localDuration > 0.0)
                || AsoSync.LoopStart(c.Bag) + SimClient.FRAME_TIME_MAX * c.D(AsoK.D_SPEED) < localDuration - Cfg(AsoK.CD_END_EPS);
            // Counts from the moment the client stood at its end inside a running loop; replayed media starts it anew.
            now.Parked = now.Local == AsoK.L_ENDED && following && covers && loop > 0.0 && Wanted(now.Phase) && LoopOn(now.Flags, now.AbStart, now.AbEnd);
            now.ParkedSince = now.Parked && prev != null && prev.Parked ? Math.Max(prev.ParkedSince, c.LastAwakeLocal) : c.NowLocal;
            double parked = c.NowLocal - now.ParkedSince;
            // A file that covers less of the range than it takes to notice a lost wrap timer is over by then, so its client waits for the next pass.
            double late = Cfg(AsoK.CD_TIMER_LATE) + tick + SLACK, rate = c.D(AsoK.D_SPEED) > 0.0 ? c.D(AsoK.D_SPEED) : 1.0;
            bool brief = localDuration > 0.0 && localDuration - AsoSync.LoopStart(c.Bag) < late * rate;
            if (now.Parked && parked > (brief ? 2.0 : 1.0) * loop / rate + late)
                Fail(stepped, 18, c, "parked in L_ENDED for " + parked + " inside a loop of " + loop);

            bool tickStep = c.LastCauseEv == AsoK.EV_TIMER && c.LastCauseArg == AsoK.T_TICK;
            now.EndTicks = !StandsAtEnd(c) ? 0 : (prev == null ? 0 : prev.EndTicks) + (tickStep ? 1 : 0);
            if (!tickStep) return;
            bool early = now.Local == AsoK.L_PLAYING && c.Follows && c.I(AsoK.I_LOCAL_LIVE) == 0 && AsoSync.LocalDelay(c.Bag) > 0.05;
            now.EarlyTicks = early ? (prev == null || prev.Rouses != now.Rouses ? 0 : prev.EarlyTicks) + 1 : 0;
            if (now.EarlyTicks > 1) Fail(stepped, 7, c, "playing before the start for more than one tick");
        }

        // The decoder stopped at the end of its file while the kernel takes it to play.
        private bool StandsAtEnd(SimClient c)
        {
            double localDuration = c.D(AsoK.D_LOCAL_DURATION);
            return c.LocalState == AsoK.L_PLAYING && c.Backend.IsReady && !c.Backend.IsPlaying
                && localDuration > 0.0 && c.Backend.Time() >= localDuration - Cfg(AsoK.CD_END_EPS);
        }

        private void TrackStarts(SimClient c, Sample now, Sample prev)
        {
            int entryId = c.I(AsoK.I_ENTRY_ID);
            // An entry that a user queues again may be started again.
            if (prev != null && prev.Role == AsoK.R_AUTHORITY)
            {
                foreach (int id in now.Queue) if (Array.IndexOf(prev.Queue, id) < 0) queueStarts.Remove(id);
            }
            // A new authority whose core missed the start plays the entry its queue marks: that continues the one start.
            bool continues = prev != null && prev.QPlayingId == entryId && prev.EntryId != entryId;
            if (entryId != 0 && now.MediaId != 0 && (prev == null || prev.MediaId != now.MediaId))
            {
                HashSet<int> medias = Medias(starts, entryId);
                medias.Add(now.MediaId);
                if (StrictStarts && !continues && medias.Count > 1) Fail(stepped, 2, c, "entry " + entryId + " was started " + medias.Count + " times");
                medias = Medias(queueStarts, entryId);
                // The queue itself may start an entry once; a user, or the history played forward after "previous", may start it again.
                // A start whose write failed, or whose writer the network never made owner, reached nobody and does not count.
                medias.IntersectWith(world.Net.SentMedia);
                // A client that received neither the queue nor the history of a start cannot know of it.
                if (!now.KnewEntry) medias.Clear();
                // The queue marks what it starts. Without a mark, a waiting "previous" from the history ran in the step of the confirmation.
                if (!continues && now.QPlayingId == entryId && !c.CausedByRequest && world.Net.TrueOwner == c.Id && prev != null && Array.IndexOf(prev.Queue, entryId) >= 0) medias.Add(now.MediaId);
                if (medias.Count > 1) Fail(stepped, 2, c, "entry " + entryId + " was started from the queue " + medias.Count + " times");
            }
            // A user's Stop leaves waiting entries in IDLE on purpose; only a mark there means that playback should go on.
            bool stopped = now.Phase == AsoK.PHASE_ENDED || now.Phase == AsoK.PHASE_FAILED
                || (now.Phase == AsoK.PHASE_IDLE && c.I(AsoK.I_QPLAYING_ID) != 0);
            bool idle = stopped && (now.Flags & AsoK.F_PAUSED) == 0 && HasWaiting(c);
            if (!idle) waitingSince.Remove(c.Id);
            else if (!waitingSince.ContainsKey(c.Id)) waitingSince[c.Id] = world.Now;
        }

        private static HashSet<int> Medias(Dictionary<int, HashSet<int>> of, int entryId)
        {
            HashSet<int> medias;
            if (!of.TryGetValue(entryId, out medias)) of[entryId] = medias = new HashSet<int>();
            return medias;
        }

        private static bool HasWaiting(SimClient c)
        {
            foreach (int id in c.QueueIds())
            {
                if (id != c.I(AsoK.I_ENTRY_ID)) return true;
            }
            return false;
        }

        private void Scan(SimClient c, bool quiescent)
        {
            SimTrace t = c.Trace;
            if (t.TickChainEnds > 0) Fail(all, 20, c, "the tick chain ended " + t.TickChainEnds + " times");
            for (int i = 1; i < c.Backend.Loads.Count; i++)
            {
                double gap = c.Backend.Loads[i].At - c.Backend.Loads[i - 1].At;
                if (gap < SimBackend.RATE_WINDOW) Fail(all, 6, c, "two loads " + gap + " s apart");
            }
            foreach (SimSerial s in t.Serials)
            {
                if (s.Role != AsoK.R_AUTHORITY || !s.HasState) Fail(all, 10, c, "serialised object " + s.Which + " in role " + s.Role + (s.HasState ? "" : " without state"));
                if (!s.EverHeld) Fail(all, 22, c, "serialised object " + s.Which + " it never received or booted");
                if (s.DoubtFor >= 0.0 && s.DoubtFor < Cfg(AsoK.CD_PARTIAL_FALLBACK) && s.Active != 1) Fail(all, 22, c, "serialised while in doubt");
                int limit = PayloadLimit(s.Which);
                int bytes = s.Which == AsoK.SYNC_CORE ? s.Snapshot.Bytes : EntryBytes(s.Snapshot);
                if (bytes > limit) Fail(all, 11, c, "object " + s.Which + " is " + bytes + " bytes, limit " + limit);
            }
            foreach (SimRequest r in t.Requests)
            {
                if (r.ReqId <= 0) continue;
                int results = t.ResultsOf(r.ReqId).Count;
                bool due = world.Now - r.At > Cfg(AsoK.CD_REQ_EXPIRY) + Cfg(AsoK.CD_TICK_IDLE) + SLACK;
                if (results > 1) Fail(all, 13, c, "request " + r.ReqId + " got " + results + " results");
                if (results == 0 && due && c.Awake) Fail(all, 13, c, "request " + r.ReqId + " of kind " + r.Kind + " got no result");
                if (Denied.Contains(c.Id) && t.ResultOf(r.ReqId) == AsoK.RES_OK) Fail(all, 9, c, "request " + r.ReqId + " of kind " + r.Kind + " was accepted");
            }
            foreach (SimReport r in t.Reports)
            {
                if (r.State != AsoK.REP_NONE && r.MediaId != r.AppliedMediaId) Fail(all, 15, c, "report for media " + r.MediaId + " while " + r.AppliedMediaId + " is applied");
                // Media that has ended reports its end again on a new epoch, whatever the repeat mode is by then.
                if (r.State == AsoK.REP_ENDED && r.Looping && r.Follows && Wanted(r.Phase)) Fail(all, 18, c, "end report inside a loop");
                if (r.State == AsoK.REP_FAILED && !r.Follows && r.LocalPaused) Fail(all, 21, c, "failure report from a private pause");
            }
            Dictionary<long, int> corrective = new Dictionary<long, int>();
            SimSeek wrap = null, before = null;
            foreach (SimSeek s in c.Backend.Seeks)
            {
                if (s.LocalLive) Fail(all, 17, c, "seek while the media is live for this client");
                bool reapply = s.Ev == AsoK.EV_CORE_RECEIVED || s.Ev == AsoK.EV_NET_BEAT || s.Ev == AsoK.EV_ROSTER;
                if (reapply && s.OnTarget) Fail(all, 16, c, "seek on a re-apply of the target the client was on");
                // A wrap timer that came due during a sleep or freeze runs on waking: that seek catches up and is not a pass.
                if (s.Wrap && s.Pass > 0.0 && s.SinceAwake >= ROUSED)
                {
                    bool same = wrap != null && wrap.MediaId == s.MediaId && wrap.DiscSeq == s.DiscSeq;
                    // If the timer of the previous pass was lost, the watchdog's seek comes before the wrap of this pass: a recovery, not two wraps.
                    // The first pass after a discontinuity has no wrap before it, so there a late seek shows the recovery.
                    bool recovered = same && wrap.PassIndex == s.PassIndex
                        && (before != null ? before.PassIndex < s.PassIndex - 1 : wrap.Into > WRAP_LATE);
                    // Clock noise can give two real wraps the same PassIndex, so seeks a whole pass apart are not a violation.
                    if (same && wrap.PassIndex == s.PassIndex && !recovered && s.At - wrap.At < 0.95 * s.Pass)
                        Fail(all, 16, c, "two wrap seeks " + (s.At - wrap.At) + " s apart in an A-B pass of " + s.Pass + " s");
                    if (!same || wrap.PassIndex != s.PassIndex) before = same ? wrap : null;
                    wrap = s;
                }
                if (!s.Corrective) continue;
                long key = ((long)s.MediaId << 32) ^ (uint)s.DiscSeq;
                int n;
                corrective.TryGetValue(key, out n);
                corrective[key] = n + 1;
            }
            int seekLimit = 2 * world.CfgI[AsoK.CI_DRIFT_SEEK_MAX] * 6;
            foreach (KeyValuePair<long, int> pair in corrective)
            {
                if (pair.Value > seekLimit) Fail(all, 16, c, pair.Value + " corrective seeks between two discontinuities");
            }
            if (c.Backend.HoldPauses > 0) Fail(all, 17, c, "hold pause while the media is live for this client");
        }

        private int PayloadLimit(int which)
        {
            if (which == AsoK.SYNC_CORE) return AsoK.CORE_BUDGET;
            if (which == AsoK.SYNC_QUEUE) return world.CfgI[AsoK.CI_QUEUE_BYTES] + world.CfgI[AsoK.CI_QUEUE_BYTES] / 4;
            return world.CfgI[AsoK.CI_HISTORY_BYTES];
        }

        private static int EntryBytes(SimSnapshot snap)
        {
            int count = snap.Ids() == null ? 0 : snap.Ids().Length;
            return AsoK.ENTRY_BASE_BYTES * count + Math.Max(snap.Bytes - 16 - 9 * count, 0);
        }

        private void Quiescence()
        {
            List<SimClient> awake = world.AwakeClients();
            List<SimClient> acting = world.ActingAuthorities();
            bool anyState = awake.Exists(c => c.HasState);
            if (anyState && acting.Count != 1) Fail(all, 14, null, acting.Count + " acting authorities");
            foreach (SimClient c in acting)
            {
                if (!c.HasState) Fail(all, 14, c, "acting authority without state");
            }
            double tickLimit = 2.0 * Cfg(AsoK.CD_TICK_IDLE) + SLACK;
            foreach (SimClient c in awake)
            {
                if (c.NowLocal - c.Trace.LastTickLocal > tickLimit) Fail(all, 20, c, "the tick stopped");
                Position(c);
            }
            Split(awake);
            if (acting.Count != 1) return;
            SimClient auth = acting[0];
            foreach (SimClient c in awake)
            {
                if (c == auth) continue;
                if (c.I(AsoK.I_CORE_EVER_RECEIVED) != 0) Converged(auth, c);
                Tally(auth, c);
            }
            Enqueues(auth);
            Liveness(auth);
        }

        private void Converged(SimClient auth, SimClient c)
        {
            string diff = null;
            if (c.MediaId != auth.MediaId) diff = "mediaId";
            else if (c.UrlText(AsoK.U_MAIN) != auth.UrlText(AsoK.U_MAIN) || c.UrlText(AsoK.U_ALT) != auth.UrlText(AsoK.U_ALT)) diff = "source";
            else if (c.Phase != auth.Phase) diff = "phase";
            else if (c.I(AsoK.I_FLAGS) != auth.I(AsoK.I_FLAGS)) diff = "flags";
            else if (AsoNum.ToFloatSat(c.D(AsoK.D_DURATION)) != AsoNum.ToFloatSat(auth.D(AsoK.D_DURATION))) diff = "duration";
            else if (c.I(AsoK.I_QPLAYING_ID) != auth.I(AsoK.I_QPLAYING_ID)) diff = "qPlayingId";
            else if (!Same(c.QueueIds(), auth.QueueIds())) diff = "queue ids";
            if (diff != null) Fail(all, 1, c, diff + " differs from the authority " + auth.Id);
        }

        private void Split(List<SimClient> awake)
        {
            SimClient first = null;
            foreach (SimClient c in awake)
            {
                int local = c.LocalState;
                if (local != AsoK.L_HOLD && local != AsoK.L_PLAYING && local != AsoK.L_ENDED) continue;
                if (first == null) first = c;
                else if (AppliedSource(c, AsoK.S_APPLIED_MAIN) != AppliedSource(first, AsoK.S_APPLIED_MAIN) || AppliedSource(c, AsoK.S_APPLIED_ALT) != AppliedSource(first, AsoK.S_APPLIED_ALT))
                    Fail(all, 4, c, "plays another source than client " + first.Id);
            }
        }

        private static string AppliedSource(SimClient c, int slot)
        {
            return ((string[])c.Bag[AsoK.BAG_S])[slot] ?? "";
        }

        private void Position(SimClient c)
        {
            if (c.Backend.IsReady && c.Follows && c.I(AsoK.I_LOCAL_LIVE) == 0)
            {
                if (c.Paused && c.Backend.IsPlaying) Fail(all, 7, c, "plays while the shared playback is paused");
                double ahead = c.Paused ? 0.0 : AsoSync.LocalDelay(c.Bag);
                if (c.LocalState == AsoK.L_HOLD && ahead > HOLD_MAX) Fail(all, 7, c, "holds for a start " + ahead + " s away");
            }
            if (!c.Backend.IsReady || c.Backend.Stalled || !c.Follows || c.LocalState != AsoK.L_PLAYING) return;
            if (c.I(AsoK.I_LOCAL_LIVE) != 0 || c.I(AsoK.I_SYNC_GAVE_UP) != 0 || c.Phase != AsoK.PHASE_PLAYING) return;
            if (AsoSync.NativeLoop(c.Bag) && AsoSync.LoopLength(c.Bag) < Cfg(AsoK.CD_SHORT_LOOP)) return;
            double speed = c.D(AsoK.D_SPEED);
            // A fixed-rate backend takes a new speed only with a load, so compare the rate the decoder runs at.
            double want = AsoNum.ToFloatSat(speed);
            if (c.Backend.HonoursSpeed && c.Backend.Rate != want) Fail(all, 7, c, "backend plays at " + c.Backend.Rate + ", shared speed " + want);
            if (c.Backend.Loop != AsoSync.NativeLoop(c.Bag)) Fail(all, 7, c, "backend loop flag differs from the shared one");
            if (AsoSync.PastLocalEnd(c.Bag)) return;
            // The position is due SETTLE after the client became ready and after a discontinuity, which is a seek for a client that was off.
            if (world.Now - c.Backend.ReadyAt < SETTLE || world.Now - c.Backend.LastSeekAt < SETTLE) return;
            // The watchdog makes a wrap whose timer event was lost, TIMER_LATE and a tick later: until then it is no error.
            double overdue = c.NowLocal - c.D(AsoK.D_TIMER_DUE + AsoK.T_WRAP);
            if (c.I(AsoK.I_TIMER_ARMED + AsoK.T_WRAP) != 0 && overdue > 0.0 && overdue < Cfg(AsoK.CD_TIMER_LATE) + Cfg(AsoK.CD_TICK_ACTIVE) + SLACK) return;
            double target = AsoSync.LocalTarget(c.Bag) + (c.NowLocal - c.D(AsoK.D_NOW_LOCAL)) * speed;
            // When the file ends between two ticks, the kernel sees only in the next one that the decoder stopped or wrapped.
            if (c.D(AsoK.D_LOCAL_DURATION) > 0.0 && target >= c.D(AsoK.D_LOCAL_DURATION) - Cfg(AsoK.CD_END_EPS)) return;
            // A backend without a loop of its own ends every pass of a repeated file with an event. When that is lost, the kernel
            // starts the pass itself once two ticks have sampled the decoder at its end (AsoSync.LocalPlayback): until then it is no error.
            Sample seen;
            if (AsoSync.NativeLoop(c.Bag) && StandsAtEnd(c) && samples.TryGetValue(c.Id, out seen) && seen.EndTicks < 2) return;
            double err = Math.Abs(AsoSync.Err(c.Bag, c.Backend.Time(), target));
            double allowed = c.D(AsoK.D_TOL) + c.Backend.LandingError + world.Profile.ClockOffsetMax * 2.0 + 0.05;
            if (err > allowed) Fail(all, 7, c, "position off by " + err + ", allowed " + allowed);
        }

        // A report in transit or lost is no violation by itself: every new epoch needs a report in time, and wanted media a refresh.
        private void Tally(SimClient auth, SimClient c)
        {
            int index = AsoRole.RosterIndex(auth.Bag, c.Id);
            if (index < 0 || c.I(AsoK.I_REPORT_MEDIA_ID) != auth.MediaId) return;
            int[] roster = (int[])auth.Bag[AsoK.BAG_ROSTER_I];
            int state = roster[index * AsoK.RS_STRIDE + AsoK.RS_TALLY_STATE], value = roster[index * AsoK.RS_STRIDE + AsoK.RS_TALLY_VALUE];
            if (state == c.I(AsoK.I_REPORT_STATE) && value == c.I(AsoK.I_REPORT_VALUE)) return;
            string text = "tally (" + state + ", " + value + ") is not the report (" + c.I(AsoK.I_REPORT_STATE) + ", " + c.I(AsoK.I_REPORT_VALUE) + ")";
            int epoch = auth.I(AsoK.I_AUTH_SEQ);
            Sample known;
            if (c.I(AsoK.I_KNOWN_AUTH_SEQ) != epoch || !samples.TryGetValue(c.Id, out known)) return;
            SimReport last = c.Trace.Reports.Count == 0 ? null : c.Trace.Reports[c.Trace.Reports.Count - 1];
            double tick = Cfg(AsoK.CD_TICK_ACTIVE);
            if (last == null || last.AuthSeq != epoch)
            {
                if (world.Now - known.KnownSince > Cfg(AsoK.CD_REPORT_JITTER) + tick + SLACK) Fail(all, 24, c, text + ", and the epoch got no report");
                return;
            }
            if (last.ArrivedAt == auth.Id && last.ArrivedSeq == epoch)
            {
                // A tally the authority cleared by itself after the report came is owed again like a lost report. Not by a ready
                // client: that answers every discontinuity it applies, and each of these clearings comes with one.
                double forgotAt;
                bool forgotten = state == AsoK.REP_NONE && c.I(AsoK.I_REPORT_STATE) != AsoK.REP_READY
                    && forgot.TryGetValue(Pair(auth.Id, c.Id), out forgotAt) && forgotAt >= last.ArrivedTime;
                if (!forgotten)
                {
                    Fail(all, 24, c, text + ", which the authority received");
                    return;
                }
            }
            double refresh = 1.25 * Cfg(AsoK.CD_REPORT_REFRESH) + Cfg(AsoK.CD_REPORT_JITTER) + tick + SLACK;
            if (Wanted(auth.Phase) && world.Now - last.At > refresh) Fail(all, 24, c, text + ", and it was not refreshed");
        }

        private void Enqueues(SimClient auth)
        {
            int[] queue = auth.QueueIds(), history = auth.HistoryIds();
            foreach (SimClient c in world.Clients)
            {
                foreach (SimRequest r in c.Trace.Requests)
                {
                    if (r.Kind != AsoK.REQ_ENQUEUE || c.Trace.ResultOf(r.ReqId) != AsoK.RES_OK) continue;
                    // The answer of an authority that the network never made owner is void once the ownership settles, and may arrive after that.
                    if (appliedApart.Contains(c.Id + ":" + r.ReqId) || c.Trace.ResultsOf(r.ReqId).Exists(x => x.SplitView)) continue;
                    // Accepted loss: the entry's write went out but never reached a client that acted as authority after it.
                    // The wake and complete-state invariants check whether that client was right to act.
                    if (missed.Contains(r.Arg) || (world.Net.SentEntries.Contains(r.Arg) && !auth.HeldEntries.Contains(r.Arg))) continue;
                    if (r.Arg == 0)
                    {
                        Fail(all, 2, c, "accepted enqueue " + r.ReqId + " whose entry id could not be read");
                        continue;
                    }
                    bool kept = auth.I(AsoK.I_ENTRY_ID) == r.Arg || Array.IndexOf(queue, r.Arg) >= 0 || Array.IndexOf(history, r.Arg) >= 0
                        || starts.ContainsKey(r.Arg) || Removed(r);
                    if (!kept) Fail(all, 2, c, "accepted entry " + r.Arg + " is gone");
                }
            }
        }

        private bool Removed(SimRequest enqueue)
        {
            foreach (SimClient c in world.Clients)
            {
                foreach (SimRequest r in c.Trace.Requests)
                {
                    if (r.At < enqueue.At || c.Trace.ResultOf(r.ReqId) != AsoK.RES_OK) continue;
                    if (r.Kind == AsoK.REQ_QUEUE_CLEAR || (r.Kind == AsoK.REQ_QUEUE_REMOVE && r.Arg == enqueue.Arg)) return true;
                }
            }
            return false;
        }

        private void Liveness(SimClient auth)
        {
            if (auth.Paused || AsoSync.Looping(auth.Bag)) return;
            double since;
            if (waitingSince.TryGetValue(auth.Id, out since) && world.Now - since > 60.0)
                Fail(all, 5, auth, "an entry has waited " + (world.Now - since) + " s with nothing playing");
            double duration = auth.D(AsoK.D_DURATION);
            if (auth.Phase == AsoK.PHASE_PLAYING && auth.I(AsoK.I_DURATION_CONFIRMED) != 0 && duration > 0.0
                && AsoSync.RawPosition(auth.Bag) > duration + 60.0 * auth.D(AsoK.D_SPEED))
                Fail(all, 5, auth, "the confirmed end passed more than 60 s ago");
        }

        private static bool Same(int[] a, int[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }
    }
}
