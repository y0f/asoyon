// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Diagnostics;
using Asoyon.Core;
using UnityEngine;
using VRC.SDK3.UdonNetworkCalling;
using VRC.SDKBase;
using VRC.Udon.Common;

namespace Asoyon
{
    public partial class AsoPlayer
    {
        // Callbacks that wait for the pump, besides the kernel's CMD_RAISE.
        private const int LR_VOLUME = 1;
        private const int LR_TEXTURE = 2;
        private const int LR_SUBTITLE = 4;
        private const int LR_TRACKS = 8;
        private const int LR_LOCAL = 16;

        private const double MEDIA_PUSH_INTERVAL = 1.0;
        // BAG_RX_ARR holds the arrays of the bag slots from this one on, in the same order.
        private const int RX_ARRAY_BASE = AsoK.BAG_SUB_URL;

        // The scheduler writes this program variable before it sends _AsoLoadSlotGranted.
        public int asoGrantBackendKey;
        // The Aso Areas of this player that the local viewer stands in.
        [NonSerialized] public int areasInside;

        private object[] _bag;
        private int[] _bagI;
        private double[] _bagD;
        private VRCPlayerApi _local;
        private int _localId;

        private int[] _argI;
        private double[] _argD;
        private object[] _argO;
        private int[] _cmdI;
        private double[] _cmdD;
        private object[] _cmdO;
        private int _cmdCount;
        private int _cmdIndex;

        private bool _inPump;
        private int _pumpGuard;
        private int _lastReqId;
        private double _tickDue;
        private double _rosterDue;
        private double _mediaPushDue;

        private double _samplePos;
        private double _sampleDur;
        private int _sampleFlags;

        private AsoBackend _active;
        private bool _hasFrame;
        private int _shownMode = -1;
        private bool _mediaDirty;
        private bool _animating;
        private bool _applyingPrefs;
        private int _localRaise;
        private string _subtitleText = "";

        private int _waitKey;
        private int _waitPrio;
        private bool _waitRetry;

        private long _stepTicks;
        private long _tickStarted;
        private long _tickTicks;
        private int _inboxPeak;
        private int _coreBytes;
        private int _queueBytes;
        private int _historyBytes;

        private int _toldAuthId;
        private int _toldQueueRev;
        private int _toldHistoryRev;
        private int _toldPlayingId;
        private int[] _toldGrants;
        private bool _isOff;

        private void _EnsureInit()
        {
            if (_bag != null) return;

            _argI = new int[AsoK.ARG_I];
            _argD = new double[AsoK.ARG_D];
            _argO = new object[AsoK.ARG_O];
            _cmdI = new int[AsoK.CMD_CAP * AsoK.COMMAND_STRIDE];
            _cmdD = new double[AsoK.CMD_CAP];
            _cmdO = new object[AsoK.CMD_CAP];
            if (listeners == null) listeners = new AsoListener[0];
            if (hooks == null) hooks = new AsoHook[0];
            if (urlFilters == null) urlFilters = new AsoUrlFilter[0];
            _FillSynced();

            _local = Networking.LocalPlayer;
            _localId = Utilities.IsValid(_local) ? _local.playerId : 0;

            object[] bag = new object[AsoK.BAG_COUNT];
            bag[AsoK.BAG_CFG_I] = cfgI != null && cfgI.Length == AsoK.CI_COUNT ? cfgI : null;
            bag[AsoK.BAG_CFG_D] = cfgD != null && cfgD.Length == AsoK.CD_COUNT ? cfgD : null;
            bag[AsoK.BAG_CFG_NAMES] = cfgAllowNames;
            bag[AsoK.BAG_CFG_DOMAINS] = cfgDomains;
            bag[AsoK.BAG_CFG_TIERS] = cfgTiers != null && cfgTiers.Length > 0 ? cfgTiers : null;
            bag[AsoK.BAG_CFG_HOSTS] = cfgTrustedHosts;
            VRCUrl[] first = new VRCUrl[2];
            first[AsoK.U_MAIN] = Utilities.IsValid(defaultUrl) ? defaultUrl : VRCUrl.Empty;
            first[AsoK.U_ALT] = Utilities.IsValid(defaultUrlMobile) ? defaultUrlMobile : VRCUrl.Empty;
            bag[AsoK.BAG_CFG_URL] = first;
            bag[AsoK.BAG_CONTENT] = _ContentArrays();
            AsoKernel.Init(bag, _localId, AsoNum.Seed(_localId, Time.realtimeSinceStartupAsDouble));

            _bagI = (int[])bag[AsoK.BAG_I];
            _bagD = (double[])bag[AsoK.BAG_D];
#if UNITY_ANDROID
            _bagI[AsoK.I_PLATFORM] = AsoK.PLATFORM_ANDROID;
#elif UNITY_IOS
            _bagI[AsoK.I_PLATFORM] = AsoK.PLATFORM_IOS;
#else
            _bagI[AsoK.I_PLATFORM] = AsoK.PLATFORM_PC;
#endif
#if UNITY_EDITOR
            _bagI[AsoK.I_IN_EDITOR] = 1;
#endif
            _bagI[AsoK.I_BACKEND_MASK] = _BackendMask();
            _BakedVariant();
            _bag = bag;
            _toldGrants = (int[])bag[AsoK.BAG_GRANTS];
            _CountGuards();
            if (Utilities.IsValid(queueStore)) queueStore._Bind(bag);
            if (Utilities.IsValid(historyStore)) historyStore._Bind(bag);

            _mediaDirty = true;
            _ClearArgs();
            AsoKernel.Post(bag, AsoK.EV_INIT, _argI, _argD, _argO);
            _PostRoster(-1);
        }

        private object[] _ContentArrays()
        {
            if (!Utilities.IsValid(content)) return null;
            object[] arrays = new object[AsoK.CT_COUNT];
            arrays[AsoK.CT_LIST_NAME] = content.listName;
            arrays[AsoK.CT_LIST_START] = content.listStart;
            arrays[AsoK.CT_TRACK_MAIN] = content.trackMain;
            arrays[AsoK.CT_TRACK_ALT] = content.trackAlt;
            arrays[AsoK.CT_TRACK_TITLE] = content.trackTitle;
            arrays[AsoK.CT_TRACK_FLAGS] = content.trackFlags;
            arrays[AsoK.CT_VARIANT_START] = content.variantStart;
            arrays[AsoK.CT_VARIANT_URL] = content.variantUrl;
            arrays[AsoK.CT_VARIANT_RULE] = content.variantRule;
            arrays[AsoK.CT_SUB_START] = content.subStart;
            arrays[AsoK.CT_SUB_LANG] = content.subLang;
            arrays[AsoK.CT_SUB_LABEL] = content.subLabel;
            arrays[AsoK.CT_SUB_ASSET] = content.subAsset;
            arrays[AsoK.CT_SUB_URL] = content.subUrl;
            return arrays;
        }

        private int _BackendMask()
        {
            int mask = 0;
            if (backends == null) return mask;
            for (int i = 0; i < backends.Length; i++)
            {
                if (Utilities.IsValid(backends[i])) mask |= 1 << backends[i].kind;
            }
            return mask;
        }

        // The backend's baked settings apply until the viewer chooses.
        private void _BakedVariant()
        {
            if (backends == null) return;
            for (int i = 0; i < backends.Length; i++)
            {
                if (!Utilities.IsValid(backends[i])) continue;
                int resolution = backends[i]._DefaultResolution();
                if (resolution > 0) _bagI[AsoK.I_DEFAULT_RES] = resolution;
                if (backends[i]._DefaultLowLatency()) _bagI[AsoK.I_DEFAULT_LOWLAT] = 1;
            }
        }

        private void _CountGuards()
        {
            _bagI[AsoK.I_GUARDS] = hooks.Length + urlFilters.Length > 0 ? 1 : 0;
        }

        private void _ClearArgs()
        {
            Array.Clear(_argI, 0, AsoK.ARG_I);
            Array.Clear(_argD, 0, AsoK.ARG_D);
            Array.Clear(_argO, 0, AsoK.ARG_O);
        }

        // VRChat throws when it serialises a null array or URL, and a joiner may be asked to serialise before writing anything.
        private void _FillSynced()
        {
            if (urlMain == null) urlMain = VRCUrl.Empty;
            if (urlAlt == null) urlAlt = VRCUrl.Empty;
            if (title == null) title = "";
            if (subUrls == null) subUrls = new VRCUrl[0];
            if (subLangs == null) subLangs = new string[0];
            if (subAddedBy == null) subAddedBy = new int[0];
            if (grantedIds == null) grantedIds = new int[0];
        }

        private int _OwnerId()
        {
            if (testOwnerId != 0) return testOwnerId;
            VRCPlayerApi o = Networking.GetOwner(gameObject);
            return Utilities.IsValid(o) ? o.playerId : -1;
        }

        private int _CallerFlags(VRCPlayerApi p)
        {
            if (!Utilities.IsValid(p)) return 0;
            int result = 0;
            if (p.isSuspended) result |= AsoK.RF_SUSPENDED;
            if (p.isMaster) result |= AsoK.RF_MASTER;
            if (p.isInstanceOwner) result |= AsoK.RF_INSTANCE_OWNER;
            if (cfgAllowNames != null && cfgAllowNames.Length > 0 && Array.IndexOf(cfgAllowNames, p.displayName) >= 0) result |= AsoK.RF_ALLOWLISTED;
            return result;
        }

        private void _Pump()
        {
            if (_inPump) return;
            _inPump = true;
            _pumpGuard = 0;
            while ((AsoKernel.Pending(_bag) > 0 || _localRaise != 0) && _pumpGuard < AsoK.PUMP_MAX)
            {
                _pumpGuard++;
                if (_localRaise != 0) _RaiseLocal();
                int waiting = AsoKernel.Pending(_bag);
                if (waiting <= 0) continue;
                if (waiting > _inboxPeak) _inboxPeak = waiting;
                _ReadSample();
                long started = Stopwatch.GetTimestamp();
                _cmdCount = AsoKernel.Step(_bag, Networking.GetServerTimeInSeconds(), Time.realtimeSinceStartupAsDouble,
                    _OwnerId(), _samplePos, _sampleDur, _sampleFlags, _cmdI, _cmdD, _cmdO);
                _stepTicks = Stopwatch.GetTimestamp() - started;
                if (Utilities.IsValid(diagnostics)) diagnostics._OnStep(_bag, _cmdI, _cmdD, _cmdCount);
                _RaiseUntold();
                for (_cmdIndex = 0; _cmdIndex < _cmdCount; _cmdIndex++) _Execute(_cmdIndex);
            }
            if (_mediaDirty) _PushMedia();
            if (_tickStarted != 0)
            {
                _tickTicks = Stopwatch.GetTimestamp() - _tickStarted;
                _tickStarted = 0;
            }
            _inPump = false;
            if (AsoKernel.Pending(_bag) > 0 || _localRaise != 0) SendCustomEventDelayedFrames(nameof(_T_Pump), 1);
        }

        private void _ReadSample()
        {
            _samplePos = 0.0;
            _sampleDur = 0.0;
            _sampleFlags = 0;
            if (Networking.IsNetworkSettled) _sampleFlags |= AsoK.SAMPLE_SETTLED;
            if (Networking.IsClogged) _sampleFlags |= AsoK.SAMPLE_CLOGGED;
            if (_isOff) _sampleFlags |= AsoK.SAMPLE_OFF;
            if (!Utilities.IsValid(_active)) return;
            _samplePos = _active._Time();
            _sampleDur = _active._Duration();
            if (_active._IsReady()) _sampleFlags |= AsoK.SAMPLE_READY;
            if (_active._IsPlaying()) _sampleFlags |= AsoK.SAMPLE_PLAYING;
            if (_active._SpeedNeedsReload()) _sampleFlags |= AsoK.SAMPLE_SPEED_FIXED;
        }

        // For reads between two steps, when the clocks and position of the last step may be a tick old.
        private void _Refresh()
        {
            _bagD[AsoK.D_NOW_SERVER] = Networking.GetServerTimeInSeconds();
            _bagD[AsoK.D_NOW_LOCAL] = Time.realtimeSinceStartupAsDouble;
            if (Utilities.IsValid(_active)) _bagD[AsoK.D_SAMPLE_POS] = _active._Time();
        }

        private void _Execute(int index)
        {
            int at = index * AsoK.COMMAND_STRIDE;
            int code = _cmdI[at];
            int i0 = _cmdI[at + 1];
            int i1 = _cmdI[at + 2];
            int i2 = _cmdI[at + 3];
            double d = _cmdD[index];
            switch (code)
            {
                case AsoK.CMD_SERIALIZE_CORE:
                    _WriteCore();
                    RequestSerialization();
                    _SerializedToNobody(AsoK.SYNC_CORE);
                    break;
                case AsoK.CMD_SERIALIZE_QUEUE:
                    if (Utilities.IsValid(queueStore)) queueStore._Write();
                    _SerializedToNobody(AsoK.SYNC_QUEUE);
                    break;
                case AsoK.CMD_SERIALIZE_HISTORY:
                    if (Utilities.IsValid(historyStore)) historyStore._Write();
                    _SerializedToNobody(AsoK.SYNC_HISTORY);
                    break;
                case AsoK.CMD_TAKE_OWNERSHIP:
                    if (Utilities.IsValid(_local)) Networking.SetOwner(_local, gameObject);
                    break;
                case AsoK.CMD_SEND_REQUEST: _SendPending(i0, i1 != 0); break;
                case AsoK.CMD_SEND_ACK: _SendAck(i0, i1, i2); break;
                case AsoK.CMD_SEND_REPORT:
                    _SendReport(_bagI[AsoK.I_REPORT_MEDIA_ID], _bagI[AsoK.I_REPORT_DISC], _bagI[AsoK.I_REPORT_STATE], _bagI[AsoK.I_REPORT_VALUE]);
                    break;
                case AsoK.CMD_SEND_BEAT:
                    if (i0 != 0) _SendBeat(_bagI[AsoK.I_AUTH_SEQ], _bagI[AsoK.I_REV], _bagI[AsoK.I_QREV], _bagI[AsoK.I_HREV]);
                    else _SendBeat(0, 0, 0, 0);
                    break;
                case AsoK.CMD_SEND_SYNC_PLEASE: _SendSyncPlease(i0); break;
                case AsoK.CMD_RUN_GUARDS: _RunGuards(i0); break;
                case AsoK.CMD_LOAD_REQUEST: _RequestSlot(i0, i1, i2, d); break;
                case AsoK.CMD_LOAD_CANCEL:
                    _waitKey = 0;
                    if (Utilities.IsValid(scheduler)) scheduler._Cancel(this, i0);
                    break;
                case AsoK.CMD_BACKEND_SELECT: _SelectBackend(i0); break;
                case AsoK.CMD_BACKEND_LOAD: _LoadMedia(i0, i1); break;
                case AsoK.CMD_BACKEND_PLAY: if (Utilities.IsValid(_active)) _active._Play(); break;
                case AsoK.CMD_BACKEND_PAUSE: if (Utilities.IsValid(_active)) _active._Pause(); break;
                case AsoK.CMD_BACKEND_STOP: if (Utilities.IsValid(_active)) _active._Stop(); break;
                case AsoK.CMD_BACKEND_SEEK:
                    if (Utilities.IsValid(_active)) _active._Seek(AsoNum.ToFloatSat(d));
                    // While paused each call draws one picture, so the frame after the seek needs another call.
                    if (!_animating && Utilities.IsValid(output)) output._SetAnimating(false);
                    _mediaDirty = true;
                    break;
                case AsoK.CMD_BACKEND_SPEED: _SetBackendSpeed(AsoNum.ToFloatSat(d)); break;
                case AsoK.CMD_BACKEND_LOOP: if (Utilities.IsValid(_active)) _active._SetLoop(i0 != 0); break;
                case AsoK.CMD_SLOT_RESULT: if (Utilities.IsValid(scheduler)) scheduler._ReportResult(this, i0, i1); break;
                case AsoK.CMD_TIMER: _ArmTimer(i0, d); break;
                case AsoK.CMD_OUTPUT_STATE:
                    _animating = i1 != 0;
                    if (!Utilities.IsValid(output)) break;
                    output._SetState(i0);
                    output._SetAnimating(_animating);
                    break;
                case AsoK.CMD_LOCAL_STATE:
                    _mediaDirty = true;
                    _TellAudible();
                    if (Utilities.IsValid(subtitles)) subtitles._OnMediaChanged();
                    break;
                case AsoK.CMD_RAISE:
                    // _RaiseUntold raises these two from the state.
                    if (i0 != AsoK.RAISE_AUTHORITY_CHANGED && i0 != AsoK.RAISE_QUEUE_CHANGED) _Raise(i0, i1, i2, d);
                    break;
                case AsoK.CMD_REQUEST_RESULT: _RaiseResult(i0, i1); break;
            }
        }

        // Without a receiver there may be no OnPostSerialization, and a queue edit would wait until it times out. ClientSim never
        // raises it for a scene object. Not verified in VRChat for a player who is alone; if it does, the kernel is told twice.
        private void _SerializedToNobody(int which)
        {
#if UNITY_EDITOR
            _PostSerialized(which, true, 0);
#else
            if (VRCPlayerApi.GetPlayerCount() <= 1) _PostSerialized(which, true, 0);
#endif
        }

        private void _WriteCore()
        {
            mediaId = _bagI[AsoK.I_MEDIA_ID];
            entryId = _bagI[AsoK.I_ENTRY_ID];
            addedBy = _bagI[AsoK.I_ADDED_BY];
            phase = AsoNum.MaskByte(_bagI[AsoK.I_PHASE]);
            durationSrc = AsoNum.MaskByte(_bagI[AsoK.I_DURATION_SRC]);
            discSeq = _bagI[AsoK.I_DISC_SEQ];
            flags = _bagI[AsoK.I_FLAGS];
            listIndex = _bagI[AsoK.I_LIST_INDEX];
            trackIndex = _bagI[AsoK.I_TRACK_INDEX];
            shuffleSeed = _bagI[AsoK.I_SHUFFLE_SEED];
            reloadSeq = _bagI[AsoK.I_RELOAD_SEQ];
            histCursor = _bagI[AsoK.I_HIST_CURSOR];
            failReason = AsoNum.MaskByte(_bagI[AsoK.I_FAIL_REASON]);
            authId = _bagI[AsoK.I_AUTH_ID];
            authSeq = _bagI[AsoK.I_AUTH_SEQ];
            rev = _bagI[AsoK.I_REV];
            qRevSeen = _bagI[AsoK.I_QREV_SEEN];

            anchorServer = _bagD[AsoK.D_ANCHOR_SERVER];
            startDelay = AsoNum.ToFloatSat(_bagD[AsoK.D_START_DELAY]);
            anchorMedia = _bagD[AsoK.D_ANCHOR_MEDIA];
            speed = AsoNum.ToFloatSat(_bagD[AsoK.D_SPEED]);
            duration = AsoNum.ToFloatSat(_bagD[AsoK.D_DURATION]);
            abStart = AsoNum.ToFloatSat(_bagD[AsoK.D_AB_START]);
            abEnd = AsoNum.ToFloatSat(_bagD[AsoK.D_AB_END]);

            title = ((string[])_bag[AsoK.BAG_S])[AsoK.S_TITLE];
            VRCUrl[] urls = (VRCUrl[])_bag[AsoK.BAG_U];
            urlMain = urls[AsoK.U_MAIN];
            urlAlt = urls[AsoK.U_ALT];
            // VRChat reads the synced fields later, so they need copies that do not change with the state.
            subUrls = (VRCUrl[])((VRCUrl[])_bag[AsoK.BAG_SUB_URL]).Clone();
            subLangs = (string[])((string[])_bag[AsoK.BAG_SUB_LANG]).Clone();
            subAddedBy = (int[])((int[])_bag[AsoK.BAG_SUB_BY]).Clone();
            grantedIds = (int[])((int[])_bag[AsoK.BAG_GRANTS]).Clone();
            _FillSynced();
        }

        private void _ReadCore()
        {
            _FillSynced();
            int[] rx = (int[])_bag[AsoK.BAG_RX_I];
            rx[AsoK.I_MEDIA_ID] = mediaId;
            rx[AsoK.I_ENTRY_ID] = entryId;
            rx[AsoK.I_ADDED_BY] = addedBy;
            rx[AsoK.I_PHASE] = phase;
            rx[AsoK.I_DURATION_SRC] = durationSrc;
            rx[AsoK.I_DISC_SEQ] = discSeq;
            rx[AsoK.I_FLAGS] = flags;
            rx[AsoK.I_LIST_INDEX] = listIndex;
            rx[AsoK.I_TRACK_INDEX] = trackIndex;
            rx[AsoK.I_SHUFFLE_SEED] = shuffleSeed;
            rx[AsoK.I_RELOAD_SEQ] = reloadSeq;
            rx[AsoK.I_HIST_CURSOR] = histCursor;
            rx[AsoK.I_FAIL_REASON] = failReason;
            rx[AsoK.I_AUTH_ID] = authId;
            rx[AsoK.I_AUTH_SEQ] = authSeq;
            rx[AsoK.I_REV] = rev;
            rx[AsoK.I_QREV_SEEN] = qRevSeen;

            double[] rxd = (double[])_bag[AsoK.BAG_RX_D];
            rxd[AsoK.D_ANCHOR_SERVER] = anchorServer;
            rxd[AsoK.D_START_DELAY] = startDelay;
            rxd[AsoK.D_ANCHOR_MEDIA] = anchorMedia;
            rxd[AsoK.D_SPEED] = speed;
            rxd[AsoK.D_DURATION] = duration;
            rxd[AsoK.D_AB_START] = abStart;
            rxd[AsoK.D_AB_END] = abEnd;

            ((string[])_bag[AsoK.BAG_RX_S])[AsoK.S_TITLE] = title;
            VRCUrl[] urls = (VRCUrl[])_bag[AsoK.BAG_RX_U];
            urls[AsoK.U_MAIN] = urlMain;
            urls[AsoK.U_ALT] = urlAlt;
            // The bag keeps these arrays, so they must be copies of the synced fields.
            object[] arrays = (object[])_bag[AsoK.BAG_RX_ARR];
            arrays[AsoK.BAG_SUB_URL - RX_ARRAY_BASE] = subUrls.Clone();
            arrays[AsoK.BAG_SUB_LANG - RX_ARRAY_BASE] = subLangs.Clone();
            arrays[AsoK.BAG_SUB_BY - RX_ARRAY_BASE] = subAddedBy.Clone();
            arrays[AsoK.BAG_GRANTS - RX_ARRAY_BASE] = grantedIds.Clone();
        }

        private void _PostRoster(int leavingId)
        {
            _rosterDue = Time.timeAsDouble + ((double[])_bag[AsoK.BAG_CFG_D])[AsoK.CD_BEAT_INTERVAL];
            int present = VRCPlayerApi.GetPlayerCount();
            VRCPlayerApi[] players = new VRCPlayerApi[present];
            if (present > 0) VRCPlayerApi.GetPlayers(players);
            int[] ids = new int[present];
            int[] facts = new int[present];
            int count = 0;
            for (int i = 0; i < present; i++)
            {
                VRCPlayerApi p = players[i];
                if (!Utilities.IsValid(p)) continue;
                int id = p.playerId;
                if (id == leavingId) continue;
                ids[count] = id;
                facts[count] = _CallerFlags(p);
                count++;
            }
            _ClearArgs();
            _argI[0] = count;
            _argO[0] = ids;
            _argO[1] = facts;
            AsoKernel.Post(_bag, AsoK.EV_ROSTER, _argI, _argD, _argO);
        }

        private void _PostTimer(int id)
        {
            _ClearArgs();
            _argI[0] = id;
            AsoKernel.Post(_bag, AsoK.EV_TIMER, _argI, _argD, _argO);
        }

        private void _ArmTimer(int id, double delay)
        {
            float wait = AsoNum.ToFloatSat(delay);
            if (!(wait > 0f)) wait = 0f;
            switch (id)
            {
                case AsoK.T_TICK:
                    _tickDue = Time.timeAsDouble - Time.deltaTime + wait;
                    SendCustomEventDelayedSeconds(nameof(_T_Tick), wait);
                    break;
                case AsoK.T_HOLD: SendCustomEventDelayedSeconds(nameof(_T_Hold), wait); break;
                case AsoK.T_WRAP: SendCustomEventDelayedSeconds(nameof(_T_Wrap), wait); break;
                case AsoK.T_RETRY: SendCustomEventDelayedSeconds(nameof(_T_Retry), wait); break;
                case AsoK.T_REPORT: SendCustomEventDelayedSeconds(nameof(_T_Report), wait); break;
                case AsoK.T_FLUSH: SendCustomEventDelayedSeconds(nameof(_T_Flush), wait); break;
                case AsoK.T_SPEED: SendCustomEventDelayedSeconds(nameof(_T_Speed), wait); break;
            }
        }

        public void _T_Tick()
        {
            _EnsureInit();
            double now = Time.timeAsDouble;
            if (now < _tickDue - 0.05) return;
            float interval = AsoKernel.TickInterval(_bag);
            _tickDue = now - Time.deltaTime + interval;
            SendCustomEventDelayedSeconds(nameof(_T_Tick), interval);
            _tickStarted = _inPump ? 0 : Stopwatch.GetTimestamp();
            if (now >= _rosterDue) _PostRoster(-1);
            if (_bagI[AsoK.I_LOCAL] == AsoK.L_PLAYING && now >= _mediaPushDue) _mediaDirty = true;
            _ClearArgs();
            _argI[0] = AsoK.T_TICK;
            _argD[0] = interval;
            AsoKernel.Post(_bag, AsoK.EV_TIMER, _argI, _argD, _argO);
            _Pump();
        }

        public void _T_Hold()
        {
            _EnsureInit();
            _PostTimer(AsoK.T_HOLD);
            _Pump();
        }

        public void _T_Wrap()
        {
            _EnsureInit();
            _PostTimer(AsoK.T_WRAP);
            _Pump();
        }

        public void _T_Retry()
        {
            _EnsureInit();
            _PostTimer(AsoK.T_RETRY);
            _Pump();
        }

        public void _T_Report()
        {
            _EnsureInit();
            _PostTimer(AsoK.T_REPORT);
            _Pump();
        }

        public void _T_Flush()
        {
            _EnsureInit();
            _PostTimer(AsoK.T_FLUSH);
            _Pump();
        }

        public void _T_Speed()
        {
            _EnsureInit();
            _PostTimer(AsoK.T_SPEED);
            _Pump();
        }

        public void _T_Pump()
        {
            _EnsureInit();
            _Pump();
        }

        private void Start()
        {
            _EnsureInit();
            _Pump();
        }

        private void OnEnable()
        {
            _EnsureInit();
            _isOff = false;
            _TellAudible();
            _mediaDirty = true;
            if (_waitKey != 0) _EnsureSlot();
            _PostRoster(-1);
            _ClearArgs();
            AsoKernel.Post(_bag, AsoK.EV_ENABLE, _argI, _argD, _argO);
            _Pump();
        }

        // Delayed events, including the tick, still arrive while disabled. Only picture and sound stop.
        private void OnDisable()
        {
            _EnsureInit();
            _isOff = true;
            // A disabled video component loads nothing, and an unused slot costs the client five seconds.
            if (_waitKey != 0 && Utilities.IsValid(scheduler)) scheduler._Cancel(this, _waitKey);
            _TellAudible();
            if (_inPump) _mediaDirty = true;
            else _PushMedia();
            // A disabled owner tells the others in this step that someone else has to take over.
            _PostRoster(-1);
            _Pump();
        }

        private void _TellAudible()
        {
            if (Utilities.IsValid(audioOut)) audioOut._OnAudible(!_isOff && _bagI[AsoK.I_LOCAL] == AsoK.L_PLAYING);
        }

        public override void OnDeserialization(DeserializationResult result)
        {
            _EnsureInit();
            _ReadCore();
            _ClearArgs();
            AsoKernel.Post(_bag, AsoK.EV_CORE_RECEIVED, _argI, _argD, _argO);
            _Pump();
        }

        public override void OnPreSerialization()
        {
            _FillSynced();
        }

        public override void OnPostSerialization(SerializationResult result)
        {
            _EnsureInit();
            _PostSerialized(AsoK.SYNC_CORE, result.success, result.byteCount);
            _Pump();
        }

        public void _OnStoreDeserialized(int which)
        {
            _EnsureInit();
            _ClearArgs();
            AsoKernel.Post(_bag, which == AsoK.SYNC_QUEUE ? AsoK.EV_QUEUE_RECEIVED : AsoK.EV_HISTORY_RECEIVED, _argI, _argD, _argO);
            _Pump();
        }

        public void _OnStorePostSerialize(int which, bool success, int byteCount)
        {
            _EnsureInit();
            _PostSerialized(which, success, byteCount);
            _Pump();
        }

        private void _PostSerialized(int which, bool success, int byteCount)
        {
            if (which == AsoK.SYNC_CORE) _coreBytes = byteCount;
            else if (which == AsoK.SYNC_QUEUE) _queueBytes = byteCount;
            else _historyBytes = byteCount;
            _ClearArgs();
            _argI[0] = which;
            _argI[1] = success ? 1 : 0;
            _argI[2] = byteCount;
            AsoKernel.Post(_bag, AsoK.EV_POST_SERIALIZE, _argI, _argD, _argO);
        }

        public override bool OnOwnershipRequest(VRCPlayerApi requestingPlayer, VRCPlayerApi requestedOwner)
        {
            _EnsureInit();
            if (!Utilities.IsValid(requestingPlayer) || !Utilities.IsValid(requestedOwner)) return false;
            int row = AsoRole.RosterIndex(_bag, _OwnerId());
            bool gone = row < 0 || (((int[])_bag[AsoK.BAG_ROSTER_I])[row * AsoK.RS_STRIDE + AsoK.RS_FLAGS] & AsoK.RF_SUSPENDED) != 0;
            int rule = ((int[])_bag[AsoK.BAG_CFG_I])[AsoK.CI_TRANSFER_RULE];
            return AsoLiveness.AllowTransfer(requestingPlayer.playerId, requestedOwner.playerId, rule, gone);
        }

        public override void OnOwnershipTransferred(VRCPlayerApi player)
        {
            _EnsureInit();
            _PostRoster(-1);
            _Pump();
        }

        public override void OnPlayerJoined(VRCPlayerApi player)
        {
            _EnsureInit();
            _PostRoster(-1);
            _Pump();
        }

        public override void OnPlayerLeft(VRCPlayerApi player)
        {
            _EnsureInit();
            _PostRoster(Utilities.IsValid(player) ? player.playerId : -1);
            _Pump();
        }

        public override void OnPlayerSuspendChanged(VRCPlayerApi player)
        {
            _EnsureInit();
            _PostRoster(-1);
            if (Utilities.IsValid(player) && player.playerId == _localId && !player.isSuspended)
            {
                _ClearArgs();
                AsoKernel.Post(_bag, AsoK.EV_LOCAL_RESUME, _argI, _argD, _argO);
            }
            _Pump();
        }

        public override void OnMasterTransferred(VRCPlayerApi newMaster)
        {
            _EnsureInit();
            _PostRoster(-1);
            _Pump();
        }

        private void _RequestSlot(int priority, int loadFlags, int key, double notBefore)
        {
            if (!Utilities.IsValid(scheduler)) return;
            double[] limits = (double[])_bag[AsoK.BAG_CFG_D];
            _waitKey = key;
            _waitRetry = (loadFlags & AsoK.LOAD_IS_RETRY) != 0;
            _waitPrio = priority;
            float distance = _ScreenDistance();
            if (priority == AsoK.PRIO_ACTIVE && distance > limits[AsoK.CD_NEAR_RADIUS]) _waitPrio = AsoK.PRIO_BACKGROUND;
            if ((loadFlags & AsoK.LOAD_ENSURE_ONLY) != 0)
            {
                scheduler._Ensure(this, key, _waitPrio, distance, _bagI[AsoK.I_URL_HASH], _waitRetry);
                return;
            }
            if (!_waitRetry && priority != AsoK.PRIO_USER) notBefore = Math.Max(notBefore, limits[AsoK.CD_LOAD_DEBOUNCE]);
            scheduler._Request(this, key, _waitPrio, distance, _bagI[AsoK.I_URL_HASH], _waitRetry, AsoNum.ToFloatSat(notBefore));
        }

        private void _EnsureSlot()
        {
            if (Utilities.IsValid(scheduler)) scheduler._Ensure(this, _waitKey, _waitPrio, _ScreenDistance(), _bagI[AsoK.I_URL_HASH], _waitRetry);
        }

        private float _ScreenDistance()
        {
            if (!Utilities.IsValid(_local)) return 0f;
            Vector3 viewer = _local.GetPosition();
            float nearest = -1f;
            int count = screenAnchors == null ? 0 : screenAnchors.Length;
            for (int i = 0; i < count; i++)
            {
                if (!Utilities.IsValid(screenAnchors[i])) continue;
                float distance = Vector3.Distance(viewer, screenAnchors[i].position);
                if (nearest < 0f || distance < nearest) nearest = distance;
            }
            return nearest < 0f ? Vector3.Distance(viewer, transform.position) : nearest;
        }

        public void _AsoLoadSlotGranted()
        {
            _EnsureInit();
            if (asoGrantBackendKey == _waitKey) _waitKey = 0;
            _ClearArgs();
            _argI[0] = asoGrantBackendKey;
            if (!AsoKernel.Post(_bag, AsoK.EV_SLOT_GRANTED, _argI, _argD, _argO) && Utilities.IsValid(scheduler))
            {
                scheduler._ReportResult(this, asoGrantBackendKey, AsoK.SLOT_DECLINED);
            }
            _Pump();
        }

        private void _SelectBackend(int kind)
        {
            AsoBackend next = null;
            int count = backends == null ? 0 : backends.Length;
            for (int i = 0; i < count; i++)
            {
                if (Utilities.IsValid(backends[i]) && backends[i].kind == kind) next = backends[i];
            }
            if (next != _active)
            {
                // Deactivated before the switch, so that its last events still count as those of the active backend.
                if (Utilities.IsValid(_active)) _active._SetActive(false);
                _active = next;
                _hasFrame = false;
                if (Utilities.IsValid(output)) output._ClearSource();
            }
            if (Utilities.IsValid(_active)) _active._SetActive(true);
            if (Utilities.IsValid(audioOut)) audioOut._OnBackendActive(kind);
        }

        private void _LoadMedia(int slot, int serial)
        {
            if (!Utilities.IsValid(_active))
            {
                if (Utilities.IsValid(scheduler)) scheduler._ReportResult(this, _bagI[AsoK.I_ACTIVE_BACKEND], AsoK.SLOT_DECLINED);
                return;
            }
            // Until the viewer chooses, the backend keeps its baked settings.
            if (_variantChosen) _active._SetVariant(_bagI[AsoK.I_VARIANT_RES], _bagI[AsoK.I_VARIANT_LOWLAT] != 0);
            _active._Load(AsoLoad.Url(_bag, slot), serial);
        }

        private void _SetBackendSpeed(float value)
        {
            if (!Utilities.IsValid(_active)) return;
            _active._SetSpeed(value);
            // Unity's VideoPlayer does not change the pitch of its AudioSource with the speed.
            if (Utilities.IsValid(audioOut)) audioOut._SetPitch(_active.kind == AsoK.BACKEND_UNITY ? value : 1f);
        }

        public void _OnBackendReady(AsoBackend b, int serial)
        {
            _EnsureInit();
            if (b != _active) return;
            _ClearArgs();
            _argI[0] = serial;
            _argI[1] = b._Width();
            _argI[2] = b._Height();
            _argI[3] = b.kind;
            AsoKernel.Post(_bag, AsoK.EV_BACKEND_READY, _argI, _argD, _argO);
            _Pump();
        }

        public void _OnBackendStart(AsoBackend b, int serial)
        {
            _EnsureInit();
            if (b != _active) return;
            _PostBackend(AsoK.EV_BACKEND_START, serial, 0);
            _Pump();
        }

        public void _OnBackendEnd(AsoBackend b, int serial)
        {
            _EnsureInit();
            if (b != _active) return;
            _PostBackend(AsoK.EV_BACKEND_END, serial, 0);
            _Pump();
        }

        public void _OnBackendLoop(AsoBackend b, int serial)
        {
            _EnsureInit();
            if (b != _active) return;
            _PostBackend(AsoK.EV_BACKEND_LOOP, serial, 0);
            _Pump();
        }

        public void _OnBackendError(AsoBackend b, int serial, int videoError)
        {
            _EnsureInit();
            if (b != _active) return;
            _PostBackend(AsoK.EV_BACKEND_ERROR, serial, videoError);
            _Pump();
        }

        public void _OnBackendTexture(AsoBackend b, bool hasTexture)
        {
            _EnsureInit();
            if (b != _active) return;
            _hasFrame = hasTexture;
            if (Utilities.IsValid(output))
            {
                if (hasTexture) output._SetSource(b._Texture(), b._FlipY(), b._NeedsGamma(), b._Width(), b._Height());
                else output._ClearSource();
            }
            _localRaise |= LR_TEXTURE;
            _PostBackend(AsoK.EV_BACKEND_TEXTURE, hasTexture ? 1 : 0, 0);
            _Pump();
        }

        private void _PostBackend(int ev, int i0, int i1)
        {
            _ClearArgs();
            _argI[0] = i0;
            _argI[1] = i1;
            AsoKernel.Post(_bag, ev, _argI, _argD, _argO);
        }

        // Authority only. The verdict goes to the front of the queue, so no event comes between the guard's answer and the edit.
        private void _RunGuards(int slot)
        {
            int at = slot * AsoK.ST_STRIDE;
            int[] stageI = (int[])_bag[AsoK.BAG_STAGE_I];
            double[] stageD = (double[])_bag[AsoK.BAG_STAGE_D];
            object[] stageO = (object[])_bag[AsoK.BAG_STAGE_O];
            int kind = stageI[at + AsoK.ST_KIND];
            VRCPlayerApi caller = VRCPlayerApi.GetPlayerById(stageI[at + AsoK.ST_CALLER]);
            int a0 = stageI[at + AsoK.ST_ARG];
            int a1 = stageI[at + AsoK.ST_ARG + 1];
            int a2 = stageI[at + AsoK.ST_ARG + 2];
            float value = AsoNum.ToFloatSat(stageD[slot * AsoK.SD_STRIDE + AsoK.SD_ARG]);
            int id = 0;
            VRCUrl main = VRCUrl.Empty;
            VRCUrl alt = VRCUrl.Empty;
            VRCUrl sub = VRCUrl.Empty;
            switch (kind)
            {
                case AsoK.REQ_PLAY_URL:
                    main = (VRCUrl)stageO[slot * AsoK.SO_STRIDE];
                    alt = (VRCUrl)stageO[slot * AsoK.SO_STRIDE + 1];
                    break;
                case AsoK.REQ_ENQUEUE:
                    id = a0;
                    main = (VRCUrl)stageO[slot * AsoK.SO_STRIDE];
                    alt = (VRCUrl)stageO[slot * AsoK.SO_STRIDE + 1];
                    sub = (VRCUrl)stageO[slot * AsoK.SO_STRIDE + 3];
                    break;
                case AsoK.REQ_ADD_SUBTITLE:
                    main = (VRCUrl)stageO[slot * AsoK.SO_STRIDE];
                    break;
                case AsoK.REQ_QUEUE_REMOVE:
                case AsoK.REQ_QUEUE_MOVE:
                    id = a0;
                    value = a1;
                    break;
                case AsoK.REQ_PLAY_ENTRY:
                case AsoK.REQ_REMOVE_SUBTITLE:
                case AsoK.REQ_ADVANCE:
                case AsoK.REQ_SET_TITLE:
                    id = a1;
                    break;
                case AsoK.REQ_PLAY_TRACK:
                    id = a2;
                    value = a1;
                    break;
                case AsoK.REQ_SET_PAUSED:
                    value = a2;
                    break;
                case AsoK.REQ_SET_REPEAT:
                case AsoK.REQ_SET_SHUFFLE:
                case AsoK.REQ_SET_LOCKED:
                    value = a0;
                    break;
                case AsoK.REQ_GRANT:
                    id = a0;
                    value = a1;
                    break;
                case AsoK.REQ_SET_VIDEO_MODE:
                    id = a1;
                    value = a2;
                    break;
                case AsoK.REQ_SET_BACKEND_HINT:
                    value = a1;
                    break;
            }
            if (main == null) main = VRCUrl.Empty;
            if (alt == null) alt = VRCUrl.Empty;
            if (sub == null) sub = VRCUrl.Empty;

            int verdict = AsoK.RES_OK;
            if (kind == AsoK.REQ_PLAY_URL || kind == AsoK.REQ_ENQUEUE || kind == AsoK.REQ_ADD_SUBTITLE)
            {
                if (!_FiltersAllow(caller, main, alt)) verdict = AsoK.RES_FILTER;
                else if (sub != VRCUrl.Empty && !string.IsNullOrEmpty(sub.Get()) && !_FiltersAllow(caller, sub, VRCUrl.Empty)) verdict = AsoK.RES_FILTER;
            }
            if (verdict == AsoK.RES_OK)
            {
                bool own = kind == AsoK.REQ_QUEUE_REMOVE && _AddedByCaller(a0, stageI[at + AsoK.ST_CALLER]);
                if (!_HooksAllow(AsoPerm.ActionOf(kind, own), caller, main, alt, value, id)) verdict = AsoK.RES_HOOK;
            }

            // Guards run user code, whose requests use the same argument arrays.
            _ClearArgs();
            _argI[0] = slot;
            _argI[1] = verdict;
            AsoKernel.PostFront(_bag, AsoK.EV_VERDICT, _argI, _argD, _argO);
        }

        private bool _AddedByCaller(int entry, int callerId)
        {
            int index = AsoQueue.IndexOf(_bag, entry);
            return index >= 0 && ((int[])_bag[AsoK.BAG_Q_BY])[index] == callerId;
        }

        private bool _FiltersAllow(VRCPlayerApi caller, VRCUrl main, VRCUrl alt)
        {
            AsoUrlFilter[] list = urlFilters;
            for (int i = 0; i < list.Length; i++)
            {
                if (Utilities.IsValid(list[i]) && !list[i]._AsoAllowUrl(this, caller, main, alt)) return false;
            }
            return true;
        }

        private bool _HooksAllow(int action, VRCPlayerApi caller, VRCUrl main, VRCUrl alt, float value, int id)
        {
            AsoHook[] list = hooks;
            for (int i = 0; i < list.Length; i++)
            {
                AsoHook hook = list[i];
                if (!Utilities.IsValid(hook)) continue;
                hook.cancel = false;
                hook._AsoBefore(this, action, caller, main, alt, value, id);
                if (hook.cancel) return false;
            }
            return true;
        }

        private void _Raise(int kind, int i1, int i2, double d)
        {
            _mediaDirty = true;
            switch (kind)
            {
                case AsoK.RAISE_MEDIA_CHANGED:
                    if (Utilities.IsValid(subtitles)) subtitles._OnMediaChanged();
                    break;
                case AsoK.RAISE_READY:
                    if (Utilities.IsValid(titles)) titles._OnMediaReady();
                    break;
                case AsoK.RAISE_QUEUE_CHANGED:
                    if (Utilities.IsValid(titles)) titles._OnQueueChanged();
                    break;
                case AsoK.RAISE_SWITCH_FAILED:
                    if (i2 != 0 && Utilities.IsValid(prefs)) prefs._SetInt(AsoPrefs.KEY_BACKEND, _bagI[AsoK.I_LOCAL_BACKEND]);
                    break;
                case AsoK.RAISE_VIDEO_MODE_CHANGED:
                    // The mode argument carries the full-frame flag as 8; listeners read that from p.StereoFull.
                    i1 &= AsoK.F_STEREO_MASK >> AsoK.F_STEREO_SHIFT;
                    break;
                case AsoK.RAISE_LIVE_CHANGED:
                case AsoK.RAISE_SUBTITLE_TRACKS_CHANGED:
                    if (Utilities.IsValid(subtitles)) subtitles._OnMediaChanged();
                    break;
            }

            float f = AsoNum.ToFloatSat(d);
            VRCPlayerApi authority = kind == AsoK.RAISE_AUTHORITY_CHANGED ? _AuthorityPlayer() : null;
            string text = kind == AsoK.RAISE_TITLE_CHANGED ? ((string[])_bag[AsoK.BAG_S])[AsoK.S_TITLE] : null;
            // A callback that adds or removes a listener replaces the array; this dispatch keeps the old one.
            AsoListener[] list = listeners;
            for (int i = 0; i < list.Length; i++)
            {
                AsoListener l = list[i];
                if (!Utilities.IsValid(l)) continue;
                switch (kind)
                {
                    case AsoK.RAISE_MEDIA_CHANGED: l.OnAsoMediaChanged(this); break;
                    case AsoK.RAISE_LOADING: l.OnAsoLoading(this); break;
                    case AsoK.RAISE_READY: l.OnAsoReady(this); break;
                    case AsoK.RAISE_PLAY: l.OnAsoPlay(this); break;
                    case AsoK.RAISE_PAUSE: l.OnAsoPause(this); break;
                    case AsoK.RAISE_SEEK: l.OnAsoSeek(this, f); break;
                    case AsoK.RAISE_END: l.OnAsoEnd(this); break;
                    case AsoK.RAISE_STOP: l.OnAsoStop(this); break;
                    case AsoK.RAISE_ERROR: l.OnAsoError(this, i1); break;
                    case AsoK.RAISE_RETRY: l.OnAsoRetry(this, i1, f); break;
                    case AsoK.RAISE_LIVE_CHANGED: l.OnAsoLiveChanged(this, i1 != 0); break;
                    case AsoK.RAISE_DURATION_CHANGED: l.OnAsoDurationChanged(this, f > 0f ? f : 0f); break;
                    case AsoK.RAISE_SPEED_CHANGED: l.OnAsoSpeedChanged(this, f); break;
                    case AsoK.RAISE_REPEAT_CHANGED: l.OnAsoRepeatChanged(this, i1, i2 != 0); break;
                    case AsoK.RAISE_AB_CHANGED: l.OnAsoABChanged(this, f, AsoNum.ToFloatSat(_bagD[AsoK.D_AB_END])); break;
                    case AsoK.RAISE_VIDEO_MODE_CHANGED: l.OnAsoVideoModeChanged(this, i1, i2); break;
                    case AsoK.RAISE_LOCK_CHANGED: l.OnAsoLockChanged(this, i1 != 0); break;
                    case AsoK.RAISE_AUTHORITY_CHANGED: l.OnAsoAuthorityChanged(this, authority); break;
                    case AsoK.RAISE_QUEUE_CHANGED: l.OnAsoQueueChanged(this); break;
                    case AsoK.RAISE_TITLE_CHANGED: l.OnAsoTitleChanged(this, text); break;
                    case AsoK.RAISE_LOCAL_STATE_CHANGED: l.OnAsoLocalStateChanged(this, i1); break;
                    case AsoK.RAISE_SUBTITLE_TRACKS_CHANGED: l.OnAsoSubtitleTracksChanged(this); break;
                    case AsoK.RAISE_LOOP: l.OnAsoLoop(this); break;
                    case AsoK.RAISE_SWITCH_FAILED: l.OnAsoBackendSwitchFailed(this, i1); break;
                }
            }
        }

        // Raised from the state, because the kernel raises these too early on a change of role and not at all for the authority's own
        // writes. The playing entry is left out of the queue, so a change of it counts as a queue change.
        private void _RaiseUntold()
        {
            int playing = _bagI[AsoK.I_QPLAYING_ID] == _bagI[AsoK.I_ENTRY_ID] ? _bagI[AsoK.I_ENTRY_ID] : 0;
            bool authority = _bagI[AsoK.I_AUTH_ID] != _toldAuthId;
            bool queue = _bagI[AsoK.I_QREV] != _toldQueueRev || _bagI[AsoK.I_HREV] != _toldHistoryRev || playing != _toldPlayingId;
            _toldAuthId = _bagI[AsoK.I_AUTH_ID];
            _toldQueueRev = _bagI[AsoK.I_QREV];
            _toldHistoryRev = _bagI[AsoK.I_HREV];
            _toldPlayingId = playing;
            if (authority) _Raise(AsoK.RAISE_AUTHORITY_CHANGED, 0, 0, 0.0);
            if (queue) _Raise(AsoK.RAISE_QUEUE_CHANGED, 0, 0, 0.0);

            // A grant changes permissions just as the lock does.
            int[] grants = (int[])_bag[AsoK.BAG_GRANTS];
            bool granted = !_SameIds(grants, _toldGrants);
            _toldGrants = grants;
            if (granted) _Raise(AsoK.RAISE_LOCK_CHANGED, _bagI[AsoK.I_FLAGS] & AsoK.F_LOCKED, 0, 0.0);
        }

        private bool _SameIds(int[] a, int[] b)
        {
            if (a == b) return true;
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }

        private void _RaiseResult(int reqId, int result)
        {
            AsoListener[] list = listeners;
            for (int i = 0; i < list.Length; i++)
            {
                if (Utilities.IsValid(list[i])) list[i].OnAsoRequestResult(this, reqId, result);
            }
        }

        // Raises one notice per call, so the pump handles what listeners request before the next one.
        private void _RaiseLocal()
        {
            AsoListener[] list = listeners;
            if ((_localRaise & LR_VOLUME) != 0)
            {
                _localRaise &= ~LR_VOLUME;
                _mediaDirty = true;
                if (!Utilities.IsValid(audioOut)) return;
                float volume = audioOut.Volume;
                bool muted = audioOut.Muted;
                for (int i = 0; i < list.Length; i++)
                {
                    if (Utilities.IsValid(list[i])) list[i].OnAsoVolumeChanged(this, volume, muted);
                }
            }
            else if ((_localRaise & LR_TEXTURE) != 0)
            {
                _localRaise &= ~LR_TEXTURE;
                Texture texture = _hasFrame ? _OutputTexture() : null;
                for (int i = 0; i < list.Length; i++)
                {
                    if (Utilities.IsValid(list[i])) list[i].OnAsoTextureChanged(this, texture);
                }
            }
            else if ((_localRaise & LR_SUBTITLE) != 0)
            {
                _localRaise &= ~LR_SUBTITLE;
                string text = _subtitleText;
                for (int i = 0; i < list.Length; i++)
                {
                    if (Utilities.IsValid(list[i])) list[i].OnAsoSubtitle(this, text);
                }
            }
            else if ((_localRaise & LR_LOCAL) != 0)
            {
                _localRaise &= ~LR_LOCAL;
                int state = _bagI[AsoK.I_LOCAL];
                for (int i = 0; i < list.Length; i++)
                {
                    if (Utilities.IsValid(list[i])) list[i].OnAsoLocalStateChanged(this, state);
                }
            }
            else
            {
                _localRaise &= ~LR_TRACKS;
                for (int i = 0; i < list.Length; i++)
                {
                    if (Utilities.IsValid(list[i])) list[i].OnAsoSubtitleTracksChanged(this);
                }
            }
        }

        private Texture _OutputTexture()
        {
            return Utilities.IsValid(output) ? output.outputTexture : null;
        }

        private VRCPlayerApi _AuthorityPlayer()
        {
            int id = _bagI[AsoK.I_AUTH_ID];
            if (id <= 0) return null;
            VRCPlayerApi p = VRCPlayerApi.GetPlayerById(id);
            return Utilities.IsValid(p) ? p : null;
        }

        private void _PushMedia()
        {
            _mediaDirty = false;
            _mediaPushDue = Time.timeAsDouble + MEDIA_PUSH_INTERVAL - 0.05;
            int shared = _bagI[AsoK.I_FLAGS];
            bool live = _IsLiveNow();
            double length = _bagD[AsoK.D_DURATION] > 0.0 ? _bagD[AsoK.D_DURATION] : _bagD[AsoK.D_LOCAL_DURATION];
            float progress = live || !(length > 0.0) ? 0f : Mathf.Clamp01(AsoNum.ToFloatSat(_LocalPosition() / length));
            if (Utilities.IsValid(audioOut)) audioOut._OnMediaState(_AudioLinkState(live), progress, _AudioLinkLoop(shared));
            if (!Utilities.IsValid(output)) return;

            int mode = shared & (AsoK.F_STEREO_MASK | AsoK.F_STEREO_FULL | AsoK.F_PROJECTION_MASK);
            if (mode != _shownMode)
            {
                _shownMode = mode;
                output._SetVideoMode((mode & AsoK.F_STEREO_MASK) >> AsoK.F_STEREO_SHIFT, (mode & AsoK.F_STEREO_FULL) != 0,
                    (mode & AsoK.F_PROJECTION_MASK) >> AsoK.F_PROJECTION_SHIFT);
            }
            bool heard = Utilities.IsValid(audioOut);
            output._SetVideoData((shared & AsoK.F_LOCKED) != 0, heard && audioOut.Muted, live, heard ? audioOut.Volume : 0f, progress,
                AsoNum.ToFloatSat(_bagD[AsoK.D_SPEED]));
        }

        private bool _IsLiveNow()
        {
            return _bagI[AsoK.I_LOCAL_LIVE] != 0 || (_bagI[AsoK.I_FLAGS] & AsoK.F_LIVE_HINT) != 0 || _bagD[AsoK.D_DURATION] == -1.0;
        }

        private int _AudioLinkState(bool live)
        {
            int state = _bagI[AsoK.I_LOCAL];
            if (state == AsoK.L_STOPPED) return AsoK.AL_ERROR;
            if (_isOff && _bagI[AsoK.I_MEDIA_ID] != 0) return AsoK.AL_STOPPED;
            if (state == AsoK.L_PLAYING) return live ? AsoK.AL_STREAMING : AsoK.AL_PLAYING;
            if (state == AsoK.L_HOLD) return AsoK.AL_PAUSED;
            if (state == AsoK.L_ENDED) return AsoK.AL_STOPPED;
            if (state != AsoK.L_NONE) return AsoK.AL_LOADING;
            return _bagI[AsoK.I_MEDIA_ID] == 0 || _bagI[AsoK.I_PHASE] == AsoK.PHASE_IDLE ? AsoK.AL_NONE : AsoK.AL_STOPPED;
        }

        private int _AudioLinkLoop(int shared)
        {
            int repeat = (shared & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT;
            if (repeat == AsoK.REPEAT_ONE) return AsoK.AL_LOOP_ONE;
            if ((shared & AsoK.F_SHUFFLE) != 0) return repeat == AsoK.REPEAT_ALL ? AsoK.AL_LOOP_RANDOM_ALL : AsoK.AL_LOOP_RANDOM;
            return repeat == AsoK.REPEAT_ALL ? AsoK.AL_LOOP_ALL : AsoK.AL_LOOP_NONE;
        }

        private double _LocalPosition()
        {
            _Refresh();
            double position = AsoSync.Pos(_bag);
            return position > 0.0 && AsoNum.IsFinite(position) ? position : 0.0;
        }

        public void _OnAsoLocalTitle()
        {
            _EnsureInit();
            // AsoTitles sends the title itself and repeats that when the player is busy; this only updates the display.
            _localRaise |= LR_LOCAL;
            _Pump();
        }

        public void _OnAsoAudioChanged()
        {
            _EnsureInit();
            _localRaise |= LR_VOLUME;
            if (_applyingPrefs) return;
            if (Utilities.IsValid(prefs) && Utilities.IsValid(audioOut))
            {
                prefs._SetFloat(AsoPrefs.KEY_VOLUME, audioOut.Volume);
                prefs._SetBool(AsoPrefs.KEY_MUTE, audioOut.Muted);
                prefs._SetBool(AsoPrefs.KEY_SPATIAL, audioOut.Spatial);
            }
            _Pump();
        }

        public void _OnAsoSubtitleText(string text)
        {
            _EnsureInit();
            _subtitleText = text == null ? "" : text;
            _localRaise |= LR_SUBTITLE;
            _Pump();
        }

        public void _OnAsoSubtitleTracks()
        {
            _EnsureInit();
            _localRaise |= LR_TRACKS;
            _Pump();
        }

        public void _OnAsoPrefsRestored()
        {
            _EnsureInit();
            if (!Utilities.IsValid(prefs)) return;
            // The setters report changes back to this player, which would store them again.
            _applyingPrefs = true;
            if (Utilities.IsValid(audioOut))
            {
                // Mute goes first: it has no creator default, and the call initialises the defaults of the others.
                audioOut._SetMuted(prefs._GetBool(AsoPrefs.KEY_MUTE, audioOut.Muted));
                audioOut._SetVolume(prefs._GetFloat(AsoPrefs.KEY_VOLUME, audioOut.Volume));
                audioOut._SetSpatial(prefs._GetBool(AsoPrefs.KEY_SPATIAL, audioOut.Spatial));
            }
            if (Utilities.IsValid(output)) output._SetBrightness(prefs._GetFloat(AsoPrefs.KEY_BRIGHTNESS, 1f));
            _applyingPrefs = false;

            // A change of backend, variant or URL reloads, so only differences are posted.
            float offset = prefs._GetFloat(AsoPrefs.KEY_OFFSET, 0f);
            if (offset != AsoNum.ToFloatSat(_bagD[AsoK.D_USER_OFFSET])) _PostUser(AsoK.USER_OFFSET, 0, offset);
            int backend = prefs._GetInt(AsoPrefs.KEY_BACKEND, AsoK.BACKEND_AUTO);
            if (backend != _bagI[AsoK.I_LOCAL_BACKEND]) _PostUser(AsoK.USER_BACKEND, _BackendChoice(backend), 0f);
            int resolution = prefs._GetInt(AsoPrefs.KEY_RESOLUTION, 0);
            bool lowLatency = prefs._GetBool(AsoPrefs.KEY_LOW_LATENCY, false);
            // False with both fallbacks means "off" is stored, and that overrides the baked setting.
            if (!lowLatency && !prefs._GetBool(AsoPrefs.KEY_LOW_LATENCY, true)) _ChooseVariant();
            if (resolution != _bagI[AsoK.I_VARIANT_RES] || lowLatency != (_bagI[AsoK.I_VARIANT_LOWLAT] != 0)) _PostVariant(resolution, lowLatency);
            int choice = prefs._GetInt(AsoPrefs.KEY_URL_CHOICE, AsoK.URL_AUTO);
            if (choice != _bagI[AsoK.I_URL_CHOICE]) _PostUser(AsoK.USER_URL_CHOICE, _UrlChoice(choice), 0f);
            _Pump();
        }
    }
}
