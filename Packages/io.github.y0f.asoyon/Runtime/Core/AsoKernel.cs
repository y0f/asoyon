// asoyon by y0f (jonathan)
using VRC.SDKBase;

namespace Asoyon.Core
{
    public static class AsoKernel
    {
        private const int RX_INTS = 32;
        private const int RX_DOUBLES = 8;
        private const int RX_ARRAYS = 20;
        
        // The caller sets the configuration slots (BAG_CFG_I to BAG_CONTENT) first; a slot it left empty gets the defaults.
        public static void Init(object[] bag, int localPlayerId, int seed)
        {
            int[] bi = new int[512];
            double[] bd = new double[160];
            bag[AsoK.BAG_I] = bi;
            bag[AsoK.BAG_D] = bd;
            string[] bs = new string[4];
            for (int i = 0; i < bs.Length; i++) bs[i] = "";
            bag[AsoK.BAG_S] = bs;
            bag[AsoK.BAG_U] = EmptyUrls(2);
            bag[AsoK.BAG_SUB_URL] = new VRCUrl[0];
            bag[AsoK.BAG_SUB_LANG] = new string[0];
            bag[AsoK.BAG_SUB_BY] = new int[0];
            bag[AsoK.BAG_GRANTS] = new int[0];
            InitStore(bag, AsoK.BAG_Q_ID);
            InitStore(bag, AsoK.BAG_H_ID);
            bag[AsoK.BAG_RX_I] = new int[RX_INTS];
            bag[AsoK.BAG_RX_D] = new double[RX_DOUBLES];
            string[] rxs = new string[1];
            rxs[0] = "";
            bag[AsoK.BAG_RX_S] = rxs;
            bag[AsoK.BAG_RX_U] = EmptyUrls(2);
            bag[AsoK.BAG_RX_ARR] = new object[RX_ARRAYS];

            if (bag[AsoK.BAG_CFG_I] == null) bag[AsoK.BAG_CFG_I] = DefaultCfgI();
            if (bag[AsoK.BAG_CFG_D] == null) bag[AsoK.BAG_CFG_D] = DefaultCfgD();
            if (bag[AsoK.BAG_CFG_NAMES] == null) bag[AsoK.BAG_CFG_NAMES] = new string[0];
            if (bag[AsoK.BAG_CFG_DOMAINS] == null) bag[AsoK.BAG_CFG_DOMAINS] = new string[0];
            // BAG_CFG_TIERS stays empty when it was not given: AsoPerm then computes the table of 8.2 from the tiers in BAG_CFG_I.
            if (bag[AsoK.BAG_CFG_URL] == null) bag[AsoK.BAG_CFG_URL] = EmptyUrls(2);
            if (bag[AsoK.BAG_CFG_HOSTS] == null) bag[AsoK.BAG_CFG_HOSTS] = new string[0];
            if (bag[AsoK.BAG_CONTENT] == null) bag[AsoK.BAG_CONTENT] = new object[0];

            bag[AsoK.BAG_ROSTER_I] = new int[AsoK.ROSTER_CAP * AsoK.RS_STRIDE];
            bag[AsoK.BAG_ROSTER_D] = new double[AsoK.ROSTER_CAP * AsoK.RD_STRIDE];
            bag[AsoK.BAG_PEND_I] = new int[AsoK.PENDING_CAP * AsoK.P_STRIDE];
            bag[AsoK.BAG_PEND_D] = new double[AsoK.PENDING_CAP * AsoK.PD_STRIDE];
            bag[AsoK.BAG_PEND_O] = new object[AsoK.PENDING_CAP * AsoK.PO_STRIDE];
            bag[AsoK.BAG_STAGE_I] = new int[AsoK.STAGE_CAP * AsoK.ST_STRIDE];
            bag[AsoK.BAG_STAGE_D] = new double[AsoK.STAGE_CAP * AsoK.SD_STRIDE];
            bag[AsoK.BAG_STAGE_O] = new object[AsoK.STAGE_CAP * AsoK.SO_STRIDE];
            bag[AsoK.BAG_INBOX_I] = new int[AsoK.INBOX_CAP * AsoK.INBOX_STRIDE];
            bag[AsoK.BAG_INBOX_D] = new double[AsoK.INBOX_CAP * AsoK.ARG_D];
            bag[AsoK.BAG_INBOX_O] = new object[AsoK.INBOX_CAP * AsoK.ARG_O];
            bag[AsoK.BAG_DEAD_I] = new int[AsoRetry.DEAD_CAP];
            bag[AsoK.BAG_DEAD_D] = new double[AsoRetry.DEAD_CAP];
            bag[AsoK.BAG_CMD_I] = null;
            bag[AsoK.BAG_CMD_D] = null;
            bag[AsoK.BAG_CMD_O] = null;

            int[] ci = (int[])bag[AsoK.BAG_CFG_I];
            bi[AsoK.I_LOCAL_ID] = localPlayerId;
            bi[AsoK.I_RNG] = seed == 0 ? AsoNum.GOLDEN : seed;
            bi[AsoK.I_ADDED_BY] = -1;
            bi[AsoK.I_LIST_INDEX] = -1;
            bi[AsoK.I_TRACK_INDEX] = -1;
            bi[AsoK.I_HIST_CURSOR] = -1;
            // The state a first authority boots the instance with; a joiner replaces it with the core it receives.
            int flags = (ci[AsoK.CI_DEFAULT_REPEAT] << AsoK.F_REPEAT_SHIFT) & AsoK.F_REPEAT_MASK;
            if (ci[AsoK.CI_DEFAULT_SHUFFLE] != 0) flags |= AsoK.F_SHUFFLE;
            if (ci[AsoK.CI_DEFAULT_LOCKED] != 0) flags |= AsoK.F_LOCKED;
            bi[AsoK.I_FLAGS] = flags;
            bd[AsoK.D_SPEED] = 1.0;
            bi[AsoK.I_OWNER_ID] = -1;
            bi[AsoK.I_FOLLOW_SHARED] = 1;
            for (int i = AsoK.D_LOAD_START_LOCAL; i <= AsoK.D_CORE_RETRY_AT; i++) bd[i] = AsoK.NO_TIME;
            for (int i = 0; i < AsoK.T_COUNT; i++) bd[AsoK.D_TIMER_DUE + i] = AsoK.NO_TIME;
            AsoRole.Reset(bag);
        }

        public static bool Post(object[] bag, int ev, int[] argI, double[] argD, object[] argO)
        {
            return AsoInbox.Post(bag, ev, argI, argD, argO, false);
        }

        public static bool PostFront(object[] bag, int ev, int[] argI, double[] argD, object[] argO)
        {
            return AsoInbox.Post(bag, ev, argI, argD, argO, true);
        }

        public static int PostRequest(object[] bag, int kind, int[] argI, double[] argD, object[] argO)
        {
            return AsoRequests.PostRequest(bag, kind, argI, argD, argO);
        }

        // Commands that did not fit into the last step count as one more event, so the pump comes back for them.
        public static int Pending(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            return bi[AsoK.I_INBOX_COUNT] + (bi[AsoK.I_SPILL_COUNT] > 0 ? 1 : 0);
        }

        public static float TickInterval(object[] bag)
        {
            return AsoNum.ToFloatSat(Interval(bag));
        }

        public static int Precheck(object[] bag, int kind, int[] argI, double[] argD, object[] argO, int callerId, int callerFlags)
        {
            return AsoAuthority.Precheck(bag, kind, argI, argD, argO, callerId, callerFlags);
        }

        public static int Step(object[] bag, double nowServer, double nowLocal, int ownerId, double samplePos, double sampleDur, int sampleFlags, int[] cmdI, double[] cmdD, object[] cmdO)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            bag[AsoK.BAG_CMD_I] = cmdI;
            bag[AsoK.BAG_CMD_D] = cmdD;
            bag[AsoK.BAG_CMD_O] = cmdO;
            bi[AsoK.I_CMD_COUNT] = 0;
            DrainSpill(bag);

            bd[AsoK.D_NOW_SERVER] = nowServer;
            bd[AsoK.D_NOW_LOCAL] = nowLocal;
            bi[AsoK.I_OWNER_ID] = ownerId;
            bd[AsoK.D_SAMPLE_POS] = samplePos;
            bd[AsoK.D_SAMPLE_DUR] = sampleDur;
            bi[AsoK.I_SAMPLE_FLAGS] = sampleFlags;
            bd[AsoK.D_PREV_TARGET] = AsoSync.Fold(bag, AsoSync.RawPosition(bag) + bd[AsoK.D_USER_OFFSET]);
            bd[AsoK.D_PREV_RATE] = AsoSync.Moving(bag) ? bd[AsoK.D_SPEED] : 0.0;
            int rev = bi[AsoK.I_REV];
            bool waiting = (bi[AsoK.I_CORE_CHANGED] & AsoK.CH_STAMP) != 0;
            bi[AsoK.I_PREV_PAUSED] = (bi[AsoK.I_FLAGS] & AsoK.F_PAUSED) != 0 ? 1 : 0;

            int ev = AsoInbox.PeekEvent(bag);
            bool tickLost = TickLost(bag, ev);
            AsoRole.UpdateRole(bag, ev == AsoK.EV_LOCAL_RESUME);
            if (bi[AsoK.I_RX_HELD] != 0)
            {
                // The receive slots may hold a later deserialisation by now, whose event is still in the inbox.
                if (!CoreIsFinite(bag)) AsoRole.DropHeld(bag, AsoK.SYNC_CORE);
                // A doubt that the last event ended is over before the core of a new epoch can begin the next.
                AsoRole.HasState(bag);
                AsoRole.ApplyHeld(bag);
            }
            AsoRole.HasState(bag);
            if (AsoInbox.Count(bag) > 0) Dispatch(bag, ev);

            bool authority = bi[AsoK.I_ROLE] == AsoK.R_AUTHORITY;
            // A takeover writes the core before the step ends: its edits are applied here too (I7), also when the event of the step took
            // the role away again.
            bool edited = (bi[AsoK.I_CORE_CHANGED] & AsoK.CH_STAMP) != 0 && (authority || !waiting);
            bool wrote = bi[AsoK.I_REV] != rev && bi[AsoK.I_AUTH_ID] == bi[AsoK.I_LOCAL_ID];
            if (edited || wrote) AsoSync.ApplyCore(bag, false, false);
            if (authority) AsoAuthority.Flush(bag);
            if (tickLost && bd[AsoK.D_TIMER_DUE + AsoK.T_TICK] <= nowLocal)
            {
                bd[AsoK.D_TIMER_DUE + AsoK.T_TICK] = nowLocal;
                Emit(bag, AsoK.CMD_TIMER, AsoK.T_TICK, 0, 0, 0.0, null);
            }
            ShortenTick(bag);

            int count = bi[AsoK.I_CMD_COUNT];
            bag[AsoK.BAG_CMD_I] = null;
            bag[AsoK.BAG_CMD_D] = null;
            bag[AsoK.BAG_CMD_O] = null;
            return count;
        }

        // Outside a step, or beyond CMD_CAP, a command waits in the spill slots and leads the commands of the next step.
        public static void Emit(object[] bag, int code, int i0, int i1, int i2, double d, object o)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int[] ci = (int[])bag[AsoK.BAG_CMD_I];
            int n = bi[AsoK.I_CMD_COUNT];
            if (ci != null && n < AsoK.CMD_CAP)
            {
                int at = n * AsoK.COMMAND_STRIDE;
                ci[at] = code;
                ci[at + 1] = i0;
                ci[at + 2] = i1;
                ci[at + 3] = i2;
                ((double[])bag[AsoK.BAG_CMD_D])[n] = d;
                ((object[])bag[AsoK.BAG_CMD_O])[n] = o;
                bi[AsoK.I_CMD_COUNT] = n + 1;
                return;
            }
            int spilled = bi[AsoK.I_SPILL_COUNT];
            // The spill slots hold no object; no command of C.4 carries one.
            if (o != null || spilled >= AsoK.SPILL_CAP)
            {
                if (bi[AsoK.I_CMD_DROPPED] < int.MaxValue) bi[AsoK.I_CMD_DROPPED]++;
                return;
            }
            int to = AsoK.I_SPILL + spilled * AsoK.COMMAND_STRIDE;
            bi[to] = code;
            bi[to + 1] = i0;
            bi[to + 2] = i1;
            bi[to + 3] = i2;
            ((double[])bag[AsoK.BAG_D])[AsoK.D_SPILL + spilled] = d;
            bi[AsoK.I_SPILL_COUNT] = spilled + 1;
        }

        public static void ArmTimer(object[] bag, int id, double delay)
        {
            if (id < 0 || id >= AsoK.T_COUNT || double.IsNaN(delay) || double.IsInfinity(delay)) return;
            if (delay < 0.0) delay = 0.0;
            double[] bd = (double[])bag[AsoK.BAG_D];
            int[] bi = (int[])bag[AsoK.BAG_I];
            bi[AsoK.I_TIMER_ARMED + id] = 1;
            bi[AsoK.I_TIMER_AGAIN + id] = 0;
            bd[AsoK.D_TIMER_DUE + id] = bd[AsoK.D_NOW_LOCAL] + delay;
            Emit(bag, AsoK.CMD_TIMER, id, 0, 0, delay, null);
        }

        public static void CancelTimer(object[] bag, int id)
        {
            if (id < 0 || id >= AsoK.T_COUNT) return;
            ((int[])bag[AsoK.BAG_I])[AsoK.I_TIMER_ARMED + id] = 0;
        }

        public static bool TimerDue(object[] bag, int id)
        {
            if (id < 0 || id >= AsoK.T_COUNT) return false;
            double[] bd = (double[])bag[AsoK.BAG_D];
            return ((int[])bag[AsoK.BAG_I])[AsoK.I_TIMER_ARMED + id] != 0
                && bd[AsoK.D_NOW_LOCAL] >= bd[AsoK.D_TIMER_DUE + id] - AsoK.TIMER_EARLY;
        }

        // The shell's delayed events count frame time, so one armed late in a long frame comes early by what had passed of that frame.
        // It may have been the only event for this due time: another is asked for, and again each time at most half of the wait is left,
        // because the events of earlier due times use up the first. The tick runs the timer if all are lost.
        private static void ArmAgain(object[] bag, int id)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            if (id <= AsoK.T_TICK || id >= AsoK.T_COUNT || bi[AsoK.I_TIMER_ARMED + id] == 0) return;
            double left = bd[AsoK.D_TIMER_DUE + id] - bd[AsoK.D_NOW_LOCAL];
            int asked = bi[AsoK.I_TIMER_AGAIN + id];
            if (asked != 0 && left * 2000.0 > asked) return;
            bi[AsoK.I_TIMER_AGAIN + id] = AsoNum.ToIntSat(left * 1000.0);
            Emit(bag, AsoK.CMD_TIMER, id, 0, 0, left, null);
        }

        private static void DrainSpill(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            int spilled = bi[AsoK.I_SPILL_COUNT];
            bi[AsoK.I_SPILL_COUNT] = 0;
            for (int k = 0; k < spilled; k++)
            {
                int from = AsoK.I_SPILL + k * AsoK.COMMAND_STRIDE;
                Emit(bag, bi[from], bi[from + 1], bi[from + 2], bi[from + 3], bd[AsoK.D_SPILL + k], null);
            }
            if (bi[AsoK.I_INBOX_DROPPED] != 0)
            {
                int dropped = bi[AsoK.I_INBOX_DROPPED];
                bi[AsoK.I_INBOX_DROPPED] = 0;
                Emit(bag, AsoK.CMD_LOG, AsoK.LOG_WARN, AsoK.LC_KERNEL_INBOX_FULL, dropped, 0.0, null);
            }
            if (bi[AsoK.I_CMD_DROPPED] != 0)
            {
                int dropped = bi[AsoK.I_CMD_DROPPED];
                bi[AsoK.I_CMD_DROPPED] = 0;
                Emit(bag, AsoK.CMD_LOG, AsoK.LOG_ERROR, AsoK.LC_KERNEL_CMD_FULL, dropped, 0.0, null);
            }
        }

        private static void Dispatch(object[] bag, int ev)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            int a0 = AsoInbox.PeekArg(bag, 0);
            int a1 = AsoInbox.PeekArg(bag, 1);
            int a2 = AsoInbox.PeekArg(bag, 2);
            int a3 = AsoInbox.PeekArg(bag, 3);
            int a4 = AsoInbox.PeekArg(bag, 4);
            double d0 = AsoInbox.PeekArgD(bag, 0);

            if (ev == AsoK.EV_LOCAL_REQUEST || ev == AsoK.EV_REQUEST)
            {
                // The handlers keep and index the arrays from 0, and the bag has no scratch slot for them.
                int[] argI = new int[AsoK.ARG_I];
                double[] argD = new double[AsoK.ARG_D];
                object[] argO = new object[AsoK.ARG_O];
                AsoInbox.Take(bag, argI, argD, argO);
                if (ev == AsoK.EV_LOCAL_REQUEST)
                {
                    AsoRequests.OnLocalRequest(bag, argI, argD, argO);
                    return;
                }
                for (int i = 0; i < 4; i++)
                {
                    argI[i] = argI[i + 4];
                    argI[i + 4] = 0;
                }
                AsoAuthority.Handle(bag, a0, a1, a2, a3, argI, argD, argO);
                return;
            }
            if (ev == AsoK.EV_ROSTER)
            {
                int[] ids = (int[])AsoInbox.PeekArgO(bag, 0);
                int[] flags = (int[])AsoInbox.PeekArgO(bag, 1);
                AsoInbox.Take(bag, null, null, null);
                AsoRole.OnRoster(bag, a0, ids, flags);
                return;
            }
            AsoInbox.Take(bag, null, null, null);

            switch (ev)
            {
                case AsoK.EV_INIT:
                    StartTick(bag);
                    break;
                case AsoK.EV_ENABLE:
                    AsoSync.ApplyCore(bag, true, false);
                    StartTick(bag);
                    break;
                case AsoK.EV_TIMER:
                    if (a0 == AsoK.T_TICK) Tick(bag, d0);
                    else if (TimerDue(bag, a0))
                    {
                        bi[AsoK.I_TIMER_ARMED + a0] = 0;
                        RunTimer(bag, a0);
                    }
                    else ArmAgain(bag, a0);
                    break;
                case AsoK.EV_CORE_RECEIVED:
                    if (CoreIsFinite(bag)) AsoRole.OnCoreReceived(bag);
                    else
                    {
                        AsoRole.DropHeld(bag, AsoK.SYNC_CORE);
                        Emit(bag, AsoK.CMD_LOG, AsoK.LOG_ERROR, AsoK.LC_KERNEL_BAD_CORE, 0, 0.0, null);
                    }
                    break;
                case AsoK.EV_QUEUE_RECEIVED:
                    AsoRole.OnQueueReceived(bag);
                    break;
                case AsoK.EV_HISTORY_RECEIVED:
                    AsoRole.OnHistoryReceived(bag);
                    break;
                case AsoK.EV_POST_SERIALIZE:
                    AsoAuthority.OnPostSerialize(bag, a0, a1 != 0, a2);
                    break;
                case AsoK.EV_VERDICT:
                    AsoAuthority.OnVerdict(bag, a0, a1);
                    break;
                case AsoK.EV_SEND_DEFERRED:
                    AsoRequests.OnSendDeferred(bag, a0);
                    break;
                case AsoK.EV_ACK:
                    AsoRequests.OnAck(bag, a0, a1, a2);
                    break;
                case AsoK.EV_NET_REPORT:
                    AsoGate.OnReport(bag, a0, a1, a2, a3, a4);
                    break;
                case AsoK.EV_NET_BEAT:
                    AsoRole.OnBeat(bag, a0, a1, a2, a3, a4);
                    break;
                case AsoK.EV_NET_SYNC_PLEASE:
                    AsoRole.OnSyncPlease(bag, a0, a1);
                    break;
                case AsoK.EV_BACKEND_READY:
                    AsoLoad.OnBackendReady(bag, a0, a1, a2);
                    break;
                case AsoK.EV_BACKEND_START:
                    if (a0 == bi[AsoK.I_LOAD_SERIAL]) bd[AsoK.D_PLAY_STARTED_AT] = bd[AsoK.D_NOW_LOCAL];
                    break;
                case AsoK.EV_BACKEND_ERROR:
                    AsoLoad.OnBackendError(bag, a0, a1);
                    break;
                case AsoK.EV_BACKEND_END:
                    AsoLoad.OnBackendEnd(bag, a0);
                    break;
                case AsoK.EV_BACKEND_LOOP:
                    if (a0 == bi[AsoK.I_LOAD_SERIAL]) Emit(bag, AsoK.CMD_RAISE, AsoK.RAISE_LOOP, 0, 0, 0.0, null);
                    break;
                case AsoK.EV_BACKEND_TEXTURE:
                    AsoLoad.OnBackendTexture(bag, a0 != 0);
                    break;
                case AsoK.EV_SLOT_GRANTED:
                    AsoLoad.OnSlotGranted(bag, a0);
                    break;
                case AsoK.EV_USER:
                    AsoSync.OnUser(bag, a0, a1, d0);
                    break;
            }
        }

        private static void RunTimer(object[] bag, int id)
        {
            switch (id)
            {
                case AsoK.T_HOLD:
                    AsoSync.OnHoldTimer(bag);
                    break;
                case AsoK.T_WRAP:
                    AsoSync.OnWrapTimer(bag);
                    break;
                case AsoK.T_RETRY:
                    AsoLoad.OnRetryTimer(bag);
                    break;
                case AsoK.T_REPORT:
                    AsoLoad.SendReport(bag);
                    break;
                case AsoK.T_SPEED:
                    AsoLoad.OnSpeedTimer(bag);
                    break;
                // T_FLUSH only has to cause a step: every step of the authority ends in Flush.
            }
        }

        private static void Tick(object[] bag, double interval)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            double now = bd[AsoK.D_NOW_LOCAL];
            if (!(interval > 0.0) || double.IsInfinity(interval)) interval = Interval(bag);
            bd[AsoK.D_TIMER_DUE + AsoK.T_TICK] = now + interval;

            AsoRole.Doubt(bag);
            AsoRole.BootCheck(bag);
            bool hasState = AsoRole.HasState(bag);
            int role = bi[AsoK.I_ROLE];
            if (role == AsoK.R_AUTHORITY)
            {
                AsoGate.Duties(bag);
                // ConfirmCheck may have stepped back to a claim.
                if (bi[AsoK.I_ROLE] == AsoK.R_AUTHORITY && BeatDue(bd, cd, now))
                {
                    Emit(bag, AsoK.CMD_SEND_BEAT, 1, 0, 0, 0.0, null);
                    bd[AsoK.D_LAST_BEAT_SENT] = now;
                }
            }
            else if (role == AsoK.R_PASSIVE && !hasState)
            {
                double settledAt = bd[AsoK.D_SETTLED_AT];
                if (bi[AsoK.I_SETTLED] != 0 && settledAt != AsoK.NO_TIME && now - settledAt >= cd[AsoK.CD_HOLLOW_DELAY] && BeatDue(bd, cd, now))
                {
                    Emit(bag, AsoK.CMD_SEND_BEAT, 0, 0, 0, 0.0, null);
                    bd[AsoK.D_LAST_BEAT_SENT] = now;
                }
            }
            else if (role == AsoK.R_VIEWER)
            {
                AsoLiveness.Tick(bag);
                AsoRole.AntiEntropy(bag);
            }
            AsoRequests.Retries(bag);
            AsoLoad.ReportRepeat(bag);
#if !COMPILER_UDONSHARP
            if (!AsoMut.Off(bag, AsoMut.TICK_WATCHDOGS))
#endif
            {
                for (int id = AsoK.T_TICK + 1; id < AsoK.T_COUNT; id++)
                {
                    if (bi[AsoK.I_TIMER_ARMED + id] == 0 || !(now - bd[AsoK.D_TIMER_DUE + id] > cd[AsoK.CD_TIMER_LATE])) continue;
                    bi[AsoK.I_TIMER_ARMED + id] = 0;
                    RunTimer(bag, id);
                }
                AsoSync.Watchdogs(bag);
            }
            AsoSync.LocalPlayback(bag);
        }

        private static bool BeatDue(double[] bd, double[] cd, double now)
        {
            double last = bd[AsoK.D_LAST_BEAT_SENT];
            return last == AsoK.NO_TIME || now - last >= cd[AsoK.CD_BEAT_INTERVAL];
        }

        private static double Interval(object[] bag)
        {
            int phase = ((int[])bag[AsoK.BAG_I])[AsoK.I_PHASE];
            bool active = phase == AsoK.PHASE_LOADING || phase == AsoK.PHASE_PLAYING;
            double value = ((double[])bag[AsoK.BAG_CFG_D])[active ? AsoK.CD_TICK_ACTIVE : AsoK.CD_TICK_IDLE];
            // An interval of 0 would make the shell re-arm its tick in the same instant for ever.
            if (!(value > 0.0) || double.IsInfinity(value)) value = active ? AsoK.DEF_TICK_ACTIVE : AsoK.DEF_TICK_IDLE;
            return value;
        }

        private static void StartTick(object[] bag)
        {
            double[] bd = (double[])bag[AsoK.BAG_D];
            double interval = Interval(bag);
            bd[AsoK.D_TIMER_DUE + AsoK.T_TICK] = bd[AsoK.D_NOW_LOCAL] + interval;
            Emit(bag, AsoK.CMD_TIMER, AsoK.T_TICK, 0, 0, interval, null);
        }

        // Nothing else would notice a tick chain that ended: every watchdog runs in the tick. The shell drops the second of two tick events,
        // so asking for one that is only late costs nothing.
        private static bool TickLost(object[] bag, int ev)
        {
            if (ev == AsoK.EV_TIMER && AsoInbox.PeekArg(bag, 0) == AsoK.T_TICK) return false;
            double[] bd = (double[])bag[AsoK.BAG_D];
            double due = bd[AsoK.D_TIMER_DUE + AsoK.T_TICK];
            return due > 0.0 && bd[AsoK.D_NOW_LOCAL] - due > ((double[])bag[AsoK.BAG_CFG_D])[AsoK.CD_TIMER_LATE];
        }

        // The phase became LOADING or PLAYING while the chain still waits out an idle interval.
        private static void ShortenTick(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            int phase = bi[AsoK.I_PHASE];
            if (phase != AsoK.PHASE_LOADING && phase != AsoK.PHASE_PLAYING) return;
            double due = bd[AsoK.D_TIMER_DUE + AsoK.T_TICK];
            double active = Interval(bag);
            if (!(due > 0.0) || !(due - bd[AsoK.D_NOW_LOCAL] > active + AsoK.TIMER_EARLY)) return;
            bd[AsoK.D_TIMER_DUE + AsoK.T_TICK] = bd[AsoK.D_NOW_LOCAL] + active;
            Emit(bag, AsoK.CMD_TIMER, AsoK.T_TICK, 0, 0, active, null);
        }

        private static bool CoreIsFinite(object[] bag)
        {
            double[] rxd = (double[])bag[AsoK.BAG_RX_D];
            for (int i = AsoK.D_ANCHOR_SERVER; i <= AsoK.D_AB_END; i++)
            {
                if (double.IsNaN(rxd[i]) || double.IsInfinity(rxd[i])) return false;
            }
            return true;
        }

        private static VRCUrl[] EmptyUrls(int count)
        {
            VRCUrl[] urls = new VRCUrl[count];
            for (int i = 0; i < count; i++) urls[i] = VRCUrl.Empty;
            return urls;
        }

        private static void InitStore(object[] bag, int first)
        {
            bag[first + AsoK.E_ID] = new int[0];
            bag[first + AsoK.E_MAIN] = new VRCUrl[0];
            bag[first + AsoK.E_ALT] = new VRCUrl[0];
            bag[first + AsoK.E_TITLE] = new string[0];
            bag[first + AsoK.E_BY] = new int[0];
            bag[first + AsoK.E_FLAGS] = new byte[0];
            bag[first + AsoK.E_SUB] = new VRCUrl[0];
            bag[first + AsoK.E_SUBLANG] = new string[0];
        }

        private static int[] DefaultCfgI()
        {
            int[] ci = new int[AsoK.CI_COUNT];
            ci[AsoK.CI_PREFER_UNITY_FILES] = 1;
            ci[AsoK.CI_LOCK_TIER] = AsoK.TIER_MASTER;
            ci[AsoK.CI_MASTER_COUNTS] = 1;
            ci[AsoK.CI_INSTANCE_OWNER_COUNTS] = 1;
            ci[AsoK.CI_GRANT_TIER] = AsoK.TIER_MASTER;
            ci[AsoK.CI_MAX_URL] = 512;
            ci[AsoK.CI_MAX_SUB_URL] = 256;
            ci[AsoK.CI_QUEUE_CAP] = 24;
            ci[AsoK.CI_HISTORY_CAP] = 8;
            ci[AsoK.CI_QUEUE_BYTES] = 6000;
            ci[AsoK.CI_HISTORY_BYTES] = 2000;
            ci[AsoK.CI_ROLL_CALL_TIER] = AsoK.TIER_MASTER;
            ci[AsoK.CI_OUT_TICKS] = AsoK.DEF_OUT_TICKS;
            ci[AsoK.CI_MISS_LIMIT] = AsoK.DEF_MISS_LIMIT;
            ci[AsoK.CI_REQ_RETRIES] = AsoK.DEF_REQ_RETRIES;
            ci[AsoK.CI_DRIFT_SEEK_MAX] = AsoK.DEF_DRIFT_SEEK_MAX;
            return ci;
        }

        private static double[] DefaultCfgD()
        {
            double[] cd = new double[AsoK.CD_COUNT];
            cd[AsoK.CD_TICK_ACTIVE] = AsoK.DEF_TICK_ACTIVE;
            cd[AsoK.CD_TICK_IDLE] = AsoK.DEF_TICK_IDLE;
            cd[AsoK.CD_DISC_LEAD] = AsoK.DEF_DISC_LEAD;
            cd[AsoK.CD_START_MAX_WAIT] = AsoK.DEF_START_MAX_WAIT;
            cd[AsoK.CD_READY_GRACE] = AsoK.DEF_READY_GRACE;
            cd[AsoK.CD_MIN_RESOLVE] = AsoK.DEF_MIN_RESOLVE;
            cd[AsoK.CD_FAIL_QUIET] = AsoK.DEF_FAIL_QUIET;
            cd[AsoK.CD_FAIL_SKIP_CAP] = AsoK.DEF_FAIL_SKIP_CAP;
            cd[AsoK.CD_TALLY_REBUILD] = AsoK.DEF_TALLY_REBUILD;
            cd[AsoK.CD_REPORT_REPEAT] = AsoK.DEF_REPORT_REPEAT;
            cd[AsoK.CD_FAIL_REPEAT] = AsoK.DEF_FAIL_REPEAT;
            cd[AsoK.CD_REPORT_REFRESH] = AsoK.DEF_REPORT_REFRESH;
            cd[AsoK.CD_REPORT_JITTER] = AsoK.DEF_REPORT_JITTER;
            cd[AsoK.CD_DURATION_OWNER_WAIT] = AsoK.DEF_DURATION_OWNER_WAIT;
            cd[AsoK.CD_DURATION_STABLE] = AsoK.DEF_DURATION_STABLE;
            cd[AsoK.CD_LIVE_EDGE] = AsoK.DEF_LIVE_EDGE;
            cd[AsoK.CD_END_GRACE] = AsoK.DEF_END_GRACE;
            cd[AsoK.CD_END_WAIT] = AsoK.DEF_END_WAIT;
            cd[AsoK.CD_END_STICKY] = AsoK.DEF_END_STICKY;
            cd[AsoK.CD_APPLY_EPS] = AsoK.DEF_APPLY_EPS;
            cd[AsoK.CD_SEEK_SETTLE] = AsoK.DEF_SEEK_SETTLE;
            cd[AsoK.CD_TOL_UNITY] = AsoK.DEF_TOL_UNITY;
            cd[AsoK.CD_TOL_AVPRO] = AsoK.DEF_TOL_AVPRO;
            cd[AsoK.CD_TOL_MAX] = AsoK.DEF_TOL_MAX;
            cd[AsoK.CD_SEEK_COOLDOWN] = AsoK.DEF_SEEK_COOLDOWN;
            cd[AsoK.CD_DRIFT_SEEK_WINDOW] = AsoK.DEF_DRIFT_SEEK_WINDOW;
            cd[AsoK.CD_TIMER_LATE] = AsoK.DEF_TIMER_LATE;
            cd[AsoK.CD_SLOT_WATCHDOG] = AsoK.DEF_SLOT_WATCHDOG;
            cd[AsoK.CD_SEEK_LEAD_MAX] = AsoK.DEF_SEEK_LEAD_MAX;
            cd[AsoK.CD_END_SKIP_WINDOW] = AsoK.DEF_END_SKIP_WINDOW;
            cd[AsoK.CD_END_EPS] = AsoK.DEF_END_EPS;
            cd[AsoK.CD_STALL_RELOAD] = AsoK.DEF_STALL_RELOAD;
            cd[AsoK.CD_LOAD_TIMEOUT] = AsoK.DEF_LOAD_TIMEOUT;
            cd[AsoK.CD_HEALTHY_RESET] = AsoK.DEF_HEALTHY_RESET;
            cd[AsoK.CD_LOAD_DEBOUNCE] = AsoK.DEF_LOAD_DEBOUNCE;
            cd[AsoK.CD_AUDIO_ONLY_WAIT] = AsoK.DEF_AUDIO_ONLY_WAIT;
            cd[AsoK.CD_WRAP_MIN] = AsoK.DEF_WRAP_MIN;
            cd[AsoK.CD_SHORT_LOOP] = AsoK.DEF_SHORT_LOOP;
            cd[AsoK.CD_AB_MIN] = AsoK.DEF_AB_MIN;
            cd[AsoK.CD_REANCHOR_AFTER] = AsoK.DEF_REANCHOR_AFTER;
            cd[AsoK.CD_BEAT_INTERVAL] = AsoK.DEF_BEAT_INTERVAL;
            cd[AsoK.CD_OWNER_SILENT] = AsoK.DEF_OWNER_SILENT;
            cd[AsoK.CD_OWNER_MISSING_HOLD] = AsoK.DEF_OWNER_MISSING_HOLD;
            cd[AsoK.CD_SUSPEND_DEBOUNCE] = AsoK.DEF_SUSPEND_DEBOUNCE;
            cd[AsoK.CD_RANK_STAGGER] = AsoK.DEF_RANK_STAGGER;
            cd[AsoK.CD_RANK_SPREAD] = AsoK.DEF_RANK_SPREAD;
            cd[AsoK.CD_ELIGIBLE_AGE] = AsoK.DEF_ELIGIBLE_AGE;
            cd[AsoK.CD_CLAIM_CONFIRM] = AsoK.DEF_CLAIM_CONFIRM;
            cd[AsoK.CD_LOCAL_GAP] = AsoK.DEF_LOCAL_GAP;
            cd[AsoK.CD_WAKE_HOLD] = AsoK.DEF_WAKE_HOLD;
            cd[AsoK.CD_SETTLE_FALLBACK] = AsoK.DEF_SETTLE_FALLBACK;
            cd[AsoK.CD_PARTIAL_FALLBACK] = AsoK.DEF_PARTIAL_FALLBACK;
            cd[AsoK.CD_HOLLOW_DELAY] = AsoK.DEF_HOLLOW_DELAY;
            cd[AsoK.CD_CONFIRM_TIMEOUT] = AsoK.DEF_CONFIRM_TIMEOUT;
            cd[AsoK.CD_ACK_TIMEOUT] = AsoK.DEF_ACK_TIMEOUT;
            cd[AsoK.CD_REQ_EXPIRY] = AsoK.DEF_REQ_EXPIRY;
            cd[AsoK.CD_CONFIRM_WAIT] = AsoK.DEF_CONFIRM_WAIT;
            cd[AsoK.CD_SYNC_PLEASE_MIN] = AsoK.DEF_SYNC_PLEASE_MIN;
            cd[AsoK.CD_SYNC_CHECK_DELAY] = AsoK.DEF_SYNC_CHECK_DELAY;
            cd[AsoK.CD_QUEUE_SER_MIN] = AsoK.DEF_QUEUE_SER_MIN;
            cd[AsoK.CD_SPEED_MIN] = 0.25;
            cd[AsoK.CD_SPEED_MAX] = 2.0;
            cd[AsoK.CD_NEAR_RADIUS] = 15.0;
            return cd;
        }
    }
}
