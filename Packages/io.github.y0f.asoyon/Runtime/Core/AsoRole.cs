// asoyon by y0f (jonathan)
using VRC.SDKBase;

namespace Asoyon.Core
{
    public static class AsoRole
    {
        private const int STAMP_LOW = 0xFFFFF;
        private const int STAMP_ID_MASK = 0x7FF;
        private const double TOOK_WINDOW = 10.0;
        private const double CONFIRM_WAIT_MAX = 60.0;
        private const double MISSING_ASK_AFTER = 2.0;
        private const double MISSING_ASK_EVERY = 3.0;
        private const int RX_ARRAY_BASE = 4;

        public static void Reset(object[] bag)
        {
            double[] bd = (double[])bag[AsoK.BAG_D];
            for (int i = AsoK.D_LAST_STEP_LOCAL; i <= AsoK.D_TOOK_AT; i++) bd[i] = AsoK.NO_TIME;
            bd[AsoK.D_PASSIVE_HOLD] = 0.0;
            bd[AsoK.D_CONFIRM_WAIT] = 0.0;
            bd[AsoK.D_WOKE_AT] = AsoK.NO_TIME;
        }

        public static void UpdateRole(object[] bag, bool resumeEvent)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            if (bi[AsoK.I_FIRST_STEP_DONE] == 0)
            {
                Reset(bag);
                bi[AsoK.I_FIRST_STEP_DONE] = 1;
            }
            double now = bd[AsoK.D_NOW_LOCAL];
            int owner = bi[AsoK.I_OWNER_ID];

            bool settled = (bi[AsoK.I_SAMPLE_FLAGS] & AsoK.SAMPLE_SETTLED) != 0;
            bi[AsoK.I_SETTLED] = settled ? 1 : 0;
            if (settled && bd[AsoK.D_SETTLED_AT] == AsoK.NO_TIME)
            {
                bd[AsoK.D_SETTLED_AT] = now;
                bd[AsoK.D_LAST_OWNER_SIGNAL] = now;
            }
            if (owner != bi[AsoK.I_PREV_OWNER_ID])
            {
                bi[AsoK.I_PREV_OWNER_ID] = owner;
                bd[AsoK.D_LAST_OWNER_SIGNAL] = now;
                // A hollow beat spoke for the owner that sent it, and the takeover timer and the absence were measured against it.
                bd[AsoK.D_HOLLOW_AT] = AsoK.NO_TIME;
                bd[AsoK.D_TAKEOVER_AT] = AsoK.NO_TIME;
                bd[AsoK.D_OWNER_MISSING_SINCE] = AsoK.NO_TIME;
            }

            double gap = DetectFreeze(bag);
            bool frozen = gap > 0.0 || resumeEvent;
            // The local clock may have stood still while the decoder ran on, so the target of a seek issued before says nothing any more.
            // A wrap that was due while it stood still would come late by the length of the sleep: its timer looks at the shared clock again.
            if (frozen)
            {
                bd[AsoK.D_SEEK_SETTLE_UNTIL] = now;
                if (bi[AsoK.I_TIMER_ARMED + AsoK.T_WRAP] != 0) AsoKernel.ArmTimer(bag, AsoK.T_WRAP, 0.0);
            }
            bool longFreeze = resumeEvent
                || gap > cd[AsoK.CD_OWNER_MISSING_HOLD] + cd[AsoK.CD_SUSPEND_DEBOUNCE] + cd[AsoK.CD_CLAIM_CONFIRM];
            // A client that slept through a change of owner may still see the owner that left, or itself, and its copy is as old as
            // its sleep: for as long as an owner that woke stays passive it takes no ownership, and acts on none it is given.
            if (longFreeze)
            {
                bd[AsoK.D_WOKE_AT] = now;
                bi[AsoK.I_SLEPT_COPY] = AsoK.SYNC_ALL;
            }

            if (owner != bi[AsoK.I_LOCAL_ID])
            {
                if (frozen)
                {
                    bd[AsoK.D_LAST_OWNER_SIGNAL] = now;
                    bd[AsoK.D_TAKEOVER_AT] = AsoK.NO_TIME;
                    bd[AsoK.D_OWNER_MISSING_SINCE] = AsoK.NO_TIME;
                }
                if (bi[AsoK.I_ROLE] != AsoK.R_VIEWER)
                {
                    bi[AsoK.I_ROLE] = AsoK.R_VIEWER;
                    AsoKernel.Emit(bag, AsoK.CMD_RAISE, AsoK.RAISE_AUTHORITY_CHANGED, 0, 0, 0.0, null);
                    if (HasCore(bag)) bd[AsoK.D_SYNC_CHECK_AT] = now + AsoNum.Random01(bi);
                }
                return;
            }

            if (bi[AsoK.I_ROLE] == AsoK.R_VIEWER)
            {
                EnterClaim(bag, AsoK.CLAIM_NEW);
                AsoKernel.Emit(bag, AsoK.CMD_RAISE, AsoK.RAISE_AUTHORITY_CHANGED, 0, 0, 0.0, null);
                double tookAt = bd[AsoK.D_TOOK_AT];
                bi[AsoK.I_NEED_CONFIRM] = tookAt != AsoK.NO_TIME && now - tookAt < TOOK_WINDOW ? 1 : 0;
                if (!frozen && WokeLately(bag))
                {
                    bi[AsoK.I_ROLE] = AsoK.R_PASSIVE;
                    bi[AsoK.I_PASSIVE_REASON] = AsoK.PASSIVE_WOKE;
                    bd[AsoK.D_PASSIVE_SINCE] = bd[AsoK.D_WOKE_AT];
                    bd[AsoK.D_PASSIVE_HOLD] = cd[AsoK.CD_WAKE_HOLD];
                    bi[AsoK.I_FOREIGN_SEEN] = 0;
                    bi[AsoK.I_NEED_CONFIRM] = 1;
                    return;
                }
            }
            if (frozen)
            {
                bi[AsoK.I_ROLE] = AsoK.R_PASSIVE;
                bi[AsoK.I_PASSIVE_REASON] = AsoK.PASSIVE_WOKE;
                bd[AsoK.D_PASSIVE_SINCE] = now;
                bd[AsoK.D_PASSIVE_HOLD] = longFreeze ? cd[AsoK.CD_WAKE_HOLD] : cd[AsoK.CD_CLAIM_CONFIRM];
#if !COMPILER_UDONSHARP
                if (AsoMut.Off(bag, AsoMut.PASSIVE_HOLD)) bd[AsoK.D_PASSIVE_HOLD] = 0.0;
#endif
                bi[AsoK.I_FOREIGN_SEEN] = 0;
                bi[AsoK.I_NEED_CONFIRM] = 1;
                return;
            }
            if (!HasState(bag))
            {
                if (bi[AsoK.I_ROLE] == AsoK.R_AUTHORITY && SwitchedOff(bag))
                {
                    // Said at once and not by the tick: whether that still runs on an object that is off is not known.
                    AsoKernel.Emit(bag, AsoK.CMD_SEND_BEAT, 0, 0, 0, 0.0, null);
                    bd[AsoK.D_LAST_BEAT_SENT] = now;
                }
                bi[AsoK.I_ROLE] = AsoK.R_PASSIVE;
                bi[AsoK.I_PASSIVE_REASON] = AsoK.PASSIVE_NO_STATE;
                return;
            }
            if (bi[AsoK.I_ROLE] == AsoK.R_PASSIVE)
            {
                if (bi[AsoK.I_PASSIVE_REASON] == AsoK.PASSIVE_NO_STATE)
                {
                    EnterClaim(bag, AsoK.CLAIM_NEW);
                    return;
                }
                if (now - bd[AsoK.D_PASSIVE_SINCE] < bd[AsoK.D_PASSIVE_HOLD]) return;
                if (bi[AsoK.I_FOREIGN_SEEN] == 0 && bi[AsoK.I_AUTH_ID] == bi[AsoK.I_LOCAL_ID]) ResumeAuthority(bag, true);
                else EnterClaim(bag, AsoK.CLAIM_NEW);
                return;
            }
            if (bi[AsoK.I_ROLE] == AsoK.R_CLAIM && (now - bd[AsoK.D_CLAIM_AT] >= cd[AsoK.CD_CLAIM_CONFIRM]
#if !COMPILER_UDONSHARP
                || AsoMut.Off(bag, AsoMut.CLAIM_CONFIRM)
#endif
                ))
            {
                if (bi[AsoK.I_CLAIM_REASON] == AsoK.CLAIM_CHALLENGED && bi[AsoK.I_FOREIGN_APPLIED] == 0
                    && bi[AsoK.I_AUTH_ID] == bi[AsoK.I_LOCAL_ID])
                {
                    ResumeAuthority(bag, false);
                }
                else
                {
                    BecomeAuthority(bag);
                }
            }
        }

        public static bool WokeLately(object[] bag)
        {
            double[] bd = (double[])bag[AsoK.BAG_D];
            double woke = bd[AsoK.D_WOKE_AT];
            return woke != AsoK.NO_TIME && bd[AsoK.D_NOW_LOCAL] - woke < ((double[])bag[AsoK.BAG_CFG_D])[AsoK.CD_WAKE_HOLD];
        }

        public static double DetectFreeze(object[] bag)
        {
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            double now = bd[AsoK.D_NOW_LOCAL];
            double nowServer = bd[AsoK.D_NOW_SERVER];
            double tickDue = bd[AsoK.D_TIMER_DUE + AsoK.T_TICK];
            double lastLocal = bd[AsoK.D_LAST_STEP_LOCAL];
            bool first = lastLocal == AsoK.NO_TIME;
            // A due time is a local time plus an interval, so anything at or below zero is a tick that was never armed.
            double gap = tickDue > 0.0 ? now - tickDue : 0.0;
            double skew = AsoTime.Delta(nowServer, bd[AsoK.D_LAST_STEP_SERVER]) - (now - lastLocal);
            if (skew > gap) gap = skew;
            bd[AsoK.D_LAST_STEP_LOCAL] = now;
            bd[AsoK.D_LAST_STEP_SERVER] = nowServer;
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.DETECT_FREEZE)) return 0.0;
#endif
            if (first || !(gap > cd[AsoK.CD_LOCAL_GAP])) return 0.0;
            bd[AsoK.D_TIMER_DUE + AsoK.T_TICK] = now;
            return gap;
        }

        public static void BootCheck(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            if (HasCore(bag)) return;
            if (bi[AsoK.I_SETTLED] == 0 || bd[AsoK.D_SETTLED_AT] == AsoK.NO_TIME) return;
            if (bd[AsoK.D_NOW_LOCAL] - bd[AsoK.D_SETTLED_AT] < cd[AsoK.CD_SETTLE_FALLBACK]) return;
            // An owner without a core that no client replaced in this time, as in Doubt: nobody holds one, and it starts with what it has.
            double since = bd[AsoK.D_LAST_OWNER_SIGNAL];
            if (bd[AsoK.D_PASSIVE_SINCE] > since) since = bd[AsoK.D_PASSIVE_SINCE];
            if (bi[AsoK.I_OWNER_ID] == bi[AsoK.I_LOCAL_ID] && bd[AsoK.D_NOW_LOCAL] - since >= cd[AsoK.CD_PARTIAL_FALLBACK])
            {
                bi[AsoK.I_SELF_BOOT] = 1;
                return;
            }
            if (bi[AsoK.I_QUEUE_EVER_RECEIVED] != 0 || bi[AsoK.I_HISTORY_EVER_RECEIVED] != 0) return;

            int[] ri = (int[])bag[AsoK.BAG_ROSTER_I];
            int local = bi[AsoK.I_LOCAL_ID];
            int count = bi[AsoK.I_ROSTER_COUNT];
            bool present = false;
            for (int i = 0; i < count; i++)
            {
                int at = i * AsoK.RS_STRIDE;
                if ((ri[at + AsoK.RS_FLAGS] & AsoK.RF_SUSPENDED) != 0) continue;
                int id = ri[at + AsoK.RS_ID];
                if (id < local) return;
                if (id == local) present = true;
            }
            if (present) bi[AsoK.I_SELF_BOOT] = 1;
        }

        public static void Doubt(object[] bag)
        {
            double[] bd = (double[])bag[AsoK.BAG_D];
            if (!InDoubt(bag)) bd[AsoK.D_DOUBT_SINCE] = AsoK.NO_TIME;
            else if (bd[AsoK.D_DOUBT_SINCE] == AsoK.NO_TIME) bd[AsoK.D_DOUBT_SINCE] = bd[AsoK.D_NOW_LOCAL];
        }

        public static bool HasCore(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            return bi[AsoK.I_SELF_BOOT] != 0 || bi[AsoK.I_CORE_EVER_RECEIVED] != 0;
        }

        public static bool HasState(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            // One doubt may end and another begin between two ticks: the wait of the first says nothing about the second.
            if (!InDoubt(bag)) ((double[])bag[AsoK.BAG_D])[AsoK.D_DOUBT_SINCE] = AsoK.NO_TIME;
            bool has = ComputeHasState(bag);
            bi[AsoK.I_HAS_STATE] = has ? 1 : 0;
            return has;
        }

        public static void EnterClaim(object[] bag, int reason)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            bi[AsoK.I_ROLE] = AsoK.R_CLAIM;
            bd[AsoK.D_CLAIM_AT] = bd[AsoK.D_NOW_LOCAL];
            bi[AsoK.I_CLAIM_REASON] = reason;
            bi[AsoK.I_FOREIGN_APPLIED] = 0;
            if (reason == AsoK.CLAIM_CHALLENGED) bi[AsoK.I_NEED_CONFIRM] = 1;
        }

        public static void BecomeAuthority(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            double now = bd[AsoK.D_NOW_LOCAL];

            bi[AsoK.I_ROLE] = AsoK.R_AUTHORITY;
            bi[AsoK.I_AUTH_ID] = bi[AsoK.I_LOCAL_ID];
            bi[AsoK.I_AUTH_SEQ] = NewStamp(bag, AsoK.STAMP_AUTH);
            bi[AsoK.I_KNOWN_AUTH_ID] = bi[AsoK.I_AUTH_ID];
            bi[AsoK.I_KNOWN_AUTH_SEQ] = bi[AsoK.I_AUTH_SEQ];
            // From here on the copy in the bag is the one every client converges on, so no part of it is missing.
            bi[AsoK.I_CORE_EVER_RECEIVED] = 1;
            bi[AsoK.I_QUEUE_EVER_RECEIVED] = 1;
            bi[AsoK.I_HISTORY_EVER_RECEIVED] = 1;
            bd[AsoK.D_BECAME_AT] = now;
            bd[AsoK.D_LOAD_START_LOCAL] = now;
            bd[AsoK.D_EMPTY_SINCE] = now;

            AsoGate.ClearTallies(bag);
            // While no write of another client replaced this copy, it holds the effect of every request in the table (I13).
            if (bi[AsoK.I_COPY_REPLACED] != 0) ClearDedupe(bag);
            bi[AsoK.I_COPY_REPLACED] = 0;
            AsoLoad.SendReport(bag);
            if (bi[AsoK.I_PHASE] == AsoK.PHASE_PLAYING && bi[AsoK.I_DURATION_SRC] != AsoK.SRC_NONE)
            {
                bd[AsoK.D_FIRST_READY_LOCAL] = now - cd[AsoK.CD_DURATION_OWNER_WAIT];
            }
            DropAbsentGrants(bag);
            if (bi[AsoK.I_PHASE] == AsoK.PHASE_LOADING)
            {
                if ((bi[AsoK.I_FLAGS] & AsoK.F_START_PENDING) != 0 && AsoGate.StartEvidence(bag))
                {
                    AsoAuthority.PullInStart(bag);
                }
                else if (AsoSync.Elapsed(bag) >= 0.0)
                {
                    bi[AsoK.I_PHASE] = AsoK.PHASE_PLAYING;
                    bi[AsoK.I_FLAGS] = bi[AsoK.I_FLAGS] & ~AsoK.F_START_PENDING;
                }
            }
            NoteSplit(bi);
            Announce(bag);
            Unconfirm(bag, bi[AsoK.I_NEED_CONFIRM] != 0);
        }

        // The repair waits until this client is confirmed, and it may lose the ownership before that. Until then its writes keep the
        // cross-stamps of the split (FinishWrites), so this client, or the one that takes over from it, sees the missed write again.
        private static void NoteSplit(int[] bi)
        {
            bi[AsoK.I_PAIR_SPLIT] = bi[AsoK.I_QREV_SEEN] != bi[AsoK.I_QREV] && bi[AsoK.I_REV_SEEN] != bi[AsoK.I_REV] ? 1 : 0;
        }

        public static void ResumeAuthority(object[] bag, bool afterFreeze)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double now = bd[AsoK.D_NOW_LOCAL];

            bi[AsoK.I_ROLE] = AsoK.R_AUTHORITY;
            bi[AsoK.I_AUTH_SEQ] = NewStamp(bag, AsoK.STAMP_AUTH);
            bi[AsoK.I_KNOWN_AUTH_ID] = bi[AsoK.I_AUTH_ID];
            bi[AsoK.I_KNOWN_AUTH_SEQ] = bi[AsoK.I_AUTH_SEQ];
            bd[AsoK.D_EMPTY_SINCE] = now;
            if (afterFreeze) bd[AsoK.D_BECAME_AT] = now;
            // The others answer the new epoch with their reports. What this client reported while it was not acting reached nobody,
            // and its own tally entry is as old as the step back: it is written again, as on a takeover.
            AsoLoad.SendReport(bag);
            NoteSplit(bi);
            Announce(bag);
            Unconfirm(bag, true);
        }

        public static void Unconfirm(object[] bag, bool needed)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            bi[AsoK.I_CONFIRMED] = 0;
            bi[AsoK.I_ASSUMED] = 0;
            bd[AsoK.D_UNCONFIRMED_SINCE] = bd[AsoK.D_NOW_LOCAL];
            bi[AsoK.I_HEARD_OTHERS] = 0;
            if (needed && ActiveCount(bag) == 1) Assume(bag);
            else if (!needed
#if !COMPILER_UDONSHARP
                || AsoMut.Off(bag, AsoMut.UNCONFIRM)
#endif
                ) Confirm(bag);
        }

        // Nobody said that this client is the owner. If the take has not completed, what it writes goes out to nobody.
        private static void Assume(object[] bag)
        {
            Confirm(bag);
            ((int[])bag[AsoK.BAG_I])[AsoK.I_ASSUMED] = 1;
        }

        public static void Confirm(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            if (bi[AsoK.I_ROLE] != AsoK.R_AUTHORITY) return;
            if (bi[AsoK.I_ASSUMED] != 0)
            {
                bi[AsoK.I_ASSUMED] = 0;
                bi[AsoK.I_SYNC_MASK] = AsoK.SYNC_ALL;
            }
            if (bi[AsoK.I_CONFIRMED] != 0) return;
            bi[AsoK.I_CONFIRMED] = 1;
            bd[AsoK.D_CONFIRM_WAIT] = cd[AsoK.CD_CONFIRM_TIMEOUT];
            AsoQueue.Reconcile(bag);
            for (int i = 0; i < AsoK.LEFT_CAP; i++) bi[AsoK.I_LEFT_ENTRY + i] = 0;
            if (bi[AsoK.I_PAIR_SPLIT] != 0)
            {
                bi[AsoK.I_PAIR_SPLIT] = 0;
                AsoAuthority.Touch(bag);
                AsoAuthority.TouchQueue(bag);
            }
            if (bi[AsoK.I_PHASE] == AsoK.PHASE_IDLE && (bi[AsoK.I_FLAGS] & AsoK.F_BOOTED) == 0)
            {
                bi[AsoK.I_FLAGS] = bi[AsoK.I_FLAGS] | AsoK.F_BOOTED;
                AsoAuthority.Touch(bag);
                AsoAuthority.Autoplay(bag);
            }
            int[] pend = (int[])bag[AsoK.BAG_PEND_I];
            for (int slot = 0; slot < AsoK.PENDING_CAP; slot++)
            {
                if (pend[slot * AsoK.P_STRIDE + AsoK.P_REQ_ID] != 0) AsoRequests.Send(bag, slot, false);
            }
        }

        public static void ConfirmCheck(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            if (bi[AsoK.I_ROLE] != AsoK.R_AUTHORITY || bi[AsoK.I_CONFIRMED] != 0) return;
            if (ActiveCount(bag) == 1)
            {
                Assume(bag);
                return;
            }
            double wait = bd[AsoK.D_CONFIRM_WAIT];
            if (!(wait > 0.0)) wait = cd[AsoK.CD_CONFIRM_TIMEOUT];
            if (bd[AsoK.D_NOW_LOCAL] - bd[AsoK.D_UNCONFIRMED_SINCE] < wait) return;
            if (bi[AsoK.I_HEARD_OTHERS] == 0)
            {
                Assume(bag);
                return;
            }
            EnterClaim(bag, AsoK.CLAIM_NEW);
            wait = wait * 2.0;
            bd[AsoK.D_CONFIRM_WAIT] = wait < CONFIRM_WAIT_MAX ? wait : CONFIRM_WAIT_MAX;
        }

        public static void ApplyHeld(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (bi[AsoK.I_RX_HELD] == 0) return;
            if (HeldDue(bag, AsoK.SYNC_CORE, AsoK.I_AUTH_ID)) OnCoreReceived(bag);
            if (HeldDue(bag, AsoK.SYNC_QUEUE, AsoK.I_QAUTH_ID)) OnQueueReceived(bag);
            if (HeldDue(bag, AsoK.SYNC_HISTORY, AsoK.I_HAUTH_ID)) OnHistoryReceived(bag);
        }

        public static void DropHeld(object[] bag, int which)
        {
            ((int[])bag[AsoK.BAG_I])[AsoK.I_RX_HELD] &= ~which;
        }

        private static bool HeldDue(object[] bag, int which, int authSlot)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if ((bi[AsoK.I_RX_HELD] & which) == 0) return false;
            int writer = ((int[])bag[AsoK.BAG_RX_I])[authSlot];
            int owner = bi[AsoK.I_OWNER_ID];
            int local = bi[AsoK.I_LOCAL_ID];
            return writer == owner || (owner == local && writer != local && bi[AsoK.I_ROLE] != AsoK.R_AUTHORITY);
        }

        public static void OnCoreReceived(object[] bag)
        {
            Receive(bag, AsoK.SYNC_CORE, AsoK.I_AUTH_ID, AsoK.I_CORE_EVER_RECEIVED);
        }

        public static void OnQueueReceived(object[] bag)
        {
            Receive(bag, AsoK.SYNC_QUEUE, AsoK.I_QAUTH_ID, AsoK.I_QUEUE_EVER_RECEIVED);
        }

        public static void OnHistoryReceived(object[] bag)
        {
            Receive(bag, AsoK.SYNC_HISTORY, AsoK.I_HAUTH_ID, AsoK.I_HISTORY_EVER_RECEIVED);
        }

        public static bool NoteEpoch(object[] bag, int authId, int authSeq)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            if (bi[AsoK.I_KNOWN_AUTH_ID] == authId && bi[AsoK.I_KNOWN_AUTH_SEQ] == authSeq) return false;
            bi[AsoK.I_KNOWN_AUTH_ID] = authId;
            bi[AsoK.I_KNOWN_AUTH_SEQ] = authSeq;
#if !COMPILER_UDONSHARP
            if (!AsoMut.Off(bag, AsoMut.REPORT_ON_EPOCH))
#endif
            AsoKernel.ArmTimer(bag, AsoK.T_REPORT, AsoNum.Random01(bi) * cd[AsoK.CD_REPORT_JITTER]);
            AsoRequests.OnEpochChanged(bag);
            AsoKernel.Emit(bag, AsoK.CMD_RAISE, AsoK.RAISE_AUTHORITY_CHANGED, 0, 0, 0.0, null);
            return true;
        }

        public static void OnBeat(object[] bag, int callerId, int authSeq, int rev, int qRev, int hRev)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double now = bd[AsoK.D_NOW_LOCAL];
            int owner = bi[AsoK.I_OWNER_ID];
            bi[AsoK.I_HEARD_OTHERS] = 1;
            SeeStamp(bag, AsoK.STAMP_AUTH, authSeq);
            SeeStamp(bag, AsoK.STAMP_REV, rev);
            SeeStamp(bag, AsoK.STAMP_QREV, qRev);
            SeeStamp(bag, AsoK.STAMP_HREV, hRev);

            if (callerId != owner)
            {
                if (authSeq == 0) return;
                if (owner != bi[AsoK.I_LOCAL_ID])
                {
                    if ((bi[AsoK.I_DENIED_ID] != callerId || bi[AsoK.I_DENIED_SEQ] != authSeq)
#if !COMPILER_UDONSHARP
                        && !AsoMut.Off(bag, AsoMut.NOT_OWNER_ANSWER)
#endif
                        )
                    {
                        bi[AsoK.I_DENIED_ID] = callerId;
                        bi[AsoK.I_DENIED_SEQ] = authSeq;
                        AsoKernel.Emit(bag, AsoK.CMD_SEND_ACK, callerId, 0, AsoK.RES_NOT_OWNER, 0.0, null);
                    }
                    return;
                }
                bi[AsoK.I_FOREIGN_SEEN] = 1;
                bd[AsoK.D_PASSIVE_SINCE] = now;
                if (bi[AsoK.I_ROLE] == AsoK.R_AUTHORITY
                    && (bi[AsoK.I_CHALLENGE_ID] != callerId || bi[AsoK.I_CHALLENGE_SEQ] != authSeq
#if !COMPILER_UDONSHARP
                        || AsoMut.Off(bag, AsoMut.CHALLENGE_ONCE)
#endif
                        ))
                {
                    bi[AsoK.I_CHALLENGE_ID] = callerId;
                    bi[AsoK.I_CHALLENGE_SEQ] = authSeq;
                    // An unconfirmed authority does nothing that a step back would stop, and its return would be a new epoch that challenges
                    // the sender in turn: two candidates of a hung owner would step back from each other once a second. ConfirmCheck
                    // sends it back to the claim, with the growing wait.
                    if (bi[AsoK.I_CONFIRMED] != 0
#if !COMPILER_UDONSHARP
                        && !AsoMut.Off(bag, AsoMut.FOREIGN_STEP_BACK)
#endif
                        ) EnterClaim(bag, AsoK.CLAIM_CHALLENGED);
                }
                return;
            }

            bd[AsoK.D_LAST_OWNER_SIGNAL] = now;
            if (authSeq == 0)
            {
                bd[AsoK.D_HOLLOW_AT] = now;
                return;
            }
            NoteEpoch(bag, callerId, authSeq);
            bi[AsoK.I_BEAT_AUTH_ID] = callerId;
            bi[AsoK.I_BEAT_AUTH_SEQ] = authSeq;
            bi[AsoK.I_BEAT_REV] = rev;
            bi[AsoK.I_BEAT_QREV] = qRev;
            bi[AsoK.I_BEAT_HREV] = hRev;
            if (BeatMismatch(bi) != 0) ArmSyncCheck(bag);
        }

        public static void AntiEntropy(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            if (bi[AsoK.I_ROLE] != AsoK.R_VIEWER) return;
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.ANTI_ENTROPY)) return;
#endif
            double now = bd[AsoK.D_NOW_LOCAL];

            int missing = 0;
            if (bi[AsoK.I_SELF_BOOT] == 0)
            {
                if (bi[AsoK.I_CORE_EVER_RECEIVED] == 0) missing |= AsoK.SYNC_CORE;
                if (bi[AsoK.I_QUEUE_EVER_RECEIVED] == 0) missing |= AsoK.SYNC_QUEUE;
                if (bi[AsoK.I_HISTORY_EVER_RECEIVED] == 0) missing |= AsoK.SYNC_HISTORY;
            }
            double settledAt = bd[AsoK.D_SETTLED_AT];
            double lastAsk = bd[AsoK.D_LAST_SYNC_PLEASE];
            if (missing != 0 && bi[AsoK.I_SETTLED] != 0 && settledAt != AsoK.NO_TIME && now - settledAt > MISSING_ASK_AFTER
                && (lastAsk == AsoK.NO_TIME || now - lastAsk > MISSING_ASK_EVERY))
            {
                AsoKernel.Emit(bag, AsoK.CMD_SEND_SYNC_PLEASE, missing, 0, 0, 0.0, null);
                bd[AsoK.D_LAST_SYNC_PLEASE] = now;
            }
            if (!HasCore(bag)) return;

            double checkAt = bd[AsoK.D_SYNC_CHECK_AT];
            if (checkAt == AsoK.NO_TIME || now < checkAt) return;
            bd[AsoK.D_SYNC_CHECK_AT] = AsoK.NO_TIME;
            int mask = BeatMismatch(bi);
            if (mask == 0) return;
            AsoKernel.Emit(bag, AsoK.CMD_SEND_SYNC_PLEASE, mask, 0, 0, 0.0, null);
            bd[AsoK.D_LAST_SYNC_PLEASE] = now;
            bd[AsoK.D_SYNC_CHECK_AT] = now + cd[AsoK.CD_SYNC_PLEASE_MIN] + 1.0;
        }

        public static void OnSyncPlease(object[] bag, int callerId, int mask)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (bi[AsoK.I_ROLE] != AsoK.R_AUTHORITY) return;
            if (callerId != bi[AsoK.I_LOCAL_ID]) Confirm(bag);
            bi[AsoK.I_SYNC_MASK] = bi[AsoK.I_SYNC_MASK] | (mask & AsoK.SYNC_ALL);
        }

        public static void OnRoster(object[] bag, int count, int[] ids, int[] flags)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            int[] ri = (int[])bag[AsoK.BAG_ROSTER_I];
            double[] rd = (double[])bag[AsoK.BAG_ROSTER_D];
            double now = bd[AsoK.D_NOW_LOCAL];

            if (ids == null || flags == null) count = 0;
            else
            {
                if (count > ids.Length) count = ids.Length;
                if (count > flags.Length) count = flags.Length;
            }
            if (count < 0) count = 0;

            bool alone = ActiveCount(bag) == 1;
            int held = bi[AsoK.I_ROSTER_COUNT];
            int kept = 0;
            for (int i = 0; i < held; i++)
            {
                int id = ri[i * AsoK.RS_STRIDE + AsoK.RS_ID];
                // The shell lists players in a stable order, so the same position is tried before a search.
                int at = kept < count && ids[kept] == id ? kept : IndexIn(ids, count, id);
                if (at < 0) continue;
                if (kept != i)
                {
                    System.Array.Copy(ri, i * AsoK.RS_STRIDE, ri, kept * AsoK.RS_STRIDE, AsoK.RS_STRIDE);
                    System.Array.Copy(rd, i * AsoK.RD_STRIDE, rd, kept * AsoK.RD_STRIDE, AsoK.RD_STRIDE);
                }
                SetFlags(ri, rd, kept, flags[at], now);
                kept++;
            }

            // Players who were here before this client finished joining are as old as the instance for the takeover ranking.
            bool joining = bd[AsoK.D_SETTLED_AT] == AsoK.NO_TIME || !Holds(ri, kept, bi[AsoK.I_LOCAL_ID]);
            double firstSeen = joining ? now - cd[AsoK.CD_ELIGIBLE_AGE] : now;
            int total = kept;
            for (int i = 0; i < count && total < AsoK.ROSTER_CAP; i++)
            {
                if (Holds(ri, total, ids[i])) continue;
                int at = total * AsoK.RS_STRIDE;
                for (int k = 0; k < AsoK.RS_STRIDE; k++) ri[at + k] = 0;
                ri[at + AsoK.RS_ID] = ids[i];
                ri[at + AsoK.RS_FLAGS] = flags[i];
                int dat = total * AsoK.RD_STRIDE;
                rd[dat + AsoK.RD_FIRST_SEEN] = firstSeen;
                rd[dat + AsoK.RD_SUSPENDED_SINCE] = (flags[i] & AsoK.RF_SUSPENDED) != 0 ? now : AsoK.NO_TIME;
                rd[dat + AsoK.RD_THROTTLE_START] = AsoK.NO_TIME;
                rd[dat + AsoK.RD_ENDED_AT] = AsoK.NO_TIME;
                total++;
            }
            for (int i = total; i < held; i++)
            {
                int at = i * AsoK.RS_STRIDE;
                for (int k = 0; k < AsoK.RS_STRIDE; k++) ri[at + k] = 0;
            }
            bi[AsoK.I_ROSTER_COUNT] = total;

            if (bi[AsoK.I_ROLE] != AsoK.R_AUTHORITY) return;
            // The return of the last owner is what completes a take.
            if (alone && bi[AsoK.I_ASSUMED] != 0 && ActiveCount(bag) > 1) bi[AsoK.I_SYNC_MASK] = AsoK.SYNC_ALL;
            AsoGate.TrackReady(bag);
        }

        public static int NewStamp(object[] bag, int kind)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int counter = (bi[AsoK.I_STAMP_COUNTER + kind] + 1) & STAMP_LOW;
            if (counter == 0) counter = 1;
            bi[AsoK.I_STAMP_COUNTER + kind] = counter;
            return ((bi[AsoK.I_LOCAL_ID] & STAMP_ID_MASK) << 20) | counter;
        }

        public static void SeeStamp(object[] bag, int kind, int value)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int low = value & STAMP_LOW;
            if (low > bi[AsoK.I_STAMP_COUNTER + kind]) bi[AsoK.I_STAMP_COUNTER + kind] = low;
        }

        public static int RosterIndex(object[] bag, int playerId)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int[] ri = (int[])bag[AsoK.BAG_ROSTER_I];
            int count = bi[AsoK.I_ROSTER_COUNT];
            for (int i = 0; i < count; i++)
            {
                if (ri[i * AsoK.RS_STRIDE + AsoK.RS_ID] == playerId) return i;
            }
            return -1;
        }

        public static int ActiveCount(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int[] ri = (int[])bag[AsoK.BAG_ROSTER_I];
            int count = bi[AsoK.I_ROSTER_COUNT];
            int active = 0;
            for (int i = 0; i < count; i++)
            {
                if ((ri[i * AsoK.RS_STRIDE + AsoK.RS_FLAGS] & AsoK.RF_SUSPENDED) == 0) active++;
            }
            return active;
        }

        private static bool ComputeHasState(object[] bag)
        {
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.HAS_STATE)) return true;
#endif
            if (bd[AsoK.D_SETTLED_AT] == AsoK.NO_TIME || !HasCore(bag)) return false;
            // An object that is off serialises nothing: what its owner decides reaches nobody, so it hands over like one that has no state.
            if (SwitchedOff(bag) && ActiveCount(bag) > 1) return false;
            // Doubt() latches the time once per tick; the condition itself is read live, so a copy that
            // became incomplete or behind since the last tick does not count as state in the meantime.
            if (!InDoubt(bag)) return true;
            double since = bd[AsoK.D_DOUBT_SINCE];
            if (since != AsoK.NO_TIME && bd[AsoK.D_NOW_LOCAL] - since >= cd[AsoK.CD_PARTIAL_FALLBACK]) return true;
            return ActiveCount(bag) == 1;
        }

        private static bool SwitchedOff(object[] bag)
        {
            return (((int[])bag[AsoK.BAG_I])[AsoK.I_SAMPLE_FLAGS] & AsoK.SAMPLE_OFF) != 0;
        }

        private static bool InDoubt(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (!HasCore(bag)) return false;
            bool complete = bi[AsoK.I_SELF_BOOT] != 0
                || (bi[AsoK.I_CORE_EVER_RECEIVED] != 0 && bi[AsoK.I_QUEUE_EVER_RECEIVED] != 0 && bi[AsoK.I_HISTORY_EVER_RECEIVED] != 0);
            if (!complete
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.EVER_APPLIED)
#endif
                ) return true;
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.DOUBT)) return false;
#endif
            return bi[AsoK.I_BEAT_AUTH_ID] == bi[AsoK.I_AUTH_ID] && bi[AsoK.I_BEAT_AUTH_SEQ] == bi[AsoK.I_AUTH_SEQ]
                && BeatMismatch(bi) != 0;
        }

        private static int BeatMismatch(int[] bi)
        {
            if (bi[AsoK.I_BEAT_AUTH_SEQ] == 0) return 0;
            int mask = 0;
            if (bi[AsoK.I_BEAT_REV] != bi[AsoK.I_APPLIED_REV]) mask |= AsoK.SYNC_CORE;
            if (bi[AsoK.I_BEAT_QREV] != bi[AsoK.I_APPLIED_QREV]) mask |= AsoK.SYNC_QUEUE;
            if (bi[AsoK.I_BEAT_HREV] != bi[AsoK.I_APPLIED_HREV]) mask |= AsoK.SYNC_HISTORY;
            return mask;
        }

        private static void ArmSyncCheck(object[] bag)
        {
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            if (bd[AsoK.D_SYNC_CHECK_AT] == AsoK.NO_TIME) bd[AsoK.D_SYNC_CHECK_AT] = bd[AsoK.D_NOW_LOCAL] + cd[AsoK.CD_SYNC_CHECK_DELAY];
        }

        private static void Announce(object[] bag)
        {
            double[] bd = (double[])bag[AsoK.BAG_D];
#if !COMPILER_UDONSHARP
            if (!AsoMut.Off(bag, AsoMut.EPOCH_REAPPLY))
#endif
            {
                AsoAuthority.Touch(bag);
                AsoAuthority.TouchQueue(bag);
                AsoAuthority.TouchHistory(bag);
                AsoAuthority.Flush(bag);
            }
            AsoKernel.Emit(bag, AsoK.CMD_SEND_BEAT, 1, 0, 0, 0.0, null);
            bd[AsoK.D_LAST_BEAT_SENT] = bd[AsoK.D_NOW_LOCAL];
            AsoRequests.OnEpochChanged(bag);
        }

        private static void ClearDedupe(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int[] ri = (int[])bag[AsoK.BAG_ROSTER_I];
            int count = bi[AsoK.I_ROSTER_COUNT];
            for (int i = 0; i < count; i++)
            {
                int at = i * AsoK.RS_STRIDE;
                for (int k = AsoK.RS_REQ_HIGH; k < AsoK.RS_THROTTLE_COUNT; k++) ri[at + k] = 0;
            }
        }

        private static void DropAbsentGrants(object[] bag)
        {
            int[] grants = (int[])bag[AsoK.BAG_GRANTS];
            if (grants == null) return;
            int keep = 0;
            for (int i = 0; i < grants.Length; i++)
            {
                if (RosterIndex(bag, grants[i]) >= 0) keep++;
            }
            if (keep == grants.Length) return;
            int[] next = new int[keep];
            int n = 0;
            for (int i = 0; i < grants.Length; i++)
            {
                if (RosterIndex(bag, grants[i]) < 0) continue;
                next[n] = grants[i];
                n++;
            }
            bag[AsoK.BAG_GRANTS] = next;
        }

        private static void Receive(object[] bag, int which, int authSlot, int everSlot)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            int[] rx = (int[])bag[AsoK.BAG_RX_I];
            double now = bd[AsoK.D_NOW_LOCAL];
            int local = bi[AsoK.I_LOCAL_ID];
            int owner = bi[AsoK.I_OWNER_ID];
            int writer = rx[authSlot];
            // An owner that has not booted yet has written nothing: its fields are still zero, and that is no state.
            if (writer <= 0)
            {
                bi[AsoK.I_RX_HELD] &= ~which;
                return;
            }

            if (which == AsoK.SYNC_CORE)
            {
                SeeStamp(bag, AsoK.STAMP_MEDIA, rx[AsoK.I_MEDIA_ID]);
                SeeStamp(bag, AsoK.STAMP_DISC, rx[AsoK.I_DISC_SEQ]);
                SeeStamp(bag, AsoK.STAMP_RELOAD, rx[AsoK.I_RELOAD_SEQ]);
                SeeStamp(bag, AsoK.STAMP_AUTH, rx[AsoK.I_AUTH_SEQ]);
                SeeStamp(bag, AsoK.STAMP_REV, rx[AsoK.I_REV]);
                SeeStamp(bag, AsoK.STAMP_QREV, rx[AsoK.I_QREV_SEEN]);
            }
            else if (which == AsoK.SYNC_QUEUE)
            {
                SeeStamp(bag, AsoK.STAMP_QREV, rx[AsoK.I_QREV]);
                SeeStamp(bag, AsoK.STAMP_REV, rx[AsoK.I_REV_SEEN]);
            }
            else
            {
                SeeStamp(bag, AsoK.STAMP_HREV, rx[AsoK.I_HREV]);
                SeeStamp(bag, AsoK.STAMP_MEDIA, rx[AsoK.I_HLAST_MEDIA_ID]);
            }
            if (writer != local) bi[AsoK.I_HEARD_OTHERS] = 1;

            if (bi[AsoK.I_ROLE] == AsoK.R_AUTHORITY)
            {
                // The answer replaces what was held, or it would be given again in every step.
                bi[AsoK.I_RX_HELD] &= ~which;
                if (writer != local
#if !COMPILER_UDONSHARP
                    && !AsoMut.Off(bag, AsoMut.FOREIGN_STEP_BACK)
#endif
                    ) EnterClaim(bag, AsoK.CLAIM_CHALLENGED);
                if (which == AsoK.SYNC_CORE) AsoAuthority.Touch(bag);
                else if (which == AsoK.SYNC_QUEUE) AsoAuthority.TouchQueue(bag);
                else AsoAuthority.TouchHistory(bag);
                return;
            }
            int revSlot = which == AsoK.SYNC_CORE ? AsoK.I_REV : which == AsoK.SYNC_QUEUE ? AsoK.I_QREV : AsoK.I_HREV;
            int ahead = (rx[revSlot] - bi[revSlot]) & STAMP_LOW;
            bool newer = ahead != 0 && ahead <= STAMP_LOW / 2;
            // A client that wakes is given the last state that went out, also when it wrote that itself. What it wrote after that and
            // could not send is newer, and an acting owner sends it again.
            if (writer == local && bi[everSlot] != 0 && !newer) return;
            if (bi[AsoK.I_ROLE] == AsoK.R_VIEWER && bi[everSlot] != 0 && writer != owner
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.FOREIGN_WRITER_GUARD)
#endif
                )
            {
                // The view of the ownership may be the stale thing here, not the packet: a client that wakes gets the last state of an
                // authority it never saw as owner. A write that counts above the copy this client holds stays in the receive slots
                // until the view names its writer, or this client, as owner (ApplyHeld). The late packet of a previous owner counts below.
                // So does the first state a client gets when it wakes, whatever it counts: what is delivered on waking is the last write
                // that went out. The copy may count higher because it was never sent, or because its writer left before a player who
                // never received it started anew.
                if (newer || ((bi[AsoK.I_SLEPT_COPY] & which) != 0 && WokeLately(bag))) bi[AsoK.I_RX_HELD] |= which;
                else bi[AsoK.I_RX_HELD] &= ~which;
                ArmSyncCheck(bag);
                return;
            }
            bi[AsoK.I_RX_HELD] &= ~which;
            if (owner == local && writer != local)
            {
                bi[AsoK.I_FOREIGN_SEEN] = 1;
                bi[AsoK.I_FOREIGN_APPLIED] = 1;
                bd[AsoK.D_CLAIM_AT] = now;
                bd[AsoK.D_PASSIVE_SINCE] = now;
            }

            // Events and synced data travel apart, so the heartbeat of a new epoch may already have made it known.
            bi[AsoK.I_COPY_REPLACED] = 1;
            bi[AsoK.I_SLEPT_COPY] &= ~which;
            bool newCoreEpoch = rx[AsoK.I_AUTH_ID] != bi[AsoK.I_AUTH_ID] || rx[AsoK.I_AUTH_SEQ] != bi[AsoK.I_AUTH_SEQ];
            if (which == AsoK.SYNC_CORE)
            {
                NoteLeft(bi, rx[AsoK.I_ENTRY_ID]);
                double[] rxd = (double[])bag[AsoK.BAG_RX_D];
                string[] rxs = (string[])bag[AsoK.BAG_RX_S];
                VRCUrl[] rxu = (VRCUrl[])bag[AsoK.BAG_RX_U];
                System.Array.Copy(rx, AsoK.I_MEDIA_ID, bi, AsoK.I_MEDIA_ID, AsoK.I_QREV_SEEN - AsoK.I_MEDIA_ID + 1);
                System.Array.Copy(rxd, AsoK.D_ANCHOR_SERVER, bd, AsoK.D_ANCHOR_SERVER, AsoK.D_AB_END - AsoK.D_ANCHOR_SERVER + 1);
                ((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE] = rxs[AsoK.S_TITLE];
                VRCUrl[] urls = (VRCUrl[])bag[AsoK.BAG_U];
                urls[AsoK.U_MAIN] = rxu[AsoK.U_MAIN];
                urls[AsoK.U_ALT] = rxu[AsoK.U_ALT];
                TakeArrays(bag, AsoK.BAG_SUB_URL, AsoK.BAG_GRANTS);
                bi[AsoK.I_APPLIED_REV] = bi[AsoK.I_REV];
                if (bi[AsoK.I_AUTH_SEQ] == bi[AsoK.I_BEAT_AUTH_SEQ]) SupersedeBeat(bi, writer, AsoK.I_BEAT_REV, AsoK.I_APPLIED_REV);
            }
            else if (which == AsoK.SYNC_QUEUE)
            {
                System.Array.Copy(rx, AsoK.I_QREV, bi, AsoK.I_QREV, AsoK.I_QPLAYING_ID - AsoK.I_QREV + 1);
                TakeArrays(bag, AsoK.BAG_Q_ID, AsoK.BAG_Q_SUBLANG);
                bi[AsoK.I_APPLIED_QREV] = bi[AsoK.I_QREV];
                ForgetLeft(bi);
                SupersedeBeat(bi, writer, AsoK.I_BEAT_QREV, AsoK.I_APPLIED_QREV);
            }
            else
            {
                System.Array.Copy(rx, AsoK.I_HREV, bi, AsoK.I_HREV, AsoK.I_HLAST_MEDIA_ID - AsoK.I_HREV + 1);
                TakeArrays(bag, AsoK.BAG_H_ID, AsoK.BAG_H_SUBLANG);
                bi[AsoK.I_APPLIED_HREV] = bi[AsoK.I_HREV];
                SupersedeBeat(bi, writer, AsoK.I_BEAT_HREV, AsoK.I_APPLIED_HREV);
            }
            bi[everSlot] = 1;
            if (writer == owner) bd[AsoK.D_LAST_OWNER_SIGNAL] = now;

            if (which == AsoK.SYNC_CORE)
            {
                bool forced = NoteEpoch(bag, bi[AsoK.I_AUTH_ID], bi[AsoK.I_AUTH_SEQ]) || newCoreEpoch;
                bi[AsoK.I_CORE_FORCED] = forced ? 1 : 0;
                AsoSync.ApplyCore(bag, forced, false);
            }
            else
            {
                AsoKernel.Emit(bag, AsoK.CMD_RAISE, AsoK.RAISE_QUEUE_CHANGED, 0, 0, 0.0, null);
            }
        }

        // The core that replaces another may be the only sign that an entry was started: the queue write that marks it and the history write
        // may both be missed. Only a queue older than that core still lists the entry as waiting without its writer knowing of the start.
        private static void NoteLeft(int[] bi, int nextEntry)
        {
            int id = bi[AsoK.I_ENTRY_ID];
            if (id == 0 || id == nextEntry || !QueueOlderThan(bi, bi[AsoK.I_REV])) return;
            for (int i = AsoK.LEFT_CAP - 1; i > 0; i--)
            {
                bi[AsoK.I_LEFT_ENTRY + i] = bi[AsoK.I_LEFT_ENTRY + i - 1];
                bi[AsoK.I_LEFT_REV + i] = bi[AsoK.I_LEFT_REV + i - 1];
            }
            bi[AsoK.I_LEFT_ENTRY] = id;
            bi[AsoK.I_LEFT_REV] = bi[AsoK.I_REV];
        }

        private static void ForgetLeft(int[] bi)
        {
            for (int i = 0; i < AsoK.LEFT_CAP; i++)
            {
                if (!QueueOlderThan(bi, bi[AsoK.I_LEFT_REV + i])) bi[AsoK.I_LEFT_ENTRY + i] = 0;
            }
        }

        private static bool QueueOlderThan(int[] bi, int rev)
        {
            int behind = (rev - bi[AsoK.I_REV_SEEN]) & STAMP_LOW;
            return behind != 0 && behind <= STAMP_LOW / 2;
        }

        // A write of the beat's authority that was applied after the beat answers it: this client is ahead, not behind.
        // Every new stamp counts above all stamps its writer has seen, so the later of two is the one ahead in the
        // 20-bit counter; an older write that arrives after the beat leaves the doubt in place.
        private static void SupersedeBeat(int[] bi, int writer, int beatSlot, int appliedSlot)
        {
            if (bi[AsoK.I_BEAT_AUTH_SEQ] == 0 || writer != bi[AsoK.I_BEAT_AUTH_ID]) return;
            int ahead = (bi[appliedSlot] - bi[beatSlot]) & STAMP_LOW;
            if (ahead != 0 && ahead <= STAMP_LOW / 2) bi[beatSlot] = bi[appliedSlot];
        }

        private static void TakeArrays(object[] bag, int from, int to)
        {
            object[] rxa = (object[])bag[AsoK.BAG_RX_ARR];
            for (int i = from; i <= to; i++)
            {
                object received = rxa[i - RX_ARRAY_BASE];
                if (received != null) bag[i] = received;
            }
        }

        private static void SetFlags(int[] ri, double[] rd, int index, int flags, double now)
        {
            int at = index * AsoK.RS_STRIDE;
            bool was = (ri[at + AsoK.RS_FLAGS] & AsoK.RF_SUSPENDED) != 0;
            bool isNow = (flags & AsoK.RF_SUSPENDED) != 0;
            if (isNow != was) rd[index * AsoK.RD_STRIDE + AsoK.RD_SUSPENDED_SINCE] = isNow ? now : AsoK.NO_TIME;
            ri[at + AsoK.RS_FLAGS] = flags;
        }

        private static int IndexIn(int[] ids, int count, int id)
        {
            for (int i = 0; i < count; i++)
            {
                if (ids[i] == id) return i;
            }
            return -1;
        }

        private static bool Holds(int[] ri, int count, int id)
        {
            for (int i = 0; i < count; i++)
            {
                if (ri[i * AsoK.RS_STRIDE + AsoK.RS_ID] == id) return true;
            }
            return false;
        }
    }
}
