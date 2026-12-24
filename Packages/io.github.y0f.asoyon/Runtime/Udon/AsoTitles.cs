// asoyon by y0f (jonathan)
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
        // The authority or a permission can change while media plays, and no event tells this behaviour.
        public const double RECHECK = 10.0;
        // VRChat serves one string download per 5 seconds and picks at random when more wait.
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
        private string _title = "";
        private int _def;
        private VRCUrl _url;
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
            // A reload of the same media keeps what was fetched for it.
            if (!titlesEnabled || media == 0 || media == _mediaId) return;
            _mediaId = media;
            _readyAt = Now();
            _fetched = false;
            _title = "";
            Arm(FIRST_DELAY);
        }

        public void _T_Check()
        {
            if (_timers > 0) _timers--;
            if (_dueAt < 0.0) return;
            // A delayed event counts frame time and can arrive early after a hitch.
            double early = _dueAt - Now();
            if (early > 0.0)
            {
                // An older timer may still wait for much later. Two at a time is enough for a due time and never piles up.
                if (_timers < 2) Send(early);
                return;
            }
            _dueAt = -1.0;
            Check();
        }

        public override void OnStringLoadSuccess(IVRCStringDownload result)
        {
            if (!IsCurrent(result)) return;
            _url = null;
            string title = AsoTitleParse.Extract(result.Result, defBefore[_def], defAfter[_def], _def < defMaxChars.Length ? defMaxChars[_def] : 0);
            if (title.Length == 0)
            {
                Log(AsoK.LOG_WARN, AsoK.LC_TITLE_ERROR, " error=0");
                return;
            }
            _title = title;
            Log(AsoK.LOG_INFO, AsoK.LC_TITLE_SET, "");
            player._OnAsoLocalTitle();
            Share();
        }

        public override void OnStringLoadError(IVRCStringDownload result)
        {
            if (!IsCurrent(result)) return;
            _url = null;
            Log(AsoK.LOG_WARN, AsoK.LC_TITLE_ERROR, " error=" + AsoText.Int(result.ErrorCode));
        }

        // Udon drops the delayed events of a behaviour that is off.
        private void OnEnable()
        {
            _timers = 0;
            if (_dueAt >= 0.0) Arm(_dueAt - Now());
        }

        private void Check()
        {
            if (player.MediaId != _mediaId || player.Title.Length > 0) return;
            if (_title.Length > 0)
            {
                Share();
                return;
            }
            if (_fetched) return;
            VRCUrl url = player.UrlMain;
            int def = Definition(url);
            if (def < 0)
            {
                url = player.UrlAlt;
                def = Definition(url);
            }
            if (def < 0) return;

            double now = Now();
            if (!MayFetch(now - _readyAt))
            {
                double fallback = _readyAt + FALLBACK_DELAY - now;
                Arm(fallback > 0.0 ? fallback : RECHECK);
                return;
            }
            // A subtitle the viewer asked for is never queued behind a title.
            AsoSubtitles subtitles = player.Subtitles;
            if (Utilities.IsValid(subtitles) && subtitles.DownloadPending)
            {
                Arm(GIVE_WAY);
                return;
            }
            double wait = _lastLoadAt + INTERVAL - now;
            if (wait > 0.0)
            {
                Arm(wait);
                return;
            }
            _fetched = true;
            _def = def;
            _url = url;
            _lastLoadAt = now;
            Log(AsoK.LOG_INFO, AsoK.LC_TITLE_LOAD, "");
            VRCStringDownloader.LoadUrl(url, (IUdonEventReceiver)this);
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
            if (player.SetTitle(_title) >= 0) return;
            int refusal = player.LastRefusal;
            if (refusal == AsoK.RES_BUSY || refusal == AsoK.RES_RATE_LIMITED) Arm(INTERVAL);
        }

        private bool IsCurrent(IVRCStringDownload result)
        {
            return _url != null && player.MediaId == _mediaId && result.Url.Get() == _url.Get();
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
            if (Utilities.IsValid(diagnostics)) diagnostics._Log(level, code, "media=" + AsoText.Int(_mediaId) + more);
        }
    }
}
