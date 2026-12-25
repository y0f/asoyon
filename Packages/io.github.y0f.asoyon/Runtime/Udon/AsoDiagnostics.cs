// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using TMPro;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Network;
using VRC.SDK3.UdonNetworkCalling;
using VRC.SDKBase;
using Asoyon.Core;

namespace Asoyon
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoDiagnostics : UdonSharpBehaviour
    {
        public const string PREFIX = "[asoyon] ";
        public const int RING = 200;
        public const int PANEL_LINES = 10;

        public const double ROLL_WINDOW = 6.0;
        public const double ROLL_INTERVAL = 10.0;
        public const float ROLL_SPREAD = 3f;
        public const int ROLL_TEXT = 24;

        // The flags in the first number of a reply.
        private const int ROLL_VR = 1 << 12;
        private const int ROLL_AUTHORITY = 1 << 13;
        private const int ROLL_NEEDS_UNTRUSTED = 1 << 14;
        private const int ROLL_GAVE_UP = 1 << 15;
        private const int ROLL_NOT_FOLLOWING = 1 << 28;
        private const int ROLL_NO_STATE = 1 << 29;
        private const int ROLL_SEES_LIVE = 1 << 30;

        public AsoPlayer player;
        public AsoStrings strings;
        public bool panelEnabled;
        public string version = "";

        [Header("Panel")]
        public GameObject panel;
        // Smaller in VR, where the panel is read from close by.
        public float vrScale = 0.43f;
        public TMP_Text titleText;
        public TMP_Text versionText;
        // One each for shared, local, scheduler, network, kernel.
        public TMP_Text[] groupTitles;
        public TMP_Text[] groupNames;
        public TMP_Text[] groupValues;
        public TMP_Text logText;
        // Moves down while more requests are pending than the network group has room for.
        public RectTransform kernelGroup;
        public float rowHeight = 26f;
        // See AsoUI: the palettes a viewer chooses from, and the token of each coloured graphic.
        public Color[] palettes;
        public Graphic[] paint;
        public int[] paintToken;
        public string textTag = "<color=#f2f2f2>";
        public string warnTag = "<color=#ffc27a>";
        public string litTag = "<color=#f2f2f2>";

        private const int KINDS = 16;
        private const int REPLIES = 4;
        private const int PENDING_ROWS = 7;
        private const int STAMPS_FIT = 30;
        private const int FLAGS_FIT = 26;
        private const int DETAIL_FIT = 92;
        private const double WRAP_MS = 4294967296.0;

        private bool _ready;
        private string _name;
        private object[] _bag;
        private bool _timed;

        private string[] _ringLevel;
        private string[] _ringCode;
        private int[] _ringTime;
        private string[] _ringText;
        private int _ringHead;
        private int _ringCount;

        private int[] _kindId;
        private int[] _kind;
        private int _kindHead;
        private int _role;
        private int _epoch;
        private int _media;
        private int _loadMedia;
        private int _loadAttempt;
        private double _loadAt;
        private int _seeks;
        private int _queueCount;
        private int _queueRev;

        private bool _visible;
        private bool _refreshing;
        private float _kernelY;

        private int _rollNonce;
        private double _rollAt;
        private bool _rolled;
        private int[] _rollId;
        private int[] _rollCall;
        private int[] _rollA;
        private int[] _rollB;
        private int[] _rollC;
        private string[] _rollText;
        private int _rollCount;
        private int[] _replyNonce;
        private int _replyCount;

        public bool PanelVisible
        {
            get { return _visible; }
        }

        public int LogCount
        {
            get { return _ringCount; }
        }

        // age 0 is the newest line.
        public string LogLine(int age)
        {
            if (age < 0 || age >= _ringCount) return "";
            int at = Slot(age);
            return Compose(_ringLevel[at], _ringCode[at], _ringTime[at], _ringText[at]);
        }

        private void Start()
        {
            EnsureInit();
            Localize();
            VRCPlayerApi local = Networking.LocalPlayer;
            if (Utilities.IsValid(panel) && Utilities.IsValid(local) && local.IsUserInVR()) panel.transform.localScale *= vrScale;
            _SetPanelVisible(panelEnabled || _visible);
        }

        private void OnEnable()
        {
            // Udon drops delayed events while the behaviour is disabled.
            _refreshing = false;
            _replyCount = 0;
            if (_visible) Schedule();
        }

        private void EnsureInit()
        {
            if (_ready) return;
            _ready = true;
            if (version == null) version = "";
            _ringLevel = new string[RING];
            _ringCode = new string[RING];
            _ringTime = new int[RING];
            _ringText = new string[RING];
            _kindId = new int[KINDS];
            _kind = new int[KINDS];
            _replyNonce = new int[REPLIES];
            _rollId = new int[0];
            _rollCall = new int[0];
            _rollA = new int[0];
            _rollB = new int[0];
            _rollC = new int[0];
            _rollText = new string[0];
            _queueCount = -1;
            if (Utilities.IsValid(kernelGroup)) _kernelY = kernelGroup.anchoredPosition.y;
        }

        // keyValues is "key=value key=value". Spaces inside a value and full URLs are removed.
        public void _Log(int level, int code, string keyValues)
        {
            Write(level, code, Clean(keyValues));
        }

        // The shell calls this after every AsoKernel.Step, before it executes the commands. A steady tick logs nothing.
        public void _OnStep(object[] bag, int[] cmdI, double[] cmdD, int count)
        {
            EnsureInit();
            _bag = bag;
            int[] bi = (int[])bag[AsoK.BAG_I];
            if (bi[AsoK.I_ROLE] != _role || (_role == AsoK.R_AUTHORITY && bi[AsoK.I_AUTH_SEQ] != _epoch)) LogRole(bi);
            for (int k = 0; k < count; k++)
            {
                int at = k * 4;
                int i0 = cmdI[at + 1];
                int i1 = cmdI[at + 2];
                int i2 = cmdI[at + 3];
                switch (cmdI[at])
                {
                    case AsoK.CMD_LOG:
                        LogKernel(bi, i0, i1, i2, cmdD[k]);
                        break;
                    case AsoK.CMD_RAISE:
                        LogRaise(i0, i1, cmdD[k]);
                        break;
                    case AsoK.CMD_BACKEND_LOAD:
                        LogGrant(bi, i0);
                        break;
                    case AsoK.CMD_BACKEND_STOP:
                        if (_loadMedia == 0) break;
                        Write(AsoK.LOG_INFO, AsoK.LC_LOAD_STOP, "media=" + Int(_loadMedia));
                        _loadMedia = 0;
                        break;
                    case AsoK.CMD_SEND_REQUEST:
                        LogResend(i0);
                        break;
                    case AsoK.CMD_REQUEST_RESULT:
                        LogResult(i0, i1, i2);
                        break;
                    case AsoK.CMD_SERIALIZE_CORE:
                        Write(AsoK.LOG_INFO, AsoK.LC_NET_SERIALIZE, "obj=CORE rev=" + Int(bi[AsoK.I_REV]));
                        break;
                    case AsoK.CMD_SERIALIZE_QUEUE:
                        Write(AsoK.LOG_INFO, AsoK.LC_NET_SERIALIZE, "obj=QUEUE rev=" + Int(bi[AsoK.I_QREV]));
                        // Only a received queue raises an event, and the authority's own never arrives.
                        LogQueue(bi);
                        break;
                    case AsoK.CMD_SERIALIZE_HISTORY:
                        Write(AsoK.LOG_INFO, AsoK.LC_NET_SERIALIZE, "obj=HISTORY rev=" + Int(bi[AsoK.I_HREV]));
                        break;
                    case AsoK.CMD_TAKE_OWNERSHIP:
                        Write(AsoK.LOG_WARN, AsoK.LC_AUTH_TAKEOVER, "from=" + Int(bi[AsoK.I_OWNER_ID]));
                        break;
                    case AsoK.CMD_SEND_SYNC_PLEASE:
                        Write(AsoK.LOG_WARN, AsoK.LC_NET_REPAIR, "obj=" + ObjectNames(i0));
                        break;
                }
            }
        }

        // The shell calls this with the result of AsoKernel.PostRequest. Requests are logged here and not at CMD_SEND_REQUEST,
        // because the authority's own requests are never sent as events.
        public void _OnRequest(object[] bag, int kind, int reqId)
        {
            EnsureInit();
            _bag = bag;
            if (reqId == -1)
            {
                int refusal = ((int[])bag[AsoK.BAG_I])[AsoK.I_LAST_REFUSAL];
                Write(AsoK.LOG_WARN, AsoK.LC_REQ_REFUSE, "id=0 kind=" + KindName(kind) + " res=" + ResultName(refusal));
                return;
            }
            _kindId[_kindHead] = reqId;
            _kind[_kindHead] = kind;
            _kindHead = (_kindHead + 1) % KINDS;
            Write(AsoK.LOG_INFO, AsoK.LC_REQ_SEND, "id=" + Int(reqId) + " kind=" + KindName(kind));
        }

        private void LogRole(int[] bi)
        {
            int role = bi[AsoK.I_ROLE];
            int seq = bi[AsoK.I_AUTH_SEQ];
            _role = role;
            if (role == AsoK.R_CLAIM)
            {
                Write(AsoK.LOG_INFO, AsoK.LC_AUTH_CLAIM, "reason=" + (bi[AsoK.I_CLAIM_REASON] == AsoK.CLAIM_CHALLENGED ? "CHALLENGED" : "NEW"));
            }
            else if (role == AsoK.R_PASSIVE)
            {
                Write(AsoK.LOG_WARN, AsoK.LC_AUTH_PASSIVE, "reason=" + (bi[AsoK.I_PASSIVE_REASON] == AsoK.PASSIVE_WOKE ? "WOKE" : "NO_STATE"));
            }
            else if (role == AsoK.R_AUTHORITY)
            {
                int code = seq == _epoch ? AsoK.LC_AUTH_RESUME : AsoK.LC_AUTH_BECOME;
                _epoch = seq;
                Write(AsoK.LOG_INFO, code, "id=" + Int(bi[AsoK.I_AUTH_ID]) + " seq=" + Int(seq));
            }
        }

        private void LogKernel(int[] bi, int level, int code, int value, double number)
        {
            string text = "n=" + Int(value);
            if (code == AsoK.LC_SYNC_SEEK)
            {
                _seeks++;
                double lead = ((double[])_bag[AsoK.BAG_D])[AsoK.D_SEEK_LEAD];
                text = "err=" + Ms(number) + " lead=" + Ms(lead) + " cause=" + (value == AsoK.SEEK_WRAP ? "WRAP" : "DRIFT");
            }
            else if (code == AsoK.LC_SYNC_GAVE_UP) text = "tol=" + Ms(number);
            else if (code == AsoK.LC_NET_BYTES) text = "obj=" + ObjectNames(AsoNum.ToIntSat(number)) + " n=" + Int(value);
            else if (code == AsoK.LC_MEDIA_ADVANCE)
            {
                text = "media=" + Int(bi[AsoK.I_MEDIA_ID]) + " from=" + Int(_media)
                    + " reason=" + (value == AsoK.REASON_FAIL ? "FAIL" : "END") + " dir=" + Int(AsoNum.ToIntSat(number));
            }
            Write(level, code, text);
        }

        private void LogRaise(int what, int value, double number)
        {
            int[] bi = (int[])_bag[AsoK.BAG_I];
            double[] bd = (double[])_bag[AsoK.BAG_D];
            switch (what)
            {
                case AsoK.RAISE_MEDIA_CHANGED:
                    _media = value;
                    _seeks = 0;
                    _loadAttempt = 0;
                    if (value == 0) return;
                    Write(AsoK.LOG_INFO, AsoK.LC_MEDIA_START, "media=" + Int(value) + " host=" + HostOf(AsoK.U_MAIN));
                    return;
                case AsoK.RAISE_END:
                    Write(AsoK.LOG_INFO, AsoK.LC_MEDIA_END, "media=" + Int(_media));
                    return;
                case AsoK.RAISE_READY:
                    Write(AsoK.LOG_INFO, AsoK.LC_LOAD_READY, "media=" + Int(_media) + " ms=" + Ms(bd[AsoK.D_NOW_LOCAL] - _loadAt)
                        + " backend=" + BackendName(bi[AsoK.I_ACTIVE_BACKEND]));
                    return;
                case AsoK.RAISE_RETRY:
                    Write(AsoK.LOG_WARN, AsoK.LC_LOAD_FAIL, "media=" + Int(_media) + " class=" + FailName(value) + " attempt=" + Int(_loadAttempt)
                        + " retry=" + Ms(number));
                    return;
                case AsoK.RAISE_ERROR:
                    Write(AsoK.LOG_WARN, AsoK.LC_LOAD_FAIL, "media=" + Int(_media) + " class=" + FailName(value) + " attempt=" + Int(_loadAttempt));
                    return;
                case AsoK.RAISE_QUEUE_CHANGED:
                    LogQueue(bi);
                    return;
            }
        }

        private void LogQueue(int[] bi)
        {
            int count = ((int[])_bag[AsoK.BAG_Q_ID]).Length;
            int rev = bi[AsoK.I_QREV];
            if (count == _queueCount && rev == _queueRev) return;
            _queueCount = count;
            _queueRev = rev;
            Write(AsoK.LOG_INFO, AsoK.LC_QUEUE_STATE, "n=" + Int(count) + " rev=" + Int(rev));
        }

        private void LogGrant(int[] bi, int urlSlot)
        {
            double[] bd = (double[])_bag[AsoK.BAG_D];
            _loadMedia = bi[AsoK.I_APPLIED_MEDIA_ID];
            _loadAttempt = bi[AsoK.I_ATTEMPT];
            _loadAt = bd[AsoK.D_NOW_LOCAL];
            Write(AsoK.LOG_INFO, AsoK.LC_LOAD_GRANT, "media=" + Int(_loadMedia) + " prio=" + Int(bi[AsoK.I_WAIT_PRIO])
                + " wait=" + Ms(_loadAt - bd[AsoK.D_WAIT_SLOT_SINCE]) + " attempt=" + Int(_loadAttempt)
                + " backend=" + BackendName(bi[AsoK.I_ACTIVE_BACKEND]) + " host=" + HostOf(urlSlot) + " hash=" + AsoText.Hex8(bi[AsoK.I_URL_HASH]));
        }

        private void LogResend(int slot)
        {
            int[] pending = (int[])_bag[AsoK.BAG_PEND_I];
            int at = slot * AsoK.P_STRIDE;
            int tries = pending[at + AsoK.P_TRIES];
            if (tries < 2) return;
            Write(AsoK.LOG_WARN, AsoK.LC_REQ_RESEND, "id=" + Int(pending[at + AsoK.P_REQ_ID]) + " kind=" + KindName(pending[at + AsoK.P_KIND])
                + " tries=" + Int(tries));
        }

        private void LogResult(int reqId, int result, int tries)
        {
            EnsureInit();
            string kind = "UNKNOWN";
            for (int i = 0; i < KINDS; i++)
            {
                if (_kindId[i] == reqId && _kind[i] != 0) kind = KindName(_kind[i]);
            }
            // These four are the outcome of a request; every other code is a refusal.
            bool answered = result == AsoK.RES_OK || result == AsoK.RES_STALE || result == AsoK.RES_NOT_OWNER || result == AsoK.RES_TIMEOUT;
            Write(result == AsoK.RES_OK ? AsoK.LOG_INFO : AsoK.LOG_WARN, answered ? AsoK.LC_REQ_RESULT : AsoK.LC_REQ_REFUSE,
                "id=" + Int(reqId) + " kind=" + kind + " res=" + ResultName(result) + " tries=" + Int(tries));
        }

        private void Write(int level, int code, string text)
        {
            if (level == AsoK.LOG_VERBOSE && !panelEnabled) return;
            EnsureInit();
            int time = NextTime();
            _ringHead = (_ringHead + 1) % RING;
            if (_ringCount < RING) _ringCount++;
            string letter = LevelName(level);
            string name = CodeName(code);
            _ringLevel[_ringHead] = letter;
            _ringCode[_ringHead] = name;
            _ringTime[_ringHead] = time;
            _ringText[_ringHead] = text;
            Debug.Log(Compose(letter, name, time, text));
        }

        private string Compose(string level, string code, int time, string text)
        {
            return PREFIX + level + " " + code + " t=" + Int(time) + " p=" + PlayerName() + (text.Length > 0 ? " " + text : "");
        }

        private int Slot(int age)
        {
            return (_ringHead - age + RING) % RING;
        }

        // Uses the time of the shell's last step: a separate clock would put a line outside a step ahead of the next step's lines.
        // The server clock can be set back; log times then stay the same until it catches up.
        private int NextTime()
        {
            int last = _timed ? _ringTime[_ringHead] : 0;
            object[] bag = Bag();
            if (bag == null) return last;
            double ms = Math.Floor(((double[])bag[AsoK.BAG_D])[AsoK.D_NOW_SERVER] * 1000.0);
            if (!AsoNum.IsFinite(ms)) return last;
            if (_timed && Wrapped(ms - last) < 0.0) return last;
            _timed = true;
            return AsoNum.ToIntSat(Wrapped(ms));
        }

        private double Wrapped(double ms)
        {
            return ms - Math.Floor((ms + WRAP_MS * 0.5) / WRAP_MS) * WRAP_MS;
        }

        // The creator names the prefab root; the behaviour itself always sits on "Sync".
        private string PlayerName()
        {
            if (_name != null) return _name;
            Transform root = Utilities.IsValid(player) ? player.transform : transform;
            if (Utilities.IsValid(root.parent)) root = root.parent;
            string text = root.name.Replace(" ", "_").Replace("\t", "_").Replace("\n", "_").Replace("\r", "_");
            _name = text.Length > 0 ? text : "?";
            return _name;
        }

        private string Clean(string keyValues)
        {
            if (string.IsNullOrEmpty(keyValues)) return "";
            char[] split = { ' ', '\t', '\n', '\r', '\u00A0', '\u2028', '\u2029', '\u3000' };
            string[] tokens = keyValues.Split(split);
            string text = "";
            for (int i = 0; i < tokens.Length; i++)
            {
                string token = tokens[i];
                if (token.Length == 0) continue;
                int equals = token.IndexOf('=');
                if (token.IndexOf("://", StringComparison.Ordinal) >= 0)
                {
                    string value = equals >= 0 && equals < token.IndexOf("://", StringComparison.Ordinal) ? token.Substring(equals + 1) : token;
                    token = token.Substring(0, token.Length - value.Length) + UrlValue(value);
                    equals = token.IndexOf('=');
                }
                if (text.Length == 0) text = equals > 0 ? token : "text=" + token;
                else text = text + (equals > 0 ? " " : "_") + token;
            }
            return text;
        }

        private string UrlValue(string url)
        {
            string host = AsoHost.Host(url);
            return (host == null ? "invalid" : host) + "#" + AsoText.Hex8(AsoUrl.Hash(url));
        }

        private string HostOf(int urlSlot)
        {
            VRCUrl url = AsoLoad.Url(_bag, urlSlot);
            string host = url == null ? null : AsoHost.Host(url.Get());
            return host == null ? "invalid" : host;
        }

        public bool RollCallDone
        {
            get { return _rolled && Now() - _rollAt > ROLL_WINDOW; }
        }

        public int RollAnswerCount
        {
            get
            {
                int count = 0;
                if (!_rolled) return count;
                for (int i = 0; i < _rollCount; i++)
                {
                    if (_rollCall[i] == _rollNonce) count++;
                }
                return count;
            }
        }

        public bool RollAnswered(int playerId)
        {
            return Answer(playerId) >= 0;
        }

        // Up to two lines for the host's list. First: "PC, VR · AVPro · 1920×1080", or what is wrong in place of the last parts.
        // Second: the state, with "!" in front when it needs the host's attention and "~" while the client is still working.
        // The second line is missing when the player did not answer in time.
        public string RollSummary(int playerId)
        {
            int at = -1;
            for (int i = 0; i < _rollCount; i++)
            {
                if (_rollId[i] == playerId) at = i;
            }
            string platform = "";
            if (at >= 0)
            {
                int kind = (_rollA[at] >> 10) & 3;
                platform = kind == AsoK.PLATFORM_ANDROID ? "Android" : kind == AsoK.PLATFORM_IOS ? "iOS" : "PC";
                if ((_rollA[at] & ROLL_VR) != 0) platform += ", VR";
            }
            if (Answer(playerId) >= 0) return Join(platform, RollDetail(at)) + "\n" + RollStatus(at);
            if (Suspended(playerId)) platform = Join(platform, Text(AsoStr.DIAGNOSTICS_ROLL_SUSPENDED));
            return RollCallDone ? platform : platform + "\n~" + Text(AsoStr.DIAGNOSTICS_ROLL_WAITING);
        }

        private string RollStatus(int at)
        {
            int failure = (_rollA[at] >> 4) & 0xF;
            switch (_rollA[at] & 0xF)
            {
                case AsoK.L_NONE: return ((_rollA[at] & ROLL_NO_STATE) != 0 ? "~" : "") + Text(AsoStr.DIAGNOSTICS_ROLL_IDLE);
                case AsoK.L_LOADING: return "~" + Text(AsoStr.DIAGNOSTICS_ROLL_LOADING);
                case AsoK.L_PLAYING: return Text(AsoStr.DIAGNOSTICS_ROLL_PLAYING);
                case AsoK.L_ENDED: return Text(AsoStr.DIAGNOSTICS_ROLL_ENDED);
                case AsoK.L_RETRY_WAIT: return "~" + Text(AsoStr.DIAGNOSTICS_ROLL_RETRYING);
                case AsoK.L_STOPPED: return "!" + Text(failure == AsoK.FAIL_BLOCKED ? AsoStr.DIAGNOSTICS_ROLL_BLOCKED : AsoStr.DIAGNOSTICS_ROLL_FAILED);
                case AsoK.L_HOLD:
                    if (HeldByAPause(at)) return Text(AsoStr.DIAGNOSTICS_ROLL_PAUSED);
                    break;
            }
            return "~" + Text(AsoStr.DIAGNOSTICS_ROLL_WAITING);
        }

        // Ready but not playing: paused for everyone, or by a viewer who does not follow the others.
        private bool HeldByAPause(int at)
        {
            if ((_rollA[at] & ROLL_NOT_FOLLOWING) != 0) return true;
            object[] bag = Bag();
            return bag != null && (((int[])bag[AsoK.BAG_I])[AsoK.I_FLAGS] & AsoK.F_PAUSED) != 0;
        }

        public void _StartRollCall()
        {
            EnsureInit();
            if (!Utilities.IsValid(player) || (_rolled && Now() - _rollAt < ROLL_INTERVAL)) return;
            int before = _rollNonce;
            double at = _rollAt;
            bool rolled = _rolled;
            int nonce = UnityEngine.Random.Range(1, int.MaxValue);
            // The host receives its own roll-call inside the send, so the nonce is set first.
            _rollNonce = nonce;
            _rollAt = Now();
            _rolled = true;
            if (player.RollCall(nonce))
            {
                Write(AsoK.LOG_INFO, AsoK.LC_ROLL_CALL, "nonce=" + Int(nonce));
                return;
            }
            _rollNonce = before;
            _rollAt = at;
            _rolled = rolled;
        }

        public void _OnRollCall(int nonce)
        {
            EnsureInit();
            if (_replyCount == REPLIES) return;
            _replyNonce[_replyCount] = nonce;
            _replyCount++;
            SendCustomEventDelayedSeconds(nameof(_T_Reply), UnityEngine.Random.Range(0f, ROLL_SPREAD));
        }

        public void _T_Reply()
        {
            if (_replyCount == 0) return;
            int nonce = _replyNonce[0];
            _replyCount--;
            for (int i = 0; i < _replyCount; i++) _replyNonce[i] = _replyNonce[i + 1];
            object[] bag = Bag();
            if (bag == null) return;
            player.RollReply(nonce, PackA(bag), ((int[])bag[AsoK.BAG_I])[AsoK.I_APPLIED_MEDIA_ID], PackC(bag), PackText());
        }

        public void _OnRollReply(int playerId, int nonce, int packedA, int packedB, int packedC, string text)
        {
            if (!_rolled || nonce != _rollNonce || Now() - _rollAt > ROLL_WINDOW) return;
            int at = -1;
            for (int i = 0; i < _rollCount; i++)
            {
                if (_rollId[i] == playerId) at = i;
            }
            if (at < 0)
            {
                if (_rollCount == _rollId.Length) GrowRoll();
                at = _rollCount;
                _rollCount++;
                _rollId[at] = playerId;
            }
            _rollCall[at] = nonce;
            _rollA[at] = packedA;
            _rollB[at] = packedB;
            _rollC[at] = packedC;
            _rollText[at] = Reply(text);
            Write(AsoK.LOG_INFO, AsoK.LC_ROLL_REPLY, "id=" + Int(playerId) + " media=" + Int(packedB) + " state=" + LocalName(packedA & 0xF)
                + " class=" + FailName((packedA >> 4) & 0xF) + " err=" + Int((packedC << 16) >> 16) + " seeks=" + Int((packedC >> 24) & 0xFF));
        }

        // Any client in the instance can send this event, so the text is cleaned and cut here too.
        private string Reply(string text)
        {
            if (text == null) return "";
            return AsoText.CleanTitle(text.Length > ROLL_TEXT ? text.Substring(0, ROLL_TEXT) : text);
        }

        private int Answer(int playerId)
        {
            if (!_rolled) return -1;
            for (int i = 0; i < _rollCount; i++)
            {
                if (_rollId[i] == playerId) return _rollCall[i] == _rollNonce ? i : -1;
            }
            return -1;
        }

        private void GrowRoll()
        {
            int size = _rollCount + 16;
            _rollId = Grown(_rollId, size);
            _rollCall = Grown(_rollCall, size);
            _rollA = Grown(_rollA, size);
            _rollB = Grown(_rollB, size);
            _rollC = Grown(_rollC, size);
            string[] texts = new string[size];
            Array.Copy(_rollText, texts, _rollCount);
            _rollText = texts;
        }

        private int[] Grown(int[] from, int size)
        {
            int[] to = new int[size];
            Array.Copy(from, to, from.Length);
            return to;
        }

        private string RollDetail(int at)
        {
            int a = _rollA[at];
            int local = a & 0xF;
            int failure = (a >> 4) & 0xF;
            if (local == AsoK.L_STOPPED) return Text(FailText(failure));
            if ((a & ROLL_NO_STATE) != 0) return Text(AsoStr.DIAGNOSTICS_ROLL_NOSTATE);
            object[] bag = Bag();
            if (bag != null && _rollB[at] != ((int[])bag[AsoK.BAG_I])[AsoK.I_MEDIA_ID]) return Text(AsoStr.DIAGNOSTICS_ROLL_OTHERMEDIA);
            int backend = (a >> 8) & 3;
            string kind = backend == AsoK.BACKEND_AUTO ? "" : BackendName(backend);
            if (local == AsoK.L_LOADING || local == AsoK.L_RETRY_WAIT || local == AsoK.L_WAIT_SLOT)
            {
                return Join(kind, Text(AsoStr.DIAGNOSTICS_ROLL_ATTEMPT).Replace("{0}", Int((a >> 16) & 0xF)));
            }
            if ((a & ROLL_NOT_FOLLOWING) != 0) return Text(AsoStr.DIAGNOSTICS_ROLL_NOTFOLLOWING);
            if ((a & ROLL_SEES_LIVE) != 0) return Text(AsoStr.DIAGNOSTICS_ROLL_LIVE);
            if (local == AsoK.L_PLAYING)
            {
                int err = (_rollC[at] << 16) >> 16;
                int off = err < 0 ? -err : err;
                bool gaveUp = (a & ROLL_GAVE_UP) != 0;
                if (off > ((_rollC[at] >> 16) & 0xFF) * 20 && off >= 100)
                {
                    int key = err < 0 ? AsoStr.DIAGNOSTICS_ROLL_BEHIND : AsoStr.DIAGNOSTICS_ROLL_AHEAD;
                    string far = Text(key).Replace("{0}", Fixed(off / 1000.0, 1));
                    return gaveUp ? Join(Text(AsoStr.DIAGNOSTICS_ROLL_GAVEUP), far) : far;
                }
                if (gaveUp) return Text(AsoStr.DIAGNOSTICS_ROLL_GAVEUP);
            }
            string size = _rollText[at];
            int space = size.IndexOf(' ');
            if (space >= 0) size = size.Substring(0, space);
            return Join(kind, size == "0x0" ? "" : size.Replace("x", "\u00D7"));
        }

        private int FailText(int failure)
        {
            switch (failure)
            {
                case AsoK.FAIL_RATE_LIMITED: return AsoStr.DIAGNOSTICS_FAIL_RATE;
                case AsoK.FAIL_BLOCKED: return AsoStr.DIAGNOSTICS_FAIL_BLOCKED;
                case AsoK.FAIL_INVALID: return AsoStr.DIAGNOSTICS_FAIL_INVALID;
                case AsoK.FAIL_PLAYER: return AsoStr.DIAGNOSTICS_FAIL_PLAYER;
                case AsoK.FAIL_TIMEOUT: return AsoStr.DIAGNOSTICS_FAIL_TIMEOUT;
                case AsoK.FAIL_STALL: return AsoStr.DIAGNOSTICS_FAIL_STALL;
                case AsoK.FAIL_INSECURE: return AsoStr.DIAGNOSTICS_FAIL_INSECURE;
                case AsoK.FAIL_UNSUPPORTED: return AsoStr.DIAGNOSTICS_FAIL_UNSUPPORTED;
                case AsoK.FAIL_KNOWN_DEAD: return AsoStr.DIAGNOSTICS_FAIL_DEAD;
                case AsoK.FAIL_STREAM_OFFLINE: return AsoStr.DIAGNOSTICS_FAIL_OFFLINE;
                case AsoK.FAIL_STREAM_END: return AsoStr.DIAGNOSTICS_FAIL_STREAMEND;
                default: return AsoStr.DIAGNOSTICS_FAIL_UNKNOWN;
            }
        }

        private bool Suspended(int playerId)
        {
            object[] bag = Bag();
            int row = bag == null ? -1 : AsoRole.RosterIndex(bag, playerId);
            return row >= 0 && (((int[])bag[AsoK.BAG_ROSTER_I])[row * AsoK.RS_STRIDE + AsoK.RS_FLAGS] & AsoK.RF_SUSPENDED) != 0;
        }

        private int PackA(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            int a = (bi[AsoK.I_LOCAL] & 0xF) | ((bi[AsoK.I_LOCAL_FAIL_CLASS] & 0xF) << 4) | ((bi[AsoK.I_ACTIVE_BACKEND] & 3) << 8)
                | ((bi[AsoK.I_PLATFORM] & 3) << 10) | (Capped(bi[AsoK.I_ATTEMPT], 15) << 16);
            VRCPlayerApi local = Networking.LocalPlayer;
            if (Utilities.IsValid(local) && local.IsUserInVR()) a |= ROLL_VR;
            if (bi[AsoK.I_ROLE] == AsoK.R_AUTHORITY) a |= ROLL_AUTHORITY;
            if (player.NeedsUntrustedUrls) a |= ROLL_NEEDS_UNTRUSTED;
            if (bi[AsoK.I_SYNC_GAVE_UP] != 0) a |= ROLL_GAVE_UP;
            a |= (VersionPart(1) << 20) | (VersionPart(2) << 24);
            if (bi[AsoK.I_FOLLOW_SHARED] == 0) a |= ROLL_NOT_FOLLOWING;
            if (bi[AsoK.I_HAS_STATE] == 0) a |= ROLL_NO_STATE;
            bool sharedLive = (bi[AsoK.I_FLAGS] & AsoK.F_LIVE_HINT) != 0 || bd[AsoK.D_DURATION] < 0.0;
            if (!sharedLive && AsoLoad.ObservesLive(bag)) a |= ROLL_SEES_LIVE;
            return a;
        }

        private int PackC(object[] bag)
        {
            int err = ErrMs(bag);
            if (err > short.MaxValue) err = short.MaxValue;
            if (err < short.MinValue) err = short.MinValue;
            int tolerance = Capped(AsoNum.ToIntSat(((double[])bag[AsoK.BAG_D])[AsoK.D_TOL] * 50.0 + 0.5), 255);
            return (err & 0xFFFF) | (tolerance << 16) | (Capped(_seeks, 255) << 24);
        }

        private string PackText()
        {
            Texture texture = player.PeekVideoTexture;
            string size = Utilities.IsValid(texture) ? Int(texture.width) + "x" + Int(texture.height) : "0x0";
            string text = size + " " + (Utilities.IsValid(strings) ? strings.Language : VRCPlayerApi.GetCurrentLanguage());
            return text.Length > ROLL_TEXT ? text.Substring(0, ROLL_TEXT) : text;
        }

        private int VersionPart(int index)
        {
            string[] parts = version.Split('.');
            if (index >= parts.Length) return 0;
            char[] digits = parts[index].ToCharArray();
            return Capped(AsoText.ParseInt(digits, 0, digits.Length), 15);
        }

        private int Capped(int value, int max)
        {
            return value < 0 ? 0 : value > max ? max : value;
        }

        public void _SetPanelVisible(bool visible)
        {
            _visible = visible;
            if (Utilities.IsValid(panel)) panel.SetActive(visible);
            if (!visible) return;
            Refresh();
            Schedule();
        }

        public void _ClosePanel()
        {
            _SetPanelVisible(false);
        }

        public void _OnAsoLanguageChanged()
        {
            Localize();
            if (_visible) Refresh();
        }

        public void _OnAsoPrefsRestored()
        {
            _OnAsoColoursChanged();
        }

        public void _OnAsoColoursChanged()
        {
            Color[] palette = AsoColours.Of(palettes, player.prefs._GetInt(AsoPrefs.KEY_UI_COLOURS, AsoColours.WORLD));
            if (palette == null) return;
            _Paint(palette);
            if (_visible) Refresh();
        }

        public void _Paint(Color[] palette)
        {
            AsoColours.Paint(paint, paintToken, palette);
            textTag = AsoColours.Tag(palette[AsoUI.PAL_TEXT]);
            warnTag = AsoColours.Tag(palette[AsoUI.PAL_WARN]);
            litTag = AsoColours.Tag(palette[AsoUI.PAL_LIT]);
        }

        public void _T_Panel()
        {
            _refreshing = false;
            if (!_visible) return;
            Refresh();
            Schedule();
        }

        private void Schedule()
        {
            if (_refreshing) return;
            _refreshing = true;
            SendCustomEventDelayedSeconds(nameof(_T_Panel), 1f);
        }

        private void Localize()
        {
            if (!Utilities.IsValid(strings) || !Utilities.IsValid(titleText)) return;
            titleText.text = Text(AsoStr.DIAGNOSTICS_TITLE);
            versionText.text = Text(AsoStr.DIAGNOSTICS_VERSION).Replace("{0}", version);
            groupTitles[0].text = Text(AsoStr.DIAGNOSTICS_GROUP_SHARED);
            groupTitles[1].text = Text(AsoStr.DIAGNOSTICS_GROUP_LOCAL);
            groupTitles[2].text = Text(AsoStr.DIAGNOSTICS_GROUP_SCHEDULER);
            groupTitles[3].text = Text(AsoStr.DIAGNOSTICS_GROUP_NETWORK);
            groupTitles[4].text = Text(AsoStr.DIAGNOSTICS_GROUP_KERNEL);
            groupNames[0].text = Text(AsoStr.DIAGNOSTICS_ROWS_SHARED);
            groupNames[1].text = Text(AsoStr.DIAGNOSTICS_ROWS_LOCAL);
            groupNames[2].text = Text(AsoStr.DIAGNOSTICS_ROWS_SCHEDULER);
            groupNames[4].text = Text(AsoStr.DIAGNOSTICS_ROWS_KERNEL);
        }

        private void Refresh()
        {
            EnsureInit();
            if (!Utilities.IsValid(logText)) return;
            RefreshLog();
            object[] bag = Bag();
            if (bag == null) return;
            groupValues[0].text = SharedValues(bag);
            groupValues[1].text = LocalValues(bag);
            groupValues[2].text = SchedulerValues();
            RefreshNetwork(bag);
            groupValues[4].text = Fixed(player.LastStepMs, 2) + " ms\n" + Fixed(player.LastTickMs, 2) + " ms\n" + Int(player.InboxPeak);
        }

        private string SharedValues(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            VRCUrl url = ((VRCUrl[])bag[AsoK.BAG_U])[AsoK.U_MAIN];
            string host = url == null ? null : AsoHost.Host(url.Get());
            bool live = (bi[AsoK.I_FLAGS] & AsoK.F_LIVE_HINT) != 0 || bd[AsoK.D_DURATION] < 0.0;
            bool media = bi[AsoK.I_MEDIA_ID] != 0;
            VRCPlayerApi owner = VRCPlayerApi.GetPlayerById(bi[AsoK.I_OWNER_ID]);
            return PhaseName(bi[AsoK.I_PHASE])
                + "\n" + FlagNames(bi[AsoK.I_FLAGS])
                + "\n" + Int(bi[AsoK.I_MEDIA_ID])
                + "\n" + (host == null ? "-" : host.Length > 36 ? "\u2026" + host.Substring(host.Length - 35) : host)
                + "\n" + Grouped(AsoNum.ToIntSat(bd[AsoK.D_ANCHOR_SERVER] * 1000.0)) + " ms"
                + "\n" + (media ? Fixed(AsoSync.Elapsed(bag), 1) + " s" : "-")
                + "\n" + (media && !live ? Fixed(AsoSync.SharedTarget(bag), 1) + " s" : "-")
                + "\n" + (live ? "live" : bd[AsoK.D_DURATION] > 0.0 ? Fixed(bd[AsoK.D_DURATION], 1) + " s" : "-") + ", " + SourceName(bi[AsoK.I_DURATION_SRC])
                + "\n" + (Utilities.IsValid(owner) ? AsoText.CleanTitle(owner.displayName) : "-")
                + "\n" + RoleName(bi[AsoK.I_ROLE])
                + "\n" + Int(bi[AsoK.I_AUTH_ID]) + " / " + Int(bi[AsoK.I_AUTH_SEQ])
                + "\n" + Stamps(bi[AsoK.I_REV], bi[AsoK.I_QREV], bi[AsoK.I_HREV])
                + "\n" + Stamps(bi[AsoK.I_BEAT_REV], bi[AsoK.I_BEAT_QREV], bi[AsoK.I_BEAT_HREV])
                + "\n" + Grouped(player.CoreByteCount) + " / " + Grouped(player.QueueByteCount) + " / " + Grouped(player.HistoryByteCount);
        }

        // A stamp holds the writer's player id above 20 bits of count. With high ids three stamps do not fit the column.
        private string Stamps(int rev, int qRev, int hRev)
        {
            string text = Int(rev) + " / " + Int(qRev) + " / " + Int(hRev);
            return text.Length <= STAMPS_FIT ? text : Stamp(rev) + " / " + Stamp(qRev) + " / " + Stamp(hRev);
        }

        private string Stamp(int value)
        {
            return Int((value >> 20) & 0x7FF) + "." + Int(value & 0xFFFFF);
        }

        private string LocalValues(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            double pos = AsoSync.Pos(bag);
            bool known = pos != AsoK.UNKNOWN_POS;
            double since = bd[AsoK.D_BUFFER_SINCE];
            return LocalName(bi[AsoK.I_LOCAL])
                + "\n" + BackendName(bi[AsoK.I_ACTIVE_BACKEND])
                + "\n" + Int(bi[AsoK.I_ATTEMPT])
                + "\n" + (bi[AsoK.I_LOCAL_FAIL_CLASS] == AsoK.FAIL_NONE ? "none" : FailName(bi[AsoK.I_LOCAL_FAIL_CLASS]))
                + "\n" + (known ? Fixed(pos, 2) + " s" : "-")
                + "\n" + (known ? Int(ErrMs(bag)) + " ms" : "-")
                + "\n" + Ms(bd[AsoK.D_TOL]) + " ms"
                + "\n" + Fixed(bd[AsoK.D_SEEK_LEAD], 2) + " s"
                + "\n" + Int(_seeks)
                + "\n" + Int(bi[AsoK.I_MISS_COUNT])
                + "\n" + (bi[AsoK.I_SYNC_GAVE_UP] != 0 ? Marked(warnTag, "yes") : "no")
                + "\n" + Fixed(since < 0.0 ? 0.0 : bd[AsoK.D_NOW_LOCAL] - since, 1) + " s";
        }

        private string SchedulerValues()
        {
            AsoLoadScheduler scheduler = player.scheduler;
            if (!Utilities.IsValid(scheduler)) return "-\n-\n-";
            float delay = scheduler._PeekDelay();
            string waiting = "";
            for (int priority = AsoK.PRIO_USER; priority <= AsoK.PRIO_BACKGROUND; priority++)
            {
                int count = scheduler._CountPending(priority);
                if (count > 0) waiting += (waiting.Length > 0 ? ", " : "") + Int(count) + " " + PriorityName(priority);
            }
            return (delay > 0f ? Fixed(delay, 1) + " s" : "ready") + "\n" + (waiting.Length > 0 ? waiting : "0") + "\n" + Int(scheduler._CountInFlight());
        }

        private void RefreshNetwork(object[] bag)
        {
            int[] bi = (int[])bag[AsoK.BAG_I];
            double[] bd = (double[])bag[AsoK.BAG_D];
            int[] pending = (int[])bag[AsoK.BAG_PEND_I];
            double[] sent = (double[])bag[AsoK.BAG_PEND_D];
            double now = bd[AsoK.D_NOW_LOCAL];
            string names = "";
            string values = "";
            int count = 0;
            for (int slot = 0; slot < AsoK.PENDING_CAP; slot++)
            {
                int at = slot * AsoK.P_STRIDE;
                if (pending[at + AsoK.P_REQ_ID] == 0) continue;
                count++;
                if (count > PENDING_ROWS) continue;
                names += "\n#" + Int(pending[at + AsoK.P_REQ_ID]) + " " + KindName(pending[at + AsoK.P_KIND]).ToLowerInvariant().Replace("_", " ");
                values += "\n" + Fixed(now - sent[slot * AsoK.PD_STRIDE + AsoK.PD_FIRST_SENT], 1) + " s "
                    + (pending[at + AsoK.P_STATE] == AsoK.P_WAIT_ACK ? "WAIT_ACK " : "WAIT_STATE ") + Int(pending[at + AsoK.P_TRIES]);
            }
            if (count > 0) values = Marked(litTag, values);

            string[] rows = Text(AsoStr.DIAGNOSTICS_ROWS_NETWORK).Split('\n');
            if (rows.Length == 5) groupNames[3].text = rows[0] + "\n" + rows[1] + names + "\n" + rows[2] + "\n" + rows[3] + "\n" + rows[4];
            bool own = bi[AsoK.I_OWNER_ID] == bi[AsoK.I_LOCAL_ID];
            double signal = bd[AsoK.D_LAST_OWNER_SIGNAL];
            groupValues[3].text = (own ? "self" : signal < 0.0 ? "none" : Fixed(now - signal, 1) + " s ago")
                + "\n" + Int(count) + values
                + "\n" + (Networking.IsClogged ? Marked(warnTag, "yes") : "no")
                + "\n" + Int(NetworkCalling.GetAllQueuedEvents())
                + "\n" + Ms(Stats.RoundTripTime) + " ms";

            int extra = (count > PENDING_ROWS ? PENDING_ROWS : count) - 1;
            kernelGroup.anchoredPosition = new Vector2(kernelGroup.anchoredPosition.x, _kernelY - (extra > 0 ? extra * rowHeight : 0f));
        }

        private void RefreshLog()
        {
            string text = "";
            int lines = _ringCount < PANEL_LINES ? _ringCount : PANEL_LINES;
            for (int age = 0; age < lines; age++)
            {
                int at = Slot(age);
                string level = _ringLevel[at];
                string detail = _ringText[at];
                if (detail.Length > DETAIL_FIT) detail = detail.Substring(0, DETAIL_FIT - 1) + "\u2026";
                string line = level + "<pos=36>" + _ringCode[at] + "<pos=216>" + Int(_ringTime[at]) + "<pos=336>" + detail.Replace("<", "\u2039");
                if (level == "W" || level == "E") line = Marked(warnTag, line);
                else if (age == 0) line = Marked(textTag, line);
                text += (age > 0 ? "\n" : "") + line;
            }
            logText.text = text;
        }

        private string Text(int id)
        {
            return Utilities.IsValid(strings) ? strings._Get(id) : "";
        }

        private string Marked(string tag, string text)
        {
            return tag + text + "</color>";
        }

        private string Join(string first, string second)
        {
            return first.Length > 0 && second.Length > 0 ? first + " \u00B7 " + second : first + second;
        }

        private object[] Bag()
        {
            if (_bag == null && Utilities.IsValid(player)) _bag = player.Bag;
            return _bag;
        }

        private double Now()
        {
            return Time.realtimeSinceStartupAsDouble;
        }

        private int ErrMs(object[] bag)
        {
            double pos = AsoSync.Pos(bag);
            if (pos == AsoK.UNKNOWN_POS || AsoLoad.LocalLive(bag)) return 0;
            double err = AsoSync.Err(bag, pos, AsoSync.LocalTarget(bag));
            return AsoNum.IsFinite(err) ? AsoNum.ToIntSat(Math.Round(err * 1000.0)) : 0;
        }

        private string Int(int value)
        {
            return AsoText.Int(value);
        }

        private string Ms(double seconds)
        {
            return AsoNum.IsFinite(seconds) ? Int(AsoNum.ToIntSat(Math.Round(seconds * 1000.0))) : "0";
        }

        private string Fixed(double value, int decimals)
        {
            if (!AsoNum.IsFinite(value)) return "-";
            int unit = decimals == 1 ? 10 : 100;
            int scaled = AsoNum.ToIntSat(Math.Round(Math.Abs(value) * unit));
            string fraction = Int(scaled % unit).PadLeft(decimals, '0');
            return (value < 0.0 && scaled > 0 ? "-" : "") + Int(scaled / unit) + "." + fraction;
        }

        private string Grouped(int value)
        {
            string digits = Int(value);
            int stop = value < 0 ? 1 : 0;
            for (int at = digits.Length - 3; at > stop; at -= 3) digits = digits.Insert(at, "\u00A0");
            return digits;
        }

        private string ObjectNames(int mask)
        {
            string text = (mask & AsoK.SYNC_CORE) != 0 ? "+CORE" : "";
            if ((mask & AsoK.SYNC_QUEUE) != 0) text += "+QUEUE";
            if ((mask & AsoK.SYNC_HISTORY) != 0) text += "+HISTORY";
            return text.Length > 0 ? text.Substring(1) : "NONE";
        }

        // Uses the short flag names when the long ones do not fit the column.
        private string FlagNames(int flags)
        {
            string text = FlagList(flags, false);
            if (text.Length > FLAGS_FIT + 1) text = FlagList(flags, true);
            return text.Length > 0 ? text.Substring(1) : "none";
        }

        private string FlagList(int flags, bool cut)
        {
            int repeat = (flags & AsoK.F_REPEAT_MASK) >> AsoK.F_REPEAT_SHIFT;
            string text = repeat == AsoK.REPEAT_NONE ? "" : (cut ? " R_" : " REPEAT_") + (repeat == AsoK.REPEAT_ONE ? "ONE" : "ALL");
            if ((flags & AsoK.F_SHUFFLE) != 0) text += cut ? " SHUF" : " SHUFFLE";
            if ((flags & AsoK.F_PAUSED) != 0) text += cut ? " PAUS" : " PAUSED";
            if ((flags & AsoK.F_LOCKED) != 0) text += cut ? " LOCK" : " LOCKED";
            if ((flags & AsoK.F_LIVE_HINT) != 0) text += " LIVE";
            if ((flags & AsoK.F_START_PENDING) != 0) text += cut ? " STRT" : " START";
            return text;
        }

        private string LevelName(int level)
        {
            switch (level)
            {
                case AsoK.LOG_INFO: return "I";
                case AsoK.LOG_WARN: return "W";
                case AsoK.LOG_ERROR: return "E";
                default: return "V";
            }
        }

        private string CodeName(int code)
        {
            switch (code)
            {
                case AsoK.LC_KERNEL_INBOX_FULL: return "KERNEL.INBOX_FULL";
                case AsoK.LC_KERNEL_CMD_FULL: return "KERNEL.CMD_FULL";
                case AsoK.LC_KERNEL_BAD_CORE: return "KERNEL.BAD_CORE";
                case AsoK.LC_SYNC_SEEK: return "SYNC.SEEK";
                case AsoK.LC_SYNC_GAVE_UP: return "SYNC.GAVE_UP";
                case AsoK.LC_LOAD_GRANT: return "LOAD.GRANT";
                case AsoK.LC_LOAD_READY: return "LOAD.READY";
                case AsoK.LC_LOAD_FAIL: return "LOAD.FAIL";
                case AsoK.LC_LOAD_STOP: return "LOAD.STOP";
                case AsoK.LC_LOAD_DROP: return "LOAD.DROP";
                case AsoK.LC_AUTH_CLAIM: return "AUTH.CLAIM";
                case AsoK.LC_AUTH_BECOME: return "AUTH.BECOME";
                case AsoK.LC_AUTH_RESUME: return "AUTH.RESUME";
                case AsoK.LC_AUTH_PASSIVE: return "AUTH.PASSIVE";
                case AsoK.LC_AUTH_TAKEOVER: return "AUTH.TAKEOVER";
                case AsoK.LC_REQ_SEND: return "REQ.SEND";
                case AsoK.LC_REQ_RESEND: return "REQ.RESEND";
                case AsoK.LC_REQ_RESULT: return "REQ.RESULT";
                case AsoK.LC_REQ_REFUSE: return "REQ.REFUSE";
                case AsoK.LC_NET_SERIALIZE: return "NET.SERIALIZE";
                case AsoK.LC_NET_REPAIR: return "NET.REPAIR";
                case AsoK.LC_NET_BYTES: return "NET.BYTES";
                case AsoK.LC_MEDIA_START: return "MEDIA.START";
                case AsoK.LC_MEDIA_END: return "MEDIA.END";
                case AsoK.LC_MEDIA_ADVANCE: return "MEDIA.ADVANCE";
                case AsoK.LC_QUEUE_STATE: return "QUEUE.STATE";
                case AsoK.LC_SUB_LOAD: return "SUB.LOAD";
                case AsoK.LC_SUB_ERROR: return "SUB.ERROR";
                case AsoK.LC_TITLE_LOAD: return "TITLE.LOAD";
                case AsoK.LC_TITLE_SET: return "TITLE.SET";
                case AsoK.LC_TITLE_ERROR: return "TITLE.ERROR";
                case AsoK.LC_ROLL_CALL: return "ROLL.CALL";
                case AsoK.LC_ROLL_REPLY: return "ROLL.REPLY";
                default: return "LOG." + Int(code < 0 ? 0 : code);
            }
        }

        private string KindName(int kind)
        {
            switch (kind)
            {
                case AsoK.REQ_PLAY_URL: return "PLAY_URL";
                case AsoK.REQ_ENQUEUE: return "ENQUEUE";
                case AsoK.REQ_QUEUE_REMOVE: return "QUEUE_REMOVE";
                case AsoK.REQ_QUEUE_MOVE: return "QUEUE_MOVE";
                case AsoK.REQ_QUEUE_CLEAR: return "QUEUE_CLEAR";
                case AsoK.REQ_PLAY_ENTRY: return "PLAY_ENTRY";
                case AsoK.REQ_PLAY_TRACK: return "PLAY_TRACK";
                case AsoK.REQ_SET_PAUSED: return "SET_PAUSED";
                case AsoK.REQ_SEEK: return "SEEK";
                case AsoK.REQ_SET_SPEED: return "SET_SPEED";
                case AsoK.REQ_SET_REPEAT: return "SET_REPEAT";
                case AsoK.REQ_SET_SHUFFLE: return "SET_SHUFFLE";
                case AsoK.REQ_SET_AB: return "SET_AB";
                case AsoK.REQ_ADVANCE: return "ADVANCE";
                case AsoK.REQ_STOP: return "STOP";
                case AsoK.REQ_SET_LOCKED: return "SET_LOCKED";
                case AsoK.REQ_GRANT: return "GRANT";
                case AsoK.REQ_SET_VIDEO_MODE: return "SET_VIDEO_MODE";
                case AsoK.REQ_SET_BACKEND_HINT: return "SET_BACKEND_HINT";
                case AsoK.REQ_ADD_SUBTITLE: return "ADD_SUBTITLE";
                case AsoK.REQ_REMOVE_SUBTITLE: return "REMOVE_SUBTITLE";
                case AsoK.REQ_SET_TITLE: return "SET_TITLE";
                case AsoK.REQ_RELOAD_ALL: return "RELOAD_ALL";
                default: return "UNKNOWN";
            }
        }

        private string ResultName(int result)
        {
            switch (result)
            {
                case AsoK.RES_OK: return "OK";
                case AsoK.RES_PERMISSION: return "PERMISSION";
                case AsoK.RES_LOCKED: return "LOCKED";
                case AsoK.RES_STALE: return "STALE";
                case AsoK.RES_HOOK: return "HOOK";
                case AsoK.RES_FILTER: return "FILTER";
                case AsoK.RES_QUEUE_FULL: return "QUEUE_FULL";
                case AsoK.RES_QUEUE_BYTES: return "QUEUE_BYTES";
                case AsoK.RES_DUPLICATE: return "DUPLICATE";
                case AsoK.RES_NOT_OWNER: return "NOT_OWNER";
                case AsoK.RES_INVALID: return "INVALID";
                case AsoK.RES_RATE_LIMITED: return "RATE_LIMITED";
                case AsoK.RES_UNSUPPORTED: return "UNSUPPORTED";
                case AsoK.RES_TIMEOUT: return "TIMEOUT";
                case AsoK.RES_BUSY: return "BUSY";
                default: return "UNKNOWN";
            }
        }

        private string FailName(int failure)
        {
            switch (failure)
            {
                case AsoK.FAIL_NONE: return "NONE";
                case AsoK.FAIL_RATE_LIMITED: return "RATE_LIMITED";
                case AsoK.FAIL_BLOCKED: return "BLOCKED";
                case AsoK.FAIL_INVALID: return "INVALID";
                case AsoK.FAIL_PLAYER: return "PLAYER";
                case AsoK.FAIL_TIMEOUT: return "TIMEOUT";
                case AsoK.FAIL_STALL: return "STALL";
                case AsoK.FAIL_INSECURE: return "INSECURE";
                case AsoK.FAIL_UNSUPPORTED: return "UNSUPPORTED";
                case AsoK.FAIL_KNOWN_DEAD: return "KNOWN_DEAD";
                case AsoK.FAIL_STREAM_OFFLINE: return "STREAM_OFFLINE";
                case AsoK.FAIL_STREAM_END: return "STREAM_END";
                default: return "UNKNOWN";
            }
        }

        private string LocalName(int local)
        {
            switch (local)
            {
                case AsoK.L_NONE: return "L_NONE";
                case AsoK.L_WAIT_SLOT: return "L_WAIT_SLOT";
                case AsoK.L_LOADING: return "L_LOADING";
                case AsoK.L_HOLD: return "L_HOLD";
                case AsoK.L_PLAYING: return "L_PLAYING";
                case AsoK.L_ENDED: return "L_ENDED";
                case AsoK.L_RETRY_WAIT: return "L_RETRY_WAIT";
                case AsoK.L_STOPPED: return "L_STOPPED";
                default: return "L_UNKNOWN";
            }
        }

        private string PhaseName(int phase)
        {
            switch (phase)
            {
                case AsoK.PHASE_IDLE: return "IDLE";
                case AsoK.PHASE_LOADING: return "LOADING";
                case AsoK.PHASE_PLAYING: return "PLAYING";
                case AsoK.PHASE_ENDED: return "ENDED";
                case AsoK.PHASE_FAILED: return "FAILED";
                default: return "UNKNOWN";
            }
        }

        private string RoleName(int role)
        {
            switch (role)
            {
                case AsoK.R_CLAIM: return "claim";
                case AsoK.R_PASSIVE: return "passive";
                case AsoK.R_AUTHORITY: return "authority";
                default: return "viewer";
            }
        }

        private string SourceName(int source)
        {
            switch (source)
            {
                case AsoK.SRC_OWN: return "own";
                case AsoK.SRC_REPORTS: return "reported";
                case AsoK.SRC_SINGLE: return "single";
                case AsoK.SRC_HINT: return "hint";
                default: return "none";
            }
        }

        private string PriorityName(int priority)
        {
            switch (priority)
            {
                case AsoK.PRIO_USER: return "user";
                case AsoK.PRIO_ACTIVE: return "active";
                case AsoK.PRIO_RETRY: return "retry";
                default: return "background";
            }
        }

        private string BackendName(int backend)
        {
            return backend == AsoK.BACKEND_AVPRO ? "AVPro" : backend == AsoK.BACKEND_UNITY ? "Unity" : "none";
        }
    }
}
