// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using VRC.SDKBase;

namespace Asoyon.Core
{
    public static class AsoRequests
    {
        private const double BACKOFF_FIRST = 0.5;
        private const double BACKOFF_MAX = 2.0;
        private const int DEFERRALS_MAX = 2;
        // Index of a0 in the stored event arguments (kind, reqId, a0..a3).
        private const int P_A0 = AsoK.P_ARG + 2;

        public static int PostRequest(object[] bag, int kind, int[] argI, double[] argD, object[] argO)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int local = bi[AsoK.I_LOCAL_ID];
            FillIdentity(bag, kind, argI);
            int result = AsoAuthority.Precheck(bag, kind, argI, argD, argO, local, LocalFlags(bag));
            if (result == AsoK.RES_OK
                && (bi[AsoK.I_PENDING_COUNT] >= AsoK.PENDING_CAP || AsoInbox.Count(bag) >= AsoK.INBOX_CAP - AsoK.INBOX_RESERVE))
            {
                result = AsoK.RES_BUSY;
            }
            if (result != AsoK.RES_OK)
            {
                bi[AsoK.I_LAST_REFUSAL] = result;
                return -1;
            }
            int reqId = bi[AsoK.I_REQ_COUNTER] + 1;
            if (reqId <= 0) reqId = 1;
            bi[AsoK.I_REQ_COUNTER] = reqId;
            FillExpectations(bi, kind, argI);

            // The event carries (kind, reqId, a0..a3): it borrows the caller's array, which is restored afterwards.
            int a0 = argI[0];
            int a1 = argI[1];
            int a2 = argI[2];
            int a3 = argI[3];
            int a4 = argI[4];
            int a5 = argI[5];
            argI[0] = kind;
            argI[1] = reqId;
            argI[2] = a0;
            argI[3] = a1;
            argI[4] = a2;
            argI[5] = a3;
            bool posted = AsoInbox.Post(bag, AsoK.EV_LOCAL_REQUEST, argI, argD, argO, false);
            argI[0] = a0;
            argI[1] = a1;
            argI[2] = a2;
            argI[3] = a3;
            argI[4] = a4;
            argI[5] = a5;
            if (!posted)
            {
                bi[AsoK.I_LAST_REFUSAL] = AsoK.RES_BUSY;
                return -1;
            }
            bi[AsoK.I_LAST_REFUSAL] = AsoK.RES_OK;
            return reqId;
        }

        // Identifies a resend as the same request: the entry id of an enqueue, the hash of the subtitle URL the requester saw.
        private static void FillIdentity(object[] bag, int kind, int[] argI)
        {
            if (kind == AsoK.REQ_ENQUEUE)
            {
                if (argI[0] == 0) argI[0] = AsoQueue.NewEntryId(bag);
            }
            else if (kind == AsoK.REQ_REMOVE_SUBTITLE)
            {
                VRCUrl[] urls = (VRCUrl[])bag[AsoK.BAG_SUB_URL];
                if (urls != null && argI[1] >= 0 && argI[1] < urls.Length && urls[argI[1]] != null) argI[2] = AsoUrl.Hash(urls[argI[1]].Get());
            }
        }

        private static void FillExpectations(int[] bi, int kind, int[] argI)
        {
            switch (kind)
            {
                case AsoK.REQ_QUEUE_CLEAR:
                    argI[0] = bi[AsoK.I_QREV];
                    break;
                case AsoK.REQ_SET_PAUSED:
                case AsoK.REQ_SEEK:
                    argI[0] = bi[AsoK.I_MEDIA_ID];
                    argI[1] = bi[AsoK.I_DISC_SEQ];
                    break;
                case AsoK.REQ_PLAY_URL:
                case AsoK.REQ_PLAY_ENTRY:
                case AsoK.REQ_PLAY_TRACK:
                case AsoK.REQ_SET_SPEED:
                case AsoK.REQ_SET_AB:
                case AsoK.REQ_ADVANCE:
                case AsoK.REQ_STOP:
                case AsoK.REQ_RELOAD_ALL:
                case AsoK.REQ_SET_VIDEO_MODE:
                case AsoK.REQ_SET_BACKEND_HINT:
                case AsoK.REQ_ADD_SUBTITLE:
                case AsoK.REQ_REMOVE_SUBTITLE:
                case AsoK.REQ_SET_TITLE:
                    argI[0] = bi[AsoK.I_MEDIA_ID];
                    break;
            }
        }

        private static int LocalFlags(object[] bag)
        {
            int row = AsoRole.RosterIndex(bag, ((int[])bag[AsoK.BAG_I])[AsoK.I_LOCAL_ID]);
            return row < 0 ? 0 : ((int[])bag[AsoK.BAG_ROSTER_I])[row * AsoK.RS_STRIDE + AsoK.RS_FLAGS];
        }

        public static void OnLocalRequest(object[] bag, int[] argI, double[] argD, object[] argO)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int[] pi = (int[])bag[AsoK.BAG_PEND_I];
            double[] pd = (double[])bag[AsoK.BAG_PEND_D];
            object[] po = (object[])bag[AsoK.BAG_PEND_O];
            int slot = -1;
            for (int i = 0; i < AsoK.PENDING_CAP && slot < 0; i++)
            {
                if (pi[i * AsoK.P_STRIDE + AsoK.P_REQ_ID] == 0) slot = i;
            }
            if (slot < 0)
            {
                AsoKernel.Emit(bag, AsoK.CMD_REQUEST_RESULT, argI[1], AsoK.RES_BUSY, 0, 0.0, null);
                return;
            }
            double now = ((double[])bag[AsoK.BAG_D])[AsoK.D_NOW_LOCAL];
            int at = slot * AsoK.P_STRIDE;
            int atD = slot * AsoK.PD_STRIDE;
            pi[at + AsoK.P_REQ_ID] = argI[1];
            pi[at + AsoK.P_KIND] = argI[0];
            pi[at + AsoK.P_STATE] = AsoK.P_WAIT_ACK;
            pi[at + AsoK.P_TRIES] = 1;
            pi[at + AsoK.P_DEFERRALS] = 0;
            pi[at + AsoK.P_NOT_OWNER] = 0;
            pi[at + AsoK.P_ACKED_OK] = 0;
            pi[at + AsoK.P_QUEUE_OUT] = 0;
            for (int i = 0; i < AsoK.ARG_I; i++) pi[at + AsoK.P_ARG + i] = argI[i];
            pd[atD + AsoK.PD_FIRST_SENT] = now;
            pd[atD + AsoK.PD_SENT] = now;
            pd[atD + AsoK.PD_WAIT] = ((double[])bag[AsoK.BAG_CFG_D])[AsoK.CD_ACK_TIMEOUT];
            pd[atD + AsoK.PD_BACKOFF] = BACKOFF_FIRST;
            pd[atD + AsoK.PD_QUEUE_AT] = AsoK.NO_TIME;
            for (int i = 0; i < AsoK.ARG_D; i++) pd[atD + AsoK.PD_ARG + i] = argD[i];
            for (int i = 0; i < AsoK.PO_STRIDE; i++) po[slot * AsoK.PO_STRIDE + i] = argO[i];
            bi[AsoK.I_PENDING_COUNT]++;
            ForgetAsked(bag, argI, argO);
            Send(bag, slot, false);
        }

        // Asking for a link that failed must try it again, so its dead mark is cleared.
        private static void ForgetAsked(object[] bag, int[] argI, object[] argO)
        {
            int a1 = argI[3];
            switch (argI[0])
            {
                case AsoK.REQ_PLAY_URL:
                case AsoK.REQ_ENQUEUE:
                    Forget(bag, (VRCUrl)argO[0]);
                    Forget(bag, (VRCUrl)argO[1]);
                    break;
                case AsoK.REQ_PLAY_ENTRY:
                    ForgetStored(bag, AsoK.BAG_Q_ID, a1);
                    ForgetStored(bag, AsoK.BAG_H_ID, a1);
                    break;
                case AsoK.REQ_PLAY_TRACK:
                    object[] content = (object[])bag[AsoK.BAG_CONTENT];
                    int track = ((int[])content[AsoK.CT_LIST_START])[a1] + argI[4];
                    Forget(bag, ((VRCUrl[])content[AsoK.CT_TRACK_MAIN])[track]);
                    Forget(bag, ((VRCUrl[])content[AsoK.CT_TRACK_ALT])[track]);
                    if (content.Length <= AsoK.CT_VARIANT_RULE) break;
                    int[] starts = (int[])content[AsoK.CT_VARIANT_START];
                    VRCUrl[] variants = (VRCUrl[])content[AsoK.CT_VARIANT_URL];
                    if (starts == null || variants == null || track + 1 >= starts.Length) break;
                    for (int i = starts[track]; i < starts[track + 1]; i++) Forget(bag, variants[i]);
                    break;
            }
        }

        private static void ForgetStored(object[] bag, int first, int entryId)
        {
            int[] ids = (int[])bag[first];
            for (int i = 0; i < ids.Length; i++)
            {
                if (ids[i] != entryId) continue;
                Forget(bag, ((VRCUrl[])bag[first + 1])[i]);
                Forget(bag, ((VRCUrl[])bag[first + 2])[i]);
            }
        }

        private static void Forget(object[] bag, VRCUrl url)
        {
            if (url != null) AsoRetry.ForgetDead(bag, AsoUrl.Hash(url.Get()));
        }

        public static void Retries(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int[] pi = (int[])bag[AsoK.BAG_PEND_I];
            double[] pd = (double[])bag[AsoK.BAG_PEND_D];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            int retries = ((int[])bag[AsoK.BAG_CFG_I])[AsoK.CI_REQ_RETRIES];
            double now = bd[AsoK.D_NOW_LOCAL];
            for (int slot = 0; slot < AsoK.PENDING_CAP; slot++)
            {
                int at = slot * AsoK.P_STRIDE;
                int atD = slot * AsoK.PD_STRIDE;
                int reqId = pi[at + AsoK.P_REQ_ID];
                if (reqId == 0) continue;
                // Tested before the expiry: a request that is visible in the state did not time out.
                if (ConfirmedByState(bag, slot))
                {
                    Complete(bag, slot, AsoK.RES_OK);
                    continue;
                }
                if (now - pd[atD + AsoK.PD_FIRST_SENT] > cd[AsoK.CD_REQ_EXPIRY])
                {
                    Complete(bag, slot, AsoK.RES_TIMEOUT);
                    continue;
                }
                if (now - pd[atD + AsoK.PD_SENT] <= pd[atD + AsoK.PD_WAIT]) continue;
#if !COMPILER_UDONSHARP
                if (AsoMut.Off(bag, AsoMut.REQUEST_RESEND)) continue;
#endif
                if (pi[at + AsoK.P_STATE] == AsoK.P_WAIT_STATE)
                {
                    // Acknowledged but not visible in the state.
                    pd[atD + AsoK.PD_SENT] = now;
                    Send(bag, slot, false);
                    if (bi[AsoK.I_OWNER_ID] != bi[AsoK.I_LOCAL_ID])
                    {
                        AsoKernel.Emit(bag, AsoK.CMD_SEND_SYNC_PLEASE, AsoK.SYNC_QUEUE, 0, 0, 0.0, null);
                        bd[AsoK.D_LAST_SYNC_PLEASE] = now;
                    }
                }
                else if (pi[at + AsoK.P_NOT_OWNER] != 0)
                {
                    // Does not count as a try.
                    pd[atD + AsoK.PD_SENT] = now;
                    Send(bag, slot, false);
                }
                else if (pi[at + AsoK.P_TRIES] <= retries)
                {
                    pd[atD + AsoK.PD_SENT] = now;
                    // A local handler may have completed the request inside Send.
                    if (Send(bag, slot, pi[at + AsoK.P_DEFERRALS] < DEFERRALS_MAX) && pi[at + AsoK.P_REQ_ID] == reqId) pi[at + AsoK.P_TRIES]++;
                }
            }
        }

        public static bool Send(object[] bag, int slot, bool onlyIfNotQueued)
        {
            if (slot < 0 || slot >= AsoK.PENDING_CAP) return false;
            int[] bi = (int[])bag[AsoK.BAG_I];
            int[] pi = (int[])bag[AsoK.BAG_PEND_I];
            double[] pd = (double[])bag[AsoK.BAG_PEND_D];
            int at = slot * AsoK.P_STRIDE;
            int atD = slot * AsoK.PD_STRIDE;
            if (pi[at + AsoK.P_REQ_ID] == 0) return false;
            int local = bi[AsoK.I_LOCAL_ID];
            if (bi[AsoK.I_OWNER_ID] != local
#if !COMPILER_UDONSHARP
                || AsoMut.Off(bag, AsoMut.OWNER_SEND)
#endif
                )
            {
                AsoKernel.Emit(bag, AsoK.CMD_SEND_REQUEST, slot, onlyIfNotQueued ? 1 : 0, 0, 0.0, null);
                return true;
            }
            // The owner's own requests never travel as events.
            if (bi[AsoK.I_ROLE] == AsoK.R_AUTHORITY && bi[AsoK.I_CONFIRMED] != 0)
            {
                if (bi[AsoK.I_IN_HANDLE] != 0)
                {
                    // Confirm released it inside another request: AsoAuthority.Handle runs Retries when that one is done.
                    pi[at + AsoK.P_NOT_OWNER] = 1;
                    pd[atD + AsoK.PD_WAIT] = -1.0;
                    bi[AsoK.I_SEND_AFTER_HANDLE] = 1;
                    return false;
                }
                object[] po = (object[])bag[AsoK.BAG_PEND_O];
                int[] argI = new int[AsoK.ARG_I];
                double[] argD = new double[AsoK.ARG_D];
                object[] argO = new object[AsoK.ARG_O];
                for (int i = 0; i < 4; i++) argI[i] = pi[at + P_A0 + i];
                for (int i = 0; i < AsoK.ARG_D; i++) argD[i] = pd[atD + AsoK.PD_ARG + i];
                for (int i = 0; i < AsoK.PO_STRIDE; i++) argO[i] = po[slot * AsoK.PO_STRIDE + i];
                AsoAuthority.Handle(bag, local, LocalFlags(bag), pi[at + AsoK.P_KIND], pi[at + AsoK.P_REQ_ID], argI, argD, argO);
                return true;
            }
            Backoff(bag, slot);
            return false;
        }

        public static void OnAck(object[] bag, int senderId, int reqId, int result)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double now = bd[AsoK.D_NOW_LOCAL];
            int owner = bi[AsoK.I_OWNER_ID];
            if (senderId != bi[AsoK.I_LOCAL_ID])
            {
                bi[AsoK.I_HEARD_OTHERS] = 1;
                if (senderId == owner) bd[AsoK.D_LAST_OWNER_SIGNAL] = now;
            }
            // reqId 0 is a viewer's "you are not the owner I see" and matches no request.
            if (reqId <= 0) return;
            int[] pi = (int[])bag[AsoK.BAG_PEND_I];
            double[] pd = (double[])bag[AsoK.BAG_PEND_D];
            int slot = -1;
            for (int i = 0; i < AsoK.PENDING_CAP && slot < 0; i++)
            {
                if (pi[i * AsoK.P_STRIDE + AsoK.P_REQ_ID] == reqId) slot = i;
            }
            if (slot < 0) return;
            if (result == AsoK.RES_NOT_OWNER)
            {
                Backoff(bag, slot);
                return;
            }
            // Only the owner's answer completes a request.
            if (senderId != owner) return;
            int at = slot * AsoK.P_STRIDE;
            int kind = pi[at + AsoK.P_KIND];
            pi[at + AsoK.P_NOT_OWNER] = 0;
            if (NeedsState(kind) && (result == AsoK.RES_OK || result == AsoK.RES_DUPLICATE)
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.PENDING_UNTIL_VISIBLE)
#endif
                )
            {
                if (result == AsoK.RES_OK) pi[at + AsoK.P_ACKED_OK] = 1;
                pi[at + AsoK.P_STATE] = AsoK.P_WAIT_STATE;
                pd[slot * AsoK.PD_STRIDE + AsoK.PD_WAIT] = ((double[])bag[AsoK.BAG_CFG_D])[AsoK.CD_CONFIRM_WAIT];
                pd[slot * AsoK.PD_STRIDE + AsoK.PD_SENT] = now;
                return;
            }
            // The track is already there, which is what was asked.
            if (kind == AsoK.REQ_ADD_SUBTITLE && result == AsoK.RES_DUPLICATE) result = AsoK.RES_OK;
            Complete(bag, slot, result);
        }

        public static void OnSendDeferred(object[] bag, int slot)
        {
            if (slot < 0 || slot >= AsoK.PENDING_CAP) return;
            int[] pi = (int[])bag[AsoK.BAG_PEND_I];
            int at = slot * AsoK.P_STRIDE;
            if (pi[at + AsoK.P_REQ_ID] == 0) return;
            // The earlier copy has not left this client yet, so this was not a try.
            pi[at + AsoK.P_TRIES]--;
            pi[at + AsoK.P_DEFERRALS]++;
            ((double[])bag[AsoK.BAG_PEND_D])[slot * AsoK.PD_STRIDE + AsoK.PD_SENT] = ((double[])bag[AsoK.BAG_D])[AsoK.D_NOW_LOCAL];
        }

        public static void OnEpochChanged(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int[] pi = (int[])bag[AsoK.BAG_PEND_I];
            double[] pd = (double[])bag[AsoK.BAG_PEND_D];
            double now = ((double[])bag[AsoK.BAG_D])[AsoK.D_NOW_LOCAL];
            for (int slot = 0; slot < AsoK.PENDING_CAP; slot++)
            {
                int at = slot * AsoK.P_STRIDE;
                if (pi[at + AsoK.P_REQ_ID] == 0) continue;
                pi[at + AsoK.P_STATE] = AsoK.P_WAIT_ACK;
                pi[at + AsoK.P_NOT_OWNER] = 0;
                pi[at + AsoK.P_TRIES] = 1;
                pi[at + AsoK.P_QUEUE_OUT] = 0;
                pd[slot * AsoK.PD_STRIDE + AsoK.PD_QUEUE_AT] = AsoK.NO_TIME;
                pd[slot * AsoK.PD_STRIDE + AsoK.PD_WAIT] = 0.5 + 0.5 * AsoNum.Random01(bi);
                pd[slot * AsoK.PD_STRIDE + AsoK.PD_SENT] = now;
            }
        }

        public static bool ConfirmedByState(object[] bag, int slot)
        {
            if (slot < 0 || slot >= AsoK.PENDING_CAP) return false;
            int[] bi = (int[])bag[AsoK.BAG_I];
            int[] pi = (int[])bag[AsoK.BAG_PEND_I];
            int at = slot * AsoK.P_STRIDE;
            if (pi[at + AsoK.P_REQ_ID] == 0) return false;
            int kind = pi[at + AsoK.P_KIND];
            if (!NeedsState(kind)) return false;
            int id = pi[at + P_A0];
            // Only state written by the authority of the current epoch counts: an older copy may show what a new authority never received.
            int known = bi[AsoK.I_KNOWN_AUTH_ID];
            bool own = known == bi[AsoK.I_LOCAL_ID];
            if (own && WentOut(bag, slot)) return true;
            bool queueNow = bi[AsoK.I_QAUTH_ID] == known && (!own || Sent(bag, AsoK.I_QUEUE_CHANGED, AsoK.I_QREV, AsoK.I_QREV_SENT, AsoK.D_LAST_QUEUE_SER));
            if (kind == AsoK.REQ_QUEUE_REMOVE) return pi[at + AsoK.P_ACKED_OK] != 0 && queueNow && !AsoQueue.Contains(bag, id);
            if (queueNow && AsoQueue.Contains(bag, id)) return true;
            bool coreNow = bi[AsoK.I_AUTH_ID] == known && bi[AsoK.I_AUTH_SEQ] == bi[AsoK.I_KNOWN_AUTH_SEQ]
                           && (!own || Sent(bag, AsoK.I_CORE_CHANGED, AsoK.I_REV, AsoK.I_REV_SENT, AsoK.D_LAST_CORE_SER));
            if (coreNow && bi[AsoK.I_ENTRY_ID] == id) return true;
            return bi[AsoK.I_HAUTH_ID] == known && (!own || Sent(bag, AsoK.I_HISTORY_CHANGED, AsoK.I_HREV, AsoK.I_HREV_SENT, AsoK.D_LAST_HIST_SER))
                   && AsoQueue.HistoryContains(bag, id);
        }

        // Tracks the authority's own requests per queue write: Sent alone never holds while others change the queue
        // more often than once per CLAIM_CONFIRM.
        public static void OnQueueOut(object[] bag)
        {
            int[] pi = (int[])bag[AsoK.BAG_PEND_I];
            for (int slot = 0; slot < AsoK.PENDING_CAP; slot++)
            {
                int at = slot * AsoK.P_STRIDE;
                if (pi[at + AsoK.P_REQ_ID] == 0 || !NeedsState(pi[at + AsoK.P_KIND])) continue;
                bool there = AsoQueue.Contains(bag, pi[at + P_A0]);
                if (pi[at + AsoK.P_KIND] == AsoK.REQ_ENQUEUE ? there : !there && pi[at + AsoK.P_ACKED_OK] != 0) pi[at + AsoK.P_QUEUE_OUT] = 1;
            }
        }

        public static void OnQueueSent(object[] bag, bool success)
        {
            int[] pi = (int[])bag[AsoK.BAG_PEND_I];
            double[] pd = (double[])bag[AsoK.BAG_PEND_D];
            for (int slot = 0; slot < AsoK.PENDING_CAP; slot++)
            {
                int outAt = slot * AsoK.P_STRIDE + AsoK.P_QUEUE_OUT;
                int sentAt = slot * AsoK.PD_STRIDE + AsoK.PD_QUEUE_AT;
                if (pi[outAt] == 0 || pd[sentAt] != AsoK.NO_TIME) continue;
                if (success) pd[sentAt] = ((double[])bag[AsoK.BAG_D])[AsoK.D_NOW_LOCAL];
                else pi[outAt] = 0;
            }
        }

        private static bool WentOut(object[] bag, int slot)
        {
            double[] bd = (double[])bag[AsoK.BAG_D];
            double at = ((double[])bag[AsoK.BAG_PEND_D])[slot * AsoK.PD_STRIDE + AsoK.PD_QUEUE_AT];
            if (((int[])bag[AsoK.BAG_I])[AsoK.I_ROLE] != AsoK.R_AUTHORITY) return false;
            if (((int[])bag[AsoK.BAG_PEND_I])[slot * AsoK.P_STRIDE + AsoK.P_QUEUE_OUT] == 0 || at == AsoK.NO_TIME) return false;
            return bd[AsoK.D_NOW_LOCAL] - at >= ((double[])bag[AsoK.BAG_CFG_D])[AsoK.CD_CLAIM_CONFIRM];
        }

        // Own writes count only once they reached the others; else the request must go to the next authority.
        // A write went out when this client still acts CLAIM_CONFIRM after it: a change of owner would have made it a viewer by then.
        private static bool Sent(object[] bag, int changedSlot, int revSlot, int sentSlot, int timeSlot)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            // A change of this step has no stamp yet: the old stamp only says that the write before it went out.
            if (bi[changedSlot] != 0) return false;
            if (bi[AsoK.I_ROLE] != AsoK.R_AUTHORITY || bi[revSlot] != bi[sentSlot] || bd[timeSlot] == AsoK.NO_TIME) return false;
            return bd[AsoK.D_NOW_LOCAL] - bd[timeSlot] >= ((double[])bag[AsoK.BAG_CFG_D])[AsoK.CD_CLAIM_CONFIRM];
        }

        private static bool NeedsState(int kind)
        {
            return kind == AsoK.REQ_ENQUEUE || kind == AsoK.REQ_QUEUE_REMOVE;
        }

        // For RES_NOT_OWNER or an owner that is not acting: 0.5 s, 1 s, then every 2 s, without using up a try.
        private static void Backoff(object[] bag, int slot)
        {
            int[] pi = (int[])bag[AsoK.BAG_PEND_I];
            double[] pd = (double[])bag[AsoK.BAG_PEND_D];
            int atD = slot * AsoK.PD_STRIDE;
            double backoff = pd[atD + AsoK.PD_BACKOFF];
            pi[slot * AsoK.P_STRIDE + AsoK.P_NOT_OWNER] = 1;
            pd[atD + AsoK.PD_WAIT] = backoff;
            pd[atD + AsoK.PD_BACKOFF] = backoff * 2.0 < BACKOFF_MAX ? backoff * 2.0 : BACKOFF_MAX;
            pd[atD + AsoK.PD_SENT] = ((double[])bag[AsoK.BAG_D])[AsoK.D_NOW_LOCAL];
        }

        private static void Complete(object[] bag, int slot, int result)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int[] pi = (int[])bag[AsoK.BAG_PEND_I];
            object[] po = (object[])bag[AsoK.BAG_PEND_O];
            int at = slot * AsoK.P_STRIDE;
            int reqId = pi[at + AsoK.P_REQ_ID];
            int tries = pi[at + AsoK.P_TRIES];
            pi[at + AsoK.P_REQ_ID] = 0;
            for (int i = 0; i < AsoK.PO_STRIDE; i++) po[slot * AsoK.PO_STRIDE + i] = null;
            bi[AsoK.I_PENDING_COUNT]--;
            AsoKernel.Emit(bag, AsoK.CMD_REQUEST_RESULT, reqId, result, tries, 0.0, null);
        }
    }
}
