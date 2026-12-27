// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using VRC.SDKBase;

namespace Asoyon.Core
{
    public static class AsoAuthority
    {
        private const int PICK_SHIFT = 24;
        private const int PICK_MASK = 0xFFFFFF;
        private const int PICK_NONE = -1;

        private const int AUTOPLAY_URL = 1;
        private const int AUTOPLAY_LIST = 2;

        private const double SPEED_CHANGE_MIN = 2.0;
        private const double SPEED_EPS = 0.0001;
        private const double CORE_OUTSTANDING_MAX = 2.0;
        private const double CORE_RETRY = 1.0;
        private const double STAGE_STALE = 5.0;
        // Longer than an instance lasts, and exact in the float it is sent as.
        public const double START_HELD = 1000000000.0;
        private const double TIMER_PAD = 0.02;

        public static int Precheck(object[] bag, int kind, int[] argI, double[] argD, object[] argO, int callerId, int callerFlags)
        {
            int result = CheckArguments(bag, kind, argI, argD, argO, callerId);
            if (result != AsoK.RES_OK) return result;
            result = CheckPermission(bag, kind, argI, callerId, callerFlags);
            if (result != AsoK.RES_OK) return result;
            result = CheckUrls(bag, kind, argO);
            if (result != AsoK.RES_OK) return result;
            return CheckSupported(bag, kind, argI);
        }

        private static int CheckArguments(object[] bag, int kind, int[] argI, double[] argD, object[] argO, int callerId)
        {
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            int a0 = argI[0];
            int a1 = argI[1];
            int a2 = argI[2];
            bool ok;
            switch (kind)
            {
                case AsoK.REQ_PLAY_URL:
                    ok = AsoNum.IsFinite(argD[0]) && EntryFlagsValid(a1) && UrlText(argO[0]).Length > 0;
                    break;
                case AsoK.REQ_ENQUEUE:
                    ok = UserEntryId(a0, callerId) && EntryFlagsValid(a1) && UrlText(argO[0]).Length > 0;
                    break;
                case AsoK.REQ_QUEUE_REMOVE:
                case AsoK.REQ_QUEUE_MOVE:
                    ok = a0 != 0;
                    break;
                case AsoK.REQ_PLAY_ENTRY:
                    ok = a1 != 0;
                    break;
                case AsoK.REQ_PLAY_TRACK:
                    ok = a2 >= 0 && a2 < TrackCount(bag, a1);
                    break;
                case AsoK.REQ_SET_PAUSED:
                    ok = IsBool(a2);
                    break;
                case AsoK.REQ_SEEK:
                    ok = AsoNum.IsFinite(argD[0]);
                    break;
                case AsoK.REQ_SET_SPEED:
                    ok = AsoNum.IsFinite(argD[0])
                         && argD[0] >= cd[AsoK.CD_SPEED_MIN] - SPEED_EPS && argD[0] <= cd[AsoK.CD_SPEED_MAX] + SPEED_EPS;
                    break;
                case AsoK.REQ_SET_REPEAT:
                    ok = a0 >= AsoK.REPEAT_NONE && a0 <= AsoK.REPEAT_ALL;
                    break;
                case AsoK.REQ_SET_SHUFFLE:
                case AsoK.REQ_SET_LOCKED:
                    ok = IsBool(a0);
                    break;
                case AsoK.REQ_SET_AB:
                    ok = AsoNum.IsFinite(argD[0]) && AsoNum.IsFinite(argD[1]) && (argD[1] <= argD[0] || argD[0] >= 0.0);
                    break;
                case AsoK.REQ_ADVANCE:
                    ok = a1 == 1 || a1 == -1;
                    break;
                case AsoK.REQ_GRANT:
                    ok = a0 > 0 && IsBool(a1);
                    break;
                case AsoK.REQ_SET_VIDEO_MODE:
                    ok = a1 >= 0 && (a1 & ~8) <= 4 && a2 >= 0 && a2 <= 2;
                    break;
                case AsoK.REQ_SET_BACKEND_HINT:
                    ok = a1 >= AsoK.BACKEND_AUTO && a1 <= AsoK.BACKEND_AVPRO;
                    break;
                case AsoK.REQ_ADD_SUBTITLE:
                    ok = UrlText(argO[0]).Length > 0;
                    break;
                case AsoK.REQ_REMOVE_SUBTITLE:
                    ok = a1 >= 0 && a1 < AsoK.SUB_URL_MAX;
                    break;
                case AsoK.REQ_QUEUE_CLEAR:
                case AsoK.REQ_STOP:
                case AsoK.REQ_RELOAD_ALL:
                case AsoK.REQ_SET_TITLE:
                    ok = true;
                    break;
                default:
                    ok = false;
                    break;
            }
            return ok ? AsoK.RES_OK : AsoK.RES_INVALID;
        }

        private static int CheckPermission(object[] bag, int kind, int[] argI, int callerId, int callerFlags)
        {
#if !COMPILER_UDONSHARP
            if (((int[])bag[AsoK.BAG_I])[AsoK.I_IN_HANDLE] != 0 && AsoMut.Off(bag, AsoMut.AUTHORITY_PRECHECK)) return AsoK.RES_OK;
#endif
            int[] bi = (int[])bag[AsoK.BAG_I];
            bool own = false;
            bool adder = false;
            bool queuedTitle = kind == AsoK.REQ_SET_TITLE && argI[1] != 0;
            if (kind == AsoK.REQ_QUEUE_REMOVE || queuedTitle)
            {
                // For an entry that is gone everyone may ask: Apply answers RES_STALE.
                int at = AsoQueue.IndexOf(bag, queuedTitle ? argI[1] : argI[0]);
                int[] by = (int[])bag[AsoK.BAG_Q_BY];
                own = at < 0 || by == null || at >= by.Length || by[at] == callerId;
                adder = own;
            }
            else if (kind == AsoK.REQ_ADD_SUBTITLE || kind == AsoK.REQ_REMOVE_SUBTITLE || kind == AsoK.REQ_SET_TITLE)
            {
                adder = bi[AsoK.I_MEDIA_ID] != 0 && bi[AsoK.I_ADDED_BY] == callerId;
                if (!adder && kind == AsoK.REQ_REMOVE_SUBTITLE)
                {
                    int[] subBy = (int[])bag[AsoK.BAG_SUB_BY];
                    adder = subBy != null && argI[1] < subBy.Length && subBy[argI[1]] == callerId;
                }
            }
            int tier = AsoPerm.Tier(bag, callerId, callerFlags);
            if (kind == AsoK.REQ_RELOAD_ALL)
            {
                // Apply answers RES_STALE when the media has changed, as after a restart by someone else.
                if (argI[0] != 0 && argI[0] != bi[AsoK.I_MEDIA_ID]) return AsoK.RES_OK;
                return AsoPerm.CheckReloadAll(bag, tier);
            }
            return AsoPerm.Check(bag, AsoPerm.ActionOf(kind, own), tier, adder);
        }

        private static int CheckUrls(object[] bag, int kind, object[] argO)
        {
            int[] ci = (int[])bag[AsoK.BAG_CFG_I];
            int result = AsoK.RES_OK;
            if (kind == AsoK.REQ_PLAY_URL || kind == AsoK.REQ_ENQUEUE)
            {
                result = CheckUrl(bag, UrlText(argO[0]), ci[AsoK.CI_MAX_URL], false, false);
                if (result == AsoK.RES_OK) result = CheckUrl(bag, UrlText(argO[1]), ci[AsoK.CI_MAX_URL], false, true);
                if (result == AsoK.RES_OK && kind == AsoK.REQ_ENQUEUE) result = CheckUrl(bag, UrlText(argO[3]), ci[AsoK.CI_MAX_SUB_URL], true, true);
            }
            else if (kind == AsoK.REQ_ADD_SUBTITLE)
            {
                result = CheckUrl(bag, UrlText(argO[0]), ci[AsoK.CI_MAX_SUB_URL], true, false);
            }
            return result;
        }

        private static int CheckUrl(object[] bag, string text, int maxLength, bool subtitle, bool optional)
        {
            if (text.Length == 0) return optional ? AsoK.RES_OK : AsoK.RES_INVALID;
            if (text.Length > maxLength) return AsoK.RES_FILTER;
            int[] ci = (int[])bag[AsoK.BAG_CFG_I];
            int result = AsoHost.Filter(text, ci[AsoK.CI_DOMAIN_MODE], (string[])bag[AsoK.BAG_CFG_DOMAINS]);
            if (result != AsoK.RES_OK) return result;
            return SchemeAllowed(AsoUrl.Scheme(text), subtitle) ? AsoK.RES_OK : AsoK.RES_FILTER;
        }

        private static bool SchemeAllowed(string scheme, bool subtitle)
        {
            if (scheme == "https" || scheme == "http") return true;
            if (subtitle) return false;
            return AsoUrl.IsLive(scheme);
        }

        private static int CheckSupported(object[] bag, int kind, int[] argI)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            int phase = bi[AsoK.I_PHASE];
            bool live = (bi[AsoK.I_FLAGS] & AsoK.F_LIVE_HINT) != 0 || bd[AsoK.D_DURATION] == -1.0;
            bool nothing = phase == AsoK.PHASE_IDLE || phase == AsoK.PHASE_FAILED;
            bool supported = true;
            switch (kind)
            {
                case AsoK.REQ_SEEK:
                case AsoK.REQ_SET_AB:
                    supported = !live && !nothing;
                    break;
                case AsoK.REQ_SET_SPEED:
                    supported = !live;
                    break;
                case AsoK.REQ_SET_PAUSED:
                    supported = !nothing;
                    break;
                case AsoK.REQ_ADD_SUBTITLE:
                case AsoK.REQ_REMOVE_SUBTITLE:
                    supported = bi[AsoK.I_MEDIA_ID] != 0;
                    break;
                case AsoK.REQ_SET_TITLE:
                    supported = argI[1] != 0 || bi[AsoK.I_MEDIA_ID] != 0;
                    break;
            }
            return supported ? AsoK.RES_OK : AsoK.RES_UNSUPPORTED;
        }

        public static void Handle(object[] bag, int callerId, int callerFlags, int kind, int reqId, int[] argI, double[] argD, object[] argO)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            bi[AsoK.I_IN_HANDLE] = 1;
            HandleRequest(bag, callerId, callerFlags, kind, reqId, argI, argD, argO);
            bi[AsoK.I_IN_HANDLE] = 0;
            // Confirm may have released own requests meanwhile. They go out last: a nested Handle would overwrite this call's parameters in Udon.
            if (bi[AsoK.I_SEND_AFTER_HANDLE] != 0)
            {
                bi[AsoK.I_SEND_AFTER_HANDLE] = 0;
                AsoRequests.Retries(bag);
            }
        }

        private static void HandleRequest(object[] bag, int callerId, int callerFlags, int kind, int reqId, int[] argI, double[] argD, object[] argO)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (bi[AsoK.I_ROLE] != AsoK.R_AUTHORITY)
            {
                Ack(bag, callerId, reqId, AsoK.RES_NOT_OWNER);
                return;
            }
            if (callerId != bi[AsoK.I_LOCAL_ID]) AsoRole.Confirm(bag);
            else if (bi[AsoK.I_CONFIRMED] == 0)
            {
                Ack(bag, callerId, reqId, AsoK.RES_NOT_OWNER);
                return;
            }
            if (reqId <= 0)
            {
                Ack(bag, callerId, reqId, AsoK.RES_INVALID);
                return;
            }
            int row = AsoRole.RosterIndex(bag, callerId);
            if (row < 0)
            {
                Ack(bag, callerId, reqId, AsoK.RES_BUSY);
                return;
            }
            int[] rs = (int[])bag[AsoK.BAG_ROSTER_I];
            int at = row * AsoK.RS_STRIDE;
            int slot = reqId % AsoK.DEDUPE_RING;
            if (rs[at + AsoK.RS_REQ_ID + slot] == reqId
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.DEDUPE_TABLE)
#endif
                )
            {
                Ack(bag, callerId, reqId, rs[at + AsoK.RS_REQ_RESULT + slot]);
                return;
            }
            int high = rs[at + AsoK.RS_REQ_HIGH];
            bool cold = high == 0 || reqId < rs[at + AsoK.RS_REQ_LOW];
            if (high != 0 && reqId <= high - AsoK.DEDUPE_RING)
            {
                Ack(bag, callerId, reqId, AsoK.RES_STALE);
                return;
            }
            // Confirm can release more own requests than the stage or the throttle takes: the rest waits without using a try.
            if (callerId == bi[AsoK.I_LOCAL_ID] && bi[AsoK.I_GUARDS] != 0 && FreeStage(bag) < 0)
            {
                Ack(bag, callerId, reqId, AsoK.RES_NOT_OWNER);
                return;
            }
            if (Throttled(bag, row))
            {
                if (rs[at + AsoK.RS_THROTTLE_ACKED] == 0)
                {
                    rs[at + AsoK.RS_THROTTLE_ACKED] = 1;
                    Ack(bag, callerId, reqId, AsoK.RES_RATE_LIMITED);
                }
                return;
            }
            int result = Precheck(bag, kind, argI, argD, argO, callerId, callerFlags);
            if (result != AsoK.RES_OK)
            {
                Finish(bag, callerId, reqId, result);
                return;
            }
            if (bi[AsoK.I_GUARDS] != 0)
            {
                int stage = Stage(bag, callerId, callerFlags, kind, reqId, cold, argI, argD, argO);
                if (stage < 0) Ack(bag, callerId, reqId, AsoK.RES_BUSY);
                else AsoKernel.Emit(bag, AsoK.CMD_RUN_GUARDS, stage, 0, 0, 0.0, null);
                return;
            }
            bi[AsoK.I_REQ_COLD] = cold ? 1 : 0;
            result = ApplyAt(bag, callerId, kind, argI, 0, argD, 0, argO, 0);
            bi[AsoK.I_REQ_COLD] = 0;
            Finish(bag, callerId, reqId, result);
        }

        public static void OnVerdict(object[] bag, int stageSlot, int verdict)
        {
            if (stageSlot < 0 || stageSlot >= AsoK.STAGE_CAP) return;
            int[] bi = (int[])bag[AsoK.BAG_I];
            int[] st = (int[])bag[AsoK.BAG_STAGE_I];
            int at = stageSlot * AsoK.ST_STRIDE;
            int kind = st[at + AsoK.ST_KIND];
            if (kind == 0) return;
            int callerId = st[at + AsoK.ST_CALLER];
            int reqId = st[at + AsoK.ST_REQ_ID];
            if (bi[AsoK.I_ROLE] != AsoK.R_AUTHORITY)
            {
                Unstage(bag, stageSlot);
                Ack(bag, callerId, reqId, AsoK.RES_NOT_OWNER);
                return;
            }
            int result = verdict;
            if (verdict == AsoK.RES_OK)
            {
                bi[AsoK.I_REQ_COLD] = st[at + AsoK.ST_COLD];
                result = ApplyAt(bag, callerId, kind, st, at + AsoK.ST_ARG,
                                 (double[])bag[AsoK.BAG_STAGE_D], stageSlot * AsoK.SD_STRIDE + AsoK.SD_ARG,
                                 (object[])bag[AsoK.BAG_STAGE_O], stageSlot * AsoK.SO_STRIDE);
                bi[AsoK.I_REQ_COLD] = 0;
            }
            Unstage(bag, stageSlot);
            Finish(bag, callerId, reqId, result);
        }

        private static bool Throttled(object[] bag, int row)
        {
            int[] rs = (int[])bag[AsoK.BAG_ROSTER_I];
            double[] rd = (double[])bag[AsoK.BAG_ROSTER_D];
            double now = ((double[])bag[AsoK.BAG_D])[AsoK.D_NOW_LOCAL];
            int at = row * AsoK.RS_STRIDE;
            int start = row * AsoK.RD_STRIDE + AsoK.RD_THROTTLE_START;
            if (rs[at + AsoK.RS_THROTTLE_COUNT] == 0 || now - rd[start] >= AsoK.THROTTLE_WINDOW)
            {
                rd[start] = now;
                rs[at + AsoK.RS_THROTTLE_COUNT] = 0;
                rs[at + AsoK.RS_THROTTLE_ACKED] = 0;
            }
            rs[at + AsoK.RS_THROTTLE_COUNT]++;
            return rs[at + AsoK.RS_THROTTLE_COUNT] > AsoK.THROTTLE_COUNT;
        }

        private static int FreeStage(object[] bag)
        {
            int[] st = (int[])bag[AsoK.BAG_STAGE_I];
            double[] sd = (double[])bag[AsoK.BAG_STAGE_D];
            double now = ((double[])bag[AsoK.BAG_D])[AsoK.D_NOW_LOCAL];
            for (int i = 0; i < AsoK.STAGE_CAP; i++)
            {
                if (st[i * AsoK.ST_STRIDE + AsoK.ST_KIND] == 0) return i;
            }
            // A verdict that never came (a dropped event) expires, so stale records cannot block every request.
            for (int i = 0; i < AsoK.STAGE_CAP; i++)
            {
                if (now - sd[i * AsoK.SD_STRIDE + AsoK.SD_STAGED_AT] > STAGE_STALE) return i;
            }
            return -1;
        }

        private static int Stage(object[] bag, int callerId, int callerFlags, int kind, int reqId, bool cold, int[] argI, double[] argD, object[] argO)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int[] st = (int[])bag[AsoK.BAG_STAGE_I];
            double[] sd = (double[])bag[AsoK.BAG_STAGE_D];
            object[] so = (object[])bag[AsoK.BAG_STAGE_O];
            double now = ((double[])bag[AsoK.BAG_D])[AsoK.D_NOW_LOCAL];
            int slot = FreeStage(bag);
            if (slot < 0) return -1;
            Unstage(bag, slot);
            int at = slot * AsoK.ST_STRIDE;
            st[at + AsoK.ST_CALLER] = callerId;
            st[at + AsoK.ST_FLAGS] = callerFlags;
            st[at + AsoK.ST_KIND] = kind;
            st[at + AsoK.ST_REQ_ID] = reqId;
            for (int i = 0; i < 4; i++) st[at + AsoK.ST_ARG + i] = argI[i];
            st[at + AsoK.ST_COLD] = cold ? 1 : 0;
            sd[slot * AsoK.SD_STRIDE + AsoK.SD_ARG] = argD[0];
            sd[slot * AsoK.SD_STRIDE + AsoK.SD_ARG + 1] = argD[1];
            sd[slot * AsoK.SD_STRIDE + AsoK.SD_STAGED_AT] = now;
            for (int i = 0; i < 5; i++) so[slot * AsoK.SO_STRIDE + i] = argO[i];
            bi[AsoK.I_STAGE_COUNT]++;
            return slot;
        }

        private static void Unstage(object[] bag, int slot)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int[] st = (int[])bag[AsoK.BAG_STAGE_I];
            object[] so = (object[])bag[AsoK.BAG_STAGE_O];
            if (st[slot * AsoK.ST_STRIDE + AsoK.ST_KIND] == 0) return;
            st[slot * AsoK.ST_STRIDE + AsoK.ST_KIND] = 0;
            for (int i = 0; i < AsoK.SO_STRIDE; i++) so[slot * AsoK.SO_STRIDE + i] = null;
            bi[AsoK.I_STAGE_COUNT]--;
        }

        private static void Finish(object[] bag, int callerId, int reqId, int result)
        {
            int row = AsoRole.RosterIndex(bag, callerId);
            if (row >= 0)
            {
                int[] rs = (int[])bag[AsoK.BAG_ROSTER_I];
                int at = row * AsoK.RS_STRIDE;
                if (rs[at + AsoK.RS_REQ_HIGH] == 0) rs[at + AsoK.RS_REQ_LOW] = reqId;
                // A verdict can come after eight newer requests: do not give their slot back to an older one.
                if (rs[at + AsoK.RS_REQ_HIGH] == 0 || reqId > rs[at + AsoK.RS_REQ_HIGH] - AsoK.DEDUPE_RING)
                {
                    int slot = reqId % AsoK.DEDUPE_RING;
                    rs[at + AsoK.RS_REQ_ID + slot] = reqId;
                    rs[at + AsoK.RS_REQ_RESULT + slot] = result;
                    if (reqId > rs[at + AsoK.RS_REQ_HIGH]) rs[at + AsoK.RS_REQ_HIGH] = reqId;
                }
            }
            Ack(bag, callerId, reqId, result);
        }

        private static void Ack(object[] bag, int callerId, int reqId, int result)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (callerId == bi[AsoK.I_LOCAL_ID]) AsoRequests.OnAck(bag, callerId, reqId, result);
            else AsoKernel.Emit(bag, AsoK.CMD_SEND_ACK, callerId, reqId, result, 0.0, null);
        }

        public static int Apply(object[] bag, int callerId, int kind, int[] argI, double[] argD, object[] argO)
        {
            return ApplyAt(bag, callerId, kind, argI, 0, argD, 0, argO, 0);
        }

        private static int ApplyAt(object[] bag, int callerId, int kind, int[] ai, int i0, double[] ad, int d0, object[] ao, int o0)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            int a0 = ai[i0];
            int a1 = ai[i0 + 1];
            int a2 = ai[i0 + 2];
            bool cold = bi[AsoK.I_REQ_COLD] != 0;
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.COLD_EXPECTATIONS)) cold = false;
#endif
            bool queuedTitle = kind == AsoK.REQ_SET_TITLE && a1 != 0;
            if (CarriesMediaId(kind) && !queuedTitle && a0 != bi[AsoK.I_MEDIA_ID]
#if !COMPILER_UDONSHARP
                && !(kind == AsoK.REQ_ADVANCE && AsoMut.Off(bag, AsoMut.EXPECT_MEDIA_ID))
#endif
                ) return AsoK.RES_STALE;
            int flags = bi[AsoK.I_FLAGS];
            int result;
            switch (kind)
            {
                case AsoK.REQ_PLAY_URL:
                    VRCUrl main = (VRCUrl)ao[o0];
                    LeaveCurrent(bag, false, false);
                    bi[AsoK.I_HIST_CURSOR] = -1;
                    StartEntry(bag, main, (VRCUrl)ao[o0 + 1], "", 0, callerId, a1 & AsoK.EF_REQUEST_MASK, null, "",
                               ad[d0] >= 0.0 ? ad[d0] : AsoUrl.StartSeconds(UrlText(main)), false);
                    RearmClients(bag);
                    return AsoK.RES_OK;

                case AsoK.REQ_PLAY_TRACK:
                    // The play button after a stop picks the stopped track, and then the round goes on.
                    bool goesOn = bi[AsoK.I_LIST_INDEX] == a1 && bi[AsoK.I_TRACK_INDEX] == a2
                        && AsoShuffle.Next(TrackCount(bag, a1), a2, true, bi[AsoK.I_SHUFFLE_SEED], false) != AsoK.SHUFFLE_END;
                    LeaveCurrent(bag, false, false);
                    bi[AsoK.I_HIST_CURSOR] = -1;
                    bi[AsoK.I_LIST_INDEX] = a1;
                    if ((bi[AsoK.I_FLAGS] & AsoK.F_SHUFFLE) != 0 && !goesOn) DrawShuffle(bag, a2);
                    StartMedia(bag, AsoK.ENTRY_FROM_PLAYLIST, a2, TrackStart(bag, a1, a2));
                    RearmClients(bag);
                    return AsoK.RES_OK;

                case AsoK.REQ_PLAY_ENTRY:
                    result = PlayEntry(bag, a1);
                    if (result == AsoK.RES_OK) RearmClients(bag);
                    return result;

                case AsoK.REQ_ENQUEUE:
                    result = AsoQueue.Enqueue(bag, a0, (VRCUrl)ao[o0], UrlOrEmpty(ao[o0 + 1]), Title(ao[o0 + 2]), callerId,
                                               a1 & AsoK.EF_REQUEST_MASK, UrlOrEmpty(ao[o0 + 3]), Cap((string)ao[o0 + 4], AsoK.LANG_MAX));
                    if (result != AsoK.RES_OK) return result;
                    TouchQueue(bag);
                    if (bi[AsoK.I_PHASE] == AsoK.PHASE_IDLE || bi[AsoK.I_PHASE] == AsoK.PHASE_ENDED || bi[AsoK.I_PHASE] == AsoK.PHASE_FAILED)
                    {
                        Advance(bag, bi[AsoK.I_MEDIA_ID], AsoK.REASON_END, 1);
                        RearmClients(bag);
                    }
                    return AsoK.RES_OK;

                case AsoK.REQ_QUEUE_REMOVE:
                    result = AsoQueue.Remove(bag, a0);
                    if (result == AsoK.RES_OK) TouchQueue(bag);
                    return result;

                case AsoK.REQ_QUEUE_MOVE:
                    result = AsoQueue.Move(bag, a0, a1);
                    if (result == AsoK.RES_OK) TouchQueue(bag);
                    return result;

                case AsoK.REQ_QUEUE_CLEAR:
                    if (cold && a0 != bi[AsoK.I_QREV]) return AsoK.RES_STALE;
                    result = AsoQueue.Clear(bag);
                    if (result == AsoK.RES_OK) TouchQueue(bag);
                    return result;

                case AsoK.REQ_SET_PAUSED:
                    if (cold && a1 != bi[AsoK.I_DISC_SEQ]) return AsoK.RES_STALE;
                    bool paused = (flags & AsoK.F_PAUSED) != 0;
                    if (bi[AsoK.I_PHASE] == AsoK.PHASE_ENDED ? a2 != 0 : paused == (a2 != 0)) return AsoK.RES_OK;
                    if (a2 != 0) EditPause(bag);
                    else EditResume(bag);
                    return AsoK.RES_OK;

                case AsoK.REQ_SEEK:
                    if (cold && a1 != bi[AsoK.I_DISC_SEQ]) return AsoK.RES_STALE;
                    EditSeek(bag, ad[d0]);
                    return AsoK.RES_OK;

                case AsoK.REQ_SET_SPEED:
                    if (Near(ad[d0], bd[AsoK.D_SPEED])) return AsoK.RES_OK;
                    double now = bd[AsoK.D_NOW_LOCAL];
                    if (bd[AsoK.D_LAST_SPEED_CHANGE] != AsoK.NO_TIME && now - bd[AsoK.D_LAST_SPEED_CHANGE] < SPEED_CHANGE_MIN) return AsoK.RES_RATE_LIMITED;
                    EditSpeed(bag, ad[d0]);
                    bd[AsoK.D_LAST_SPEED_CHANGE] = now;
                    return AsoK.RES_OK;

                case AsoK.REQ_SET_REPEAT:
                    if (a0 == (flags & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT) return AsoK.RES_OK;
                    EditRepeat(bag, a0);
                    return AsoK.RES_OK;

                case AsoK.REQ_SET_SHUFFLE:
                    if ((a0 != 0) == ((flags & AsoK.F_SHUFFLE) != 0)) return AsoK.RES_OK;
                    EditShuffle(bag, a0 != 0);
                    return AsoK.RES_OK;

                case AsoK.REQ_SET_AB:
                    double a = ad[d0];
                    double b = ad[d0 + 1];
                    if (b <= a)
                    {
                        a = 0.0;
                        b = 0.0;
                    }
                    bool active = bd[AsoK.D_AB_END] > bd[AsoK.D_AB_START];
                    if (b > a ? Near(a, bd[AsoK.D_AB_START]) && Near(b, bd[AsoK.D_AB_END]) : !active) return AsoK.RES_OK;
                    return EditAB(bag, a, b);

                case AsoK.REQ_ADVANCE:
                    return Advance(bag, a0, AsoK.REASON_SKIP, a1);

                case AsoK.REQ_STOP:
                    if (bi[AsoK.I_PHASE] == AsoK.PHASE_IDLE && bi[AsoK.I_MEDIA_ID] == 0 && bi[AsoK.I_QPLAYING_ID] == 0) return AsoK.RES_OK;
                    EditStop(bag);
                    return AsoK.RES_OK;

                case AsoK.REQ_RELOAD_ALL:
                    EditReloadAll(bag);
                    return AsoK.RES_OK;

                case AsoK.REQ_SET_LOCKED:
                    if ((a0 != 0) == ((flags & AsoK.F_LOCKED) != 0)) return AsoK.RES_OK;
                    bi[AsoK.I_FLAGS] = a0 != 0 ? flags | AsoK.F_LOCKED : flags & ~AsoK.F_LOCKED;
                    Touch(bag);
                    return AsoK.RES_OK;

                case AsoK.REQ_GRANT:
                    return Grant(bag, a0, a1 != 0);

                case AsoK.REQ_SET_VIDEO_MODE:
                    int mode = flags & ~(AsoK.F_STEREO_MASK | AsoK.F_STEREO_FULL | AsoK.F_PROJECTION_MASK);
                    mode |= (a1 & 7) << AsoK.F_STEREO_SHIFT;
                    if ((a1 & 8) != 0) mode |= AsoK.F_STEREO_FULL;
                    mode |= a2 << AsoK.F_PROJECTION_SHIFT;
                    return SetFlags(bag, mode);

                case AsoK.REQ_SET_BACKEND_HINT:
                    return SetFlags(bag, (flags & ~AsoK.F_BACKEND_HINT_MASK) | (a1 << AsoK.F_BACKEND_HINT_SHIFT));

                case AsoK.REQ_ADD_SUBTITLE:
                    return AddSubtitle(bag, callerId, (VRCUrl)ao[o0], Cap((string)ao[o0 + 1], AsoK.LANG_MAX));

                case AsoK.REQ_REMOVE_SUBTITLE:
                    return RemoveSubtitle(bag, a1, a2);

                case AsoK.REQ_SET_TITLE:
                    string title = Title(ao[o0]);
                    if (queuedTitle)
                    {
                        result = AsoQueue.SetTitle(bag, a1, title);
                        if (result == AsoK.RES_OK) TouchQueue(bag);
                        return result;
                    }
                    string[] bs = (string[])bag[AsoK.BAG_S];
                    if (title == bs[AsoK.S_TITLE]) return AsoK.RES_OK;
                    bs[AsoK.S_TITLE] = title;
                    Touch(bag);
                    return AsoK.RES_OK;

                default:
                    return AsoK.RES_INVALID;
            }
        }

        private static bool CarriesMediaId(int kind)
        {
            switch (kind)
            {
                case AsoK.REQ_PLAY_URL:
                case AsoK.REQ_PLAY_ENTRY:
                case AsoK.REQ_PLAY_TRACK:
                case AsoK.REQ_SET_PAUSED:
                case AsoK.REQ_SEEK:
                case AsoK.REQ_SET_SPEED:
                case AsoK.REQ_SET_AB:
                case AsoK.REQ_STOP:
                case AsoK.REQ_RELOAD_ALL:
                case AsoK.REQ_SET_VIDEO_MODE:
                case AsoK.REQ_SET_BACKEND_HINT:
                case AsoK.REQ_ADD_SUBTITLE:
                case AsoK.REQ_REMOVE_SUBTITLE:
                case AsoK.REQ_SET_TITLE:
                    return true;
                default:
                    return false;
            }
        }

        private static int PlayEntry(object[] bag, int id)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int at = AsoQueue.IndexOf(bag, id);
            if (at >= 0)
            {
                // The playing entry restarts in place; any other entry takes the mark.
                bool current = bi[AsoK.I_QPLAYING_ID] == id && bi[AsoK.I_ENTRY_ID] == id;
                LeaveCurrent(bag, false, current);
                bi[AsoK.I_HIST_CURSOR] = -1;
                if (!current)
                {
                    bi[AsoK.I_QPLAYING_ID] = id;
                    TouchQueue(bag);
                    at = AsoQueue.IndexOf(bag, id);
                }
                StartMedia(bag, AsoK.ENTRY_FROM_QUEUE, at, UrlStart(((VRCUrl[])bag[AsoK.BAG_Q_MAIN])[at]));
                return AsoK.RES_OK;
            }
            int[] ids = (int[])bag[AsoK.BAG_H_ID];
            at = -1;
            for (int i = 0; ids != null && i < ids.Length && at < 0; i++)
            {
                if (ids[i] == id) at = i;
            }
            if (at < 0) return AsoK.RES_STALE;
            // Read before LeaveCurrent: its push moves the history and may evict this entry.
            VRCUrl main = ((VRCUrl[])bag[AsoK.BAG_H_MAIN])[at];
            VRCUrl alt = ((VRCUrl[])bag[AsoK.BAG_H_ALT])[at];
            string title = ((string[])bag[AsoK.BAG_H_TITLE])[at];
            int by = ((int[])bag[AsoK.BAG_H_BY])[at];
            int entryFlags = ((byte[])bag[AsoK.BAG_H_FLAGS])[at] & ~AsoK.EF_FAILED;
            VRCUrl sub = ((VRCUrl[])bag[AsoK.BAG_H_SUB])[at];
            string subLang = ((string[])bag[AsoK.BAG_H_SUBLANG])[at];
            LeaveCurrent(bag, false, false);
            bi[AsoK.I_HIST_CURSOR] = -1;
            StartEntry(bag, main, alt, title, id, by, entryFlags, sub, subLang, UrlStart(main), false);
            return AsoK.RES_OK;
        }

        private static int Grant(object[] bag, int playerId, bool granted)
        {
            int[] grants = (int[])bag[AsoK.BAG_GRANTS];
            int count = grants == null ? 0 : grants.Length;
            int at = -1;
            for (int i = 0; i < count && at < 0; i++)
            {
                if (grants[i] == playerId) at = i;
            }
            if (granted == (at >= 0)) return AsoK.RES_OK;
            int[] next;
            if (granted)
            {
                if (AsoRole.RosterIndex(bag, playerId) < 0) return AsoK.RES_STALE;
                if (count >= AsoK.GRANT_MAX) return AsoK.RES_QUEUE_FULL;
                next = new int[count + 1];
                for (int i = 0; i < count; i++) next[i] = grants[i];
                next[count] = playerId;
            }
            else
            {
                next = new int[count - 1];
                for (int i = 0; i < count - 1; i++) next[i] = grants[i < at ? i : i + 1];
            }
            bag[AsoK.BAG_GRANTS] = next;
            Touch(bag);
            return AsoK.RES_OK;
        }

        private static int SetFlags(object[] bag, int flags)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (flags == bi[AsoK.I_FLAGS]) return AsoK.RES_OK;
            bi[AsoK.I_FLAGS] = flags;
            Touch(bag);
            return AsoK.RES_OK;
        }

        private static int AddSubtitle(object[] bag, int callerId, VRCUrl url, string lang)
        {
            VRCUrl[] urls = (VRCUrl[])bag[AsoK.BAG_SUB_URL];
            string[] langs = (string[])bag[AsoK.BAG_SUB_LANG];
            int[] by = (int[])bag[AsoK.BAG_SUB_BY];
            int count = urls == null ? 0 : urls.Length;
            string text = UrlText(url);
            for (int i = 0; i < count; i++)
            {
                if (UrlText(urls[i]) == text) return AsoK.RES_DUPLICATE;
            }
            if (count >= AsoK.SUB_URL_MAX) return AsoK.RES_QUEUE_FULL;
            VRCUrl[] nextUrls = new VRCUrl[count + 1];
            string[] nextLangs = new string[count + 1];
            int[] nextBy = new int[count + 1];
            for (int i = 0; i < count; i++)
            {
                nextUrls[i] = urls[i];
                nextLangs[i] = langs[i];
                nextBy[i] = by[i];
            }
            nextUrls[count] = url;
            nextLangs[count] = lang;
            nextBy[count] = callerId;
            bag[AsoK.BAG_SUB_URL] = nextUrls;
            bag[AsoK.BAG_SUB_LANG] = nextLangs;
            bag[AsoK.BAG_SUB_BY] = nextBy;
            Touch(bag);
            return AsoK.RES_OK;
        }

        private static int RemoveSubtitle(object[] bag, int index, int urlHash)
        {
            VRCUrl[] urls = (VRCUrl[])bag[AsoK.BAG_SUB_URL];
            string[] langs = (string[])bag[AsoK.BAG_SUB_LANG];
            int[] by = (int[])bag[AsoK.BAG_SUB_BY];
            int count = urls == null ? 0 : urls.Length;
            if (index < 0 || index >= count || AsoUrl.Hash(UrlText(urls[index])) != urlHash) return AsoK.RES_STALE;
            VRCUrl[] nextUrls = new VRCUrl[count - 1];
            string[] nextLangs = new string[count - 1];
            int[] nextBy = new int[count - 1];
            for (int i = 0; i < count - 1; i++)
            {
                int from = i < index ? i : i + 1;
                nextUrls[i] = urls[from];
                nextLangs[i] = langs[from];
                nextBy[i] = by[from];
            }
            bag[AsoK.BAG_SUB_URL] = nextUrls;
            bag[AsoK.BAG_SUB_LANG] = nextLangs;
            bag[AsoK.BAG_SUB_BY] = nextBy;
            Touch(bag);
            return AsoK.RES_OK;
        }

        public static void StartMedia(object[] bag, int entrySource, int index, double startOffset)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (index < 0) return;
            switch (entrySource)
            {
                case AsoK.ENTRY_FROM_ARGS:
                    if (index >= AsoK.STAGE_CAP) return;
                    int[] st = (int[])bag[AsoK.BAG_STAGE_I];
                    object[] so = (object[])bag[AsoK.BAG_STAGE_O];
                    StartEntry(bag, (VRCUrl)so[index * AsoK.SO_STRIDE], (VRCUrl)so[index * AsoK.SO_STRIDE + 1], "", 0,
                               st[index * AsoK.ST_STRIDE + AsoK.ST_CALLER],
                               st[index * AsoK.ST_STRIDE + AsoK.ST_ARG + 1] & AsoK.EF_REQUEST_MASK, null, "", startOffset, false);
                    break;

                case AsoK.ENTRY_FROM_QUEUE:
                    StartStored(bag, AsoK.BAG_Q_ID, index, startOffset);
                    break;

                case AsoK.ENTRY_FROM_HISTORY:
                    StartStored(bag, AsoK.BAG_H_ID, index, startOffset);
                    break;

                case AsoK.ENTRY_FROM_PLAYLIST:
                    int list = bi[AsoK.I_LIST_INDEX];
                    if (index >= TrackCount(bag, list)) return;
                    object[] content = (object[])bag[AsoK.BAG_CONTENT];
                    int track = ((int[])content[AsoK.CT_LIST_START])[list] + index;
                    bi[AsoK.I_TRACK_INDEX] = index;
                    StartEntry(bag, ((VRCUrl[])content[AsoK.CT_TRACK_MAIN])[track], ((VRCUrl[])content[AsoK.CT_TRACK_ALT])[track],
                               ((string[])content[AsoK.CT_TRACK_TITLE])[track], AsoQueue.PlaylistEntryId(list, index), -1,
                               ((byte[])content[AsoK.CT_TRACK_FLAGS])[track] | AsoK.EF_PLAYLIST, null, "", startOffset, false);
                    PlaylistSubtitles(bag, content, track);
                    break;

                case AsoK.ENTRY_CURRENT:
                    VRCUrl[] urls = (VRCUrl[])bag[AsoK.BAG_U];
                    int flags = bi[AsoK.I_FLAGS];
                    int entryFlags = ((flags & AsoK.F_BACKEND_HINT_MASK) >> AsoK.F_BACKEND_HINT_SHIFT) << AsoK.EF_BACKEND_SHIFT;
                    if ((flags & AsoK.F_LIVE_HINT) != 0) entryFlags |= AsoK.EF_LIVE;
                    StartEntry(bag, urls[AsoK.U_MAIN], urls[AsoK.U_ALT], ((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE],
                               bi[AsoK.I_ENTRY_ID], bi[AsoK.I_ADDED_BY], entryFlags, null, "", startOffset, true);
                    break;
            }
        }

        // The queue and the history hold the same eight arrays in the same order, starting at their id array.
        private static void StartStored(object[] bag, int idArray, int index, double startOffset)
        {
            int[] ids = (int[])bag[idArray];
            if (ids == null || index >= ids.Length) return;
            int off = idArray - AsoK.BAG_Q_ID;
            StartEntry(bag, ((VRCUrl[])bag[AsoK.BAG_Q_MAIN + off])[index], ((VRCUrl[])bag[AsoK.BAG_Q_ALT + off])[index],
                       ((string[])bag[AsoK.BAG_Q_TITLE + off])[index], ids[index], ((int[])bag[AsoK.BAG_Q_BY + off])[index],
                       ((byte[])bag[AsoK.BAG_Q_FLAGS + off])[index] & ~AsoK.EF_FAILED,
                       ((VRCUrl[])bag[AsoK.BAG_Q_SUB + off])[index], ((string[])bag[AsoK.BAG_Q_SUBLANG + off])[index], startOffset, false);
        }

        private static void StartEntry(object[] bag, VRCUrl main, VRCUrl alt, string title, int entryId, int addedBy, int entryFlags,
                                       VRCUrl sub, string subLang, double startOffset, bool keepSubtitles)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            VRCUrl[] urls = (VRCUrl[])bag[AsoK.BAG_U];
            bi[AsoK.I_MEDIA_ID] = AsoRole.NewStamp(bag, AsoK.STAMP_MEDIA);
            urls[AsoK.U_MAIN] = main == null ? VRCUrl.Empty : main;
            urls[AsoK.U_ALT] = alt == null ? VRCUrl.Empty : alt;
            ((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE] = title == null ? "" : title;
            bi[AsoK.I_ENTRY_ID] = entryId;
            bi[AsoK.I_ADDED_BY] = addedBy;

            bool live = (entryFlags & AsoK.EF_LIVE) != 0 || AsoUrl.IsLiveScheme(UrlText(main));
            int hint = (entryFlags & AsoK.EF_BACKEND_MASK) >> AsoK.EF_BACKEND_SHIFT;
            if (hint > AsoK.BACKEND_AVPRO) hint = AsoK.BACKEND_AUTO;
            int flags = bi[AsoK.I_FLAGS] & ~(AsoK.F_LIVE_HINT | AsoK.F_BACKEND_HINT_MASK | AsoK.F_PAUSED | AsoK.F_START_PENDING);
            flags |= hint << AsoK.F_BACKEND_HINT_SHIFT;
            flags |= live ? AsoK.F_LIVE_HINT : AsoK.F_START_PENDING;
            bi[AsoK.I_FLAGS] = flags;
            bd[AsoK.D_DURATION] = live ? -1.0 : 0.0;
            bi[AsoK.I_DURATION_SRC] = live ? AsoK.SRC_HINT : AsoK.SRC_NONE;
            bd[AsoK.D_AB_START] = 0.0;
            bd[AsoK.D_AB_END] = 0.0;
            bi[AsoK.I_FAIL_REASON] = AsoK.FAIL_NONE;

            if (!keepSubtitles)
            {
                bool has = UrlText(sub).Length > 0;
                VRCUrl[] subUrls = new VRCUrl[has ? 1 : 0];
                string[] subLangs = new string[has ? 1 : 0];
                int[] subBy = new int[has ? 1 : 0];
                if (has)
                {
                    subUrls[0] = sub;
                    subLangs[0] = subLang == null ? "" : subLang;
                    subBy[0] = addedBy;
                }
                bag[AsoK.BAG_SUB_URL] = subUrls;
                bag[AsoK.BAG_SUB_LANG] = subLangs;
                bag[AsoK.BAG_SUB_BY] = subBy;
            }

            bd[AsoK.D_ANCHOR_MEDIA] = startOffset > 0.0 ? startOffset : 0.0;
            bd[AsoK.D_ANCHOR_SERVER] = bd[AsoK.D_NOW_SERVER];
            bd[AsoK.D_START_DELAY] = live ? 0.0 : cd[AsoK.CD_START_MAX_WAIT];
            bi[AsoK.I_PHASE] = live ? AsoK.PHASE_PLAYING : AsoK.PHASE_LOADING;

            AsoGate.ClearTallies(bag);
            bd[AsoK.D_LOAD_START_LOCAL] = bd[AsoK.D_NOW_LOCAL];
            bd[AsoK.D_EMPTY_SINCE] = bd[AsoK.D_NOW_LOCAL];
            Disc(bag);
            Touch(bag);
        }

        private static void PlaylistSubtitles(object[] bag, object[] content, int track)
        {
            int[] starts = (int[])content[AsoK.CT_SUB_START];
            VRCUrl[] urls = (VRCUrl[])content[AsoK.CT_SUB_URL];
            string[] langs = (string[])content[AsoK.CT_SUB_LANG];
            if (starts == null || urls == null || track + 1 >= starts.Length) return;
            int count = 0;
            for (int i = starts[track]; i < starts[track + 1] && count < AsoK.SUB_URL_MAX; i++)
            {
                if (UrlText(urls[i]).Length > 0) count++;
            }
            if (count == 0) return;
            VRCUrl[] subUrls = new VRCUrl[count];
            string[] subLangs = new string[count];
            int[] subBy = new int[count];
            int n = 0;
            for (int i = starts[track]; n < count; i++)
            {
                if (UrlText(urls[i]).Length == 0) continue;
                subUrls[n] = urls[i];
                subLangs[n] = langs == null || langs[i] == null ? "" : langs[i];
                subBy[n] = -1;
                n++;
            }
            bag[AsoK.BAG_SUB_URL] = subUrls;
            bag[AsoK.BAG_SUB_LANG] = subLangs;
            bag[AsoK.BAG_SUB_BY] = subBy;
        }

        public static void PullInStart(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            if ((bi[AsoK.I_FLAGS] & AsoK.F_START_PENDING) == 0) return;
            if (-AsoSync.Elapsed(bag) > cd[AsoK.CD_READY_GRACE])
            {
                bd[AsoK.D_ANCHOR_SERVER] = bd[AsoK.D_NOW_SERVER];
                bd[AsoK.D_START_DELAY] = cd[AsoK.CD_READY_GRACE];
                Disc(bag);
            }
            bi[AsoK.I_FLAGS] &= ~AsoK.F_START_PENDING;
            bi[AsoK.I_PHASE] = AsoK.PHASE_PLAYING;
            Touch(bag);
        }

        public static void ExtendStart(object[] bag)
        {
            double[] bd = (double[])bag[AsoK.BAG_D];
            // discSeq stays: nobody should be playing yet, and a client that is returns to its hold.
            bd[AsoK.D_ANCHOR_SERVER] = bd[AsoK.D_NOW_SERVER];
            bd[AsoK.D_START_DELAY] = ((double[])bag[AsoK.BAG_CFG_D])[AsoK.CD_START_MAX_WAIT];
            Touch(bag);
        }

        // With every viewer away nobody can load, so the start gets no deadline: one write instead of one every few seconds.
        public static void HoldStart(object[] bag)
        {
            double[] bd = (double[])bag[AsoK.BAG_D];
            bd[AsoK.D_ANCHOR_SERVER] = bd[AsoK.D_NOW_SERVER];
            bd[AsoK.D_START_DELAY] = START_HELD;
            Touch(bag);
        }

        public static bool StartHeld(object[] bag)
        {
            return ((double[])bag[AsoK.BAG_D])[AsoK.D_START_DELAY] >= START_HELD / 2.0;
        }

        public static void Reanchor(object[] bag)
        {
            double[] bd = (double[])bag[AsoK.BAG_D];
            double remaining = Remaining(bag);
            if (bd[AsoK.D_DURATION] != -1.0) bd[AsoK.D_ANCHOR_MEDIA] = AsoSync.SharedTarget(bag);
            bd[AsoK.D_ANCHOR_SERVER] = bd[AsoK.D_NOW_SERVER];
            bd[AsoK.D_START_DELAY] = remaining;
            Touch(bag);
        }

        public static void EditSeek(object[] bag, double p)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double lead = ((double[])bag[AsoK.BAG_CFG_D])[AsoK.CD_DISC_LEAD];
            double duration = bd[AsoK.D_DURATION];
            if (duration > 0.0 && p > duration - 1.0) p = duration - 1.0;
            if (!(p > 0.0)) p = 0.0;
            // Fold leaves a position before A where it is, but the anchor must lie inside the range.
            if (bd[AsoK.D_AB_END] > bd[AsoK.D_AB_START] && p < bd[AsoK.D_AB_START]) p = bd[AsoK.D_AB_START];
            double remaining = Remaining(bag);
            bool held = (bi[AsoK.I_FLAGS] & (AsoK.F_PAUSED | AsoK.F_START_PENDING)) != 0;
            bd[AsoK.D_ANCHOR_MEDIA] = AsoSync.Fold(bag, p);
            bd[AsoK.D_ANCHOR_SERVER] = bd[AsoK.D_NOW_SERVER];
            bd[AsoK.D_START_DELAY] = held ? remaining : lead;
            if (bi[AsoK.I_PHASE] == AsoK.PHASE_ENDED)
            {
                bi[AsoK.I_PHASE] = AsoK.PHASE_PLAYING;
                bi[AsoK.I_FLAGS] &= ~AsoK.F_PAUSED;
                bd[AsoK.D_START_DELAY] = lead;
                Replay(bag);
            }
            Disc(bag);
            Touch(bag);
        }

        public static void EditPause(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            if (bd[AsoK.D_DURATION] != -1.0)
            {
                bd[AsoK.D_ANCHOR_MEDIA] = AsoSync.SharedTarget(bag);
                bd[AsoK.D_ANCHOR_SERVER] = bd[AsoK.D_NOW_SERVER];
                bd[AsoK.D_START_DELAY] = 0.0;
            }
            bi[AsoK.I_FLAGS] |= AsoK.F_PAUSED;
            Disc(bag);
            Touch(bag);
        }

        public static void EditResume(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            if (bi[AsoK.I_PHASE] == AsoK.PHASE_ENDED)
            {
                bd[AsoK.D_ANCHOR_MEDIA] = bd[AsoK.D_AB_END] > bd[AsoK.D_AB_START] ? bd[AsoK.D_AB_START] : 0.0;
                bi[AsoK.I_PHASE] = AsoK.PHASE_PLAYING;
                Replay(bag);
            }
            else if ((bi[AsoK.I_FLAGS] & AsoK.F_PAUSED) != 0)
            {
                // A failure during the pause is no reason to skip: every client that gave up tries again.
                AsoGate.ForgetFailures(bag);
                Replay(bag);
                RearmClients(bag);
            }
            if (bd[AsoK.D_DURATION] != -1.0)
            {
                bd[AsoK.D_ANCHOR_SERVER] = bd[AsoK.D_NOW_SERVER];
                bd[AsoK.D_START_DELAY] = ((double[])bag[AsoK.BAG_CFG_D])[AsoK.CD_DISC_LEAD];
            }
            bi[AsoK.I_FLAGS] &= ~AsoK.F_PAUSED;
            Disc(bag);
            Touch(bag);
        }

        // The failure rules do not run in ENDED or in a pause, so their times are stale: start a new period.
        private static void Replay(object[] bag)
        {
            double[] bd = (double[])bag[AsoK.BAG_D];
            bd[AsoK.D_LAST_REPORT_CHANGE] = bd[AsoK.D_NOW_LOCAL];
            bd[AsoK.D_EMPTY_SINCE] = AsoK.NO_TIME;
            AsoGate.TrackReady(bag);
        }

        public static void EditSpeed(object[] bag, double r)
        {
            Reanchor(bag);
            ((double[])bag[AsoK.BAG_D])[AsoK.D_SPEED] = AsoNum.ToFloatSat(r);
            HoldForReload(bag);
            Disc(bag);
        }

        // A backend that takes a new speed only while it loads makes everyone load again: the room waits at the anchor as at a start.
        private static void HoldForReload(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            bool running = bi[AsoK.I_PHASE] == AsoK.PHASE_LOADING || bi[AsoK.I_PHASE] == AsoK.PHASE_PLAYING;
            if ((bi[AsoK.I_SAMPLE_FLAGS] & AsoK.SAMPLE_SPEED_FIXED) == 0 || !running || (bi[AsoK.I_FLAGS] & AsoK.F_PAUSED) != 0) return;
            AsoGate.ForgetReady(bag);
            bi[AsoK.I_PHASE] = AsoK.PHASE_LOADING;
            bi[AsoK.I_FLAGS] |= AsoK.F_START_PENDING;
            bd[AsoK.D_START_DELAY] = ((double[])bag[AsoK.BAG_CFG_D])[AsoK.CD_START_MAX_WAIT];
        }

        public static void EditRepeat(object[] bag, int mode)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
#if !COMPILER_UDONSHARP
            if (!AsoMut.Off(bag, AsoMut.REANCHOR_ON_LOOP_EDIT))
#endif
            Reanchor(bag);
            bi[AsoK.I_FLAGS] = (bi[AsoK.I_FLAGS] & ~AsoK.F_REPEAT_MASK) | ((mode << AsoK.F_REPEAT_SHIFT) & AsoK.F_REPEAT_MASK);
            Disc(bag);
        }

        public static void EditShuffle(object[] bag, bool on)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            Reanchor(bag);
            if (on)
            {
                bi[AsoK.I_FLAGS] |= AsoK.F_SHUFFLE;
                DrawShuffle(bag, bi[AsoK.I_TRACK_INDEX]);
            }
            else
            {
                bi[AsoK.I_FLAGS] &= ~AsoK.F_SHUFFLE;
            }
        }

        // A round ends where it began, so it has to begin at the track on screen or the tracks before that one never play.
        private static void DrawShuffle(object[] bag, int track)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            bi[AsoK.I_SHUFFLE_SEED] = AsoShuffle.SeedAt(TrackCount(bag, bi[AsoK.I_LIST_INDEX]), track, AsoNum.NextRandom(bi));
        }

        public static int EditAB(object[] bag, double a, double b)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            bool range = b > a;
            if (range && bd[AsoK.D_DURATION] > 0.0 && b > bd[AsoK.D_DURATION]) b = bd[AsoK.D_DURATION];
            // The bounds are synced as float: use the rounded values, so the anchor is inside the range for every client.
            a = AsoNum.ToFloatSat(a);
            b = AsoNum.ToFloatSat(b);
            if (range && b - a < cd[AsoK.CD_AB_MIN]) return AsoK.RES_INVALID;
            // Fold under the old loop and read the position before the range changes.
#if !COMPILER_UDONSHARP
            if (!AsoMut.Off(bag, AsoMut.REANCHOR_ON_LOOP_EDIT))
#endif
            Reanchor(bag);
            double p = bd[AsoK.D_ANCHOR_MEDIA];
            double remaining = bd[AsoK.D_START_DELAY];
            bd[AsoK.D_AB_START] = range ? a : 0.0;
            bd[AsoK.D_AB_END] = range ? b : 0.0;
            if (range && (p < a || p >= b))
            {
                double lead = cd[AsoK.CD_DISC_LEAD];
                bd[AsoK.D_ANCHOR_MEDIA] = a;
                bd[AsoK.D_ANCHOR_SERVER] = bd[AsoK.D_NOW_SERVER];
                bd[AsoK.D_START_DELAY] = (bi[AsoK.I_FLAGS] & AsoK.F_PAUSED) != 0 ? 0.0 : (remaining > lead ? remaining : lead);
            }
            Disc(bag);
            return AsoK.RES_OK;
        }

        public static void EditStop(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            VRCUrl[] urls = (VRCUrl[])bag[AsoK.BAG_U];
            LeaveCurrent(bag, false, false);
            // A mark that names another entry is cleared, so that entry waits again.
            if (bi[AsoK.I_QPLAYING_ID] != 0)
            {
                bi[AsoK.I_QPLAYING_ID] = 0;
                TouchQueue(bag);
            }
            bi[AsoK.I_PHASE] = AsoK.PHASE_IDLE;
            bi[AsoK.I_MEDIA_ID] = 0;
            urls[AsoK.U_MAIN] = VRCUrl.Empty;
            urls[AsoK.U_ALT] = VRCUrl.Empty;
            ((string[])bag[AsoK.BAG_S])[AsoK.S_TITLE] = "";
            bi[AsoK.I_ENTRY_ID] = 0;
            bi[AsoK.I_ADDED_BY] = -1;
            bag[AsoK.BAG_SUB_URL] = new VRCUrl[0];
            bag[AsoK.BAG_SUB_LANG] = new string[0];
            bag[AsoK.BAG_SUB_BY] = new int[0];
            bi[AsoK.I_FLAGS] &= ~(AsoK.F_PAUSED | AsoK.F_START_PENDING | AsoK.F_LIVE_HINT | AsoK.F_BACKEND_HINT_MASK);
            bd[AsoK.D_DURATION] = 0.0;
            bi[AsoK.I_DURATION_SRC] = AsoK.SRC_NONE;
            bd[AsoK.D_AB_START] = 0.0;
            bd[AsoK.D_AB_END] = 0.0;
            bi[AsoK.I_FAIL_REASON] = AsoK.FAIL_NONE;
            bi[AsoK.I_HIST_CURSOR] = -1;
            Disc(bag);
            Touch(bag);
        }

        // Every client forgets its failed links and its used attempts.
        private static void RearmClients(object[] bag)
        {
            ((int[])bag[AsoK.BAG_I])[AsoK.I_RELOAD_SEQ] = AsoRole.NewStamp(bag, AsoK.STAMP_RELOAD);
        }

        public static void EditReloadAll(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            RearmClients(bag);
            Touch(bag);
            bool over = bi[AsoK.I_PHASE] == AsoK.PHASE_ENDED || bi[AsoK.I_PHASE] == AsoK.PHASE_FAILED;
            if (over && UrlText(((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN]).Length > 0) StartMedia(bag, AsoK.ENTRY_CURRENT, 0, 0.0);
        }

        public static void Autoplay(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int[] ci = (int[])bag[AsoK.BAG_CFG_I];
            if (bi[AsoK.I_PHASE] != AsoK.PHASE_IDLE) return;
            if (ci[AsoK.CI_AUTOPLAY] == AUTOPLAY_URL)
            {
                VRCUrl[] urls = (VRCUrl[])bag[AsoK.BAG_CFG_URL];
                if (urls == null || UrlText(urls[0]).Length == 0) return;
                StartEntry(bag, urls[0], urls[1], "", 0, -1, 0, null, "", UrlStart(urls[0]), false);
            }
            else if (ci[AsoK.CI_AUTOPLAY] == AUTOPLAY_LIST)
            {
                int list = ci[AsoK.CI_AUTOPLAY_LIST];
                int count = TrackCount(bag, list);
                if (count <= 0) return;
                if ((bi[AsoK.I_FLAGS] & AsoK.F_SHUFFLE) != 0) bi[AsoK.I_SHUFFLE_SEED] = AsoNum.NextRandom(bi);
                int track = (bi[AsoK.I_FLAGS] & AsoK.F_SHUFFLE) != 0 ? AsoShuffle.First(count, bi[AsoK.I_SHUFFLE_SEED]) : 0;
                if (track < 0 || track >= count) track = 0;
                bi[AsoK.I_LIST_INDEX] = list;
                StartMedia(bag, AsoK.ENTRY_FROM_PLAYLIST, track, TrackStart(bag, list, track));
            }
        }

        public static int Advance(object[] bag, int expectMediaId, int reason, int direction)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (bi[AsoK.I_MEDIA_ID] != expectMediaId
#if !COMPILER_UDONSHARP
                && !AsoMut.Off(bag, AsoMut.EXPECT_MEDIA_ID)
#endif
                ) return AsoK.RES_STALE;
            if (direction < 0 && !HasEarlier(bag)) return AsoK.RES_UNSUPPORTED;
            bool failed = reason == AsoK.REASON_FAIL;
            if (direction < 0 && WillPush(bi)) return PreviousAfterPush(bag, failed);
            int failClass = failed ? CommonFailClass(bag) : AsoK.FAIL_NONE;
            bool hadMedia = bi[AsoK.I_MEDIA_ID] != 0;
            bool again = reason == AsoK.REASON_END && direction > 0 && PlaysAgain(bag);
            bool queued = bi[AsoK.I_QPLAYING_ID] != 0 && bi[AsoK.I_QPLAYING_ID] == bi[AsoK.I_ENTRY_ID];
            if (again && !queued && AsoQueue.FirstWaiting(bag) < 0)
            {
                bi[AsoK.I_FAIL_STREAK] = 0;
                StartMedia(bag, AsoK.ENTRY_CURRENT, 0, UrlStart(((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN]));
                LogAdvance(bag, false, direction);
                return AsoK.RES_OK;
            }
            LeaveCurrent(bag, failed, again && queued);
            if (again && queued)
            {
                AsoQueue.RequeueMarked(bag);
                TouchQueue(bag);
            }
            bi[AsoK.I_FAIL_STREAK] = failed ? bi[AsoK.I_FAIL_STREAK] + 1 : 0;
            int next = PickNext(bag, direction);
            if (next == PICK_NONE)
            {
                int stopped = failed ? AsoK.PHASE_FAILED : AsoK.PHASE_ENDED;
                // The media id stays, so expectMediaId does not stop a second advance at the end: it must change nothing.
                if ((!hadMedia || bi[AsoK.I_PHASE] == stopped) && bi[AsoK.I_FAIL_REASON] == failClass
                    && (bi[AsoK.I_FLAGS] & (AsoK.F_PAUSED | AsoK.F_START_PENDING)) == 0)
                {
                    return AsoK.RES_OK;
                }
                // The anchor stays: clients keep their last frame.
                if (hadMedia) bi[AsoK.I_PHASE] = stopped;
                bi[AsoK.I_FAIL_REASON] = failClass;
                bi[AsoK.I_FLAGS] &= ~(AsoK.F_PAUSED | AsoK.F_START_PENDING);
                Disc(bag);
                Touch(bag);
                return AsoK.RES_OK;
            }
            int source = next >> PICK_SHIFT;
            int index = next & PICK_MASK;
            double offset = 0.0;
            if (source == AsoK.ENTRY_FROM_QUEUE) offset = UrlStart(((VRCUrl[])bag[AsoK.BAG_Q_MAIN])[index]);
            else if (source == AsoK.ENTRY_FROM_PLAYLIST) offset = TrackStart(bag, bi[AsoK.I_LIST_INDEX], index);
            StartMedia(bag, source, index, offset);
            LogAdvance(bag, failed, direction);
            return AsoK.RES_OK;
        }

        // Repeat all without a playlist, for media that played to its end. The history goes forward first when the room went back in it.
        private static bool PlaysAgain(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            return (bi[AsoK.I_FLAGS] & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT == AsoK.REPEAT_ALL
                && (bi[AsoK.I_PHASE] == AsoK.PHASE_LOADING || bi[AsoK.I_PHASE] == AsoK.PHASE_PLAYING)
                && ((double[])bag[AsoK.BAG_D])[AsoK.D_DURATION] != -1.0
                && bi[AsoK.I_HIST_CURSOR] <= 0 && TrackCount(bag, bi[AsoK.I_LIST_INDEX]) == 0;
        }

        public static void LeaveCurrent(object[] bag, bool failed, bool keepQueueMark)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (WillPush(bi))
            {
                AsoQueue.PushHistory(bag, failed);
                bi[AsoK.I_HLAST_MEDIA_ID] = bi[AsoK.I_MEDIA_ID];
                TouchHistory(bag);
            }
            // Keep a mark that names another entry: the queue says it was started, but this core never played it.
            int marked = bi[AsoK.I_QPLAYING_ID];
            if (!keepQueueMark && marked != 0 && (marked == bi[AsoK.I_ENTRY_ID]
#if !COMPILER_UDONSHARP
                || AsoMut.Off(bag, AsoMut.PLAYING_MARK)
#endif
                ))
            {
                AsoQueue.RemoveMarked(bag);
                TouchQueue(bag);
            }
        }

        private static bool WillPush(int[] bi)
        {
            int phase = bi[AsoK.I_PHASE];
            return bi[AsoK.I_MEDIA_ID] != 0 && (phase == AsoK.PHASE_LOADING || phase == AsoK.PHASE_PLAYING)
                   && bi[AsoK.I_HIST_CURSOR] < 0 && bi[AsoK.I_HLAST_MEDIA_ID] != bi[AsoK.I_MEDIA_ID];
        }

        private static int HistoryCount(object[] bag)
        {
            int[] ids = (int[])bag[AsoK.BAG_H_ID];
            return ids == null ? 0 : ids.Length;
        }

        private static bool HasEarlier(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            // The newest history entry precedes media that is still to be pushed.
            if (WillPush(bi)) return HistoryCount(bag) > 0;
            return EarlierIndex(bi) < HistoryCount(bag);
        }

        private static int EarlierIndex(int[] bi)
        {
            if (bi[AsoK.I_HIST_CURSOR] >= 0) return bi[AsoK.I_HIST_CURSOR] + 1;
            return bi[AsoK.I_HLAST_MEDIA_ID] == bi[AsoK.I_MEDIA_ID] ? 1 : 0;
        }

        // LeaveCurrent's push may evict the entry to play, so it is read first. The cursor then points at it, or at the oldest entry if it is gone.
        private static int PreviousAfterPush(object[] bag, bool failed)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int id = ((int[])bag[AsoK.BAG_H_ID])[0];
            VRCUrl main = ((VRCUrl[])bag[AsoK.BAG_H_MAIN])[0];
            VRCUrl alt = ((VRCUrl[])bag[AsoK.BAG_H_ALT])[0];
            string title = ((string[])bag[AsoK.BAG_H_TITLE])[0];
            int by = ((int[])bag[AsoK.BAG_H_BY])[0];
            int entryFlags = ((byte[])bag[AsoK.BAG_H_FLAGS])[0] & ~AsoK.EF_FAILED;
            VRCUrl sub = ((VRCUrl[])bag[AsoK.BAG_H_SUB])[0];
            string subLang = ((string[])bag[AsoK.BAG_H_SUBLANG])[0];
            LeaveCurrent(bag, failed, false);
            bi[AsoK.I_FAIL_STREAK] = failed ? bi[AsoK.I_FAIL_STREAK] + 1 : 0;
            int history = HistoryCount(bag);
            bi[AsoK.I_HIST_CURSOR] = history > 1 ? 1 : history - 1;
            StartEntry(bag, main, alt, title, id, by, entryFlags, sub, subLang, 0.0, false);
            LogAdvance(bag, failed, -1);
            return AsoK.RES_OK;
        }

        private static void LogAdvance(object[] bag, bool failed, int direction)
        {
            AsoKernel.Emit(bag, AsoK.CMD_LOG, AsoK.LOG_INFO, AsoK.LC_MEDIA_ADVANCE, failed ? AsoK.REASON_FAIL : AsoK.REASON_END, direction, null);
        }

        private static int PickNext(object[] bag, int direction)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int history = HistoryCount(bag);
            if (direction < 0)
            {
                int k = EarlierIndex(bi);
                if (k >= history) return PICK_NONE;
                bi[AsoK.I_HIST_CURSOR] = k;
                return (AsoK.ENTRY_FROM_HISTORY << PICK_SHIFT) | k;
            }
            if (bi[AsoK.I_HIST_CURSOR] > 0 && bi[AsoK.I_HIST_CURSOR] - 1 < history)
            {
                bi[AsoK.I_HIST_CURSOR]--;
                return (AsoK.ENTRY_FROM_HISTORY << PICK_SHIFT) | bi[AsoK.I_HIST_CURSOR];
            }
            bi[AsoK.I_HIST_CURSOR] = -1;
            if (bi[AsoK.I_QPLAYING_ID] != 0)
            {
                // A mark that survived LeaveCurrent: that entry becomes the current one.
                int marked = AsoQueue.IndexOf(bag, bi[AsoK.I_QPLAYING_ID]);
                if (marked >= 0) return (AsoK.ENTRY_FROM_QUEUE << PICK_SHIFT) | marked;
                bi[AsoK.I_QPLAYING_ID] = 0;
                TouchQueue(bag);
            }
            int waiting = AsoQueue.FirstWaiting(bag);
            if (waiting >= 0)
            {
                bi[AsoK.I_QPLAYING_ID] = ((int[])bag[AsoK.BAG_Q_ID])[waiting];
                TouchQueue(bag);
                return (AsoK.ENTRY_FROM_QUEUE << PICK_SHIFT) | waiting;
            }
            int list = bi[AsoK.I_LIST_INDEX];
            int count = TrackCount(bag, list);
            if (ListGoesOn(count, bi[AsoK.I_FAIL_STREAK]))
            {
                int track = NextTrack(bi, count);
                if (track >= 0 && track < count)
                {
                    bi[AsoK.I_TRACK_INDEX] = track;
                    return (AsoK.ENTRY_FROM_PLAYLIST << PICK_SHIFT) | track;
                }
            }
            return PICK_NONE;
        }

        private static bool ListGoesOn(int count, int failStreak)
        {
            return failStreak < (count < 5 ? count : 5);
        }

        // Whether a skip after a failure would find something to play. Changes nothing.
        public static bool HasNext(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (bi[AsoK.I_HIST_CURSOR] > 0 && bi[AsoK.I_HIST_CURSOR] - 1 < HistoryCount(bag)) return true;
            int marked = bi[AsoK.I_QPLAYING_ID];
            if (marked != bi[AsoK.I_ENTRY_ID] && AsoQueue.Contains(bag, marked)) return true;
            if (AsoQueue.FirstWaiting(bag) >= 0) return true;
            int count = TrackCount(bag, bi[AsoK.I_LIST_INDEX]);
            if (!ListGoesOn(count, bi[AsoK.I_FAIL_STREAK] + 1)) return false;
            bool repeatAll = (bi[AsoK.I_FLAGS] & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT == AsoK.REPEAT_ALL;
            return AsoShuffle.Next(count, bi[AsoK.I_TRACK_INDEX], (bi[AsoK.I_FLAGS] & AsoK.F_SHUFFLE) != 0, bi[AsoK.I_SHUFFLE_SEED], repeatAll)
                != AsoK.SHUFFLE_END;
        }

        private static int NextTrack(int[] bi, int count)
        {
            int flags = bi[AsoK.I_FLAGS];
            bool shuffle = (flags & AsoK.F_SHUFFLE) != 0;
            bool repeatAll = (flags & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT == AsoK.REPEAT_ALL;
            int current = bi[AsoK.I_TRACK_INDEX];
            int track = AsoShuffle.Next(count, current, shuffle, bi[AsoK.I_SHUFFLE_SEED], repeatAll);
            if (track != AsoK.SHUFFLE_RESEED) return track;
            bi[AsoK.I_SHUFFLE_SEED] = AsoNum.Mix(bi[AsoK.I_SHUFFLE_SEED]);
            track = AsoShuffle.First(count, bi[AsoK.I_SHUFFLE_SEED]);
            if (track == current && count > 1)
            {
                int after = AsoShuffle.Next(count, track, true, bi[AsoK.I_SHUFFLE_SEED], false);
                if (after >= 0)
                {
                    track = after;
                    bi[AsoK.I_SHUFFLE_SEED] = AsoShuffle.SeedAt(count, after, bi[AsoK.I_SHUFFLE_SEED]);
                }
            }
            return track;
        }

        public static int CommonFailClass(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            int[] rs = (int[])bag[AsoK.BAG_ROSTER_I];
            int count = bi[AsoK.I_ROSTER_COUNT];
            int best = AsoK.FAIL_NONE;
            int bestCount = 0;
            for (int c = AsoK.FAIL_RATE_LIMITED; c <= AsoK.FAIL_STREAM_END; c++)
            {
                int n = 0;
                for (int row = 0; row < count; row++)
                {
                    int at = row * AsoK.RS_STRIDE;
                    if (rs[at + AsoK.RS_ID] <= 0 || (rs[at + AsoK.RS_FLAGS] & AsoK.RF_SUSPENDED) != 0) continue;
                    if (rs[at + AsoK.RS_TALLY_STATE] == AsoK.REP_FAILED && rs[at + AsoK.RS_TALLY_VALUE] == c) n++;
                }
                if (n > bestCount)
                {
                    best = c;
                    bestCount = n;
                }
            }
            return best;
        }

        public static void Touch(object[] bag)
        {
            ((int[])bag[AsoK.BAG_I])[AsoK.I_CORE_CHANGED] = AsoK.CH_STAMP | AsoK.CH_SEND;
        }

        public static void TouchQueue(object[] bag)
        {
            ((int[])bag[AsoK.BAG_I])[AsoK.I_QUEUE_CHANGED] = AsoK.CH_STAMP | AsoK.CH_SEND;
        }

        public static void TouchHistory(object[] bag)
        {
            ((int[])bag[AsoK.BAG_I])[AsoK.I_HISTORY_CHANGED] = AsoK.CH_STAMP | AsoK.CH_SEND;
        }

        public static void Disc(object[] bag)
        {
            ((int[])bag[AsoK.BAG_I])[AsoK.I_DISC_SEQ] = AsoRole.NewStamp(bag, AsoK.STAMP_DISC);
            AsoGate.ClearStickyVotes(bag);
            Touch(bag);
        }

        public static void FinishWrites(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            bool core = (bi[AsoK.I_CORE_CHANGED] & AsoK.CH_STAMP) != 0;
            bool queue = (bi[AsoK.I_QUEUE_CHANGED] & AsoK.CH_STAMP) != 0;
            bool history = (bi[AsoK.I_HISTORY_CHANGED] & AsoK.CH_STAMP) != 0;
            if (core) bi[AsoK.I_REV] = AsoRole.NewStamp(bag, AsoK.STAMP_REV);
            if (queue)
            {
                bi[AsoK.I_QREV] = AsoRole.NewStamp(bag, AsoK.STAMP_QREV);
                bi[AsoK.I_QAUTH_ID] = bi[AsoK.I_AUTH_ID];
            }
            if (history)
            {
                bi[AsoK.I_HREV] = AsoRole.NewStamp(bag, AsoK.STAMP_HREV);
                bi[AsoK.I_HAUTH_ID] = bi[AsoK.I_AUTH_ID];
            }
            // After both new stamps exist: each object records the other's stamp. An unrepaired split must stay visible in them.
            if (core && bi[AsoK.I_PAIR_SPLIT] == 0) bi[AsoK.I_QREV_SEEN] = bi[AsoK.I_QREV];
            if (queue && bi[AsoK.I_PAIR_SPLIT] == 0) bi[AsoK.I_REV_SEEN] = bi[AsoK.I_REV];
            // This client's copy is its own: another authority that beats with the older stamps is behind.
            if (core) bi[AsoK.I_APPLIED_REV] = bi[AsoK.I_REV];
            if (queue) bi[AsoK.I_APPLIED_QREV] = bi[AsoK.I_QREV];
            if (history) bi[AsoK.I_APPLIED_HREV] = bi[AsoK.I_HREV];
            bi[AsoK.I_CORE_CHANGED] &= ~AsoK.CH_STAMP;
            bi[AsoK.I_QUEUE_CHANGED] &= ~AsoK.CH_STAMP;
            bi[AsoK.I_HISTORY_CHANGED] &= ~AsoK.CH_STAMP;
        }

        public static void Flush(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double[] cd = (double[])bag[AsoK.BAG_CFG_D];
            if (bi[AsoK.I_ROLE] != AsoK.R_AUTHORITY) return;
            FinishWrites(bag);
            double now = bd[AsoK.D_NOW_LOCAL];
            int mask = bi[AsoK.I_SYNC_MASK];
            bool sent = false;
            double wait = -1.0;

            bool coreChanged = bi[AsoK.I_CORE_CHANGED] != 0;
            bool coreHeld = false;
            if (coreChanged || (mask & AsoK.SYNC_CORE) != 0)
            {
                double hold = bd[AsoK.D_CORE_RETRY_AT] == AsoK.NO_TIME ? 0.0 : bd[AsoK.D_CORE_RETRY_AT] - now;
                if (!coreChanged) hold = Later(hold, Until(bd[AsoK.D_LAST_CORE_SER], cd[AsoK.CD_SYNC_PLEASE_MIN], now));
                if (hold <= 0.0)
                {
                    AsoKernel.Emit(bag, AsoK.CMD_SERIALIZE_CORE, 0, 0, 0, 0.0, null);
                    bi[AsoK.I_REV_OUT] = bi[AsoK.I_REV];
                    bd[AsoK.D_CORE_OUTSTANDING] = now;
                    bd[AsoK.D_LAST_CORE_SER] = now;
                    bd[AsoK.D_CORE_RETRY_AT] = AsoK.NO_TIME;
                    bi[AsoK.I_CORE_CHANGED] = 0;
                    mask &= ~AsoK.SYNC_CORE;
                    sent = true;
                }
                else
                {
                    coreHeld = coreChanged;
                    wait = hold;
                }
            }

            // Never send the queue ahead of the core it refers to, neither while a core is on its way nor while one waits for its retry.
            double behind = coreHeld ? wait : Until(bd[AsoK.D_CORE_OUTSTANDING], CORE_OUTSTANDING_MAX, now);
#if !COMPILER_UDONSHARP
            if (AsoMut.Off(bag, AsoMut.CORE_BEFORE_QUEUE)) behind = 0.0;
#endif

            if (bi[AsoK.I_QUEUE_CHANGED] != 0 || (mask & AsoK.SYNC_QUEUE) != 0)
            {
                double hold = Later(behind, Until(bd[AsoK.D_LAST_QUEUE_SER], cd[AsoK.CD_QUEUE_SER_MIN], now));
                if (hold <= 0.0)
                {
                    AsoKernel.Emit(bag, AsoK.CMD_SERIALIZE_QUEUE, 0, 0, 0, 0.0, null);
                    bi[AsoK.I_QREV_OUT] = bi[AsoK.I_QREV];
                    AsoRequests.OnQueueOut(bag);
                    bd[AsoK.D_LAST_QUEUE_SER] = now;
                    bi[AsoK.I_QUEUE_CHANGED] = 0;
                    mask &= ~AsoK.SYNC_QUEUE;
                    sent = true;
                }
                else if (wait < 0.0 || hold < wait) wait = hold;
            }

            if (bi[AsoK.I_HISTORY_CHANGED] != 0 || (mask & AsoK.SYNC_HISTORY) != 0)
            {
                double hold = Later(behind, Until(bd[AsoK.D_LAST_HIST_SER], cd[AsoK.CD_QUEUE_SER_MIN], now));
                if (hold <= 0.0)
                {
                    AsoKernel.Emit(bag, AsoK.CMD_SERIALIZE_HISTORY, 0, 0, 0, 0.0, null);
                    bi[AsoK.I_HREV_OUT] = bi[AsoK.I_HREV];
                    bd[AsoK.D_LAST_HIST_SER] = now;
                    bi[AsoK.I_HISTORY_CHANGED] = 0;
                    mask &= ~AsoK.SYNC_HISTORY;
                    sent = true;
                }
                else if (wait < 0.0 || hold < wait) wait = hold;
            }

            bi[AsoK.I_SYNC_MASK] = mask;
            if (sent)
            {
                // Announce the new stamps with the first tick at least 1 s after the last beat.
                double soon = now - cd[AsoK.CD_BEAT_INTERVAL] + 1.0;
                if (bd[AsoK.D_LAST_BEAT_SENT] > soon) bd[AsoK.D_LAST_BEAT_SENT] = soon;
            }
            if (wait >= 0.0) ArmFlush(bag, wait + TIMER_PAD);
        }

        private static void ArmFlush(object[] bag, double delay)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double due = bd[AsoK.D_NOW_LOCAL] + delay;
            // Flush runs at the end of every authority step: one timer that is due in time is enough.
            if (bi[AsoK.I_TIMER_ARMED + AsoK.T_FLUSH] != 0 && bd[AsoK.D_TIMER_DUE + AsoK.T_FLUSH] <= due + TIMER_PAD) return;
            AsoKernel.ArmTimer(bag, AsoK.T_FLUSH, delay);
        }

        public static void OnPostSerialize(object[] bag, int which, bool success, int byteCount)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            if (success)
            {
                // Own requests are confirmed only by what has left this client.
                if (which == AsoK.SYNC_CORE)
                {
                    bd[AsoK.D_CORE_OUTSTANDING] = AsoK.NO_TIME;
                    bi[AsoK.I_REV_SENT] = bi[AsoK.I_REV_OUT];
                }
                else if (which == AsoK.SYNC_QUEUE)
                {
                    bi[AsoK.I_QREV_SENT] = bi[AsoK.I_QREV_OUT];
                    AsoRequests.OnQueueSent(bag, true);
                }
                else if (which == AsoK.SYNC_HISTORY) bi[AsoK.I_HREV_SENT] = bi[AsoK.I_HREV_OUT];
            }
            else
            {
                // A failed core stays outstanding, so the queue waits for its retry.
                if (which == AsoK.SYNC_CORE)
                {
                    Touch(bag);
                    bd[AsoK.D_CORE_RETRY_AT] = bd[AsoK.D_NOW_LOCAL] + CORE_RETRY;
                }
                else if (which == AsoK.SYNC_QUEUE)
                {
                    TouchQueue(bag);
                    AsoRequests.OnQueueSent(bag, false);
                }
                else if (which == AsoK.SYNC_HISTORY) TouchHistory(bag);
                AsoKernel.ArmTimer(bag, AsoK.T_FLUSH, CORE_RETRY + TIMER_PAD);
            }
            AsoKernel.Emit(bag, AsoK.CMD_LOG, AsoK.LOG_INFO, AsoK.LC_NET_BYTES, byteCount, which, null);
        }

        private static double Remaining(object[] bag)
        {
            double before = -AsoSync.Elapsed(bag);
            return before > 0.0 ? before : 0.0;
        }

        // Seconds until `interval` has passed since `last`; 0 or less when it has, or when `last` is not set.
        private static double Until(double last, double interval, double now)
        {
            return last == AsoK.NO_TIME ? 0.0 : interval - (now - last);
        }

        private static double Later(double a, double b)
        {
            return a > b ? a : b;
        }

        private static bool Near(double a, double b)
        {
            double d = a - b;
            return d < SPEED_EPS && d > -SPEED_EPS;
        }

        private static bool IsBool(int v)
        {
            return v == 0 || v == 1;
        }

        private static bool EntryFlagsValid(int entryFlags)
        {
            return (entryFlags & AsoK.EF_BACKEND_MASK) >> AsoK.EF_BACKEND_SHIFT <= AsoK.BACKEND_AVPRO;
        }

        // A user entry id carries the id of the player that made it and a sequence that skips 0.
        private static bool UserEntryId(int id, int callerId)
        {
            return id > 0 && (id & 0x40000000) == 0 && (id & 0xFFFF) != 0 && ((id >> 16) & 0x3FFF) == (callerId & 0x3FFF);
        }

        private static string UrlText(object url)
        {
            if (url == null) return "";
            string text = ((VRCUrl)url).Get();
            return text == null ? "" : text;
        }

        private static VRCUrl UrlOrEmpty(object url)
        {
            return url == null ? VRCUrl.Empty : (VRCUrl)url;
        }

        private static double UrlStart(VRCUrl url)
        {
            return AsoUrl.StartSeconds(UrlText(url));
        }

        private static string Cap(string text, int max)
        {
            if (text == null) return "";
            return text.Length > max ? text.Substring(0, max) : text;
        }

        private static string Title(object title)
        {
            return Cap(AsoText.CleanTitle(title == null ? "" : (string)title), AsoK.TITLE_MAX);
        }

        private static int TrackCount(object[] bag, int list)
        {
            object[] content = (object[])bag[AsoK.BAG_CONTENT];
            if (content == null || list < 0 || content.Length <= AsoK.CT_LIST_START) return 0;
            int[] starts = (int[])content[AsoK.CT_LIST_START];
            // Written without list + 1: the index comes from a request and may be int.MaxValue.
            if (starts == null || list >= starts.Length - 1) return 0;
            return starts[list + 1] - starts[list];
        }

        private static double TrackStart(object[] bag, int list, int track)
        {
            if (track < 0 || track >= TrackCount(bag, list)) return 0.0;
            object[] content = (object[])bag[AsoK.BAG_CONTENT];
            return UrlStart(((VRCUrl[])content[AsoK.CT_TRACK_MAIN])[((int[])content[AsoK.CT_LIST_START])[list] + track]);
        }
    }
}
