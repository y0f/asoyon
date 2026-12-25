// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using Asoyon.Core;
using UnityEngine;
using VRC.SDK3.UdonNetworkCalling;
using VRC.SDKBase;

namespace Asoyon
{
    public partial class AsoPlayer
    {
        public const float USER_OFFSET_MAX = 5f;

        public int MediaId
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_MEDIA_ID];
            }
        }

        public VRCUrl UrlMain
        {
            get
            {
                _EnsureInit();
                return ((VRCUrl[])_bag[AsoK.BAG_U])[AsoK.U_MAIN];
            }
        }

        public VRCUrl UrlAlt
        {
            get
            {
                _EnsureInit();
                return ((VRCUrl[])_bag[AsoK.BAG_U])[AsoK.U_ALT];
            }
        }

        public string Title
        {
            get
            {
                _EnsureInit();
                return ((string[])_bag[AsoK.BAG_S])[AsoK.S_TITLE];
            }
        }

        public int EntryId
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_ENTRY_ID];
            }
        }

        public int AddedBy
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_ADDED_BY];
            }
        }

        public int Phase
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_PHASE];
            }
        }

        public bool IsPaused
        {
            get
            {
                _EnsureInit();
                return (_bagI[AsoK.I_FLAGS] & AsoK.F_PAUSED) != 0;
            }
        }

        public bool IsLive
        {
            get
            {
                _EnsureInit();
                return (_bagI[AsoK.I_FLAGS] & AsoK.F_LIVE_HINT) != 0 || _bagD[AsoK.D_DURATION] == -1.0;
            }
        }

        public bool IsLocked
        {
            get
            {
                _EnsureInit();
                return (_bagI[AsoK.I_FLAGS] & AsoK.F_LOCKED) != 0;
            }
        }

        public float Speed
        {
            get
            {
                _EnsureInit();
                return AsoNum.ToFloatSat(_bagD[AsoK.D_SPEED]);
            }
        }

        // 0 for live media and while the length is unknown.
        public float Duration
        {
            get
            {
                _EnsureInit();
                return _bagD[AsoK.D_DURATION] > 0.0 ? AsoNum.ToFloatSat(_bagD[AsoK.D_DURATION]) : 0f;
            }
        }

        public int RepeatMode
        {
            get
            {
                _EnsureInit();
                return (_bagI[AsoK.I_FLAGS] & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT;
            }
        }

        public bool Shuffle
        {
            get
            {
                _EnsureInit();
                return (_bagI[AsoK.I_FLAGS] & AsoK.F_SHUFFLE) != 0;
            }
        }

        public float ABStart
        {
            get
            {
                _EnsureInit();
                return AsoNum.ToFloatSat(_bagD[AsoK.D_AB_START]);
            }
        }

        public float ABEnd
        {
            get
            {
                _EnsureInit();
                return AsoNum.ToFloatSat(_bagD[AsoK.D_AB_END]);
            }
        }

        public int StereoMode
        {
            get
            {
                _EnsureInit();
                return (_bagI[AsoK.I_FLAGS] & AsoK.F_STEREO_MASK) >> AsoK.F_STEREO_SHIFT;
            }
        }

        public bool StereoFull
        {
            get
            {
                _EnsureInit();
                return (_bagI[AsoK.I_FLAGS] & AsoK.F_STEREO_FULL) != 0;
            }
        }

        public int Projection
        {
            get
            {
                _EnsureInit();
                return (_bagI[AsoK.I_FLAGS] & AsoK.F_PROJECTION_MASK) >> AsoK.F_PROJECTION_SHIFT;
            }
        }

        public int BackendHint
        {
            get
            {
                _EnsureInit();
                return (_bagI[AsoK.I_FLAGS] & AsoK.F_BACKEND_HINT_MASK) >> AsoK.F_BACKEND_HINT_SHIFT;
            }
        }

        public int ListIndex
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_LIST_INDEX];
            }
        }

        public int TrackIndex
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_TRACK_INDEX];
            }
        }

        public float SpeedMin
        {
            get
            {
                _EnsureInit();
                return AsoNum.ToFloatSat(((double[])_bag[AsoK.BAG_CFG_D])[AsoK.CD_SPEED_MIN]);
            }
        }

        public float SpeedMax
        {
            get
            {
                _EnsureInit();
                return AsoNum.ToFloatSat(((double[])_bag[AsoK.BAG_CFG_D])[AsoK.CD_SPEED_MAX]);
            }
        }

        public float Position
        {
            get
            {
                _EnsureInit();
                return AsoNum.ToFloatSat(_LocalPosition());
            }
        }

        public float SharedPosition
        {
            get
            {
                _EnsureInit();
                if (_bagI[AsoK.I_MEDIA_ID] == 0) return 0f;
                _Refresh();
                double target = AsoSync.SharedTarget(_bag);
                return AsoNum.IsFinite(target) && target > 0.0 ? AsoNum.ToFloatSat(target) : 0f;
            }
        }

        public float UserOffset
        {
            get
            {
                _EnsureInit();
                return AsoNum.ToFloatSat(_bagD[AsoK.D_USER_OFFSET]);
            }
        }

        public bool FollowsShared
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_FOLLOW_SHARED] != 0;
            }
        }

        public bool LocalLoading
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_AWAY] == 0;
            }
        }

        public bool LocalPaused
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_LOCAL_PAUSED] != 0;
            }
        }

        public int UrlChoice
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_URL_CHOICE];
            }
        }

        public int LocalBackend
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_LOCAL_BACKEND];
            }
        }

        public int LocalMaxResolution
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_VARIANT_RES];
            }
        }

        public bool LocalLowLatency
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_VARIANT_LOWLAT] != 0 || _bagI[AsoK.I_DEFAULT_LOWLAT] != 0;
            }
        }

        public int LocalState
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_LOCAL];
            }
        }

        public int LocalFailClass
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_LOCAL_FAIL_CLASS];
            }
        }

        // The attempts of the plan are used up. This viewer tries on at long intervals, and the others do not wait.
        public bool LocalGaveUp
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_REPORT_STATE] == AsoK.REP_FAILED;
            }
        }

        public float RetrySeconds
        {
            get
            {
                _EnsureInit();
                int state = _bagI[AsoK.I_LOCAL];
                if (state == AsoK.L_WAIT_SLOT && _bagI[AsoK.I_LOCAL_FAIL_CLASS] != AsoK.FAIL_NONE && Utilities.IsValid(scheduler)) return scheduler._PeekDelay();
                if (state != AsoK.L_RETRY_WAIT) return 0f;
                float left = AsoNum.ToFloatSat(_bagD[AsoK.D_TIMER_DUE + AsoK.T_RETRY] - Time.realtimeSinceStartupAsDouble);
                return left > 0f ? left : 0f;
            }
        }

        public bool IsBuffering
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_LOCAL] == AsoK.L_PLAYING && _bagD[AsoK.D_BUFFER_SINCE] >= 0.0;
            }
        }

        public bool NeedsUntrustedUrls
        {
            get
            {
                _EnsureInit();
                string[] trusted = (string[])_bag[AsoK.BAG_CFG_HOSTS];
                if (_bagI[AsoK.I_MEDIA_ID] == 0 || trusted.Length == 0) return false;
                VRCUrl url = AsoLoad.Url(_bag, _bagI[AsoK.I_PICKED_URL_SLOT]);
                if (url != _judgedUrl)
                {
                    _judgedUrl = url;
                    _judgedUntrusted = !AsoHost.InList(AsoHost.Host(url.Get()), trusted);
                }
                return _judgedUntrusted;
            }
        }

        public bool IsAuthority
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_ROLE] == AsoK.R_AUTHORITY;
            }
        }

        public VRCPlayerApi Authority
        {
            get
            {
                _EnsureInit();
                return _AuthorityPlayer();
            }
        }

        public int LocalTier
        {
            get
            {
                _EnsureInit();
                return AsoPerm.Tier(_bag, _localId, _CallerFlags(_local));
            }
        }

        public int LastRefusal
        {
            get
            {
                _EnsureInit();
                return _bagI[AsoK.I_LAST_REFUSAL];
            }
        }

        public int SubtitleUrlCount
        {
            get
            {
                _EnsureInit();
                return ((VRCUrl[])_bag[AsoK.BAG_SUB_URL]).Length;
            }
        }

        public Texture VideoTexture => Utilities.IsValid(output) ? output.OutputTexture : null;
        // Unlike VideoTexture, does not make the output draw every frame.
        public Texture PeekVideoTexture => _OutputTexture();
        public AsoQueueStore Queue => queueStore;
        public AsoHistoryStore History => historyStore;
        public AsoContent Content => content;
        public AsoOutput Output => output;
        public AsoAudio Audio => audioOut;
        public AsoSubtitles Subtitles => subtitles;

        // Only for the package's own parts and the tests.
        public object[] Bag
        {
            get
            {
                _EnsureInit();
                return _bag;
            }
        }

        public float LastStepMs => _Milliseconds(_stepTicks);
        public float LastTickMs => _Milliseconds(_tickTicks);
        public int InboxPeak => _inboxPeak;
        public int CoreByteCount => _coreBytes;
        public int QueueByteCount => _queueBytes;
        public int HistoryByteCount => _historyBytes;

        private float _Milliseconds(long ticks)
        {
            return AsoNum.ToFloatSat(ticks * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
        }

        private VRCUrl _judgedUrl;
        private bool _judgedUntrusted;
        private bool _variantChosen;

        // For the stores, which need the player's state to exist.
        public void _EnsureReady()
        {
            _EnsureInit();
        }

        public bool CanDo(int action)
        {
            _EnsureInit();
            return _Allows(action, _localId, _CallerFlags(_local));
        }

        public int TierOf(VRCPlayerApi target)
        {
            _EnsureInit();
            return Utilities.IsValid(target) ? AsoPerm.Tier(_bag, target.playerId, _CallerFlags(target)) : AsoK.TIER_EVERYONE;
        }

        public bool IsGranted(int playerId)
        {
            _EnsureInit();
            int[] granted = (int[])_bag[AsoK.BAG_GRANTS];
            for (int i = 0; i < granted.Length; i++)
            {
                if (granted[i] == playerId) return true;
            }
            return false;
        }

        private bool _Allows(int action, int playerId, int callerFlags)
        {
            if (action < 0 || action >= AsoK.ACT_COUNT) return false;
            return AsoPerm.Check(_bag, action, AsoPerm.Tier(_bag, playerId, callerFlags), _bagI[AsoK.I_ADDED_BY] == playerId) == AsoK.RES_OK;
        }

        public VRCUrl SubtitleUrlAt(int i)
        {
            _EnsureInit();
            VRCUrl[] list = (VRCUrl[])_bag[AsoK.BAG_SUB_URL];
            return i >= 0 && i < list.Length ? list[i] : VRCUrl.Empty;
        }

        public string SubtitleLangAt(int i)
        {
            _EnsureInit();
            string[] list = (string[])_bag[AsoK.BAG_SUB_LANG];
            return i >= 0 && i < list.Length ? list[i] : "";
        }

        public int SubtitleAddedByAt(int i)
        {
            _EnsureInit();
            int[] list = (int[])_bag[AsoK.BAG_SUB_BY];
            return i >= 0 && i < list.Length ? list[i] : -1;
        }

        // While the pump runs, the caller is a local listener, hook or filter, even if a network event started the pump.
        public int PlayUrl(VRCUrl main, VRCUrl alt)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            return PlayUrlAt(main, alt, 0, -1f);
        }

        public int PlayUrlAt(VRCUrl main, VRCUrl alt, int entryFlags, float startSeconds)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argI[1] = entryFlags;
            _argD[0] = startSeconds;
            _argO[0] = _UrlOf(main);
            _argO[1] = _UrlOf(alt);
            return _Request(AsoK.REQ_PLAY_URL);
        }

        public int Enqueue(VRCUrl main, VRCUrl alt, string title, int entryFlags)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            return EnqueueWithSubtitle(main, alt, title, entryFlags, VRCUrl.Empty, "");
        }

        public int EnqueueWithSubtitle(VRCUrl main, VRCUrl alt, string title, int entryFlags, VRCUrl subtitle, string subtitleLang)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argI[1] = entryFlags;
            _argO[0] = _UrlOf(main);
            _argO[1] = _UrlOf(alt);
            _argO[2] = AsoText.CleanTitle(title);
            _argO[3] = _UrlOf(subtitle);
            _argO[4] = _LanguageOf(subtitleLang);
            return _Request(AsoK.REQ_ENQUEUE);
        }

        public int QueueRemove(int entryId)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argI[0] = entryId;
            return _Request(AsoK.REQ_QUEUE_REMOVE);
        }

        public int QueueMove(int entryId, int beforeEntryId)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argI[0] = entryId;
            _argI[1] = beforeEntryId;
            return _Request(AsoK.REQ_QUEUE_MOVE);
        }

        public int _QueueClear()
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            return _Request(AsoK.REQ_QUEUE_CLEAR);
        }

        public int PlayEntry(int entryId)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argI[1] = entryId;
            return _Request(AsoK.REQ_PLAY_ENTRY);
        }

        public int PlayTrack(int listIndex, int trackIndex)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argI[1] = listIndex;
            _argI[2] = trackIndex;
            return _Request(AsoK.REQ_PLAY_TRACK);
        }

        public int SetPaused(bool paused)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argI[2] = paused ? 1 : 0;
            return _Request(AsoK.REQ_SET_PAUSED);
        }

        public int Seek(float seconds)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argD[0] = seconds;
            return _Request(AsoK.REQ_SEEK);
        }

        public int SetSpeed(float speed)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argD[0] = speed;
            return _Request(AsoK.REQ_SET_SPEED);
        }

        public int SetRepeat(int repeatMode)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argI[0] = repeatMode;
            return _Request(AsoK.REQ_SET_REPEAT);
        }

        public int SetShuffle(bool on)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argI[0] = on ? 1 : 0;
            return _Request(AsoK.REQ_SET_SHUFFLE);
        }

        public int SetAB(float startSeconds, float endSeconds)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argD[0] = startSeconds;
            _argD[1] = endSeconds;
            return _Request(AsoK.REQ_SET_AB);
        }

        public int Advance(int direction)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argI[1] = direction;
            return _Request(AsoK.REQ_ADVANCE);
        }

        public int _StopMedia()
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            return _Request(AsoK.REQ_STOP);
        }

        public int SetLocked(bool locked)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argI[0] = locked ? 1 : 0;
            return _Request(AsoK.REQ_SET_LOCKED);
        }

        public int Grant(VRCPlayerApi target, bool granted)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            if (!Utilities.IsValid(target))
            {
                _bagI[AsoK.I_LAST_REFUSAL] = AsoK.RES_INVALID;
                return -1;
            }
            _ClearArgs();
            _argI[0] = target.playerId;
            _argI[1] = granted ? 1 : 0;
            return _Request(AsoK.REQ_GRANT);
        }

        public int SetVideoMode(int stereoMode, bool stereoFull, int projection)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argI[1] = stereoFull ? stereoMode | (AsoK.F_STEREO_FULL >> AsoK.F_STEREO_SHIFT) : stereoMode;
            _argI[2] = projection;
            return _Request(AsoK.REQ_SET_VIDEO_MODE);
        }

        public int SetBackendHint(int backendHint)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argI[1] = backendHint;
            return _Request(AsoK.REQ_SET_BACKEND_HINT);
        }

        public int AddSubtitleUrl(VRCUrl url, string languageCode)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argO[0] = _UrlOf(url);
            _argO[1] = _LanguageOf(languageCode);
            return _Request(AsoK.REQ_ADD_SUBTITLE);
        }

        public int RemoveSubtitleUrl(int index)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argI[1] = index;
            return _Request(AsoK.REQ_REMOVE_SUBTITLE);
        }

        public int SetTitle(string title)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argO[0] = AsoText.CleanTitle(title);
            return _Request(AsoK.REQ_SET_TITLE);
        }

        // Only while the entry waits and has no title.
        public int SetQueueTitle(int entryId, string title)
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            _argI[1] = entryId;
            _argO[0] = AsoText.CleanTitle(title);
            return _Request(AsoK.REQ_SET_TITLE);
        }

        public int _ReloadForEveryone()
        {
            if (NetworkCalling.InNetworkCall && !_inPump) return -1;
            _EnsureInit();
            _ClearArgs();
            return _Request(AsoK.REQ_RELOAD_ALL);
        }

        // When a listener, hook or filter calls this, it returns before it writes any local, because the outer call still uses them.
        private int _Request(int kind)
        {
            _lastReqId = AsoKernel.PostRequest(_bag, kind, _argI, _argD, _argO);
            if (Utilities.IsValid(diagnostics)) diagnostics._OnRequest(_bag, kind, _lastReqId);
            if (_inPump) return _lastReqId;
            int id = _lastReqId;
            _Pump();
            return id;
        }

        public void _Play()
        {
            SetPaused(false);
        }

        public void _Pause()
        {
            SetPaused(true);
        }

        public void _PlayPause()
        {
            SetPaused(!IsPaused && Phase != AsoK.PHASE_ENDED);
        }

        public void _Next()
        {
            Advance(1);
        }

        public void _Previous()
        {
            Advance(-1);
        }

        public void _Stop()
        {
            _StopMedia();
        }

        public void _Lock()
        {
            SetLocked(true);
        }

        public void _Unlock()
        {
            SetLocked(false);
        }

        public void _RepeatNone()
        {
            SetRepeat(AsoK.REPEAT_NONE);
        }

        public void _RepeatOne()
        {
            SetRepeat(AsoK.REPEAT_ONE);
        }

        public void _RepeatAll()
        {
            SetRepeat(AsoK.REPEAT_ALL);
        }

        public void _ShuffleOn()
        {
            SetShuffle(true);
        }

        public void _ShuffleOff()
        {
            SetShuffle(false);
        }

        public void _ClearAB()
        {
            SetAB(0f, 0f);
        }

        public void SetUserOffset(float seconds)
        {
            _EnsureInit();
            if (float.IsNaN(seconds) || float.IsInfinity(seconds)) return;
            float offset = Mathf.Clamp(seconds, -USER_OFFSET_MAX, USER_OFFSET_MAX);
            if (Utilities.IsValid(prefs)) prefs._SetFloat(AsoPrefs.KEY_OFFSET, offset);
            _PostUser(AsoK.USER_OFFSET, 0, offset);
            _Pump();
        }

        public void _Resync()
        {
            _EnsureInit();
            _PostUser(AsoK.USER_RESYNC, 0, 0f);
            _Pump();
        }

        public void _ReloadLocal()
        {
            _EnsureInit();
            // No client loads media that failed for everyone, so only a new start for everyone helps.
            if (_bagI[AsoK.I_PHASE] == AsoK.PHASE_FAILED)
            {
                _ReloadForEveryone();
                return;
            }
            _PostUser(AsoK.USER_RELOAD, 0, 0f);
            _Pump();
        }

        public void SetLocalBackend(int backendHint)
        {
            _EnsureInit();
            int backend = _BackendChoice(backendHint);
            if (Utilities.IsValid(prefs)) prefs._SetInt(AsoPrefs.KEY_BACKEND, backend);
            _PostUser(AsoK.USER_BACKEND, backend, 0f);
            _Pump();
        }

        public void SetLocalVariant(int maxResolution, bool lowLatency)
        {
            _EnsureInit();
            int resolution = Mathf.Max(maxResolution, 0);
            if (Utilities.IsValid(prefs))
            {
                prefs._SetInt(AsoPrefs.KEY_RESOLUTION, resolution);
                prefs._SetBool(AsoPrefs.KEY_LOW_LATENCY, lowLatency);
            }
            _PostVariant(resolution, lowLatency);
            _Pump();
        }

        public void SetUrlChoice(int choice)
        {
            _EnsureInit();
            int slot = _UrlChoice(choice);
            if (Utilities.IsValid(prefs)) prefs._SetInt(AsoPrefs.KEY_URL_CHOICE, slot);
            _PostUser(AsoK.USER_URL_CHOICE, slot, 0f);
            _Pump();
        }

        public void SetFollowShared(bool follow)
        {
            _EnsureInit();
            _PostUser(AsoK.USER_FOLLOW, follow ? 1 : 0, 0f);
            _Pump();
        }

        // Off: this viewer loads nothing, and the others do not wait for them. Sync stays on, so an owner keeps the shared clock.
        public void SetLocalLoading(bool load)
        {
            _EnsureInit();
            _PostUser(AsoK.USER_AWAY, load ? 0 : 1, 0f);
            _Pump();
        }

        public void LocalSetPaused(bool paused)
        {
            _EnsureInit();
            _PostUser(AsoK.USER_LOCAL_PAUSE, paused ? 1 : 0, 0f);
            _Pump();
        }

        public void LocalSeek(float seconds)
        {
            _EnsureInit();
            _PostUser(AsoK.USER_LOCAL_SEEK, 0, seconds);
            _Pump();
        }

        private void _PostUser(int kind, int number, float value)
        {
            _ClearArgs();
            _argI[0] = kind;
            _argI[1] = number;
            _argD[0] = value;
            AsoKernel.Post(_bag, AsoK.EV_USER, _argI, _argD, _argO);
            // Makes the other panels of this viewer redraw.
            _localRaise |= LR_LOCAL;
        }

        private void _ChooseVariant()
        {
            _variantChosen = true;
            _bagI[AsoK.I_DEFAULT_LOWLAT] = 0;
        }

        private void _PostVariant(int resolution, bool lowLatency)
        {
            _ChooseVariant();
            _PostUser(AsoK.USER_VARIANT, Mathf.Max(resolution, 0), lowLatency ? 1f : 0f);
        }

        // Stored settings can come from another version, so an unknown value means automatic.
        private int _BackendChoice(int backend)
        {
            return backend == AsoK.BACKEND_UNITY || backend == AsoK.BACKEND_AVPRO ? backend : AsoK.BACKEND_AUTO;
        }

        private int _UrlChoice(int choice)
        {
            return choice == AsoK.URL_MAIN || choice == AsoK.URL_ALT ? choice : AsoK.URL_AUTO;
        }

        public void _AddListener(AsoListener listener)
        {
            _EnsureInit();
            if (!Utilities.IsValid(listener) || System.Array.IndexOf(listeners, listener) >= 0) return;
            AsoListener[] longer = new AsoListener[listeners.Length + 1];
            System.Array.Copy(listeners, longer, listeners.Length);
            longer[listeners.Length] = listener;
            listeners = longer;
            // OnAsoTextureChanged hands it the texture.
            if (Utilities.IsValid(output)) output._KeepOutputLive();
        }

        public void _RemoveListener(AsoListener listener)
        {
            _EnsureInit();
            int at = System.Array.IndexOf(listeners, listener);
            if (at < 0) return;
            AsoListener[] shorter = new AsoListener[listeners.Length - 1];
            System.Array.Copy(listeners, 0, shorter, 0, at);
            System.Array.Copy(listeners, at + 1, shorter, at, shorter.Length - at);
            listeners = shorter;
        }

        public void _AddHook(AsoHook hook)
        {
            _EnsureInit();
            if (!Utilities.IsValid(hook) || System.Array.IndexOf(hooks, hook) >= 0) return;
            AsoHook[] longer = new AsoHook[hooks.Length + 1];
            System.Array.Copy(hooks, longer, hooks.Length);
            longer[hooks.Length] = hook;
            hooks = longer;
            _CountGuards();
        }

        public void _RemoveHook(AsoHook hook)
        {
            _EnsureInit();
            int at = System.Array.IndexOf(hooks, hook);
            if (at < 0) return;
            AsoHook[] shorter = new AsoHook[hooks.Length - 1];
            System.Array.Copy(hooks, 0, shorter, 0, at);
            System.Array.Copy(hooks, at + 1, shorter, at, shorter.Length - at);
            hooks = shorter;
            _CountGuards();
        }

        public void _AddUrlFilter(AsoUrlFilter filter)
        {
            _EnsureInit();
            if (!Utilities.IsValid(filter) || System.Array.IndexOf(urlFilters, filter) >= 0) return;
            AsoUrlFilter[] longer = new AsoUrlFilter[urlFilters.Length + 1];
            System.Array.Copy(urlFilters, longer, urlFilters.Length);
            longer[urlFilters.Length] = filter;
            urlFilters = longer;
            _CountGuards();
        }

        public void _RemoveUrlFilter(AsoUrlFilter filter)
        {
            _EnsureInit();
            int at = System.Array.IndexOf(urlFilters, filter);
            if (at < 0) return;
            AsoUrlFilter[] shorter = new AsoUrlFilter[urlFilters.Length - 1];
            System.Array.Copy(urlFilters, 0, shorter, 0, at);
            System.Array.Copy(urlFilters, at + 1, shorter, at, shorter.Length - at);
            urlFilters = shorter;
            _CountGuards();
        }
    }
}
