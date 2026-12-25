using System;
using System.Collections.Generic;
using Asoyon.Core;
using VRC.SDKBase;

namespace Asoyon.Tests.Sim
{
    // The shell without VRChat: the same inbox and pump order, with every command routed into the simulated world.
    public sealed class SimClient
    {
        public const double FRAME = 1.0 / 90.0;
        public const double SCHED_POLL = 0.05;
        public const int CAUSE = 5;
        public const double SEEK_QUIET = 5.0;
        // Time.maximumDeltaTime, the most that frame time gains over a pause, and the shortest delay the event scheduler takes.
        public const double FRAME_TIME_MAX = 1.0 / 3.0;
        public const double DELAY_MIN = 0.001;

        public readonly int Id;
        public readonly SimWorld World;
        public readonly object[] Bag = new object[AsoK.BAG_COUNT];
        public readonly object[] Sched = new object[SimBag.SCHED_SLOTS];
        public readonly ISimKernel Kernel;
        public readonly SimBackend Backend;
        public readonly SimTrace Trace = new SimTrace();
        public readonly long[] MaxSerial = new long[AsoK.SYNC_HISTORY + 1];
        public readonly Dictionary<long, long> SerialFrom = new Dictionary<long, long>();
        public readonly int[] FailSerialisations = new int[AsoK.SYNC_HISTORY + 1];
        public readonly List<KeyValuePair<string, double>> Outbox = new List<KeyValuePair<string, double>>();
        // Every queue entry this client received, applied or not, or wrote.
        public readonly HashSet<int> HeldEntries = new HashSet<int>();

        public bool Suspended;
        public bool Frozen;
        public bool Left;
        public bool MarksSuspended = true;
        public bool Clogged;
        // The player's object is disabled on this client: it still runs, but serialises nothing.
        public bool Off { get; private set; }
        public int OwnerView = -1;
        public int PlayerFlags;
        public double JoinedAt;
        public double SettledAt;
        public double StaleViewUntil;
        public double ClockOffset;
        public double Drift;
        public double SortKey;
        public Func<int, int> Guard;
        public Func<string, double> EventFault;
        // Synced objects the network delivered to this client, or that it wrote with the right to (SimNetwork.Serialize).
        public int HeldObjects;
        // Seconds in doubt when the current step began, -1 when not in doubt.
        public double DoubtBefore = -1.0;
        // Active players in its roster when the current step began.
        public int ActiveBefore;
        // Deliberately wrong: measures the tick by the real-time clock, although its event runs on frame time.
        public bool TickByRealtime;
        public double? ForcedSamplePos;
        public double? ForcedSampleDur;
        public Func<SimSnapshot, double> StateFault;

        private readonly int[] argI = new int[AsoK.ARG_I];
        private readonly double[] argD = new double[AsoK.ARG_D];
        private readonly object[] argO = new object[AsoK.ARG_O];
        private readonly int[] cmdI = new int[AsoK.CMD_CAP * 4];
        private readonly double[] cmdD = new double[AsoK.CMD_CAP];
        private readonly object[] cmdO = new object[AsoK.CMD_CAP];
        private readonly int[] cause = new int[CAUSE];
        private readonly Dictionary<int, int[]> staged = new Dictionary<int, int[]>();
        private int[] causeRequest;
        private bool onTarget;
        private double targetBefore;
        private bool within;
        private double doubtSince = AsoK.NO_TIME;
        private List<Action> parked = new List<Action>();
        private bool inPump;
        private double tickDue;
        private int tickEvents;
        private double frameAt = -1.0;
        private double udonTime;
        private double unityTime;
        private double lostFrames;
        private double pauseStart;
        private double lostLocal;
        private double sleepStart;
        private int waitingKey;
        private bool polling;
        private int dropEv;
        private int dropArg;
        private int dropCount;

        public SimClient(SimWorld world, int id, ISimKernel kernel)
        {
            World = world;
            Id = id;
            Kernel = kernel;
            Backend = new SimBackend(this);
            JoinedAt = world.Now;
        }

        public bool Awake { get { return !Suspended && !Frozen && !Left; } }
        public bool Settled { get { return World.Now >= SettledAt; } }
        public double NowLocal { get { return 100.0 + (World.Now - JoinedAt) * (1.0 + Drift) - lostLocal; } }
        // The interval of the last armed tick, by the shell's clock.
        public double TickInterval { get; private set; }
        private double FrameClock { get { return NowLocal - lostFrames; } }
        public ProbeKernel Probe { get { return (ProbeKernel)Kernel; } }
        public int LastCauseEv { get { return cause[0]; } }
        public int LastCauseArg { get { return cause[1]; } }
        public bool CausedByRequest { get { return cause[0] == AsoK.EV_REQUEST || cause[0] == AsoK.EV_LOCAL_REQUEST || cause[0] == AsoK.EV_VERDICT; } }
        // The request behind the last step; 0 when it had another cause or the verdict names no staged request.
        public int CauseCaller { get { return causeRequest == null ? 0 : causeRequest[0]; } }
        public int CauseKind { get { return causeRequest == null ? 0 : causeRequest[1]; } }
        public int CauseReqId { get { return causeRequest == null ? 0 : causeRequest[2]; } }
        // Local time of the last wake or unfreeze, and their number: a hold time across one includes time the client could not act in.
        public double LastAwakeLocal { get; private set; } = double.NegativeInfinity;
        public int Rouses { get; private set; }

        public int Role { get { return I(AsoK.I_ROLE); } }
        public int Phase { get { return I(AsoK.I_PHASE); } }
        public int MediaId { get { return I(AsoK.I_MEDIA_ID); } }
        public int LocalState { get { return I(AsoK.I_LOCAL); } }
        public bool HasState { get { return I(AsoK.I_HAS_STATE) != 0; } }
        public bool IsAuthority { get { return Role == AsoK.R_AUTHORITY; } }
        public bool Acting { get { return IsAuthority && I(AsoK.I_CONFIRMED) != 0; } }
        public bool Paused { get { return (I(AsoK.I_FLAGS) & AsoK.F_PAUSED) != 0; } }
        public bool Follows { get { return I(AsoK.I_FOLLOW_SHARED) != 0; } }

        public int I(int index) { return ((int[])Bag[AsoK.BAG_I])[index]; }
        public double D(int index) { return ((double[])Bag[AsoK.BAG_D])[index]; }
        public double Cfg(int index) { return ((double[])Bag[AsoK.BAG_CFG_D])[index]; }
        public string UrlText(int slot) { VRCUrl u = ((VRCUrl[])Bag[AsoK.BAG_U])[slot]; return u == null ? "" : u.Get() ?? ""; }
        public int[] QueueIds() { return (int[])((int[])Bag[AsoK.BAG_Q_ID]).Clone(); }
        public int[] HistoryIds() { return (int[])((int[])Bag[AsoK.BAG_H_ID]).Clone(); }

        public double NowServer()
        {
            double jitter = World.Profile.ClockJitter * (World.ClockRng.Unit() * 2.0 - 1.0);
            return SimClock.Wrap(World.Profile.ServerStart + World.Now + ClockOffset + jitter);
        }

        public void Start()
        {
            SimBag.InstallConfig(Bag, (int[])World.CfgI.Clone(), (double[])World.CfgD.Clone(), (int[])World.CfgTiers.Clone());
            object cfgI = Bag[AsoK.BAG_CFG_I], cfgD = Bag[AsoK.BAG_CFG_D], tiers = Bag[AsoK.BAG_CFG_TIERS];
            Kernel.Init(Bag, Id, World.Rng.Next());
            SimBag.InstallConfig(Bag, (int[])cfgI, (double[])cfgD, (int[])tiers);
            SimBag.Allocate(Bag);
            if (World.Mutation != 0) ((int[])Bag[AsoK.BAG_I])[SimBag.I_TEST_MUTATION] = World.Mutation;
            AsoSchedCore.Init(Sched);
            Clear();
            Enter(AsoK.EV_INIT);
            PostRoster();
            RosterChain();
        }

        // Runs now when the client executes code, later when it is paused. A suspended client drops network input unless the profile keeps it.
        public void Gate(Action act, bool network)
        {
            if (Left) return;
            if (Frozen || (Suspended && (!network || World.Profile.SuspendDeliversOnWake)))
            {
                parked.Add(act);
                return;
            }
            if (Suspended)
            {
                Trace.DroppedAsleep++;
                return;
            }
            act();
        }

        public void Resume()
        {
            List<Action> waiting = parked;
            parked = new List<Action>();
            foreach (Action act in waiting) Gate(act, false);
        }

        public void Sleep()
        {
            Suspended = true;
            sleepStart = World.Now;
            pauseStart = NowLocal;
            Backend.Sleep();
        }

        public void WakeUp()
        {
            Suspended = false;
            if (World.Profile.SuspendClockStops) lostLocal += (World.Now - sleepStart) * (1.0 + Drift);
            Backend.Wake();
            if (World.Profile.RaisesLocalResume) Local(AsoK.EV_LOCAL_RESUME);
            Rouse();
        }

        public void Freeze()
        {
            Frozen = true;
            pauseStart = NowLocal;
        }

        public void Thaw()
        {
            Frozen = false;
            Rouse();
        }

        // The periodic roster chain of the real shell fires once after a pause, however long the pause was.
        private void Rouse()
        {
            LastAwakeLocal = NowLocal;
            lostFrames += Math.Max(NowLocal - pauseStart - FRAME_TIME_MAX, 0.0);
            Rouses++;
            Resume();
            if (Awake) PostRoster();
        }

        public void DropNext(int ev, int arg = -1, int count = 1)
        {
            dropEv = ev;
            dropArg = arg;
            dropCount = count;
        }

        public void Local(int ev, int i0 = 0, int i1 = 0, int i2 = 0, int i3 = 0, double d0 = 0.0)
        {
            Gate(() =>
            {
                bool tick = ev == AsoK.EV_TIMER && i0 == AsoK.T_TICK;
                if (DropsLocal(ev, i0))
                {
                    Trace.DroppedLocal++;
                    if (ev == AsoK.EV_SLOT_GRANTED) Trace.DroppedGrants++;
                    if (tick)
                    {
                        Trace.DroppedTicks++;
                        if (World.Now - Trace.LastTick > AsoK.DEF_LOCAL_GAP) Trace.LastTickGap = World.Now;
                    }
                    return;
                }
                if (tick) Trace.LastTick = World.Now;
                Clear();
                argI[0] = i0;
                argI[1] = i1;
                argI[2] = i2;
                argI[3] = i3;
                argD[0] = d0;
                Enter(ev);
            }, false);
        }

        public void Net(int ev, int i0, int i1 = 0, int i2 = 0, int i3 = 0, int i4 = 0)
        {
            Clear();
            argI[0] = i0;
            argI[1] = i1;
            argI[2] = i2;
            argI[3] = i3;
            argI[4] = i4;
            Enter(ev);
        }

        public void ReceiveState(SimSnapshot snap)
        {
            SimBag.Receive(Bag, snap);
            Trace.Received[snap.Which]++;
            if (snap.Writer != 0) HeldObjects |= snap.Which;
            if (snap.Which == AsoK.SYNC_QUEUE) HeldEntries.UnionWith(snap.Ids());
            Clear();
            Enter(snap.Which == AsoK.SYNC_CORE ? AsoK.EV_CORE_RECEIVED
                : snap.Which == AsoK.SYNC_QUEUE ? AsoK.EV_QUEUE_RECEIVED : AsoK.EV_HISTORY_RECEIVED);
        }

        public void Switch(bool on)
        {
            Off = !on;
            NotifyRoster();
        }

        // When the player is alone, the shell raises the post-serialize event itself (AsoPlayer._SerializedToNobody).
        private void Serialize(int which)
        {
            World.Net.Serialize(this, which);
            if (World.Present() <= 1) World.At(World.Now + FRAME, () => Local(AsoK.EV_POST_SERIALIZE, which, 1, 0));
        }

        public void NotifyRoster()
        {
            Gate(PostRoster, false);
        }

        public void User(int kind, int intValue = 0, double floatValue = 0.0)
        {
            Local(AsoK.EV_USER, kind, intValue, 0, 0, floatValue);
        }

        public void OccupySlots(int count)
        {
            for (int i = 0; i < count; i++) AsoSchedCore.GetSafeLoadUrlDelay(Sched, NowLocal);
        }

        public int Request(int kind, int a0 = 0, int a1 = 0, int a2 = 0, int a3 = 0, double d0 = 0.0, double d1 = 0.0,
            object o0 = null, object o1 = null, object o2 = null, object o3 = null, object o4 = null)
        {
            if (!Awake) return -1;
            Clear();
            argI[0] = a0;
            argI[1] = a1;
            argI[2] = a2;
            argI[3] = a3;
            argD[0] = d0;
            argD[1] = d1;
            argO[0] = o0;
            argO[1] = o1;
            argO[2] = o2;
            argO[3] = o3;
            argO[4] = o4;
            int mediaId = MediaId;
            int reqId = Kernel.PostRequest(Bag, kind, argI, argD, argO);
            // PostRequest completes the caller's arguments in place: the entry id of an enqueue is at a0.
            int arg = kind == AsoK.REQ_ENQUEUE ? argI[0] : a0 != 0 ? a0 : a1;
            Trace.Requests.Add(new SimRequest { At = World.Now, By = Id, ReqId = reqId, Kind = kind, MediaId = mediaId, Arg = arg });
            Pump();
            return reqId;
        }

        public int PlayUrl(string main, string alt = "", int entryFlags = 0, double start = -1.0)
        {
            return Request(AsoK.REQ_PLAY_URL, 0, entryFlags, 0, 0, start, 0.0, new VRCUrl(main), new VRCUrl(alt));
        }

        public int Enqueue(string main, string title = "", int entryFlags = 0)
        {
            return Request(AsoK.REQ_ENQUEUE, 0, entryFlags, 0, 0, 0.0, 0.0, new VRCUrl(main), VRCUrl.Empty, title, VRCUrl.Empty, "");
        }

        public int QueueRemove(int entryId) { return Request(AsoK.REQ_QUEUE_REMOVE, entryId); }
        public int QueueMove(int entryId, int before) { return Request(AsoK.REQ_QUEUE_MOVE, entryId, before); }
        public int QueueClear() { return Request(AsoK.REQ_QUEUE_CLEAR); }
        public int PlayEntry(int entryId) { return Request(AsoK.REQ_PLAY_ENTRY, 0, entryId); }
        public int PlayTrack(int list, int track) { return Request(AsoK.REQ_PLAY_TRACK, 0, list, track); }
        public int SetPaused(bool paused) { return Request(AsoK.REQ_SET_PAUSED, 0, 0, paused ? 1 : 0); }
        public int Seek(double seconds) { return Request(AsoK.REQ_SEEK, 0, 0, 0, 0, seconds); }
        public int SetSpeed(double speed) { return Request(AsoK.REQ_SET_SPEED, 0, 0, 0, 0, speed); }
        public int SetRepeat(int mode) { return Request(AsoK.REQ_SET_REPEAT, mode); }
        public int SetShuffle(bool on) { return Request(AsoK.REQ_SET_SHUFFLE, on ? 1 : 0); }
        public int SetLocked(bool locked) { return Request(AsoK.REQ_SET_LOCKED, locked ? 1 : 0); }
        public int SetAB(double a, double b) { return Request(AsoK.REQ_SET_AB, 0, 0, 0, 0, a, b); }
        public int Advance(int direction) { return Request(AsoK.REQ_ADVANCE, 0, direction); }
        public int Stop() { return Request(AsoK.REQ_STOP); }
        public int ReloadAll() { return Request(AsoK.REQ_RELOAD_ALL); }
        public int Grant(int playerId, bool granted) { return Request(AsoK.REQ_GRANT, playerId, granted ? 1 : 0); }
        public int SetBackendHint(int hint) { return Request(AsoK.REQ_SET_BACKEND_HINT, 0, hint); }
        public int SetTitle(string title) { return Request(AsoK.REQ_SET_TITLE, 0, 0, 0, 0, 0.0, 0.0, title); }
        public int SetQueueTitle(int entryId, string title) { return Request(AsoK.REQ_SET_TITLE, 0, entryId, 0, 0, 0.0, 0.0, title); }

        public int AddSubtitle(string url, string lang)
        {
            return Request(AsoK.REQ_ADD_SUBTITLE, 0, 0, 0, 0, 0.0, 0.0, new VRCUrl(url), lang);
        }

        public int RemoveSubtitle(int index)
        {
            VRCUrl[] subs = (VRCUrl[])Bag[AsoK.BAG_SUB_URL];
            int hash = index >= 0 && index < subs.Length ? AsoUrl.Hash(subs[index].Get()) : 0;
            return Request(AsoK.REQ_REMOVE_SUBTITLE, 0, index, hash);
        }

        public void Flood(int count, int ev, int i0 = 0)
        {
            for (int i = 0; i < count; i++)
            {
                Clear();
                argI[0] = i0;
                if (!Kernel.Post(Bag, ev, argI, argD, argO)) Trace.PostsRefused++;
            }
            Pump();
        }

        public void OnRequest(int callerId, int kind, int reqId, int[] a, double d0, double d1, object[] o)
        {
            Trace.RequestsReceived++;
            Clear();
            argI[0] = callerId;
            argI[1] = World.CallerFlags(callerId);
            argI[2] = kind;
            argI[3] = reqId;
            Array.Copy(a, 0, argI, 4, 4);
            argD[0] = d0;
            argD[1] = d1;
            Array.Copy(o, argO, 5);
            Enter(AsoK.EV_REQUEST);
        }

        private void Enter(int ev)
        {
            if (!Kernel.Post(Bag, ev, argI, argD, argO)) Trace.PostsRefused++;
            Pump();
        }

        private void Pump()
        {
            if (inPump) return;
            inPump = true;
            int guard = 0;
            while (Kernel.Pending(Bag) > 0 && guard < AsoK.PUMP_MAX)
            {
                guard++;
                Kernel.Peek(Bag, cause);
                causeRequest = CauseRequest();
                onTarget = OnTarget();
                double samplePos = ForcedSamplePos ?? Backend.Time();
                double sampleDur = ForcedSampleDur ?? Backend.Duration();
                int mediaBefore = MediaId;
                bool pausedBefore = Paused;
                if (I(AsoK.I_SELF_BOOT) != 0) HeldObjects |= AsoK.SYNC_ALL;
                doubtSince = !InDoubt() ? AsoK.NO_TIME : doubtSince == AsoK.NO_TIME ? NowLocal : doubtSince;
                DoubtBefore = doubtSince == AsoK.NO_TIME ? -1.0 : NowLocal - doubtSince;
                ActiveBefore = SimBag.Active(Bag);
                int count = Kernel.Step(Bag, NowServer(), NowLocal, OwnerView, samplePos, sampleDur, SampleFlags(), cmdI, cmdD, cmdO);
                onTarget = onTarget && MediaId == mediaBefore && Paused == pausedBefore && StillOnTarget(samplePos);
                Trace.Steps++;
                foreach (int id in (int[])Bag[AsoK.BAG_Q_ID]) HeldEntries.Add(id);
                for (int k = 0; k < count; k++) Execute(k);
                // A doubt begins in the step that brings its cause.
                if (InDoubt()) doubtSince = doubtSince == AsoK.NO_TIME ? NowLocal : doubtSince;
                World.Stepped(this);
            }
            inPump = false;
            if (Kernel.Pending(Bag) > 0)
            {
                Trace.PumpContinuations++;
                World.At(World.Now + FRAME, () => Gate(Pump, false));
            }
        }

        // Derived from what the network delivered and the last heartbeat's stamps, not from the kernel's own latch.
        private bool InDoubt()
        {
            if ((HeldObjects & AsoK.SYNC_CORE) == 0) return false;
            bool complete = HeldObjects == AsoK.SYNC_ALL;
            bool behind = I(AsoK.I_BEAT_AUTH_SEQ) != 0 && I(AsoK.I_BEAT_AUTH_ID) == I(AsoK.I_AUTH_ID) && I(AsoK.I_BEAT_AUTH_SEQ) == I(AsoK.I_AUTH_SEQ)
                && (I(AsoK.I_BEAT_REV) != I(AsoK.I_REV) || I(AsoK.I_BEAT_QREV) != I(AsoK.I_QREV) || I(AsoK.I_BEAT_HREV) != I(AsoK.I_HREV));
            return !complete || behind;
        }

        private int[] CauseRequest()
        {
            if (cause[0] == AsoK.EV_REQUEST) return new[] { cause[1], cause[3], cause[4] };
            if (cause[0] == AsoK.EV_LOCAL_REQUEST) return new[] { Id, cause[1], cause[2] };
            int[] found;
            return cause[0] == AsoK.EV_VERDICT && staged.TryGetValue(cause[1], out found) ? found : null;
        }

        private bool Steerable()
        {
            return Backend.IsReady && !Backend.Stalled && Follows && I(AsoK.I_LOCAL_LIVE) == 0 && Phase == AsoK.PHASE_PLAYING
                && !AsoSync.PastLocalEnd(Bag) && World.Now - Backend.LastSeekAt >= SEEK_QUIET;
        }

        // Whether it plays within half its tolerance of the last step's target, carried forward to now.
        private bool OnTarget()
        {
            within = false;
            if (LocalState != AsoK.L_PLAYING || Paused || !Steerable()) return false;
            targetBefore = AsoSync.LocalTarget(Bag) + (NowLocal - D(AsoK.D_NOW_LOCAL)) * D(AsoK.D_SPEED);
            // Past the end of its pass the target has stopped or gone back to A, so a re-apply may seek.
            // The margin covers the clock error of the step's own sample.
            if (LocalTargetEnd() <= targetBefore + 2.0 * World.Profile.ClockJitter * D(AsoK.D_SPEED)) return false;
            double off = Math.Abs(AsoSync.Err(Bag, Backend.Time(), targetBefore));
            // This step's clock sample and the one behind the target each have their own error, hence twice the jitter.
            within = off <= D(AsoK.D_TOL) - 2.0 * World.Profile.ClockJitter * D(AsoK.D_SPEED);
            return off <= 0.5 * D(AsoK.D_TOL);
        }

        // When a file repeats as a whole, the decoder and the target wrap alike, so there is no end.
        private double LocalTargetEnd()
        {
            double end = D(AsoK.D_LOCAL_DURATION) > 0.0 ? D(AsoK.D_LOCAL_DURATION) - Cfg(AsoK.CD_END_EPS) : double.PositiveInfinity;
            if (D(AsoK.D_AB_END) > D(AsoK.D_AB_START)) return Math.Min(end, D(AsoK.D_AB_END));
            return AsoSync.Looping(Bag) ? double.PositiveInfinity : end;
        }

        // Whether the target after the step is the one it followed before, so that the re-apply had nothing to correct.
        private bool StillOnTarget(double samplePos)
        {
            int local = LocalState;
            if ((local != AsoK.L_PLAYING && local != AsoK.L_HOLD) || !Steerable()) return false;
            double target = AsoSync.LocalTarget(Bag);
            return Apart(target, targetBefore) <= 0.5 * Cfg(AsoK.CD_APPLY_EPS) && Apart(samplePos, target) <= 0.5 * D(AsoK.D_TOL);
        }

        // A decoder wraps by itself only at the end of the file. From B to A it needs a seek, so positions a range apart differ.
        private double Apart(double a, double b)
        {
            return Math.Abs(D(AsoK.D_AB_END) > D(AsoK.D_AB_START) ? a - b : AsoSync.Err(Bag, a, b));
        }

        private int SampleFlags()
        {
            return (Backend.IsReady ? AsoK.SAMPLE_READY : 0)
                | (Backend.IsPlaying ? AsoK.SAMPLE_PLAYING : 0)
                | (Settled ? AsoK.SAMPLE_SETTLED : 0)
                | (Clogged ? AsoK.SAMPLE_CLOGGED : 0)
                | (Off ? AsoK.SAMPLE_OFF : 0)
                | (Backend.SpeedNeedsReload ? AsoK.SAMPLE_SPEED_FIXED : 0);
        }

        private void Execute(int k)
        {
            int code = cmdI[k * 4], i0 = cmdI[k * 4 + 1], i1 = cmdI[k * 4 + 2], i2 = cmdI[k * 4 + 3];
            double d = cmdD[k];
            Trace.Commands[code]++;
            switch (code)
            {
                case AsoK.CMD_SERIALIZE_CORE: Serialize(AsoK.SYNC_CORE); break;
                case AsoK.CMD_SERIALIZE_QUEUE: Serialize(AsoK.SYNC_QUEUE); break;
                case AsoK.CMD_SERIALIZE_HISTORY: Serialize(AsoK.SYNC_HISTORY); break;
                case AsoK.CMD_TAKE_OWNERSHIP: World.Net.Take(this); break;
                case AsoK.CMD_SEND_REQUEST: SendRequest(i0, i1 != 0); break;
                case AsoK.CMD_SEND_ACK:
                    Trace.Acks.Add(new[] { i0, i1, i2 });
                    World.Net.SendEvent(this, i0, "NetAck", 12, r => r.Net(AsoK.EV_ACK, Id, i1, i2));
                    break;
                case AsoK.CMD_SEND_REPORT: SendReport(); break;
                case AsoK.CMD_SEND_BEAT: SendBeat(i0 != 0); break;
                case AsoK.CMD_SEND_SYNC_PLEASE:
                    World.Net.SendEvent(this, SimNetwork.TO_OWNER, "NetSyncPlease", 4, r => r.Net(AsoK.EV_NET_SYNC_PLEASE, Id, i0));
                    break;
                case AsoK.CMD_RUN_GUARDS:
                    Clear();
                    argI[0] = i0;
                    argI[1] = Guard == null ? AsoK.RES_OK : Guard(i0);
                    if (cause[0] != AsoK.EV_VERDICT) staged[i0] = causeRequest;
                    Kernel.PostFront(Bag, AsoK.EV_VERDICT, argI, argD, argO);
                    break;
                case AsoK.CMD_LOAD_REQUEST: LoadRequest(i0, i1, i2, d); break;
                case AsoK.CMD_LOAD_CANCEL:
                    AsoSchedCore.Cancel(Sched, 0, i0);
                    if (waitingKey == i0) waitingKey = 0;
                    break;
                case AsoK.CMD_BACKEND_SELECT: Backend.Select(i0); break;
                case AsoK.CMD_BACKEND_LOAD:
                    Backend.Load(AsoLoad.Url(Bag, i0), i1);
                    break;
                case AsoK.CMD_BACKEND_PLAY: Backend.Play(); break;
                case AsoK.CMD_BACKEND_PAUSE:
                    // A hold leaves the client waiting on wanted media; the pause on the last frame of an end is not one.
                    if (I(AsoK.I_LOCAL_LIVE) != 0 && !Paused && Follows && I(AsoK.I_LOCAL_PAUSED) == 0 && LocalState == AsoK.L_HOLD
                        && (Phase == AsoK.PHASE_LOADING || Phase == AsoK.PHASE_PLAYING)) Backend.HoldPauses++;
                    Backend.Pause();
                    break;
                case AsoK.CMD_BACKEND_STOP: Backend.Stop(); break;
                case AsoK.CMD_BACKEND_SEEK: Backend.Seek(AsoNum.ToFloatSat(d), cause[0], cause[1], onTarget, within); break;
                case AsoK.CMD_BACKEND_SPEED: Backend.SetSpeed(AsoNum.ToFloatSat(d)); break;
                case AsoK.CMD_BACKEND_LOOP: Backend.SetLoop(i0 != 0); break;
                case AsoK.CMD_SLOT_RESULT:
                    Trace.SlotResults.Add(new[] { i0, i1 });
                    AsoSchedCore.ReportResult(Sched, NowLocal, 0, i0, i1);
                    break;
                case AsoK.CMD_TIMER: ArmTimer(i0, d); break;
                case AsoK.CMD_OUTPUT_STATE:
                    Trace.OutState = i0;
                    Trace.Animating = i1 != 0;
                    break;
                case AsoK.CMD_LOCAL_STATE: Trace.LocalStates.Add(new SimLocalState { At = World.Now, State = i0, FailClass = i1 }); break;
                case AsoK.CMD_RAISE: Trace.Raises.Add(new SimRaise { At = World.Now, Kind = i0, Arg = i1, Value = d }); break;
                case AsoK.CMD_REQUEST_RESULT:
                    Trace.Results.Add(new SimResult { At = World.Now, ReqId = i0, Result = i1, Tries = i2, SplitView = OwnerView == Id && World.Net.TrueOwner != Id });
                    break;
                case AsoK.CMD_LOG: Trace.Logs.Add(new[] { i0, i1, i2 }); break;
            }
        }

        private void SendRequest(int slot, bool onlyIfNotQueued)
        {
            int[] pendI = (int[])Bag[AsoK.BAG_PEND_I];
            double[] pendD = (double[])Bag[AsoK.BAG_PEND_D];
            object[] pendO = (object[])Bag[AsoK.BAG_PEND_O];
            int at = slot * AsoK.P_STRIDE;
            int kind = pendI[at + AsoK.P_KIND], reqId = pendI[at + AsoK.P_REQ_ID];
            string name = "NetReq" + kind;
            if (onlyIfNotQueued && World.Net.Queued(this, name) > 0)
            {
                Trace.RequestsDeferred++;
                Clear();
                argI[0] = slot;
                Kernel.Post(Bag, AsoK.EV_SEND_DEFERRED, argI, argD, argO);
                return;
            }
            int[] a = new int[4];
            Array.Copy(pendI, at + AsoK.P_ARG + 2, a, 0, 4);
            // The typed senders declare float parameters, so a double loses precision on the wire.
            double d0 = AsoNum.ToFloatSat(pendD[slot * AsoK.PD_STRIDE + AsoK.PD_ARG]);
            double d1 = AsoNum.ToFloatSat(pendD[slot * AsoK.PD_STRIDE + AsoK.PD_ARG + 1]);
            object[] o = new object[5];
            Array.Copy(pendO, slot * AsoK.PO_STRIDE, o, 0, 5);
            int bytes = 24;
            foreach (object item in o)
            {
                string text = item is VRCUrl ? ((VRCUrl)item).Get() : item as string;
                if (text != null) bytes += System.Text.Encoding.UTF8.GetByteCount(text);
            }
            Trace.RequestsSent++;
            World.Net.SendEvent(this, SimNetwork.TO_OWNER, name, bytes, r => r.OnRequest(Id, kind, reqId, a, d0, d1, o));
        }

        private void SendReport()
        {
            int mediaId = I(AsoK.I_REPORT_MEDIA_ID), disc = I(AsoK.I_REPORT_DISC), state = I(AsoK.I_REPORT_STATE), value = I(AsoK.I_REPORT_VALUE);
            SimReport sent = new SimReport
            {
                At = World.Now, MediaId = mediaId, DiscSeq = disc, State = state, Value = value, AppliedMediaId = I(AsoK.I_APPLIED_MEDIA_ID), Phase = Phase,
                Looping = AsoSync.Looping(Bag), Follows = Follows, LocalPaused = I(AsoK.I_LOCAL_PAUSED) != 0, AuthSeq = I(AsoK.I_KNOWN_AUTH_SEQ)
            };
            Trace.Reports.Add(sent);
            World.Net.SendEvent(this, SimNetwork.TO_OWNER, "NetReport", 16, r =>
            {
                r.Net(AsoK.EV_NET_REPORT, Id, mediaId, disc, state, value);
                if (!r.IsAuthority) return;
                sent.ArrivedAt = r.Id;
                sent.ArrivedSeq = r.I(AsoK.I_AUTH_SEQ);
                sent.ArrivedTime = World.Now;
            });
        }

        private void SendBeat(bool full)
        {
            int authSeq = full ? I(AsoK.I_AUTH_SEQ) : 0, rev = full ? I(AsoK.I_REV) : 0;
            int qRev = full ? I(AsoK.I_QREV) : 0, hRev = full ? I(AsoK.I_HREV) : 0;
            if (full) Trace.FullBeats++;
            else Trace.HollowBeats++;
            World.Net.SendEvent(this, SimNetwork.TO_OTHERS, "NetBeat", 16, r => r.Net(AsoK.EV_NET_BEAT, Id, authSeq, rev, qRev, hRev));
        }

        private void LoadRequest(int priority, int flags, int key, double notBefore)
        {
            AsoSchedCore.Request(Sched, NowLocal, 0, key, priority, SortKey, I(AsoK.I_URL_HASH),
                (flags & AsoK.LOAD_IS_RETRY) != 0, notBefore, (flags & AsoK.LOAD_ENSURE_ONLY) != 0);
            waitingKey = key;
            if (polling) return;
            polling = true;
            SchedPoll();
        }

        private void SchedPoll()
        {
            Gate(() =>
            {
                if (waitingKey != 0 && AsoSchedCore.Pump(Sched, NowLocal) >= 0)
                {
                    int key = waitingKey;
                    waitingKey = 0;
                    Local(AsoK.EV_SLOT_GRANTED, key);
                }
                if (waitingKey == 0) polling = false;
                else World.At(World.Now + SCHED_POLL, SchedPoll);
            }, false);
        }

        private void ArmTimer(int id, double delay)
        {
            if (id == AsoK.T_TICK) ArmTick(delay);
            else After(delay, () => Local(AsoK.EV_TIMER, id));
        }

        // SendCustomEventDelayedSeconds counts from the scheduler's clock, which advances once per frame by Time.deltaTime. Code that
        // runs late in a frame, or before the scheduler has advanced in it, arms against a time that has already passed.
        private void After(double delay, Action act)
        {
            EnterFrame();
            Deliver(udonTime + Math.Max(delay, DELAY_MIN), Lateness(), act);
        }

        // Frame time stands still while the client is paused, so an event may have to wait again.
        private void Deliver(double due, double late, Action act)
        {
            double wait = (due + late - FrameClock) / (1.0 + Drift);
            World.At(World.Now + Math.Max(wait, 0.0), () => Gate(() =>
            {
                if (FrameClock < due + late - 1e-6)
                {
                    Deliver(due, late, act);
                    return;
                }
                frameAt = World.Now;
                udonTime = Math.Max(udonTime, due);
                unityTime = udonTime;
                act();
            }, false));
        }

        // Puts the scheduler's clock behind the current code. In half of the cases Time.time is already new while the scheduler
        // has not run yet in this frame.
        private void EnterFrame()
        {
            if (frameAt == World.Now) return;
            frameAt = World.Now;
            udonTime = Math.Max(udonTime, FrameClock - Lateness());
            unityTime = World.FrameRng.Chance(0.5) ? Math.Max(udonTime, FrameClock) : udonTime;
        }

        private double Lateness()
        {
            SimProfile p = World.Profile;
            return World.FrameRng.Chance(p.HitchChance) ? World.FrameRng.Range(0.0, p.HitchMax) : 0.0;
        }

        private void ArmTick(double delay)
        {
            EnterFrame();
            // The shell computes Time.timeAsDouble - Time.deltaTime + delay: never later than the scheduler's own due time.
            tickDue = TickByRealtime ? NowLocal + delay : udonTime + delay;
            TickInterval = delay;
            tickEvents++;
            After(delay, TickFire);
        }

        private void TickFire()
        {
            tickEvents--;
            if ((TickByRealtime ? NowLocal : unityTime) < tickDue - 0.05)
            {
                if (tickEvents == 0) Trace.TickChainEnds++;
                return;
            }
            float interval = Kernel.TickInterval(Bag);
            // An interval of 0 would re-arm the chain in the same instant forever.
            if (!(interval > 0f)) interval = AsoNum.ToFloatSat(AsoK.DEF_TICK_IDLE);
            ArmTick(interval);
            Trace.Ticks++;
            Trace.LastTickLocal = NowLocal;
            Local(AsoK.EV_TIMER, AsoK.T_TICK, 0, 0, 0, interval);
        }

        private void PostRoster()
        {
            int[] ids, flags;
            World.Roster(this, out ids, out flags);
            PostRoster(ids, flags);
        }

        public void PostRoster(int[] ids, int[] flags)
        {
            Clear();
            argI[0] = ids.Length;
            argO[0] = ids;
            argO[1] = flags;
            Enter(AsoK.EV_ROSTER);
        }

        private void RosterChain()
        {
            World.At(World.Now + World.CfgD[AsoK.CD_BEAT_INTERVAL], () =>
            {
                if (Left) return;
                if (Awake) PostRoster();
                RosterChain();
            });
        }

        private bool DropsLocal(int ev, int arg)
        {
            if (dropCount > 0 && dropEv == ev && (dropArg < 0 || dropArg == arg))
            {
                dropCount--;
                return true;
            }
            bool droppable = ev == AsoK.EV_TIMER || ev == AsoK.EV_SLOT_GRANTED || (ev >= AsoK.EV_BACKEND_READY && ev <= AsoK.EV_BACKEND_TEXTURE);
            return droppable && World.FaultRng.Chance(World.Profile.LocalLoss);
        }

        private void Clear()
        {
            Array.Clear(argI, 0, argI.Length);
            Array.Clear(argD, 0, argD.Length);
            Array.Clear(argO, 0, argO.Length);
        }
    }
}
