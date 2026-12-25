// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using Asoyon.Core;
using UnityEngine;
using VRC.SDK3.UdonNetworkCalling;
using VRC.SDKBase;
using VRC.Udon.Common.Interfaces;

namespace Asoyon
{
    // Every network event of the package. A receiver checks the argument types exactly and a mismatch halts the sender, so each
    // event has one sender with the handler's parameter types, and nothing else calls SendCustomNetworkEvent.
    public partial class AsoPlayer
    {
        public const double ROLL_CALL_INTERVAL = 10.0;

        private double _rollCallAt = double.NegativeInfinity;

        [NetworkCallable]
        public void NetReqPlayUrl(int reqId, int expectMediaId, VRCUrl main, VRCUrl alt, int entryFlags, float startSeconds)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_PLAY_URL, reqId)) return;
            _argI[4] = expectMediaId;
            _argI[5] = entryFlags;
            _argD[0] = startSeconds;
            _argO[0] = main;
            _argO[1] = alt;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqEnqueue(int reqId, int entryId, VRCUrl main, VRCUrl alt, string title, int entryFlags, VRCUrl sub, string subLang)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_ENQUEUE, reqId)) return;
            _argI[4] = entryId;
            _argI[5] = entryFlags;
            _argO[0] = main;
            _argO[1] = alt;
            _argO[2] = title;
            _argO[3] = sub;
            _argO[4] = subLang;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqQueueRemove(int reqId, int entryId)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_QUEUE_REMOVE, reqId)) return;
            _argI[4] = entryId;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqQueueMove(int reqId, int entryId, int beforeEntryId)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_QUEUE_MOVE, reqId)) return;
            _argI[4] = entryId;
            _argI[5] = beforeEntryId;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqQueueClear(int reqId, int expectQRev)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_QUEUE_CLEAR, reqId)) return;
            _argI[4] = expectQRev;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqPlayEntry(int reqId, int expectMediaId, int entryId)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_PLAY_ENTRY, reqId)) return;
            _argI[4] = expectMediaId;
            _argI[5] = entryId;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqPlayTrack(int reqId, int expectMediaId, int listIndex, int trackIndex)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_PLAY_TRACK, reqId)) return;
            _argI[4] = expectMediaId;
            _argI[5] = listIndex;
            _argI[6] = trackIndex;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqSetPaused(int reqId, int expectMediaId, int expectDiscSeq, bool paused)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_SET_PAUSED, reqId)) return;
            _argI[4] = expectMediaId;
            _argI[5] = expectDiscSeq;
            _argI[6] = paused ? 1 : 0;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqSeek(int reqId, int expectMediaId, int expectDiscSeq, float seconds)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_SEEK, reqId)) return;
            _argI[4] = expectMediaId;
            _argI[5] = expectDiscSeq;
            _argD[0] = seconds;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqSetSpeed(int reqId, int expectMediaId, float speed)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_SET_SPEED, reqId)) return;
            _argI[4] = expectMediaId;
            _argD[0] = speed;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqSetRepeat(int reqId, int repeatMode)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_SET_REPEAT, reqId)) return;
            _argI[4] = repeatMode;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqSetShuffle(int reqId, bool on)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_SET_SHUFFLE, reqId)) return;
            _argI[4] = on ? 1 : 0;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqSetAB(int reqId, int expectMediaId, float start, float end)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_SET_AB, reqId)) return;
            _argI[4] = expectMediaId;
            _argD[0] = start;
            _argD[1] = end;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqAdvance(int reqId, int expectMediaId, int direction)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_ADVANCE, reqId)) return;
            _argI[4] = expectMediaId;
            _argI[5] = direction;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqStop(int reqId, int expectMediaId)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_STOP, reqId)) return;
            _argI[4] = expectMediaId;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqSetLocked(int reqId, bool locked)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_SET_LOCKED, reqId)) return;
            _argI[4] = locked ? 1 : 0;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqGrant(int reqId, int playerId, bool granted)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_GRANT, reqId)) return;
            _argI[4] = playerId;
            _argI[5] = granted ? 1 : 0;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqSetVideoMode(int reqId, int expectMediaId, int stereoMode, int projection)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_SET_VIDEO_MODE, reqId)) return;
            _argI[4] = expectMediaId;
            _argI[5] = stereoMode;
            _argI[6] = projection;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqSetBackendHint(int reqId, int expectMediaId, int backendHint)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_SET_BACKEND_HINT, reqId)) return;
            _argI[4] = expectMediaId;
            _argI[5] = backendHint;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqAddSubtitle(int reqId, int expectMediaId, VRCUrl url, string lang)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_ADD_SUBTITLE, reqId)) return;
            _argI[4] = expectMediaId;
            _argO[0] = url;
            _argO[1] = lang;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqRemoveSubtitle(int reqId, int expectMediaId, int index, int urlHash)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_REMOVE_SUBTITLE, reqId)) return;
            _argI[4] = expectMediaId;
            _argI[5] = index;
            _argI[6] = urlHash;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqSetTitle(int reqId, int expectMediaId, int entryId, string title)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_SET_TITLE, reqId)) return;
            _argI[4] = expectMediaId;
            _argI[5] = entryId;
            _argO[0] = title;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReqReloadAll(int reqId, int expectMediaId)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(AsoK.REQ_RELOAD_ALL, reqId)) return;
            _argI[4] = expectMediaId;
            AsoKernel.Post(_bag, AsoK.EV_REQUEST, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable(20)]
        public void NetAck(int targetPlayerId, int reqId, int result)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (targetPlayerId != _localId) return;
            if (!_FromCaller(0, 0)) return;
            _argI[1] = reqId;
            _argI[2] = result;
            AsoKernel.Post(_bag, AsoK.EV_ACK, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable]
        public void NetReport(int mediaId, int discSeq, int state, int value)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(0, 0)) return;
            _argI[1] = mediaId;
            _argI[2] = discSeq;
            _argI[3] = state;
            _argI[4] = value;
            AsoKernel.Post(_bag, AsoK.EV_NET_REPORT, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable(1)]
        public void NetBeat(int authSeq, int rev, int qRev, int hRev)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(0, 0)) return;
            _argI[1] = authSeq;
            _argI[2] = rev;
            _argI[3] = qRev;
            _argI[4] = hRev;
            AsoKernel.Post(_bag, AsoK.EV_NET_BEAT, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable(1)]
        public void NetSyncPlease(int mask)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            if (!_FromCaller(0, 0)) return;
            _argI[1] = mask;
            AsoKernel.Post(_bag, AsoK.EV_NET_SYNC_PLEASE, _argI, _argD, _argO);
            _Pump();
        }

        [NetworkCallable(1)]
        public void NetRollCall(int nonce)
        {
            if (!NetworkCalling.InNetworkCall) return;
            _EnsureInit();
            VRCPlayerApi caller = NetworkCalling.CallingPlayer;
            if (!Utilities.IsValid(caller) || !Utilities.IsValid(diagnostics)) return;
            if (!_Allows(AsoK.ACT_ROLL_CALL, caller.playerId, _CallerFlags(caller))) return;
            diagnostics._OnRollCall(nonce);
        }

        [NetworkCallable]
        public void NetRollReply(int nonce, int packedA, int packedB, int packedC, string text)
        {
            if (!NetworkCalling.InNetworkCall) return;
            VRCPlayerApi caller = NetworkCalling.CallingPlayer;
            if (!Utilities.IsValid(caller) || !Utilities.IsValid(diagnostics)) return;
            diagnostics._OnRollReply(caller.playerId, nonce, packedA, packedB, packedC, text);
        }

        public bool RollCall(int nonce)
        {
            if (NetworkCalling.InNetworkCall) return false;
            _EnsureInit();
            if (!_Allows(AsoK.ACT_ROLL_CALL, _localId, _CallerFlags(_local))) return false;
            double now = Time.realtimeSinceStartupAsDouble;
            if (now - _rollCallAt < ROLL_CALL_INTERVAL) return false;
            _rollCallAt = now;
            _SendRollCall(nonce);
            return true;
        }

        public void RollReply(int nonce, int packedA, int packedB, int packedC, string text)
        {
            if (NetworkCalling.InNetworkCall) return;
            _SendRollReply(nonce, packedA, packedB, packedC, text == null ? "" : text);
        }

        // The sender comes from VRChat, never from the payload.
        private bool _FromCaller(int kind, int reqId)
        {
            VRCPlayerApi caller = NetworkCalling.CallingPlayer;
            if (!Utilities.IsValid(caller)) return false;
            _ClearArgs();
            _argI[0] = caller.playerId;
            if (kind == 0) return true;
            _argI[1] = _CallerFlags(caller);
            _argI[2] = kind;
            _argI[3] = reqId;
            return true;
        }

        // A resend waits while the first copy is still in this client's send queue.
        private void _SendPending(int slot, bool onlyIfNotQueued)
        {
            int[] pendI = (int[])_bag[AsoK.BAG_PEND_I];
            int kind = pendI[slot * AsoK.P_STRIDE + AsoK.P_KIND];
            if (onlyIfNotQueued && NetworkCalling.GetQueuedEvents((IUdonEventReceiver)this, _EventOf(kind)) > 0)
            {
                _ClearArgs();
                _argI[0] = slot;
                AsoKernel.Post(_bag, AsoK.EV_SEND_DEFERRED, _argI, _argD, _argO);
                return;
            }
            int a = slot * AsoK.P_STRIDE + AsoK.P_ARG + 2;
            int o = slot * AsoK.PO_STRIDE;
            double[] pendD = (double[])_bag[AsoK.BAG_PEND_D];
            object[] pendO = (object[])_bag[AsoK.BAG_PEND_O];
            int reqId = pendI[slot * AsoK.P_STRIDE + AsoK.P_REQ_ID];
            int a0 = pendI[a];
            int a1 = pendI[a + 1];
            int a2 = pendI[a + 2];
            float f0 = AsoNum.ToFloatSat(pendD[slot * AsoK.PD_STRIDE + AsoK.PD_ARG]);
            float f1 = AsoNum.ToFloatSat(pendD[slot * AsoK.PD_STRIDE + AsoK.PD_ARG + 1]);
            switch (kind)
            {
                case AsoK.REQ_PLAY_URL: _SendReqPlayUrl(reqId, a0, _UrlOf(pendO[o]), _UrlOf(pendO[o + 1]), a1, f0); break;
                case AsoK.REQ_ENQUEUE: _SendReqEnqueue(reqId, a0, _UrlOf(pendO[o]), _UrlOf(pendO[o + 1]), _TextOf(pendO[o + 2]), a1, _UrlOf(pendO[o + 3]), _TextOf(pendO[o + 4])); break;
                case AsoK.REQ_QUEUE_REMOVE: _SendReqQueueRemove(reqId, a0); break;
                case AsoK.REQ_QUEUE_MOVE: _SendReqQueueMove(reqId, a0, a1); break;
                case AsoK.REQ_QUEUE_CLEAR: _SendReqQueueClear(reqId, a0); break;
                case AsoK.REQ_PLAY_ENTRY: _SendReqPlayEntry(reqId, a0, a1); break;
                case AsoK.REQ_PLAY_TRACK: _SendReqPlayTrack(reqId, a0, a1, a2); break;
                case AsoK.REQ_SET_PAUSED: _SendReqSetPaused(reqId, a0, a1, a2 != 0); break;
                case AsoK.REQ_SEEK: _SendReqSeek(reqId, a0, a1, f0); break;
                case AsoK.REQ_SET_SPEED: _SendReqSetSpeed(reqId, a0, f0); break;
                case AsoK.REQ_SET_REPEAT: _SendReqSetRepeat(reqId, a0); break;
                case AsoK.REQ_SET_SHUFFLE: _SendReqSetShuffle(reqId, a0 != 0); break;
                case AsoK.REQ_SET_AB: _SendReqSetAB(reqId, a0, f0, f1); break;
                case AsoK.REQ_ADVANCE: _SendReqAdvance(reqId, a0, a1); break;
                case AsoK.REQ_STOP: _SendReqStop(reqId, a0); break;
                case AsoK.REQ_SET_LOCKED: _SendReqSetLocked(reqId, a0 != 0); break;
                case AsoK.REQ_GRANT: _SendReqGrant(reqId, a0, a1 != 0); break;
                case AsoK.REQ_SET_VIDEO_MODE: _SendReqSetVideoMode(reqId, a0, a1, a2); break;
                case AsoK.REQ_SET_BACKEND_HINT: _SendReqSetBackendHint(reqId, a0, a1); break;
                case AsoK.REQ_ADD_SUBTITLE: _SendReqAddSubtitle(reqId, a0, _UrlOf(pendO[o]), _TextOf(pendO[o + 1])); break;
                case AsoK.REQ_REMOVE_SUBTITLE: _SendReqRemoveSubtitle(reqId, a0, a1, a2); break;
                case AsoK.REQ_SET_TITLE: _SendReqSetTitle(reqId, a0, a1, _TextOf(pendO[o])); break;
                case AsoK.REQ_RELOAD_ALL: _SendReqReloadAll(reqId, a0); break;
            }
        }

        private VRCUrl _UrlOf(object stored)
        {
            return stored == null ? VRCUrl.Empty : (VRCUrl)stored;
        }

        private string _TextOf(object stored)
        {
            return stored == null ? "" : (string)stored;
        }

        // The authority cuts to the same length, but an oversized event would never reach it.
        private string _LanguageOf(string code)
        {
            if (code == null) return "";
            return code.Length > AsoK.LANG_MAX ? code.Substring(0, AsoK.LANG_MAX) : code;
        }

        private string _EventOf(int kind)
        {
            switch (kind)
            {
                case AsoK.REQ_PLAY_URL: return nameof(NetReqPlayUrl);
                case AsoK.REQ_ENQUEUE: return nameof(NetReqEnqueue);
                case AsoK.REQ_QUEUE_REMOVE: return nameof(NetReqQueueRemove);
                case AsoK.REQ_QUEUE_MOVE: return nameof(NetReqQueueMove);
                case AsoK.REQ_QUEUE_CLEAR: return nameof(NetReqQueueClear);
                case AsoK.REQ_PLAY_ENTRY: return nameof(NetReqPlayEntry);
                case AsoK.REQ_PLAY_TRACK: return nameof(NetReqPlayTrack);
                case AsoK.REQ_SET_PAUSED: return nameof(NetReqSetPaused);
                case AsoK.REQ_SEEK: return nameof(NetReqSeek);
                case AsoK.REQ_SET_SPEED: return nameof(NetReqSetSpeed);
                case AsoK.REQ_SET_REPEAT: return nameof(NetReqSetRepeat);
                case AsoK.REQ_SET_SHUFFLE: return nameof(NetReqSetShuffle);
                case AsoK.REQ_SET_AB: return nameof(NetReqSetAB);
                case AsoK.REQ_ADVANCE: return nameof(NetReqAdvance);
                case AsoK.REQ_STOP: return nameof(NetReqStop);
                case AsoK.REQ_SET_LOCKED: return nameof(NetReqSetLocked);
                case AsoK.REQ_GRANT: return nameof(NetReqGrant);
                case AsoK.REQ_SET_VIDEO_MODE: return nameof(NetReqSetVideoMode);
                case AsoK.REQ_SET_BACKEND_HINT: return nameof(NetReqSetBackendHint);
                case AsoK.REQ_ADD_SUBTITLE: return nameof(NetReqAddSubtitle);
                case AsoK.REQ_REMOVE_SUBTITLE: return nameof(NetReqRemoveSubtitle);
                case AsoK.REQ_SET_TITLE: return nameof(NetReqSetTitle);
                case AsoK.REQ_RELOAD_ALL: return nameof(NetReqReloadAll);
            }
            return "";
        }

        private void _SendReqPlayUrl(int reqId, int expectMediaId, VRCUrl main, VRCUrl alt, int entryFlags, float startSeconds)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqPlayUrl), reqId, expectMediaId, main, alt, entryFlags, startSeconds);
        }

        private void _SendReqEnqueue(int reqId, int entryId, VRCUrl main, VRCUrl alt, string title, int entryFlags, VRCUrl sub, string subLang)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqEnqueue), reqId, entryId, main, alt, title, entryFlags, sub, subLang);
        }

        private void _SendReqQueueRemove(int reqId, int entryId)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqQueueRemove), reqId, entryId);
        }

        private void _SendReqQueueMove(int reqId, int entryId, int beforeEntryId)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqQueueMove), reqId, entryId, beforeEntryId);
        }

        private void _SendReqQueueClear(int reqId, int expectQRev)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqQueueClear), reqId, expectQRev);
        }

        private void _SendReqPlayEntry(int reqId, int expectMediaId, int entryId)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqPlayEntry), reqId, expectMediaId, entryId);
        }

        private void _SendReqPlayTrack(int reqId, int expectMediaId, int listIndex, int trackIndex)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqPlayTrack), reqId, expectMediaId, listIndex, trackIndex);
        }

        private void _SendReqSetPaused(int reqId, int expectMediaId, int expectDiscSeq, bool paused)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqSetPaused), reqId, expectMediaId, expectDiscSeq, paused);
        }

        private void _SendReqSeek(int reqId, int expectMediaId, int expectDiscSeq, float seconds)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqSeek), reqId, expectMediaId, expectDiscSeq, seconds);
        }

        private void _SendReqSetSpeed(int reqId, int expectMediaId, float speed)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqSetSpeed), reqId, expectMediaId, speed);
        }

        private void _SendReqSetRepeat(int reqId, int repeatMode)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqSetRepeat), reqId, repeatMode);
        }

        private void _SendReqSetShuffle(int reqId, bool on)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqSetShuffle), reqId, on);
        }

        private void _SendReqSetAB(int reqId, int expectMediaId, float start, float end)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqSetAB), reqId, expectMediaId, start, end);
        }

        private void _SendReqAdvance(int reqId, int expectMediaId, int direction)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqAdvance), reqId, expectMediaId, direction);
        }

        private void _SendReqStop(int reqId, int expectMediaId)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqStop), reqId, expectMediaId);
        }

        private void _SendReqSetLocked(int reqId, bool locked)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqSetLocked), reqId, locked);
        }

        private void _SendReqGrant(int reqId, int playerId, bool granted)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqGrant), reqId, playerId, granted);
        }

        private void _SendReqSetVideoMode(int reqId, int expectMediaId, int stereoMode, int projection)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqSetVideoMode), reqId, expectMediaId, stereoMode, projection);
        }

        private void _SendReqSetBackendHint(int reqId, int expectMediaId, int backendHint)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqSetBackendHint), reqId, expectMediaId, backendHint);
        }

        private void _SendReqAddSubtitle(int reqId, int expectMediaId, VRCUrl url, string lang)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqAddSubtitle), reqId, expectMediaId, url, lang);
        }

        private void _SendReqRemoveSubtitle(int reqId, int expectMediaId, int index, int urlHash)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqRemoveSubtitle), reqId, expectMediaId, index, urlHash);
        }

        private void _SendReqSetTitle(int reqId, int expectMediaId, int entryId, string title)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqSetTitle), reqId, expectMediaId, entryId, title);
        }

        private void _SendReqReloadAll(int reqId, int expectMediaId)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReqReloadAll), reqId, expectMediaId);
        }

        private void _SendAck(int targetPlayerId, int reqId, int result)
        {
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(NetAck), targetPlayerId, reqId, result);
        }

        private void _SendReport(int mediaId, int discSeq, int state, int value)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetReport), mediaId, discSeq, state, value);
        }

        private void _SendBeat(int authSeq, int rev, int qRev, int hRev)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Others, nameof(NetBeat), authSeq, rev, qRev, hRev);
        }

        private void _SendSyncPlease(int mask)
        {
            SendCustomNetworkEvent(NetworkEventTarget.Owner, nameof(NetSyncPlease), mask);
        }

        private void _SendRollCall(int nonce)
        {
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(NetRollCall), nonce);
        }

        private void _SendRollReply(int nonce, int packedA, int packedB, int packedC, string text)
        {
            SendCustomNetworkEvent(NetworkEventTarget.All, nameof(NetRollReply), nonce, packedA, packedB, packedC, text);
        }
    }
}
