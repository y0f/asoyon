// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using UdonSharp;
using UnityEngine;
using VRC.SDK3.StringLoading;
using VRC.SDKBase;
using VRC.Udon.Common.Interfaces;
using Asoyon.Core;

namespace Asoyon
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoTitles : UdonSharpBehaviour
    {
        // The adder fetches 2 seconds after its load, the authority 8 seconds later if nobody set a title.
        public const double FIRST_DELAY = 2.0;
        public const double FALLBACK_DELAY = 10.0;
        // The authority or a permission can change while media plays, without an event for this behaviour.
        public const double RECHECK = 10.0;
        // VRChat serves one string download per 5 seconds and picks at random among waiting ones.
        public const double INTERVAL = 5.25;
        public const double GIVE_WAY = 1.0;

        public AsoPlayer player;
        public bool titlesEnabled;
        public string[] defHost;
        public string[] defBefore;
        public string[] defAfter;
        public int[] defMaxChars;

        private int _mediaId;
        private double _readyAt;
        private bool _fetched;
        private bool _shared;
        private string _title = "";
        private int _def;
        private VRCUrl _url;
        // The waiting entry whose title is looked up or still has to be shared, or 0 for the current media.
        private int _entryId;
        private string _entryTitle = "";
        // Each entry gets one lookup, also when that fails.
        private int[] _tried = new int[AsoK.QUEUE_CAP_MAX];
        private int _triedNext;
        private double _lastLoadAt = -INTERVAL;
        private double _dueAt = -1.0;
        private int _timers;

        public string LocalTitle
        {
            get { return _title.Length > 0 && player.MediaId == _mediaId ? _title : ""; }
        }

        public void _OnMediaReady()
        {
            int media = player.MediaId;
            // A reload of the same media keeps the fetched title.
            if (!titlesEnabled || media == 0 || media == _mediaId) return;
            _mediaId = media;
            _readyAt = Now();
            // The entry can start before its title is in the queue. The lookup then serves the current media.
            bool started = _entryId != 0 && _entryId == player.EntryId;
            _fetched = started;
            _shared = false;
            _title = started ? _entryTitle : "";
            if (_entryId == 0) _url = null;
            if (started) _entryId = 0;
            Arm(FIRST_DELAY);
        }

        public void _OnQueueChanged()
        {
            if (titlesEnabled) ArmBy(FIRST_DELAY);
        }

        public void _T_Check()
        {
            if (_timers > 0) _timers--;
            if (_dueAt < 0.0) return;
            // A delayed event counts frame time and can arrive early after a hitch.
            double early = _dueAt - Now();
            if (early > 0.0)
            {
                // An older timer may still be set for much later. A limit of two timers covers the due time without piling up.
                if (_timers < 2) Send(early);
                return;
            }
            _dueAt = -1.0;
            Check();
        }

        public override void OnStringLoadSuccess(IVRCStringDownload result)
        {
            if (!Arrived(result)) return;
            string title = AsoTitleParse.Extract(result.Result, defBefore[_def], defAfter[_def], _def < defMaxChars.Length ? defMaxChars[_def] : 0);
            if (title.Length == 0)
            {
                Log(AsoK.LOG_WARN, AsoK.LC_TITLE_ERROR, " error=0");
                _entryId = 0;
                return;
            }
            if (_entryId != 0)
            {
                _entryTitle = title;
                Log(AsoK.LOG_INFO, AsoK.LC_TITLE_SET, "");
                ShareEntry();
                return;
            }
            _title = title;
            Log(AsoK.LOG_INFO, AsoK.LC_TITLE_SET, "");
            player._OnAsoLocalTitle();
            Share();
        }

        public override void OnStringLoadError(IVRCStringDownload result)
        {
            if (!Arrived(result)) return;
            Log(AsoK.LOG_WARN, AsoK.LC_TITLE_ERROR, " error=" + AsoText.Int(result.ErrorCode));
            _entryId = 0;
        }

        // Udon drops delayed events while the behaviour is disabled.
        private void OnEnable()
        {
            _timers = 0;
            if (_dueAt >= 0.0) Arm(_dueAt - Now());
        }

        private void Check()
        {
            if (CheckCurrent()) CheckQueue();
        }

        // Whether the queue may have its turn.
        private bool CheckCurrent()
        {
            if (player.Title.Length > 0) return true;
            if (player.MediaId != _mediaId)
            {
                // The title of loading media goes first, and _OnMediaReady asks for it.
                if (player.Phase != AsoK.PHASE_LOADING) return true;
                Arm(FIRST_DELAY);
                return false;
            }
            if (_title.Length > 0)
            {
                if (!_shared) Share();
                return _dueAt < 0.0;
            }
            if (_fetched) return true;
            VRCUrl url = player.UrlMain;
            int def = Definition(url);
            if (def < 0)
            {
                url = player.UrlAlt;
                def = Definition(url);
            }
            if (def < 0) return true;

            double age = Now() - _readyAt;
            if (!MayFetch(age))
            {
                double fallback = FALLBACK_DELAY - age;
                Arm(fallback > 0.0 ? fallback : RECHECK);
                return true;
            }
            if (Load(url, def, 0)) _fetched = true;
            return false;
        }

        private void CheckQueue()
        {
            if (_url != null)
            {
                double timeout = _lastLoadAt + AsoSubtitles.DOWNLOAD_TIMEOUT - Now();
                if (timeout > 0.0)
                {
                    ArmBy(timeout);
                    return;
                }
            }
            else if (_entryId != 0)
            {
                ShareEntry();
                if (_entryId != 0) return;
            }
            AsoQueueStore queue = player.Queue;
            VRCPlayerApi local = Networking.LocalPlayer;
            if (!Utilities.IsValid(queue) || !Utilities.IsValid(local)) return;
            int count = queue.Count;
            for (int i = 0; i < count; i++)
            {
                if (queue.AddedByAt(i) != local.playerId || queue.TitleAt(i).Length > 0) continue;
                int id = queue.IdAt(i);
                if (System.Array.IndexOf(_tried, id) >= 0) continue;
                VRCUrl url = queue.MainAt(i);
                int def = Definition(url);
                if (def < 0)
                {
                    url = queue.AltAt(i);
                    def = Definition(url);
                }
                if (def < 0) continue;
                if (!Load(url, def, id)) return;
                _tried[_triedNext] = id;
                _triedNext = (_triedNext + 1) % _tried.Length;
                return;
            }
        }

        private bool Load(VRCUrl url, int def, int entryId)
        {
            // A subtitle download goes before a title.
            AsoSubtitles subtitles = player.Subtitles;
            if (Utilities.IsValid(subtitles) && subtitles.DownloadPending)
            {
                ArmBy(GIVE_WAY);
                return false;
            }
            double now = Now();
            double wait = _lastLoadAt + INTERVAL - now;
            if (wait > 0.0)
            {
                ArmBy(wait);
                return false;
            }
            _entryId = entryId;
            _entryTitle = "";
            _def = def;
            _url = url;
            _lastLoadAt = now;
            Log(AsoK.LOG_INFO, AsoK.LC_TITLE_LOAD, "");
            VRCStringDownloader.LoadUrl(url, (IUdonEventReceiver)this);
            ArmBy(INTERVAL);
            return true;
        }

        private bool MayFetch(double age)
        {
            if (!player.CanDo(AsoK.ACT_TITLE)) return false;
            int adder = player.AddedBy;
            VRCPlayerApi local = Networking.LocalPlayer;
            if (adder > 0 && Utilities.IsValid(local) && local.playerId == adder) return true;
            return player.IsAuthority && (adder <= 0 || age >= FALLBACK_DELAY);
        }

        private void Share()
        {
            if (player.Title.Length > 0 || !player.CanDo(AsoK.ACT_TITLE)) return;
            _shared = player.SetTitle(_title) >= 0;
            if (!_shared && MayRepeat()) Arm(INTERVAL);
        }

        private void ShareEntry()
        {
            bool started = player.EntryId == _entryId;
            if (started && player.Title.Length > 0)
            {
                _entryId = 0;
                return;
            }
            // A started entry does not wait for _OnMediaReady, which never comes when the video fails for this viewer alone.
            int request = started ? player.SetTitle(_entryTitle) : player.SetQueueTitle(_entryId, _entryTitle);
            if (request < 0 && MayRepeat()) ArmBy(INTERVAL);
            else _entryId = 0;
        }

        private bool MayRepeat()
        {
            int refusal = player.LastRefusal;
            return refusal == AsoK.RES_BUSY || refusal == AsoK.RES_RATE_LIMITED;
        }

        private bool Arrived(IVRCStringDownload result)
        {
            if (_url == null || result.Url.Get() != _url.Get()) return false;
            _url = null;
            ArmBy(INTERVAL);
            return _entryId != 0 || player.MediaId == _mediaId;
        }

        private int Definition(VRCUrl url)
        {
            if (url == null || defHost == null || defBefore == null || defAfter == null) return -1;
            string text = url.Get();
            string scheme = AsoUrl.Scheme(text);
            if (scheme != "https" && scheme != "http") return -1;
            string host = AsoHost.Host(text);
            for (int i = 0; i < defHost.Length; i++)
            {
                if (i < defBefore.Length && i < defAfter.Length && AsoHost.Matches(host, defHost[i])) return i;
            }
            return -1;
        }

        private void Arm(double delay)
        {
            if (delay < 0.0) delay = 0.0;
            _dueAt = Now() + delay;
            Send(delay);
        }

        private void ArmBy(double delay)
        {
            if (_dueAt < 0.0 || _dueAt > Now() + delay) Arm(delay);
        }

        private void Send(double delay)
        {
            _timers++;
            SendCustomEventDelayedSeconds(nameof(_T_Check), AsoNum.ToFloatSat(delay));
        }

        private double Now()
        {
            return Time.realtimeSinceStartupAsDouble;
        }

        private void Log(int level, int code, string more)
        {
            AsoDiagnostics diagnostics = player.diagnostics;
            if (Utilities.IsValid(diagnostics)) diagnostics._Log(level, code, (_entryId != 0 ? "entry=" + AsoText.Int(_entryId) : "media=" + AsoText.Int(_mediaId)) + more);
        }
    }
}
