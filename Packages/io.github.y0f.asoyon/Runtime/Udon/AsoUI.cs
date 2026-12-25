// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using Asoyon.Core;
using TMPro;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDK3.Platform;
using VRC.SDKBase;
using VRC.Udon.Common;

namespace Asoyon
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public partial class AsoUI : AsoListener
    {
        // Index of each design token in palette.
        public const int PAL_PANEL = 0;
        public const int PAL_KEY = 1;
        public const int PAL_SEL = 2;
        public const int PAL_TRACK = 3;
        public const int PAL_OFF = 4;
        public const int PAL_SOFT = 5;
        public const int PAL_TEXT = 6;
        public const int PAL_ACCENT = 7;
        public const int PAL_LIT = 8;
        public const int PAL_INK = 9;
        public const int PAL_WARN = 10;
        public const int PAL_LIVE = 11;
        public const int PAL_COUNT = 12;

        // A panel has three layouts, the hand-held remote has one. The arrays below are indexed [layout * COUNT + index].
        public const int LAYOUT_DESKTOP = 0;
        public const int LAYOUT_VR = 1;
        public const int LAYOUT_MOBILE = 2;
        public const int LAYOUT_COUNT = 3;

        public const int IC_PLAY = 0;
        public const int IC_PAUSE = 1;
        public const int IC_REPEAT_ALL = 2;
        public const int IC_REPEAT_ONE = 3;
        public const int IC_VOLUME = 4;
        public const int IC_VOLUME_LOW = 5;
        public const int IC_MUTE = 6;
        public const int IC_LOCK = 7;
        public const int IC_UNLOCK = 8;
        public const int IC_RESYNC = 9;
        public const int IC_FOLLOW = 10;
        public const int IC_FULLSCREEN = 11;
        public const int IC_FULLSCREEN_EXIT = 12;
        public const int IC_GRANT = 13;
        public const int IC_REVOKE = 14;
        public const int IC_WARNING = 15;
        public const int IC_WAIT = 16;
        public const int IC_LINK = 17;
        public const int IC_CHECK = 18;
        public const int IC_PLAYING = 19;

        public const int K_PREVIOUS = 0;
        public const int K_PLAY = 1;
        public const int K_NEXT = 2;
        public const int K_STOP = 3;
        public const int K_REPEAT = 4;
        public const int K_SHUFFLE = 5;
        public const int K_AB = 6;
        public const int K_SPEED = 7;
        public const int K_SPEED_MINUS = 8;
        public const int K_SPEED_PLUS = 9;
        public const int K_SPEED_RESET = 10;
        public const int K_LOCK = 11;
        public const int K_MUTE = 12;
        public const int K_SUBTITLES = 13;
        public const int K_RESYNC = 14;
        public const int K_RELOAD = 15;
        public const int K_SETTINGS = 16;
        public const int K_FULLSCREEN = 17;
        public const int K_LIST = 18;
        public const int K_ROW_PLAY = 19;
        public const int K_ROW_UP = 20;
        public const int K_ROW_DOWN = 21;
        public const int K_ROW_REMOVE = 22;
        public const int K_CLEAR = 23;
        public const int K_ADD_LINK = 24;
        public const int K_HISTORY_PLAY = 25;
        public const int K_TRACK_PLAY = 26;
        public const int K_LINK_PLAY = 27;
        public const int K_LINK_ADD = 28;
        public const int K_RELOAD_ALL = 29;
        public const int K_ROLL_CALL = 30;
        public const int K_GRANT = 31;
        public const int K_DIAGNOSTICS = 32;
        public const int K_SUB_REMOVE = 33;
        public const int K_SUB_PAGE = 34;
        public const int K_SUB_ROW = 35;
        public const int K_SUB_ADD = 36;
        public const int K_VOLUME_DOWN = 37;
        public const int K_VOLUME_UP = 38;
        public const int K_HISTORY_ADD = 39;
        public const int K_TRACK_ADD = 40;
        public const int K_PAGE_UP = 41;
        public const int K_PAGE_DOWN = 42;
        public const int K_SWAP = 43;
        public const int K_FULL = 44;
        // One key per choice of AsoColours.
        public const int K_COLOURS = 45;
        public const int K_ROW_NEXT = 48;
        public const int K_SKIP_BACK = 49;
        public const int K_SKIP_AHEAD = 50;
        // Two keys per stepper: minus at K_STEP + 2 * step, plus at the next index.
        public const int K_STEP = 51;

        public const int S_OFFSET = 0;
        public const int S_BRIGHTNESS = 1;
        public const int S_RESOLUTION = 2;
        public const int S_BACKEND = 3;
        public const int S_URL = 4;
        public const int S_SUB_SIZE = 5;
        public const int S_SUB_OFFSET = 6;
        public const int S_REMOTE = 7;
        public const int S_STEREO = 8;
        public const int S_PROJECTION = 9;
        public const int S_SUB_LANGUAGE = 10;
        public const int S_COUNT = 11;
        public const int K_COUNT = K_STEP + 2 * S_COUNT;
        // Pending ids after the keys: a switch at K_COUNT + W_*, then the seek bar.
        public const int P_SEEK = K_COUNT + W_COUNT;

        public const int STYLE_KEY = 0;
        // Without a fill of its own: in a tray, or bare on the margin.
        public const int STYLE_BARE = 1;
        public const int STYLE_PRIMARY = 2;
        public const int STYLE_STRONG = 3;

        public const int ST_ON = 1;
        public const int ST_OFF = 2;
        public const int ST_PENDING = 4;
        public const int ST_LABEL = 8;
        public const int ST_WARN = 16;

        public const int T_TITLE = 0;
        public const int T_STATUS = 1;
        public const int T_STATUS_LONG = 2;
        public const int T_ELAPSED = 3;
        public const int T_DURATION = 4;
        public const int T_TIMES = 5;
        public const int T_VOLUME = 6;
        public const int T_THEN_LIST = 8;
        public const int T_THEN_TRACK = 9;
        public const int T_LIST_NAME = 10;
        public const int T_LIST_COUNT = 11;
        public const int T_PAGE_TITLE = 12;
        public const int T_QUEUE_COUNT = 13;
        public const int T_ANSWERED = 14;
        public const int T_LINK_ERROR = 15;
        public const int T_SUB_NOTICE = 16;
        public const int T_SUB_USED = 17;
        public const int T_LANGUAGE = 18;
        public const int T_TRACK = 19;
        public const int T_TIP = 20;
        public const int T_SUB_LANGUAGE = 22;
        public const int T_STEP = 23;
        public const int T_COUNT = T_STEP + S_COUNT;

        // How long a refusal, the confirmation of Clear and an idle speed stepper stay visible.
        public const float REFUSAL_SECONDS = 4f;
        public const float CLEAR_SECONDS = 3f;
        public const float SPEED_IDLE_SECONDS = 5f;
        public const float SPEED_SEND_SECONDS = 1f;
        public const float SPEED_GAP_SECONDS = 2f;
        public const float SKIP_SECONDS = 10f;
        public const float SKIP_SEND_SECONDS = 0.5f;
        public const float HOLD_FIRST_SECONDS = 0.4f;
        public const float HOLD_NEXT_SECONDS = 0.15f;
        public const float SPEED_STEP = 0.05f;

        private const string SEMIBOLD = "<font-weight=600>";
        private const string GAP = "\u00A0\u00B7 ";
        private const int PENDING_MAX = 8;
        // Between the status and the icon of the lock word, and between that icon and the word.
        private const float LOCK_GAPS = 32f;
        private const float TIMER_SLACK = 0.02f;

        private const int D_MAIN = 1;
        private const int D_LIST = 2;
        private const int D_SETTINGS = 4;
        private const int D_TABS = 8;
        private const int D_VOLUME = 16;
        private const int D_ALL = 15;

        public AsoPlayer player;
        public TMP_Text[] locTargets;
        public int[] locKeys;
        public string[] locArgs;
        public GameObject desktopRoot;
        public GameObject vrRoot;
        public GameObject mobileRoot;
        public Color[] palette;
        // [choice * PAL_COUNT + PAL_*], the choices are in AsoColours.
        public Color[] palettes;
        // Every coloured graphic and its token at rest.
        public Graphic[] paint;
        public int[] paintToken;

        public AsoStrings strings;
        public AsoOverlay overlay;
        public AsoUI remote;
        // The panel this hand-held remote belongs to, because the remote has no pages.
        [System.NonSerialized] public AsoUI panel;
        public bool handheld;
        public VRC_Pickup pickup;
        public Sprite[] icons;

        // Position of the phone column: under the screen at its width, or beside it when there is no room.
        public Vector3 columnUnder;
        public float columnUnderScale;
        public Vector3 columnBeside;
        public float columnBesideScale;
        public float columnHeight;

        public Button[] keyButton;
        public Image[] keyFill;
        public Image[] keyIcon;
        public TextMeshProUGUI[] keyGlyph;
        public TextMeshProUGUI[] keyLabel;
        public Image[] keyMark;
        public Image[] keyDot;
        public int[] keyStyle;

        public TextMeshProUGUI[] texts;

        // Icon and text laid out as one group. fitShape: x, width, icon size, gap, font size, smallest font size.
        public TextMeshProUGUI[] fitLabel;
        public RectTransform[] fitRect;
        public Image[] fitIcon;
        public float[] fitShape;
        public int[] fitAlign;
        public int[] fitStart;

        public Slider[] seekSlider;
        public Image[] seekTrack;
        public GameObject[] seekFill;
        public GameObject[] seekHandle;
        public GameObject[] seekDot;
        public RectTransform[] seekBracket;
        public RectTransform[] seekA;
        public RectTransform[] seekB;
        public GameObject[] liveMark;
        public Image[] statusIcon;
        public Image[] statusLongIcon;
        public Slider[] volumeSlider;
        public GameObject[] speedBox;
        public GameObject[] speedHides;
        // The Speed key of the desktop, closed and open.
        public Vector2 speedWidths;
        public RectTransform tip;
        // On desktop, for a viewer who cannot lock: a word at the end of the status line, which is then longer.
        public GameObject lockTold;
        public float statusRoom;
        public float statusWholeRoom;
        public TextMeshProUGUI lockWord;
        public Image lockIcon;
        // What the seek bar of the desktop gains on the left and on the right while nothing plays.
        public Vector2 seekSpare;

        private bool ready;
        private int slot = -1;
        private int[] keyState;
        private bool[] fitDirty;
        private int dirty;
        private bool flushArmed;
        private bool tickArmed;

        private int[] pendRequest;
        private int[] pendKey;
        private int earlyRequest;
        private int earlyResult;

        private string refusal = "";
        private float refusalUntil;

        private bool seeking;
        private float seekWanted;
        private bool skipping;
        private float skipSendAt;
        private int tipKey = -1;
        private string shownTitle = "";
        private bool shownBuffering;
        private int shownSecond = -1;
        private int shownLength = -1;
        private string elapsedText = "";
        private string lengthText = "";

        private bool abArmed;
        private float abFrom;

        private bool speedOpen;
        private bool speedWaiting;
        private bool speedUnsent;
        private float speedTarget = 1f;
        private float speedSendAt;
        private float speedSentAt = -100f;
        private float speedCloseAt;
        private int holdDirection;
        private float holdAt;

        public int Slot => slot;

        private void Start()
        {
            EnsureInit();
            _SelectLayout();
        }

        private void OnEnable()
        {
            if (!ready) return;
            _Mark(D_ALL);
        }

        private void OnDisable()
        {
            _LetGo();
        }

        // No release or blur event follows when the panel is disabled, so held state is reset here.
        public void _LetGo()
        {
            focused = -1;
            seeking = false;
            skipping = false;
            holdDirection = 0;
            tipKey = -1;
        }

        public override void OnInputMethodChanged(VRCInputMethod inputMethod)
        {
            EnsureInit();
            _SelectLayout();
        }

        public override void OnScreenUpdate(ScreenUpdateData data)
        {
            if (handheld) return;
            _PlaceColumn(data.resolution.y > data.resolution.x);
        }

        // On an upright phone the column goes under the picture, unless something below the screen blocks it.
        public void _PlaceColumn(bool upright)
        {
            if (!Utilities.IsValid(mobileRoot)) return;
            Transform column = mobileRoot.transform;
            float tall = columnHeight * columnUnderScale * transform.lossyScale.y;
            bool under = upright && !Physics.Raycast(transform.TransformPoint(columnUnder), -transform.up, tall);
            float scale = under ? columnUnderScale : columnBesideScale;
            column.localPosition = under ? columnUnder : columnBeside;
            column.localScale = new Vector3(scale, scale, scale);
        }

        private bool _Hidden()
        {
            return !gameObject.activeInHierarchy || handheld && hand == HAND_OFF;
        }

        private void EnsureInit()
        {
            if (ready) return;
            ready = true;
            int layouts = handheld ? 1 : LAYOUT_COUNT;
            keyState = new int[layouts * K_COUNT];
            fitDirty = new bool[fitLabel.Length];
            pendRequest = new int[PENDING_MAX];
            pendKey = new int[PENDING_MAX];
            if (Utilities.IsValid(remote)) remote.panel = this;
            InitLists();
            InitSettings();
            _ForgetKeys();
            _TakeColours();
            _SharePanelTone();
        }

        private void _ForgetKeys()
        {
            for (int i = 0; i < keyState.Length; i++) keyState[i] = -1;
        }

        public void _SelectLayout()
        {
            EnsureInit();
            if (handheld)
            {
                _Activate(0);
                return;
            }
            int wanted = LAYOUT_DESKTOP;
            VRCPlayerApi local = Networking.LocalPlayer;
            if (Utilities.IsValid(local) && local.IsUserInVR()) wanted = LAYOUT_VR;
#if UNITY_ANDROID || UNITY_IOS
            else wanted = LAYOUT_MOBILE;
#endif
            _Activate(wanted);
        }

        public void _Activate(int layout)
        {
            EnsureInit();
            if (layout == slot) return;
            slot = layout;
            _LetGo();
            _ClearSearch();
            if (!handheld)
            {
                if (Utilities.IsValid(desktopRoot)) desktopRoot.SetActive(slot == LAYOUT_DESKTOP);
                if (Utilities.IsValid(vrRoot)) vrRoot.SetActive(slot == LAYOUT_VR);
                if (Utilities.IsValid(mobileRoot)) mobileRoot.SetActive(slot == LAYOUT_MOBILE);
            }
            speedOpen = false;
            _ApplyLanguage();
            _ShowPage(slot == LAYOUT_DESKTOP ? PG_NONE : PG_QUEUE);
        }

        public void _OnAsoPrefsRestored()
        {
            EnsureInit();
            _TakeColours();
            _RestoreRemote();
            _Mark(D_ALL);
        }

        public void _OnAsoLanguageChanged()
        {
            EnsureInit();
            _ApplyLanguage();
            _Mark(D_ALL);
        }

        private void _ApplyLanguage()
        {
            if (Utilities.IsValid(strings) && locTargets != null)
            {
                for (int i = 0; i < locTargets.Length; i++)
                {
                    if (!Utilities.IsValid(locTargets[i])) continue;
                    locTargets[i].text = string.IsNullOrEmpty(locArgs[i]) ? strings._Get(locKeys[i]) : strings._Format1(locKeys[i], locArgs[i]);
                }
            }
            for (int i = 0; i < fitDirty.Length; i++) fitDirty[i] = true;
            _ForgetKeys();
            shownSecond = -1;
            shownLength = -1;
        }

        // Callbacks arrive in bursts; the panel is redrawn once, in the next frame.
        private void _Mark(int parts)
        {
            dirty |= parts;
            if (flushArmed || _Hidden()) return;
            flushArmed = true;
            SendCustomEventDelayedSeconds(nameof(_Flush), 0f);
        }

        public void _Flush()
        {
            flushArmed = false;
            if (!ready || slot < 0 || _Hidden() || !Utilities.IsValid(player)) return;
            int parts = dirty;
            dirty = 0;
            if ((parts & D_MAIN) != 0)
            {
                _DrawTime();
                _DrawKeys();
                // The row of what plays shows the title too, and one that only this viewer fetched has no callback of its own.
                if (_DrawTitle()) parts |= D_LIST;
                _DrawOffer();
                _DrawStatus();
                _DrawTip();
            }
            else if ((parts & D_VOLUME) != 0) _DrawVolume();
            if ((parts & D_TABS) != 0) _DrawTabs();
            if ((parts & D_LIST) != 0) _DrawList();
            else if ((parts & D_MAIN) != 0) _DrawStrip();
            if ((parts & (D_SETTINGS | D_MAIN)) != 0) _DrawSettings();
            _FitPending();
            _ArmTick();
        }

        public void _Tick()
        {
            tickArmed = false;
            if (!ready || slot < 0 || _Hidden() || !Utilities.IsValid(player)) return;
            if (!_Ticking()) return;
            _DrawTime();
            // Buffering raises no callback.
            if (_Retrying() || player.IsBuffering != shownBuffering)
            {
                _DrawStatus();
                _FitPending();
            }
            _ArmTick();
        }

        private bool _Ticking()
        {
            return player.LocalState == AsoK.L_PLAYING && !_Paused() || _Retrying();
        }

        // A retry waits for its time and then for a slot. Both count down.
        private bool _Retrying()
        {
            int state = player.LocalState;
            return state == AsoK.L_RETRY_WAIT || state == AsoK.L_WAIT_SLOT && player.LocalFailClass != AsoK.FAIL_NONE;
        }

        private void _ArmTick()
        {
            if (tickArmed || !_Ticking()) return;
            tickArmed = true;
            SendCustomEventDelayedSeconds(nameof(_Tick), 1f);
        }

        public override void OnAsoMediaChanged(AsoPlayer p)
        {
            abArmed = false;
            skipping = false;
            shownSecond = -1;
            shownLength = -1;
            _Mark(D_ALL);
        }

        public override void OnAsoLoading(AsoPlayer p) { _Mark(D_MAIN); }
        public override void OnAsoReady(AsoPlayer p) { _Mark(D_MAIN); }
        public override void OnAsoPlay(AsoPlayer p) { _Mark(D_MAIN); }
        public override void OnAsoPause(AsoPlayer p) { _Mark(D_MAIN); }
        public override void OnAsoSeek(AsoPlayer p, float seconds) { _Mark(D_MAIN); }
        public override void OnAsoEnd(AsoPlayer p) { _Mark(D_MAIN | D_LIST | D_TABS); }
        public override void OnAsoStop(AsoPlayer p) { _Mark(D_MAIN | D_LIST | D_TABS); }
        public override void OnAsoError(AsoPlayer p, int failClass) { _Mark(D_MAIN); }
        public override void OnAsoRetry(AsoPlayer p, int failClass, float delay) { _Mark(D_MAIN); }
        public override void OnAsoLiveChanged(AsoPlayer p, bool live) { _Mark(D_MAIN | D_LIST); }
        public override void OnAsoRepeatChanged(AsoPlayer p, int mode, bool shuffle) { _Mark(D_MAIN); }
        public override void OnAsoVideoModeChanged(AsoPlayer p, int stereo, int projection) { _Mark(D_SETTINGS); }
        public override void OnAsoLockChanged(AsoPlayer p, bool locked) { _Mark(D_ALL); }
        // While nothing plays, Play, Next and Previous depend on the queue and the history.
        public override void OnAsoQueueChanged(AsoPlayer p) { _Mark(_Idle() ? D_ALL : D_LIST | D_TABS); }
        public override void OnAsoTitleChanged(AsoPlayer p, string title) { _Mark(D_MAIN | D_LIST); }
        public override void OnAsoLoop(AsoPlayer p) { _Mark(D_MAIN); }

        public override void OnAsoVolumeChanged(AsoPlayer p, float volume, bool muted)
        {
            if (_IsFullscreen()) overlay._Say(strings._Format1(AsoStr.UI_VOLUME, _VolumePercent(volume, muted).ToString()));
            _Mark(D_VOLUME);
        }

        public override void OnAsoBackendSwitchFailed(AsoPlayer p, int backend)
        {
            _Refuse(AsoStr.UI_RES_SWITCHBACK);
            _Mark(D_SETTINGS);
        }

        public override void OnAsoSubtitleTracksChanged(AsoPlayer p) { _Mark(D_MAIN | D_LIST | D_SETTINGS); }
        public override void OnAsoLocalStateChanged(AsoPlayer p, int localState) { _Mark(D_MAIN); }
        public override void OnAsoAuthorityChanged(AsoPlayer p, VRCPlayerApi authority) { _Mark(D_ALL); }
        public override void OnMasterTransferred(VRCPlayerApi newMaster) { _Mark(D_ALL); }

        public override void OnAsoDurationChanged(AsoPlayer p, float seconds)
        {
            shownLength = -1;
            shownSecond = -1;
            _Mark(D_MAIN);
        }

        public override void OnAsoSpeedChanged(AsoPlayer p, float speed)
        {
            if (!speedUnsent && speedWaiting && Mathf.Abs(speed - speedTarget) < SPEED_STEP * 0.5f) speedWaiting = false;
            _Mark(D_MAIN);
        }

        public override void OnAsoABChanged(AsoPlayer p, float start, float end)
        {
            abArmed = false;
            _Mark(D_MAIN);
        }

        public override void OnAsoRequestResult(AsoPlayer p, int reqId, int result)
        {
            EnsureInit();
            for (int i = 0; i < PENDING_MAX; i++)
            {
                if (pendRequest[i] != reqId || reqId <= 0) continue;
                int k = pendKey[i];
                pendRequest[i] = 0;
                _Settle(k, result);
                return;
            }
            // The authority answers its own request before the requesting call returns the id.
            earlyRequest = reqId;
            earlyResult = result;
        }

        private void _Track(int request, int k)
        {
            if (request <= 0)
            {
                _Settle(k, player.LastRefusal);
                return;
            }
            if (request == earlyRequest)
            {
                earlyRequest = 0;
                _Settle(k, earlyResult);
                return;
            }
            int free = 0;
            for (int i = 0; i < PENDING_MAX; i++)
            {
                if (pendRequest[i] == 0)
                {
                    free = i;
                    break;
                }
            }
            pendRequest[free] = request;
            pendKey[free] = k;
            _Mark(D_MAIN);
        }

        private bool _Pending(int k)
        {
            for (int i = 0; i < PENDING_MAX; i++)
            {
                if (pendRequest[i] != 0 && pendKey[i] == k) return true;
            }
            return false;
        }

        private void _Settle(int k, int result)
        {
            if (k == K_AB) abArmed = false;
            if (result == AsoK.RES_OK)
            {
                _LinkAccepted(k);
                _Mark(D_MAIN);
                return;
            }
            if (k == K_SPEED)
            {
                speedWaiting = false;
                speedUnsent = false;
            }
            _Mark(D_MAIN);
            if (_LinkRefused(k, result)) return;
            _Refuse(k == K_GRANT && result == AsoK.RES_QUEUE_FULL ? AsoStr.UI_HOST_GRANTFULL : _ResultText(result));
        }

        private void _Refuse(int stringId)
        {
            refusal = strings._Get(stringId);
            refusalUntil = Time.realtimeSinceStartup + REFUSAL_SECONDS;
            SendCustomEventDelayedSeconds(nameof(_RefusalOver), REFUSAL_SECONDS);
            _Mark(D_MAIN);
        }

        // Delays count from the start of a frame, so an event can arrive before a deadline that was set later in that frame.
        private bool _Early(string handler, float due)
        {
            float left = due - Time.realtimeSinceStartup;
            if (left <= TIMER_SLACK) return false;
            SendCustomEventDelayedSeconds(handler, left);
            return true;
        }

        public void _RefusalOver()
        {
            if (refusal == "" || _Early(nameof(_RefusalOver), refusalUntil)) return;
            refusal = "";
            _Mark(D_MAIN);
        }

        private int _ResultText(int result)
        {
            if (result == AsoK.RES_PERMISSION) return AsoStr.UI_RES_PERMISSION;
            if (result == AsoK.RES_LOCKED) return AsoStr.UI_RES_LOCKED;
            if (result == AsoK.RES_STALE) return AsoStr.UI_RES_STALE;
            if (result == AsoK.RES_HOOK) return AsoStr.UI_RES_HOOK;
            if (result == AsoK.RES_FILTER) return AsoStr.UI_RES_FILTER;
            if (result == AsoK.RES_QUEUE_FULL) return AsoStr.UI_RES_QUEUEFULL;
            if (result == AsoK.RES_QUEUE_BYTES) return AsoStr.UI_RES_QUEUEBYTES;
            if (result == AsoK.RES_DUPLICATE) return AsoStr.UI_RES_DUPLICATE;
            if (result == AsoK.RES_NOT_OWNER) return AsoStr.UI_RES_NOTOWNER;
            if (result == AsoK.RES_INVALID) return AsoStr.UI_RES_INVALID;
            if (result == AsoK.RES_RATE_LIMITED) return AsoStr.UI_RES_RATELIMITED;
            if (result == AsoK.RES_UNSUPPORTED) return AsoStr.UI_RES_UNSUPPORTED;
            if (result == AsoK.RES_TIMEOUT) return AsoStr.UI_RES_TIMEOUT;
            return AsoStr.UI_RES_BUSY;
        }

        private bool _Idle()
        {
            return player.MediaId == 0;
        }

        private bool _Paused()
        {
            if (!player.FollowsShared) return player.LocalPaused;
            return player.IsPaused || player.Phase == AsoK.PHASE_ENDED;
        }

        // The next track of the playlist, SHUFFLE_END when there is none, or SHUFFLE_RESEED when a new round starts.
        private int _NextTrack()
        {
            AsoContent content = player.Content;
            int count = Utilities.IsValid(content) ? content.TrackCount(player.ListIndex) : 0;
            return AsoShuffle.Next(count, player.TrackIndex, player.Shuffle, player.shuffleSeed, player.RepeatMode == AsoK.REPEAT_ALL);
        }

        private bool _HasNext()
        {
            return player.Queue.Count > 0 || _NextTrack() != AsoK.SHUFFLE_END;
        }

        // What Play does while nothing plays: the first waiting entry, or else the track that was stopped. -1 when there is neither.
        private int _StartAction()
        {
            if (player.Queue.Count > 0) return AsoK.ACT_ADVANCE;
            AsoContent content = player.Content;
            int track = player.TrackIndex;
            return Utilities.IsValid(content) && track >= 0 && track < content.TrackCount(player.ListIndex) ? AsoK.ACT_PLAY_TRACK : -1;
        }

        private void _StartPlaying()
        {
            int action = _StartAction();
            if (action == AsoK.ACT_ADVANCE) _Track(player.Advance(1), K_PLAY);
            else if (action == AsoK.ACT_PLAY_TRACK) _Track(player.PlayTrack(player.ListIndex, player.TrackIndex), K_PLAY);
        }

        public void _UI_Play()
        {
            if (_Idle())
            {
                _StartPlaying();
                return;
            }
            if (!player.FollowsShared)
            {
                player.LocalSetPaused(!player.LocalPaused);
                _Mark(D_MAIN);
                return;
            }
            _Track(player.SetPaused(!_Paused()), K_PLAY);
        }

        public void _UI_Previous() { _Track(player.Advance(-1), K_PREVIOUS); }
        public void _UI_Next() { _Track(player.Advance(1), K_NEXT); }
        public void _UI_Stop() { _Track(player._StopMedia(), K_STOP); }
        public void _UI_Shuffle() { _Track(player.SetShuffle(!player.Shuffle), K_SHUFFLE); }

        public void _UI_Repeat()
        {
            int mode = player.RepeatMode;
            int next = mode == AsoK.REPEAT_NONE ? AsoK.REPEAT_ALL : mode == AsoK.REPEAT_ALL ? AsoK.REPEAT_ONE : AsoK.REPEAT_NONE;
            _Track(player.SetRepeat(next), K_REPEAT);
        }

        public void _UI_AB()
        {
            if (_HasAB())
            {
                _Track(player.SetAB(0f, 0f), K_AB);
                return;
            }
            float now = player.Position;
            if (!abArmed)
            {
                abArmed = true;
                abFrom = now;
                _Mark(D_MAIN);
                return;
            }
            _Track(player.SetAB(Mathf.Min(abFrom, now), Mathf.Max(abFrom, now)), K_AB);
        }

        private bool _HasAB()
        {
            return player.ABEnd > player.ABStart;
        }

        public void _UI_Lock()
        {
            if (player.CanDo(AsoK.ACT_LOCK)) _Track(player.SetLocked(!player.IsLocked), K_LOCK);
        }

        public void _UI_Resync()
        {
            if (player.FollowsShared) player._Resync();
            else player.SetFollowShared(true);
            _Mark(D_MAIN | D_SETTINGS);
        }

        public void _UI_Reload()
        {
            if (player.Phase == AsoK.PHASE_FAILED) _Track(player._ReloadForEveryone(), K_RELOAD);
            else player._ReloadLocal();
            _Mark(D_MAIN);
        }

        // Media that failed for everyone starts again for everyone.
        private bool _MayReload()
        {
            return player.Phase != AsoK.PHASE_FAILED || player.CanDo(AsoK.ACT_PLAY_URL) || player.CanDo(AsoK.ACT_RELOAD_ALL);
        }

        // No track is in the viewer's language: the key is unlit, and a press opens the list.
        private bool _NoTrackFits(AsoSubtitles subs)
        {
            return subs.Enabled && subs.SelectedTrack < 0 && subs.TrackCount > 0;
        }

        public void _UI_SubtitleKey()
        {
            if (Utilities.IsValid(player.Subtitles) && _NoTrackFits(player.Subtitles)) _PickTrack();
            else _UI_Subtitles();
        }

        public void _UI_Subtitles()
        {
            AsoSubtitles subs = player.Subtitles;
            if (!Utilities.IsValid(subs)) return;
            subs._SetEnabled(!subs.Enabled);
            if (_NoTrackFits(subs)) _PickTrack();
            _Mark(D_MAIN | D_SETTINGS);
        }

        private void _PickTrack()
        {
            if (!handheld) _ShowPage(PG_TRACKS);
            else if (Utilities.IsValid(panel)) panel._ShowPage(PG_TRACKS);
        }

        public void _UI_Fullscreen()
        {
            if (!Utilities.IsValid(overlay)) return;
            overlay._SetFullscreen(!overlay.Fullscreen);
        }

        public void _OnFullscreenChanged()
        {
            if (_IsFullscreen()) overlay._Say(overlay.exitKeys + GAP + strings._Get(AsoStr.UI_FULLSCREEN_EXIT));
            _Mark(D_MAIN);
        }

        // The slider moves for this viewer only; one request goes out on release.

        public void _UI_SeekDown()
        {
            if (!seekSlider[slot].interactable) return;
            seeking = true;
            skipping = false;
        }

        public void _UI_SeekMove()
        {
            if (seeking) _DrawTime();
        }

        public void _UI_SeekUp()
        {
            if (!seeking) return;
            seeking = false;
            _Seek(seekSlider[slot].value * player.Duration);
        }

        private void _Seek(float wanted)
        {
            if (player.FollowsShared)
            {
                seekWanted = wanted;
                _Track(player.Seek(wanted), P_SEEK);
                return;
            }
            player.LocalSeek(wanted);
            _Mark(D_MAIN);
        }

        private bool _MaySeek()
        {
            return !_Idle() && !player.IsLive && player.Duration > 0f && (!player.FollowsShared || player.CanDo(AsoK.ACT_SEEK));
        }

        public void _UI_SkipBack() { _Skip(-SKIP_SECONDS); }
        public void _UI_SkipAhead() { _Skip(SKIP_SECONDS); }

        // Quick presses are collected into one request, and the bar shows where they lead.
        private void _Skip(float by)
        {
            if (seeking || !_MaySeek()) return;
            float from = skipping || _Pending(P_SEEK) ? seekWanted : player.Position;
            seekWanted = Mathf.Clamp(from + by, 0f, player.Duration);
            skipping = true;
            skipSendAt = Time.realtimeSinceStartup + SKIP_SEND_SECONDS;
            SendCustomEventDelayedSeconds(nameof(_SkipSend), SKIP_SEND_SECONDS);
            _Mark(D_MAIN);
        }

        public void _SkipSend()
        {
            if (!skipping || _Early(nameof(_SkipSend), skipSendAt)) return;
            skipping = false;
            _Seek(seekWanted);
        }

        public void _UI_VolumeMove()
        {
            AsoAudio audioOut = player.Audio;
            if (!Utilities.IsValid(audioOut)) return;
            float wanted = volumeSlider[slot].value;
            if (audioOut.Muted && wanted > 0f) audioOut._SetMuted(false);
            audioOut._SetVolume(wanted);
            _Mark(D_VOLUME);
        }

        public void _UI_Mute()
        {
            AsoAudio audioOut = player.Audio;
            if (!Utilities.IsValid(audioOut)) return;
            audioOut._ToggleMute();
            _Mark(D_VOLUME);
        }

        public void _UI_VolumeDown() { _StepVolume(-0.05f); }
        public void _UI_VolumeUp() { _StepVolume(0.05f); }

        private void _StepVolume(float by)
        {
            AsoAudio audioOut = player.Audio;
            if (!Utilities.IsValid(audioOut)) return;
            if (audioOut.Muted && by > 0f) audioOut._SetMuted(false);
            audioOut._SetVolume(Mathf.Clamp01(Mathf.Round((audioOut.Volume + by) * 20f) / 20f));
            _Mark(D_VOLUME);
        }

        // Every speed change makes AVPro reload, so presses are collected into one request.

        public void _UI_Speed()
        {
            speedOpen = !speedOpen;
            if (speedOpen)
            {
                if (!speedWaiting) speedTarget = player.Speed;
                _KeepSpeedOpen();
            }
            _Mark(D_MAIN);
        }

        public void _UI_SpeedMinus() { _HoldSpeed(-1); }
        public void _UI_SpeedPlus() { _HoldSpeed(1); }
        public void _UI_SpeedRelease() { holdDirection = 0; }
        public void _UI_SpeedReset() { _ChooseSpeed(1f); }

        private void _HoldSpeed(int direction)
        {
            holdDirection = direction;
            holdAt = Time.realtimeSinceStartup + HOLD_FIRST_SECONDS;
            _ChooseSpeed(speedTarget + direction * SPEED_STEP);
            SendCustomEventDelayedSeconds(nameof(_SpeedHold), HOLD_FIRST_SECONDS);
        }

        public void _SpeedHold()
        {
            if (holdDirection == 0 || !speedOpen || _Early(nameof(_SpeedHold), holdAt)) return;
            holdAt = Time.realtimeSinceStartup + HOLD_NEXT_SECONDS;
            _ChooseSpeed(speedTarget + holdDirection * SPEED_STEP);
            SendCustomEventDelayedSeconds(nameof(_SpeedHold), HOLD_NEXT_SECONDS);
        }

        private void _ChooseSpeed(float wanted)
        {
            _KeepSpeedOpen();
            float next = Mathf.Clamp(Mathf.Round(wanted / SPEED_STEP) * SPEED_STEP, player.SpeedMin, player.SpeedMax);
            if (Mathf.Abs(next - speedTarget) < SPEED_STEP * 0.1f) return;
            speedTarget = next;
            speedWaiting = true;
            speedUnsent = true;
            float now = Time.realtimeSinceStartup;
            speedSendAt = Mathf.Max(now + SPEED_SEND_SECONDS, speedSentAt + SPEED_GAP_SECONDS);
            SendCustomEventDelayedSeconds(nameof(_SpeedSend), speedSendAt - now);
            _Mark(D_MAIN);
        }

        public void _SpeedSend()
        {
            if (!speedUnsent || _Early(nameof(_SpeedSend), speedSendAt)) return;
            speedUnsent = false;
            if (Mathf.Abs(player.Speed - speedTarget) < SPEED_STEP * 0.1f)
            {
                speedWaiting = false;
                _Mark(D_MAIN);
                return;
            }
            speedSentAt = Time.realtimeSinceStartup;
            _Track(player.SetSpeed(speedTarget), K_SPEED);
        }

        private void _KeepSpeedOpen()
        {
            speedCloseAt = Time.realtimeSinceStartup + SPEED_IDLE_SECONDS;
            SendCustomEventDelayedSeconds(nameof(_SpeedIdle), SPEED_IDLE_SECONDS);
        }

        public void _SpeedIdle()
        {
            if (!speedOpen || _Early(nameof(_SpeedIdle), speedCloseAt)) return;
            speedOpen = false;
            _Mark(D_MAIN);
        }

        public void _UI_TipRepeat() { _ShowTip(K_REPEAT); }
        public void _UI_TipShuffle() { _ShowTip(K_SHUFFLE); }
        public void _UI_TipAB() { _ShowTip(K_AB); }
        public void _UI_TipSpeed() { _ShowTip(K_SPEED); }
        public void _UI_TipMute() { _ShowTip(K_MUTE); }
        public void _UI_TipSubtitles() { _ShowTip(K_SUBTITLES); }
        public void _UI_TipReload() { _ShowTip(K_RELOAD); }
        public void _UI_TipSettings() { _ShowTip(K_SETTINGS); }
        public void _UI_TipFullscreen() { _ShowTip(K_FULLSCREEN); }
        public void _UI_TipList() { _ShowTip(K_LIST); }
        public void _UI_TipOff() { _ShowTip(-1); }

        private void _ShowTip(int k)
        {
            tipKey = k;
            _DrawTip();
        }

        private int _TipText()
        {
            if (tipKey == K_REPEAT) return _RepeatText();
            if (tipKey == K_SHUFFLE) return AsoStr.UI_SHUFFLE;
            if (tipKey == K_AB) return AsoStr.UI_AB;
            if (tipKey == K_SPEED) return AsoStr.UI_SPEED;
            if (tipKey == K_MUTE) return AsoStr.UI_MUTE;
            if (tipKey == K_SUBTITLES) return AsoStr.UI_SUBTITLES;
            if (tipKey == K_RELOAD) return AsoStr.UI_RELOAD;
            if (tipKey == K_SETTINGS) return AsoStr.UI_SETTINGS;
            if (tipKey == K_FULLSCREEN) return _IsFullscreen() ? AsoStr.UI_FULLSCREEN_EXIT : AsoStr.UI_FULLSCREEN;
            return AsoStr.UI_QUEUE;
        }

        private void _DrawTip()
        {
            if (!Utilities.IsValid(tip)) return;
            Button button = tipKey < 0 ? null : keyButton[slot * K_COUNT + tipKey];
            TextMeshProUGUI label = texts[slot * T_COUNT + T_TIP];
            bool shown = Utilities.IsValid(button) && Utilities.IsValid(label);
            tip.gameObject.SetActive(shown);
            if (!shown) return;
            label.text = strings._Get(_TipText());
            RectTransform at = button.GetComponent<RectTransform>();
            tip.sizeDelta = new Vector2(Mathf.Ceil(_Wide(label)) + 24f, tip.sizeDelta.y);
            tip.anchoredPosition = new Vector2(tip.parent.InverseTransformPoint(at.position).x + at.sizeDelta.x * 0.5f, tip.anchoredPosition.y);
        }

        private bool _IsFullscreen()
        {
            return Utilities.IsValid(overlay) && overlay.Fullscreen;
        }

        // The keys of the phone are too narrow for the mode, and the icon tells it.
        private int _RepeatText()
        {
            int mode = player.RepeatMode;
            if (mode == AsoK.REPEAT_NONE || slot == LAYOUT_MOBILE) return AsoStr.UI_REPEAT;
            return mode == AsoK.REPEAT_ALL ? AsoStr.UI_REPEAT_ALL : AsoStr.UI_REPEAT_ONE;
        }

        private int _Allow(int action)
        {
            return player.CanDo(action) ? 0 : ST_OFF;
        }

        private void _DrawKeys()
        {
            bool idle = _Idle();
            bool live = player.IsLive;
            bool alone = !player.FollowsShared;
            bool paused = _Paused();
            int nothing = idle ? ST_OFF : 0;
            int fixedRate = idle || live ? ST_OFF : 0;

            _KeyIcon(K_PLAY, idle || paused ? IC_PLAY : IC_PAUSE);
            if (idle)
            {
                int start = _StartAction();
                _Key(K_PLAY, start < 0 ? ST_OFF : _Allow(start));
            }
            else _Key(K_PLAY, alone ? 0 : _Allow(AsoK.ACT_PAUSE));
            _Key(K_PREVIOUS, (idle && player.History.Count == 0 ? ST_OFF : 0) | _Allow(AsoK.ACT_ADVANCE));
            _Key(K_NEXT, (idle && !_HasNext() ? ST_OFF : 0) | _Allow(AsoK.ACT_ADVANCE));
            _Key(K_STOP, nothing | _Allow(AsoK.ACT_STOP));
            int skip = _MaySeek() ? 0 : ST_OFF;
            _Key(K_SKIP_BACK, skip);
            _Key(K_SKIP_AHEAD, skip);

            int mode = player.RepeatMode;
            _KeyIcon(K_REPEAT, mode == AsoK.REPEAT_ONE ? IC_REPEAT_ONE : IC_REPEAT_ALL);
            _KeyText(K_REPEAT, strings._Get(_RepeatText()));
            _Key(K_REPEAT, (mode == AsoK.REPEAT_NONE ? 0 : ST_ON) | (live ? ST_OFF : 0) | _Allow(AsoK.ACT_REPEAT));
            _Key(K_SHUFFLE, (player.Shuffle ? ST_ON : 0) | _Allow(AsoK.ACT_SHUFFLE));
            _Key(K_AB, (abArmed || _HasAB() ? ST_ON : 0) | fixedRate | _Allow(AsoK.ACT_AB));
            _DrawSpeed(fixedRate | _Allow(AsoK.ACT_SPEED));

            bool locked = player.IsLocked;
            _KeyIcon(K_LOCK, locked ? IC_LOCK : IC_UNLOCK);
            _KeyText(K_LOCK, strings._Get(locked ? AsoStr.UI_LOCKED : slot == LAYOUT_MOBILE ? AsoStr.UI_OPEN_SHORT : AsoStr.UI_OPEN));
            _Key(K_LOCK, player.CanDo(AsoK.ACT_LOCK) ? 0 : ST_LABEL);
            if (_IsBar())
            {
                keyButton[K_LOCK].gameObject.SetActive(player.CanDo(AsoK.ACT_LOCK));
                lockIcon.sprite = icons[locked ? IC_LOCK : IC_UNLOCK];
                string word = strings._Get(locked ? AsoStr.UI_LOCKED : AsoStr.UI_OPEN);
                if (lockWord.text != word)
                {
                    lockWord.text = word;
                    _Refit(lockWord);
                }
            }

            AsoSubtitles subs = player.Subtitles;
            bool hasSubs = Utilities.IsValid(subs);
            _Key(K_SUBTITLES, (hasSubs && subs.Enabled && subs.SelectedTrack >= 0 && !idle && !live ? ST_ON : 0) | fixedRate | (hasSubs ? 0 : ST_OFF));
            _KeyIcon(K_RESYNC, alone ? IC_FOLLOW : IC_RESYNC);
            _KeyText(K_RESYNC, strings._Get(alone ? AsoStr.UI_FOLLOW : AsoStr.UI_RESYNC));
            _Key(K_RESYNC, alone ? 0 : live && paused ? ST_OFF : nothing);
            _Key(K_RELOAD, _MayReload() ? nothing : ST_OFF);
            _KeyIcon(K_FULLSCREEN, _IsFullscreen() ? IC_FULLSCREEN_EXIT : IC_FULLSCREEN);
            _Key(K_FULLSCREEN, 0);
            _Key(K_LIST, _IsListPage(page) ? ST_ON : 0);
            _Key(K_SETTINGS, slot == LAYOUT_DESKTOP && page != PG_NONE && !_IsListPage(page) ? ST_ON : 0);
            _DrawVolume();
        }

        private void _DrawSpeed(int off)
        {
            if (off != 0) speedOpen = false;
            GameObject box = speedBox[slot];
            if (Utilities.IsValid(box))
            {
                box.SetActive(speedOpen);
                speedHides[slot].SetActive(!speedOpen);
            }
            if (_IsBar())
            {
                RectTransform key = keyButton[K_SPEED].GetComponent<RectTransform>();
                key.sizeDelta = new Vector2(speedOpen ? speedWidths.y : speedWidths.x, key.sizeDelta.y);
            }
            TextMeshProUGUI glyph = keyGlyph[slot * K_COUNT + K_SPEED];
            if (Utilities.IsValid(glyph)) glyph.text = _SpeedText(speedOpen || speedWaiting ? speedTarget : player.Speed);
            _Key(K_SPEED, off | (speedOpen || Mathf.Abs(player.Speed - 1f) > 0.001f ? ST_ON : 0) | (speedWaiting ? ST_PENDING : 0));
            if (!speedOpen) return;
            _Key(K_SPEED_MINUS, speedTarget <= player.SpeedMin + 0.001f ? ST_OFF : 0);
            _Key(K_SPEED_PLUS, speedTarget >= player.SpeedMax - 0.001f ? ST_OFF : 0);
            _Key(K_SPEED_RESET, 0);
        }

        private int _VolumePercent(float volume, bool muted)
        {
            return muted ? 0 : AsoNum.ToIntSat(volume * 100f + 0.5f);
        }

        private void _DrawVolume()
        {
            AsoAudio audioOut = player.Audio;
            if (!Utilities.IsValid(audioOut)) return;
            int percent = _VolumePercent(audioOut.Volume, audioOut.Muted);
            _KeyIcon(K_MUTE, percent == 0 ? IC_MUTE : percent < 35 ? IC_VOLUME_LOW : IC_VOLUME);
            _Key(K_MUTE, 0);
            _Key(K_VOLUME_DOWN, audioOut.Volume <= 0f ? ST_OFF : 0);
            _Key(K_VOLUME_UP, audioOut.Volume >= 1f ? ST_OFF : 0);
            _Text(T_VOLUME, percent.ToString());
            _Switch(W_SPATIAL, audioOut.Spatial, true);
            Slider slider = volumeSlider[slot];
            if (Utilities.IsValid(slider)) slider.SetValueWithoutNotify(percent == 0 ? 0f : audioOut.Volume);
        }

        // True when the title is another one than before.
        private bool _DrawTitle()
        {
            string title = _Idle() ? strings._Get(AsoStr.UI_NOTHING) : _NowTitle();
            _Text(T_TITLE, title);
            bool changed = title != shownTitle;
            shownTitle = title;
            return changed;
        }

        public string _NowTitle()
        {
            string title = _Plain(player.Title);
            // Fetched by this viewer and not yet shared.
            if (title == "" && Utilities.IsValid(player.titles)) title = _Plain(player.titles.LocalTitle);
            return title == "" ? _LinkName(player.UrlMain) : title;
        }

        private string _Plain(string title)
        {
            return title == null ? "" : title.Replace("\u200B", "");
        }

        // A video without a title is shown by its address, without the scheme.
        public string _LinkName(VRCUrl url)
        {
            if (!Utilities.IsValid(url)) return "";
            string link = url.Get();
            int scheme = link.IndexOf("://");
            return scheme < 0 ? link : link.Substring(scheme + 3);
        }

        // For rich text lines, so that a name cannot open a tag.
        public string _Safe(string name)
        {
            return name.Replace("<", "\uFF1C");
        }

        public string _PlayerName(int playerId)
        {
            VRCPlayerApi who = playerId > 0 ? VRCPlayerApi.GetPlayerById(playerId) : null;
            return Utilities.IsValid(who) ? who.displayName : "";
        }

        private void _DrawStatus()
        {
            int icon = -1;
            bool warn = false;
            string text;
            int state = player.LocalState;
            int fail = player.LocalFailClass;
            bool idle = _Idle();
            if (refusal != "")
            {
                icon = IC_WARNING;
                warn = true;
                text = refusal;
            }
            else if (!idle && _Retrying())
            {
                icon = IC_WAIT;
                string left = Mathf.CeilToInt(Mathf.Max(0f, player.RetrySeconds)).ToString();
                int id = _RetryText(fail);
                // The waits after the plan are long, so the viewer reads what went wrong.
                if (id == AsoStr.UI_STATE_RETRY && player.LocalGaveUp) text = strings._Get(_ReasonText(fail)) + " " + strings._Format1(AsoStr.UI_STATE_RETRYIN, left);
                else text = strings._Format1(id, left);
            }
            else if (!idle && fail != AsoK.FAIL_NONE && state != AsoK.L_LOADING)
            {
                icon = IC_WARNING;
                warn = true;
                text = strings._Get(_FailText(fail));
            }
            else if (!player.FollowsShared)
            {
                icon = IC_FOLLOW;
                text = strings._Get(AsoStr.UI_STATE_NOTFOLLOWING);
            }
            else if (!idle && _QuietText(state) >= 0)
            {
                int id = _QuietText(state);
                icon = id == AsoStr.UI_STATE_UNTRUSTED ? IC_LINK : id == AsoStr.UI_STATE_PAUSED ? IC_PAUSE : IC_WAIT;
                text = strings._Get(id);
            }
            else if (_SubtitleNotice() != "")
            {
                icon = IC_WARNING;
                warn = true;
                text = _SubtitleNotice();
            }
            else if (player.IsLocked && !player.CanDo(AsoK.ACT_PAUSE))
            {
                icon = IC_LOCK;
                text = strings._Get(AsoStr.UI_STATE_LOCKED);
            }
            else if (idle)
            {
                bool more = _StartAction() >= 0 || _HasNext() || player.History.Count > 0;
                text = !more && (player.CanDo(AsoK.ACT_ENQUEUE) || player.CanDo(AsoK.ACT_PLAY_URL)) ? strings._Get(AsoStr.UI_STATE_IDLE) : "";
            }
            else
            {
                text = _Credits();
            }
            shownBuffering = player.IsBuffering;
            _PutStatus(icon, warn, text);
            if (_IsBar()) _PlaceStatus(icon == IC_LOCK);
            if (Utilities.IsValid(overlay)) overlay._SetStatus(_StopsThePicture(idle, state, fail) ? text : "");
        }

        // The remote has the slot of the desktop layout too.
        private bool _IsBar()
        {
            return slot == LAYOUT_DESKTOP && !handheld;
        }

        // The word follows the status with the gap of a word group, so both read as one line. A sentence about the lock needs no word.
        private void _PlaceStatus(bool saysLocked)
        {
            bool may = player.CanDo(AsoK.ACT_LOCK);
            bool told = !may && !saysLocked;
            lockTold.SetActive(told);
            float room = may ? statusRoom : statusWholeRoom;
            if (told) room -= _Wide(lockWord) + lockIcon.rectTransform.sizeDelta.x + LOCK_GAPS;
            int f = _FitOf(texts[slot * T_COUNT + T_STATUS]);
            fitShape[f * 6 + 1] = room;
            fitDirty[f] = true;
        }

        // The other statuses can last a whole video, so they stay off the fullscreen picture.
        private bool _StopsThePicture(bool idle, int state, int fail)
        {
            if (refusal != "") return true;
            if (idle) return false;
            return _Retrying() || fail != AsoK.FAIL_NONE && state != AsoK.L_LOADING || player.FollowsShared && _QuietText(state) >= 0;
        }

        private void _PutStatus(int icon, bool warn, string text)
        {
            TextMeshProUGUI line = texts[slot * T_COUNT + T_STATUS];
            TextMeshProUGUI two = texts[slot * T_COUNT + T_STATUS_LONG];
            if (!Utilities.IsValid(line)) return;
            bool wrap = icon >= 0 && Utilities.IsValid(two);
            Image image = wrap ? statusLongIcon[slot] : statusIcon[slot];
            line.gameObject.SetActive(!wrap);
            if (Utilities.IsValid(two))
            {
                two.gameObject.SetActive(wrap);
                statusLongIcon[slot].gameObject.SetActive(wrap);
            }
            if (wrap) line = two;
            line.text = warn ? SEMIBOLD + text : text;
            line.color = palette[warn ? PAL_WARN : PAL_SOFT];
            if (Utilities.IsValid(image))
            {
                image.gameObject.SetActive(icon >= 0);
                if (icon >= 0)
                {
                    image.sprite = icons[icon];
                    image.color = palette[warn ? PAL_WARN : PAL_SOFT];
                }
            }
            if (!wrap) _Refit(line);
        }

        private string _Credits()
        {
            string added = _PlayerName(player.AddedBy);
            string text = added != "" ? strings._Format1(AsoStr.UI_ADDED, _Safe(added)) : player.ListIndex >= 0 ? strings._Get(AsoStr.UI_FROMLIST) : "";
            VRCPlayerApi authority = player.Authority;
            if (!Utilities.IsValid(authority)) return text;
            string synced = strings._Format1(AsoStr.UI_SYNCED, _Safe(authority.displayName));
            return text == "" ? synced : text + GAP + synced;
        }

        private int _QuietText(int state)
        {
            bool waiting = state == AsoK.L_WAIT_SLOT || state == AsoK.L_LOADING;
            if (waiting && player.NeedsUntrustedUrls) return AsoStr.UI_STATE_UNTRUSTED;
            if (state == AsoK.L_WAIT_SLOT) return AsoStr.UI_STATE_WAITSLOT;
            if (state == AsoK.L_LOADING) return AsoStr.UI_STATE_LOADING;
            // Checked before L_HOLD, because a pause also holds the picture.
            if (player.IsPaused) return AsoStr.UI_STATE_PAUSED;
            if (state == AsoK.L_HOLD) return AsoStr.UI_STATE_HOLD;
            if (player.IsBuffering) return AsoStr.UI_STATE_BUFFERING;
            return -1;
        }

        private int _RetryText(int fail)
        {
            if (fail == AsoK.FAIL_RATE_LIMITED) return AsoStr.UI_FAIL_RATELIMITED;
            if (fail == AsoK.FAIL_STREAM_END) return AsoStr.UI_FAIL_STREAMEND;
            if (fail == AsoK.FAIL_STREAM_OFFLINE) return AsoStr.UI_FAIL_CHECKING;
            if (fail == AsoK.FAIL_STALL) return AsoStr.UI_FAIL_SLOW;
            return AsoStr.UI_STATE_RETRY;
        }

        private int _FailText(int fail)
        {
            // The other texts for these failures say to press Reload.
            if (!AsoRetry.IsPermanent(fail) && !_MayReload()) return AsoStr.UI_FAIL_HOST;
            return _ReasonText(fail);
        }

        private int _ReasonText(int fail)
        {
            if (fail == AsoK.FAIL_BLOCKED) return AsoStr.UI_FAIL_BLOCKED;
            if (fail == AsoK.FAIL_INVALID) return AsoStr.UI_FAIL_INVALID;
            if (fail == AsoK.FAIL_PLAYER) return AsoStr.UI_FAIL_PLAYER;
            if (fail == AsoK.FAIL_TIMEOUT) return AsoStr.UI_FAIL_TIMEOUT;
            if (fail == AsoK.FAIL_STALL) return AsoStr.UI_FAIL_STALL;
            if (fail == AsoK.FAIL_INSECURE) return AsoStr.UI_FAIL_INSECURE;
            if (fail == AsoK.FAIL_UNSUPPORTED) return AsoStr.UI_FAIL_UNSUPPORTED;
            if (fail == AsoK.FAIL_KNOWN_DEAD) return AsoStr.UI_FAIL_KNOWNDEAD;
            if (fail == AsoK.FAIL_STREAM_OFFLINE || fail == AsoK.FAIL_STREAM_END) return AsoStr.UI_FAIL_OFFLINE;
            return AsoStr.UI_FAIL_UNKNOWN;
        }

        // Hides the notice that a live stream has no subtitles, which would stay for the whole stream.
        private string _SubtitleNotice()
        {
            AsoSubtitles subs = player.Subtitles;
            return Utilities.IsValid(subs) && subs.Notice != AsoSubtitles.NOTICE_LIVE ? subs.NoticeText : "";
        }

        private void _DrawTime()
        {
            bool idle = _Idle();
            bool live = player.IsLive;
            float length = idle || live ? 0f : player.Duration;
            bool known = length > 0f;
            float at = player.Position;
            Slider slider = seekSlider[slot];
            bool bar = Utilities.IsValid(slider);
            bool waiting = !seeking && (skipping || _Pending(P_SEEK));
            if (seeking && bar) at = slider.value * length;
            else if (waiting) at = seekWanted;

            int second = idle ? -2 : Mathf.FloorToInt(Mathf.Max(0f, at));
            int lengthSecond = known ? Mathf.FloorToInt(length) : -2;
            bool hours = second >= 3600 || lengthSecond >= 3600;
            bool changed = false;
            if (lengthSecond != shownLength)
            {
                shownLength = lengthSecond;
                lengthText = known ? _Clock(lengthSecond, hours) : "";
                _Text(T_DURATION, lengthText);
                changed = true;
            }
            if (second != shownSecond)
            {
                shownSecond = second;
                elapsedText = idle ? "" : _Clock(second, hours);
                _Text(T_ELAPSED, elapsedText);
                changed = true;
            }
            if (changed) _Text(T_TIMES, known ? elapsedText + " / " + lengthText : elapsedText);
            if (!bar) return;

            bool mayMove = _MaySeek();
            liveMark[slot].SetActive(live);
            RectTransform track = seekTrack[slot].rectTransform;
            bool whole = idle && slot == LAYOUT_DESKTOP;
            track.anchoredPosition = new Vector2(whole ? (seekSpare.y - seekSpare.x) * 0.5f : 0f, 0f);
            track.sizeDelta = new Vector2(whole ? seekSpare.x + seekSpare.y : 0f, track.sizeDelta.y);
            seekTrack[slot].color = palette[idle || live ? PAL_SEL : PAL_TRACK];
            slider.interactable = mayMove;
            if (!mayMove) seeking = false;
            seekHandle[slot].SetActive(mayMove);
            seekDot[slot].SetActive(waiting);
            seekFill[slot].SetActive(known);
            float part = known ? Mathf.Clamp01(at / length) : 0f;
            if (!seeking) slider.SetValueWithoutNotify(part);
            _DrawAB(known, length, track.rect.width);
        }

        // FormatMs takes milliseconds in an int, which limits it to 596 hours; only a stream runs longer.
        private string _Clock(int second, bool hours)
        {
            return AsoText.FormatMs(Mathf.Min(second, 2147483) * 1000, hours);
        }

        private void _DrawAB(bool known, float length, float width)
        {
            bool range = known && _HasAB();
            bool start = range || known && abArmed;
            seekBracket[slot].gameObject.SetActive(range);
            seekA[slot].gameObject.SetActive(start);
            seekB[slot].gameObject.SetActive(range);
            if (!start) return;
            float from = Mathf.Round(Mathf.Clamp01((range ? player.ABStart : abFrom) / length) * width);
            float to = Mathf.Round(Mathf.Clamp01(player.ABEnd / length) * width);
            seekA[slot].anchoredPosition = new Vector2(from - 6f, seekA[slot].anchoredPosition.y);
            if (!range) return;
            seekBracket[slot].anchoredPosition = new Vector2(from, seekBracket[slot].anchoredPosition.y);
            seekBracket[slot].sizeDelta = new Vector2(to - from, seekBracket[slot].sizeDelta.y);
            seekB[slot].anchoredPosition = new Vector2(to + 6f, seekB[slot].anchoredPosition.y);
        }

        private bool _DecimalComma()
        {
            string code = strings.Language;
            return code != "en" && code != "ja" && code != "ko" && code != "th" && code != "zh-CN" && code != "zh-HK";
        }

        private string _Hundredths(int value)
        {
            int size = Mathf.Abs(value);
            int rest = size % 100;
            return (value < 0 ? "-" : "") + (size / 100).ToString() + (_DecimalComma() ? "," : ".") + (rest < 10 ? "0" : "") + rest.ToString();
        }

        private string _SpeedText(float speed)
        {
            int value = AsoNum.ToIntSat(speed * 100f + 0.5f);
            if (value % 100 == 0) return (value / 100).ToString() + "\u00D7";
            string text = _Hundredths(value);
            return (value % 10 == 0 ? text.Substring(0, text.Length - 1) : text) + "\u00D7";
        }

        private string _Percent(float part)
        {
            string code = strings.Language;
            string number = AsoNum.ToIntSat(part * 100f + 0.5f).ToString();
            if (code == "tr") return "%" + number;
            return number + (code == "de" || code == "fr" || code == "es" || code == "ru" || code == "uk" ? "\u00A0%" : "%");
        }

        private void _Text(int id, string value)
        {
            TextMeshProUGUI target = texts[slot * T_COUNT + id];
            if (!Utilities.IsValid(target) || target.text == value) return;
            target.text = value;
            // The clock and the volume have fixed boxes and change too often to search for a group.
            if (id < T_ELAPSED || id > T_VOLUME) _Refit(target);
        }

        private void _KeyIcon(int k, int icon)
        {
            Image image = keyIcon[slot * K_COUNT + k];
            if (Utilities.IsValid(image)) image.sprite = icons[icon];
        }

        private void _KeyText(int k, string value)
        {
            TextMeshProUGUI label = keyLabel[slot * K_COUNT + k];
            if (!Utilities.IsValid(label) || label.text == value) return;
            label.text = value;
            _Refit(label);
        }

        private int _StrongText(int k)
        {
            return k == K_LINK_ADD ? AsoStr.UI_ADD : AsoStr.UI_SUB_SUBMIT;
        }

        private void _Key(int k, int state)
        {
            int i = slot * K_COUNT + k;
            Button button = keyButton[i];
            if (!Utilities.IsValid(button)) return;
            if (_Pending(k)) state |= ST_PENDING;
            if ((state & ST_OFF) != 0) state &= ~(ST_ON | ST_WARN);
            if (keyState[i] == state) return;
            keyState[i] = state;

            int style = keyStyle[i];
            bool off = (state & ST_OFF) != 0;
            bool quiet = (state & ST_LABEL) != 0;
            bool on = (state & ST_ON) != 0;
            bool warn = (state & ST_WARN) != 0;
            bool main = !off && !quiet && (style == STYLE_PRIMARY || style == STYLE_STRONG);
            // The play key stands in a tray, so without its accent it has no fill either.
            bool bare = quiet || off && style == STYLE_PRIMARY || style == STYLE_BARE && !on && !warn;

            int fill = PAL_KEY;
            int icon = quiet || !on && Utilities.IsValid(keyLabel[i]) ? PAL_SOFT : PAL_TEXT;
            int label = quiet ? PAL_SOFT : PAL_TEXT;
            if (off)
            {
                icon = PAL_OFF;
                label = PAL_OFF;
            }
            else if (main)
            {
                fill = PAL_ACCENT;
                icon = PAL_INK;
                label = PAL_INK;
            }
            else if (warn)
            {
                fill = PAL_WARN;
                icon = PAL_PANEL;
                label = PAL_PANEL;
            }
            else if (on) fill = PAL_SEL;

            button.interactable = !off && !quiet;
            Color back = palette[fill];
            if (bare) back.a = 0f;
            keyFill[i].color = back;
            if (Utilities.IsValid(keyIcon[i])) keyIcon[i].color = palette[icon];
            if (Utilities.IsValid(keyGlyph[i])) keyGlyph[i].color = palette[label];
            if (Utilities.IsValid(keyLabel[i]))
            {
                keyLabel[i].color = palette[label];
                if (style == STYLE_STRONG) _KeyText(k, (main ? SEMIBOLD : "") + strings._Get(_StrongText(k)));
            }
            if (Utilities.IsValid(keyMark[i])) keyMark[i].enabled = on && !main;
            if (Utilities.IsValid(keyDot[i]))
            {
                keyDot[i].enabled = (state & ST_PENDING) != 0;
                keyDot[i].color = palette[main ? icon : PAL_TEXT];
            }
        }

        // Udon exposes no rectTransform or preferredWidth on a TextMeshPro text, and fontSize only on the base class.
        private RectTransform _Rect(TextMeshProUGUI label)
        {
            return (RectTransform)label.transform;
        }

        private float _Wide(TextMeshProUGUI label)
        {
            return LayoutUtility.GetPreferredWidth((RectTransform)label.transform);
        }

        private void _Size(TMP_Text label, float size)
        {
            label.fontSize = size;
        }

        private void _Refit(TextMeshProUGUI label)
        {
            int f = _FitOf(label);
            if (f >= 0) fitDirty[f] = true;
        }

        private int _FitOf(TextMeshProUGUI label)
        {
            for (int f = fitStart[slot]; f < fitStart[slot + 1]; f++)
            {
                if (fitLabel[f] == label) return f;
            }
            return -1;
        }

        // A text that was never active cannot be measured, so its group waits until its page is shown.
        private void _FitPending()
        {
            for (int f = fitStart[slot]; f < fitStart[slot + 1]; f++)
            {
                if (!fitDirty[f] || !fitLabel[f].gameObject.activeInHierarchy) continue;
                fitDirty[f] = false;
                _Fit(f);
            }
        }

        private void _Fit(int f)
        {
            TextMeshProUGUI label = fitLabel[f];
            Image icon = fitIcon[f];
            bool withIcon = Utilities.IsValid(icon) && icon.gameObject.activeSelf;
            float left = fitShape[f * 6];
            float width = fitShape[f * 6 + 1];
            float lead = withIcon ? fitShape[f * 6 + 2] + fitShape[f * 6 + 3] : 0f;
            float size = fitShape[f * 6 + 4];
            float smallest = fitShape[f * 6 + 5];
            float room = width - lead;

            _Size(label, size);
            float wide = _Wide(label);
            if (wide > room)
            {
                _Size(label, Mathf.Max(smallest, Mathf.Floor(size * room / wide * 2f) * 0.5f));
                wide = Mathf.Min(_Wide(label), room);
            }
            float spare = width - lead - wide;
            if (fitAlign[f] == 1) left += spare * 0.5f;
            else if (fitAlign[f] == 2) left += spare;
            if (withIcon) icon.rectTransform.anchoredPosition = new Vector2(left, icon.rectTransform.anchoredPosition.y);
            fitRect[f].anchoredPosition = new Vector2(left + lead, fitRect[f].anchoredPosition.y);
            // One extra unit, so that rounding does not cut a fitting text to an ellipsis.
            fitRect[f].sizeDelta = new Vector2(wide + 1f, fitRect[f].sizeDelta.y);
        }
    }
}
