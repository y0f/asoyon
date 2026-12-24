// asoyon by y0f (jonathan)
using Asoyon.Core;
using TMPro;
using UdonSharp;
using UnityEngine;
using VRC.SDK3.StringLoading;
using VRC.SDKBase;
using VRC.Udon.Common.Interfaces;

namespace Asoyon
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoSubtitles : UdonSharpBehaviour
    {
        public const int NOTICE_NONE = 0;
        public const int NOTICE_LIVE = 1;
        public const int NOTICE_NOT_UTF8 = 2;
        public const int NOTICE_RIGHT_TO_LEFT = 3;
        public const int NOTICE_CUT = 4;
        public const int NOTICE_GLYPHS = 5;
        public const int NOTICE_DOWNLOAD = 6;

        public const float OFFSET_MAX = 10f;
        public const float SIZE_MIN = 0.5f;
        public const float SIZE_MAX = 2f;

        // VRChat starts one string download per 5 seconds and picks at random among those that wait, so nothing is sent early.
        public const float DOWNLOAD_INTERVAL = 5.1f;
        public const float RETRY_DELAY = 10f;
        // A download without an answer would hold back the titles for good.
        public const float DOWNLOAD_TIMEOUT = 30f;
        private const int CODE_TIMEOUT = 504;

        public const float POLL_INTERVAL = 0.1f;
        public const double SLICE_SECONDS = 0.002;
        public const int SLICE_LINES = 200;
        private const int SLICE_STEP = 10;

        public const int DIRECTION_LETTERS = 2000;
        private const char REPLACEMENT = '\uFFFD';
        private const char MIDDLE_DOT = '\u00B7';
        private const string TRUSTED_HOSTS = "*.github.io|gist.githubusercontent.com|pastebin.com|*.vrcdn.cloud|*.disbridge.com";

        private const int LOAD_IDLE = 0;
        private const int LOAD_WAIT = 1;
        private const int LOAD_ISSUED = 2;
        private const int LOAD_PARSE = 3;

        private const int SLICE_PARSE = 0;
        private const int SLICE_DIRECTION = 1;
        private const int SLICE_GLYPHS = 2;

        public AsoPlayer player;
        public AsoStrings strings;
        public bool defaultOn;
        public TMP_Text[] targets;
        // Pairs of first and last code point, both covered, in ascending order. Empty: the coverage is unknown and nothing is replaced.
        public int[] glyphRanges;

        // What the player says, copied by ReadPlayer and ReadClock.
        protected AsoContent content;
        protected AsoPrefs prefs;
        protected int mediaId;
        protected int entryId;
        protected VRCUrl mainUrl;
        protected bool live;
        protected int localState;
        protected float position;
        protected int urlCount;
        protected VRCUrl[] urls;
        protected string[] urlLangs;
        protected int[] urlBy;

        private bool ready;
        private bool inVr;
        private bool enabledSetting;
        private float offset;
        private float size;
        private bool hideViewer;
        private bool attach;
        private string preferred;
        private float[] baseSizes;

        private int seenMedia;
        private bool seenLive;
        private int trackCount;
        private string[] trackIds;
        private string[] trackLangs;
        private string[] trackNames;
        private VRCUrl[] trackUrls;
        private TextAsset[] trackAssets;
        private int[] trackUrlIndex;
        private int[] trackBy;
        private int chosen;
        private bool manual;

        // A track is known by its id, "c" and the index of the playlist track or "u" and the URL, so the cues of a replay are kept.
        private string loadedId;
        private string loadingId;
        private string failedId;
        private int loadStage;
        private VRCUrl loadUrl;
        private bool retried;
        private float dueAt;
        private float nextDownloadAt;
        private int notice;
        private int errorCode;
        private bool blocked;

        private string raw;
        private int[] parser;
        private int[] starts;
        private int[] ends;
        private string[] texts;
        private int count;
        private int sliceStage;
        private int cursor;
        private int letters;
        private int rightToLeft;
        private bool missingGlyphs;
        private int sliceFrame;
        private int rangeFrom;
        private int rangeTo;

        private bool polling;
        private float pollDue;
        private int lastFound;
        private int shownFirst;
        private int shownSecond;
        private string current;
        private bool textDirty;
        private bool tracksDirty;

        public bool Enabled
        {
            get
            {
                EnsureInit();
                return enabledSetting;
            }
        }

        public int TrackCount => trackCount;

        public int SelectedTrack
        {
            get
            {
                EnsureInit();
                return enabledSetting ? chosen : -1;
            }
        }

        public string CurrentText => current == null ? "" : current;

        // Also true while the download waits for its slot or its retry: a title must not take that slot.
        public bool DownloadPending => loadStage == LOAD_WAIT || loadStage == LOAD_ISSUED;

        public float Offset
        {
            get
            {
                EnsureInit();
                return offset;
            }
        }

        public float Size
        {
            get
            {
                EnsureInit();
                return size;
            }
        }

        public bool HideViewerTracks
        {
            get
            {
                EnsureInit();
                return hideViewer;
            }
        }

        // The stored choice counts in VR only: the same viewer on desktop reads the subtitles on the screens.
        public bool AttachToView
        {
            get
            {
                EnsureInit();
                return attach && inVr;
            }
        }

        public string PreferredLanguage
        {
            get
            {
                EnsureInit();
                return preferred;
            }
        }

        public int Notice
        {
            get
            {
                EnsureInit();
                if (!enabledSetting || seenMedia == 0) return NOTICE_NONE;
                return live ? NOTICE_LIVE : notice;
            }
        }

        public string NoticeText
        {
            get
            {
                if (!Utilities.IsValid(strings)) return "";
                switch (Notice)
                {
                    case NOTICE_LIVE: return strings._Get(AsoStr.SUBTITLES_NOTICE_LIVE);
                    case NOTICE_NOT_UTF8: return strings._Get(AsoStr.SUBTITLES_NOTICE_ENCODING);
                    case NOTICE_RIGHT_TO_LEFT: return strings._Get(AsoStr.SUBTITLES_NOTICE_DIRECTION);
                    case NOTICE_CUT: return strings._Get(AsoStr.SUBTITLES_NOTICE_CUT);
                    case NOTICE_GLYPHS: return strings._Get(AsoStr.SUBTITLES_NOTICE_GLYPHS);
                    case NOTICE_DOWNLOAD: return strings._Get(DownloadMessage());
                }
                return "";
            }
        }

        public string TrackLanguage(int track)
        {
            return track >= 0 && track < trackCount ? trackLangs[track] : "";
        }

        public string TrackName(int track)
        {
            if (track < 0 || track >= trackCount) return "";
            string label = trackNames[track];
            return label == "" || label == trackLangs[track] ? LanguageName(trackLangs[track]) : label;
        }

        // TrackName, and for the track of a viewer who added it.
        public string TrackLabel(int track)
        {
            string label = TrackName(track);
            if (track < 0 || track >= trackCount || trackBy[track] == -1 || !Utilities.IsValid(strings)) return label;
            string author = PlayerName(trackBy[track]);
            string added = author == "" ? strings._Get(AsoStr.SUBTITLES_ADDED_LEFT) : strings._Format1(AsoStr.SUBTITLES_ADDED, author);
            return label + " (" + added + ")";
        }

        public int TrackUrlIndex(int track)
        {
            return track >= 0 && track < trackCount ? trackUrlIndex[track] : -1;
        }

        // VRChat loads text from these hosts for everyone; any other host needs the viewer's Allow Untrusted URLs.
        public bool NeedsUntrustedUrls(string url)
        {
            string host = AsoHost.Host(url);
            return host == null || !AsoHost.InList(host, TRUSTED_HOSTS.Split('|'));
        }

        public void _SetEnabled(bool value)
        {
            EnsureInit();
            if (value == enabledSetting) return;
            enabledSetting = value;
            if (Utilities.IsValid(prefs)) prefs._SetBool(AsoPrefs.KEY_SUB_ON, value);
            failedId = null;
            tracksDirty = true;
            Sync();
            Notify();
        }

        public void _SelectTrack(int track)
        {
            EnsureInit();
            if (track >= trackCount) return;
            if (track < 0)
            {
                _SetEnabled(false);
                return;
            }
            chosen = track;
            manual = true;
            failedId = null;
            enabledSetting = true;
            if (trackBy[track] == -1 && trackLangs[track] != "") preferred = trackLangs[track];
            if (Utilities.IsValid(prefs))
            {
                prefs._SetBool(AsoPrefs.KEY_SUB_ON, true);
                prefs._SetString(AsoPrefs.KEY_SUB_LANG, preferred);
            }
            tracksDirty = true;
            Sync();
            Notify();
        }

        public void _SetPreferredLanguage(string code)
        {
            EnsureInit();
            preferred = code == null ? "" : code;
            if (Utilities.IsValid(prefs)) prefs._SetString(AsoPrefs.KEY_SUB_LANG, preferred);
            manual = false;
            failedId = null;
            tracksDirty = true;
            AutoSelect();
            Sync();
            Notify();
        }

        public void _SetOffset(float seconds)
        {
            if (!AsoNum.IsFinite(seconds)) return;
            EnsureInit();
            offset = CleanOffset(seconds);
            if (Utilities.IsValid(prefs)) prefs._SetFloat(AsoPrefs.KEY_SUB_OFFSET, offset);
            tracksDirty = true;
            Notify();
        }

        public void _SetSize(float value)
        {
            if (!AsoNum.IsFinite(value)) return;
            EnsureInit();
            size = Mathf.Clamp(value, SIZE_MIN, SIZE_MAX);
            if (Utilities.IsValid(prefs)) prefs._SetFloat(AsoPrefs.KEY_SUB_SIZE, size);
            tracksDirty = true;
            ApplySize();
            Notify();
        }

        public void _SetHideViewerTracks(bool hide)
        {
            EnsureInit();
            if (hide == hideViewer) return;
            hideViewer = hide;
            if (Utilities.IsValid(prefs)) prefs._SetBool(AsoPrefs.KEY_SUB_HIDE_VIEWER, hide);
            tracksDirty = true;
            BuildTracks();
            AutoSelect();
            Sync();
            Notify();
        }

        public void _SetAttachToView(bool value)
        {
            EnsureInit();
            if (value == attach) return;
            attach = value;
            if (Utilities.IsValid(prefs)) prefs._SetBool(AsoPrefs.KEY_SUB_ATTACH, value);
            tracksDirty = true;
            ApplyText();
            Notify();
        }

        // The player calls this for new media, for a changed list of subtitle URLs and for a new local state.
        public void _OnMediaChanged()
        {
            EnsureInit();
            ReadPlayer();
            if (mediaId != seenMedia)
            {
                seenMedia = mediaId;
                // A track picked from the playlist entry stays picked when the entry repeats. A link of a viewer is picked for one media.
                if (chosen >= 0 && trackBy[chosen] != -1)
                {
                    chosen = -1;
                    manual = false;
                }
                failedId = null;
                tracksDirty = true;
            }
            if (live != seenLive)
            {
                seenLive = live;
                tracksDirty = true;
            }
            if (BuildTracks()) tracksDirty = true;
            AutoSelect();
            Sync();
            Notify();
        }

        public void _OnAsoPrefsRestored()
        {
            EnsureInit();
            ReadPlayer();
            ReadPrefs();
            tracksDirty = true;
            ApplySize();
            ApplyText();
            BuildTracks();
            AutoSelect();
            Sync();
            Notify();
        }

        public void _OnAsoLanguageChanged()
        {
            EnsureInit();
            tracksDirty = true;
            AutoSelect();
            Sync();
            Notify();
        }

        // AsoStrings stays silent when the interface falls back to the same language, but the subtitles may have the new one.
        public override void OnLanguageChanged(string language)
        {
            _OnAsoLanguageChanged();
        }

        public void _T_Download()
        {
            if (!DownloadPending) return;
            float wait = dueAt - Time.realtimeSinceStartup;
            if (wait > 0.05f)
            {
                SendCustomEventDelayedSeconds(nameof(_T_Download), wait);
                return;
            }
            if (loadStage == LOAD_ISSUED)
            {
                Refused(CODE_TIMEOUT);
                Notify();
                return;
            }
            ArmDownload(LOAD_ISSUED, DOWNLOAD_TIMEOUT);
            nextDownloadAt = Time.realtimeSinceStartup + DOWNLOAD_INTERVAL;
            VRCStringDownloader.LoadUrl(loadUrl, (IUdonEventReceiver)this);
        }

        public override void OnStringLoadSuccess(IVRCStringDownload result)
        {
            if (!IsAwaited(result)) return;
            if (IsUtf16(result.ResultBytes)) Fail(NOTICE_NOT_UTF8);
            else BeginParse(result.Result);
            Notify();
        }

        public override void OnStringLoadError(IVRCStringDownload result)
        {
            if (!IsAwaited(result)) return;
            Refused(result.ErrorCode);
            Notify();
        }

        public void _ParseSlice()
        {
            // Two events can wait after OnEnable or a new track. The one that ran in this frame has asked for the next.
            if (loadStage != LOAD_PARSE || Time.frameCount == sliceFrame) return;
            sliceFrame = Time.frameCount;
            double until = Time.realtimeSinceStartupAsDouble + SLICE_SECONDS;
            if (sliceStage == SLICE_PARSE) ParseLines(until);
            if (loadStage == LOAD_PARSE && sliceStage == SLICE_DIRECTION) CheckDirection(until);
            if (loadStage == LOAD_PARSE && sliceStage == SLICE_GLYPHS) CheckGlyphs(until);
            if (loadStage == LOAD_PARSE) SendCustomEventDelayedFrames(nameof(_ParseSlice), 1);
            Notify();
        }

        public void _OnCuePoll()
        {
            // OnEnable can begin a second chain; the one that is out of step ends here.
            if (!polling || Time.time < pollDue - POLL_INTERVAL * 0.5f) return;
            ReadClock();
            if (!IsShowing())
            {
                polling = false;
                ClearText();
                Notify();
                return;
            }
            pollDue = Time.time + POLL_INTERVAL;
            SendCustomEventDelayedSeconds(nameof(_OnCuePoll), POLL_INTERVAL);

            int now = AsoNum.ToIntSat((position - (double)offset) * 1000.0);
            int first = AsoSubCue.Find(starts, ends, count, now, lastFound);
            int second = -1;
            if (first >= 0)
            {
                lastFound = first;
                for (int i = first + 1; i < count && starts[i] <= now; i++)
                {
                    if (ends[i] <= now) continue;
                    second = i;
                    break;
                }
            }
            if (first == shownFirst && second == shownSecond) return;
            shownFirst = first;
            shownSecond = second;
            SetText(Compose(first, second));
            Notify();
        }

        protected virtual void ReadPlayer()
        {
            if (!Utilities.IsValid(player)) return;
            content = player.content;
            prefs = player.prefs;
            mediaId = player.MediaId;
            entryId = player.EntryId;
            mainUrl = player.UrlMain;
            live = player.IsLive;
            localState = player.LocalState;
            urlCount = Mathf.Min(player.SubtitleUrlCount, AsoK.SUB_URL_MAX);
            for (int i = 0; i < urlCount; i++)
            {
                urls[i] = player.SubtitleUrlAt(i);
                urlLangs[i] = player.SubtitleLangAt(i);
                urlBy[i] = player.SubtitleAddedByAt(i);
            }
        }

        protected virtual void ReadClock()
        {
            if (!Utilities.IsValid(player)) return;
            localState = player.LocalState;
            position = player.Position;
        }

        protected virtual void RaiseText()
        {
            if (Utilities.IsValid(player)) player._OnAsoSubtitleText(current);
        }

        protected virtual void RaiseTracks()
        {
            if (Utilities.IsValid(player)) player._OnAsoSubtitleTracks();
        }

        private void Start()
        {
            EnsureInit();
        }

        // The delayed events of a disabled object may be lost: every stage asks for its event again.
        private void OnEnable()
        {
            if (!ready) return;
            if (loadStage == LOAD_PARSE) SendCustomEventDelayedFrames(nameof(_ParseSlice), 1);
            if (DownloadPending) ArmDownload(loadStage, Mathf.Max(0f, dueAt - Time.realtimeSinceStartup));
            polling = false;
            _OnMediaChanged();
        }

        private void EnsureInit()
        {
            if (ready) return;
            ready = true;
            enabledSetting = defaultOn;
            size = 1f;
            preferred = "";
            current = "";
            chosen = -1;
            shownFirst = -1;
            shownSecond = -1;
            rangeTo = -1;
            urls = new VRCUrl[AsoK.SUB_URL_MAX];
            urlLangs = new string[AsoK.SUB_URL_MAX];
            urlBy = new int[AsoK.SUB_URL_MAX];
            VRCPlayerApi local = Networking.LocalPlayer;
            inVr = Utilities.IsValid(local) && local.IsUserInVR();
            baseSizes = new float[targets == null ? 0 : targets.Length];
            for (int i = 0; i < baseSizes.Length; i++)
            {
                if (Utilities.IsValid(targets[i])) baseSizes[i] = targets[i].fontSize;
            }
            ReadPlayer();
            ReadPrefs();
            ApplySize();
            ApplyText();
        }

        private void ReadPrefs()
        {
            if (!Utilities.IsValid(prefs)) return;
            enabledSetting = prefs._GetBool(AsoPrefs.KEY_SUB_ON, enabledSetting);
            preferred = prefs._GetString(AsoPrefs.KEY_SUB_LANG, preferred);
            size = Mathf.Clamp(prefs._GetFloat(AsoPrefs.KEY_SUB_SIZE, size), SIZE_MIN, SIZE_MAX);
            offset = CleanOffset(prefs._GetFloat(AsoPrefs.KEY_SUB_OFFSET, offset));
            attach = prefs._GetBool(AsoPrefs.KEY_SUB_ATTACH, attach);
            hideViewer = prefs._GetBool(AsoPrefs.KEY_SUB_HIDE_VIEWER, hideViewer);
        }

        private float CleanOffset(float seconds)
        {
            return Mathf.Round(Mathf.Clamp(seconds, -OFFSET_MAX, OFFSET_MAX) * 10f) / 10f;
        }

        // The last statement of every entry point: a listener may call back into this behaviour.
        private void Notify()
        {
            if (textDirty)
            {
                textDirty = false;
                RaiseText();
            }
            if (tracksDirty)
            {
                tracksDirty = false;
                RaiseTracks();
            }
        }

        // The index in the flat playlist arrays of the entry that plays, -1 for none. A link from the queue or typed by a viewer
        // is found by its URL, so an entry has its subtitles however it was started.
        private int FindEntry()
        {
            if (!Utilities.IsValid(content)) return -1;
            if ((entryId & AsoK.ENTRY_PLAYLIST_BIT) != 0)
            {
                int[] lists = content.listStart;
                int list = (entryId >> 20) & 0x3FF;
                if (lists == null || list + 1 >= lists.Length) return -1;
                int entry = lists[list] + (entryId & 0xFFFFF);
                return entry < lists[list + 1] ? entry : -1;
            }
            VRCUrl[] mains = content.trackMain;
            if (mains == null || UrlText(mainUrl) == "") return -1;
            return System.Array.IndexOf((System.Array)mains, (object)mainUrl);
        }

        // Returns false when the list is what it was. The choice follows its track to a new index.
        private bool BuildTracks()
        {
            int from = 0;
            int to = 0;
            int entry = live || mediaId == 0 ? -1 : FindEntry();
            if (entry >= 0)
            {
                int[] subStart = content.subStart;
                if (subStart != null && entry + 1 < subStart.Length)
                {
                    from = subStart[entry];
                    to = subStart[entry + 1];
                }
            }
            int shared = live || mediaId == 0 ? 0 : urlCount;
            int max = to - from + shared;
            string[] ids = new string[max];
            string[] langs = new string[max];
            string[] names = new string[max];
            VRCUrl[] links = new VRCUrl[max];
            TextAsset[] assets = new TextAsset[max];
            int[] urlIndex = new int[max];
            int[] by = new int[max];
            int n = 0;
            for (int s = from; s < to; s++)
            {
                TextAsset asset = content.subAsset[s];
                VRCUrl url = content.subUrl[s];
                if (!Utilities.IsValid(asset) && UrlText(url) == "") continue;
                ids[n] = "c" + s.ToString();
                langs[n] = AsoText.CleanTitle(content.subLang[s]);
                names[n] = AsoText.CleanTitle(content.subLabel[s]);
                links[n] = url;
                assets[n] = asset;
                urlIndex[n] = -1;
                by[n] = -1;
                n++;
            }
            int baked = n;
            for (int i = 0; i < shared; i++)
            {
                string text = UrlText(urls[i]);
                if (text == "" || (hideViewer && urlBy[i] != -1)) continue;
                bool known = false;
                for (int j = 0; j < baked; j++)
                {
                    if (UrlText(links[j]) == text) known = true;
                }
                if (known) continue;
                ids[n] = "u" + text;
                langs[n] = AsoText.CleanTitle(urlLangs[i]);
                names[n] = "";
                links[n] = urls[i];
                urlIndex[n] = i;
                by[n] = urlBy[i];
                n++;
            }

            bool same = n == trackCount;
            for (int i = 0; i < n && same; i++)
            {
                same = ids[i] == trackIds[i] && langs[i] == trackLangs[i] && by[i] == trackBy[i] && urlIndex[i] == trackUrlIndex[i];
            }
            if (same) return false;

            string chosenId = chosen >= 0 ? trackIds[chosen] : null;
            int chosenBy = chosen >= 0 ? trackBy[chosen] : -1;
            chosen = -1;
            for (int i = 0; i < n; i++)
            {
                if (ids[i] == chosenId && by[i] == chosenBy) chosen = i;
            }
            if (chosen < 0) manual = false;
            trackCount = n;
            trackIds = ids;
            trackLangs = langs;
            trackNames = names;
            trackUrls = links;
            trackAssets = assets;
            trackUrlIndex = urlIndex;
            trackBy = by;
            return true;
        }

        // A track of another viewer is never chosen here: nobody can put text in front of everyone.
        private void AutoSelect()
        {
            if (manual) return;
            int before = chosen;
            chosen = -1;
            string wanted = WantedLanguage().ToLowerInvariant();
            string wantedBase = BaseLanguage(wanted);
            int related = -1;
            for (int i = 0; i < trackCount && wanted != ""; i++)
            {
                if (trackBy[i] != -1) continue;
                string lang = trackLangs[i].ToLowerInvariant();
                if (lang == wanted)
                {
                    chosen = i;
                    break;
                }
                if (lang == "" || BaseLanguage(lang) != wantedBase) continue;
                if (related < 0 || lang == wantedBase) related = i;
            }
            if (chosen < 0) chosen = related;
            if (chosen != before) tracksDirty = true;
        }

        private string WantedLanguage()
        {
            if (preferred != "") return preferred;
            if (Utilities.IsValid(strings) && strings.LanguageIsManual) return strings.Language;
            string system = VRCPlayerApi.GetCurrentLanguage();
            return system == null ? "" : system;
        }

        private string BaseLanguage(string code)
        {
            int cut = code.IndexOf('-');
            if (cut < 0) cut = code.IndexOf('_');
            return cut < 0 ? code : code.Substring(0, cut);
        }

        // Brings loading and display in line with the choice.
        private void Sync()
        {
            string wanted = chosen >= 0 ? trackIds[chosen] : null;
            if (loadStage != LOAD_IDLE && loadingId != wanted) CancelLoad();
            if (loadedId != null && loadedId != wanted) Unload();
            if (wanted == null || (loadedId != wanted && failedId != wanted)) notice = NOTICE_NONE;
            if (enabledSetting && wanted != null && loadedId != wanted && failedId != wanted)
            {
                if (loadStage == LOAD_IDLE) StartLoad(chosen);
            }
            else if (!enabledSetting && loadStage == LOAD_WAIT)
            {
                CancelLoad();
            }
            if (IsShowing()) StartPoll();
            else ClearText();
        }

        private void StartLoad(int track)
        {
            loadingId = trackIds[track];
            retried = false;
            tracksDirty = true;
            TextAsset asset = trackAssets[track];
            if (Utilities.IsValid(asset))
            {
                BeginParse(asset.text);
                return;
            }
            loadUrl = trackUrls[track];
            ArmDownload(LOAD_WAIT, Mathf.Max(0f, nextDownloadAt - Time.realtimeSinceStartup));
        }

        // Always through the timer: the answer of a refused URL may come inside LoadUrl.
        private void ArmDownload(int stage, float seconds)
        {
            loadStage = stage;
            dueAt = Time.realtimeSinceStartup + seconds;
            SendCustomEventDelayedSeconds(nameof(_T_Download), seconds);
        }

        private void Refused(int code)
        {
            if (!retried && (code == 0 || (code >= 500 && code < 600)))
            {
                retried = true;
                ArmDownload(LOAD_WAIT, RETRY_DELAY);
                return;
            }
            errorCode = code;
            blocked = (code == 0 || code == 401 || code == 403) && NeedsUntrustedUrls(loadUrl.Get());
            Fail(NOTICE_DOWNLOAD);
        }

        private bool IsAwaited(IVRCStringDownload result)
        {
            return loadStage == LOAD_ISSUED && UrlText(result.Url) == UrlText(loadUrl);
        }

        private bool IsUtf16(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 2) return false;
            int a = bytes[0];
            int b = bytes[1];
            return (a == 0xFF && b == 0xFE) || (a == 0xFE && b == 0xFF);
        }

        private void CancelLoad()
        {
            loadStage = LOAD_IDLE;
            loadingId = null;
            loadUrl = null;
            raw = null;
            parser = null;
            tracksDirty = true;
            ClearCues();
        }

        private void Fail(int why)
        {
            string id = loadingId;
            Log(AsoK.LOG_WARN, AsoK.LC_SUB_ERROR, " error=" + (why == NOTICE_DOWNLOAD ? AsoText.Int(errorCode) : ReasonName(why)));
            CancelLoad();
            failedId = id;
            notice = why;
        }

        private string ReasonName(int why)
        {
            return why == NOTICE_RIGHT_TO_LEFT ? "RIGHT_TO_LEFT" : "NOT_UTF8";
        }

        private void Log(int level, int code, string more)
        {
            if (!Utilities.IsValid(player) || !Utilities.IsValid(player.diagnostics)) return;
            int track = trackCount - 1;
            while (track >= 0 && trackIds[track] != loadingId) track--;
            player.diagnostics._Log(level, code, "media=" + AsoText.Int(seenMedia) + " lang=" + TrackLanguage(track) + more);
        }

        private void Unload()
        {
            loadedId = null;
            ClearCues();
        }

        private void ClearCues()
        {
            if (texts != null) System.Array.Clear(texts, 0, texts.Length);
            count = 0;
            lastFound = -1;
            shownFirst = -1;
            shownSecond = -1;
        }

        private void BeginParse(string text)
        {
            if (text == null) text = "";
            // The parser needs one character more than its limit to see that the file was cut.
            if (text.Length > AsoSubParse.MAX_CHARS + 1) text = text.Substring(0, AsoSubParse.MAX_CHARS + 1);
            if (text.IndexOf(REPLACEMENT) >= 0 || text.IndexOf('\0') >= 0)
            {
                Fail(NOTICE_NOT_UTF8);
                return;
            }
            if (starts == null)
            {
                starts = new int[AsoSubParse.MAX_CUES];
                ends = new int[AsoSubParse.MAX_CUES];
                texts = new string[AsoSubParse.MAX_CUES];
            }
            raw = text;
            parser = AsoSubParse.Begin(text);
            letters = 0;
            rightToLeft = 0;
            missingGlyphs = false;
            sliceStage = SLICE_PARSE;
            loadStage = LOAD_PARSE;
            tracksDirty = true;
            SendCustomEventDelayedFrames(nameof(_ParseSlice), 1);
        }

        private void ParseLines(double until)
        {
            for (int lines = 0; lines < SLICE_LINES; lines += SLICE_STEP)
            {
                if (AsoSubParse.Step(parser, raw, SLICE_STEP, starts, ends, texts))
                {
                    raw = null;
                    count = AsoSubParse.Count(parser);
                    cursor = 0;
                    sliceStage = SLICE_DIRECTION;
                    if (count == 0)
                    {
                        errorCode = -1;
                        blocked = false;
                        Fail(NOTICE_DOWNLOAD);
                    }
                    return;
                }
                if (Time.realtimeSinceStartupAsDouble > until) return;
            }
        }

        private void CheckDirection(double until)
        {
            while (cursor < count && letters < DIRECTION_LETTERS)
            {
                if (Time.realtimeSinceStartupAsDouble > until) return;
                char[] chars = texts[cursor].ToCharArray();
                cursor++;
                for (int i = 0; i < chars.Length && letters < DIRECTION_LETTERS; i++)
                {
                    if (!char.IsLetter(chars[i])) continue;
                    letters++;
                    int c = chars[i];
                    if ((c >= 0x0590 && c <= 0x08FF) || (c >= 0xFB1D && c <= 0xFDFF) || (c >= 0xFE70 && c <= 0xFEFC)) rightToLeft++;
                }
            }
            if (rightToLeft * 3 > letters)
            {
                Fail(NOTICE_RIGHT_TO_LEFT);
                return;
            }
            cursor = 0;
            sliceStage = SLICE_GLYPHS;
        }

        private void CheckGlyphs(double until)
        {
#if UNITY_EDITOR
            // The client has fonts of its own for the letters these lack; the editor would show boxes.
            while (glyphRanges != null && glyphRanges.Length > 1 && cursor < count)
            {
                if (Time.realtimeSinceStartupAsDouble > until) return;
                texts[cursor] = ReplaceMissing(texts[cursor]);
                cursor++;
            }
#endif
            Log(AsoK.LOG_INFO, AsoK.LC_SUB_LOAD, " cues=" + AsoText.Int(count));
            loadedId = loadingId;
            loadingId = null;
            loadUrl = null;
            loadStage = LOAD_IDLE;
            if (missingGlyphs) notice = NOTICE_GLYPHS;
            else if (parser[AsoSubParse.S_CUT] != 0) notice = NOTICE_CUT;
            parser = null;
            tracksDirty = true;
            ReadClock();
            if (IsShowing()) StartPoll();
        }

        private string ReplaceMissing(string text)
        {
            char[] chars = text.ToCharArray();
            int n = 0;
            bool changed = false;
            for (int i = 0; i < chars.Length; i++)
            {
                int c = chars[i];
                chars[n] = chars[i];
                n++;
                if ((c >= rangeFrom && c <= rangeTo) || c == '\n') continue;
                bool pair = false;
                if (c >= 0xD800 && c <= 0xDBFF && i + 1 < chars.Length)
                {
                    int low = chars[i + 1];
                    pair = low >= 0xDC00 && low <= 0xDFFF;
                    if (pair) c = 0x10000 + ((c - 0xD800) << 10) + (low - 0xDC00);
                }
                bool drawn = c != 0x200B && c != 0x200C && c != 0x200D && c != 0xFE0E && c != 0xFE0F;
                if (drawn && !IsCovered(c))
                {
                    chars[n - 1] = MIDDLE_DOT;
                    changed = true;
                }
                else if (pair)
                {
                    chars[n] = chars[i + 1];
                    n++;
                }
                if (pair) i++;
            }
            if (!changed) return text;
            missingGlyphs = true;
            return new string(chars, 0, n);
        }

        private bool IsCovered(int code)
        {
            int lo = 0;
            int hi = glyphRanges.Length / 2;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (glyphRanges[mid * 2 + 1] < code) lo = mid + 1;
                else hi = mid;
            }
            if (lo * 2 + 1 >= glyphRanges.Length || glyphRanges[lo * 2] > code) return false;
            rangeFrom = glyphRanges[lo * 2];
            rangeTo = glyphRanges[lo * 2 + 1];
            return true;
        }

        private bool IsShowing()
        {
            if (!enabledSetting || chosen < 0 || loadedId == null || loadedId != trackIds[chosen]) return false;
            return localState == AsoK.L_PLAYING || localState == AsoK.L_HOLD;
        }

        private void StartPoll()
        {
            if (polling && Time.time < pollDue + 1f) return;
            polling = true;
            pollDue = Time.time;
            SendCustomEventDelayedSeconds(nameof(_OnCuePoll), 0f);
        }

        // The newer of two cues stands below the older one. The tags are closed so that a style cannot run into the next cue.
        private string Compose(int first, int second)
        {
            if (first < 0) return "";
            string text = texts[first];
            if (second < 0) return text;
            if (text.IndexOf('<') >= 0) text += "</i></b></u>";
            return text + "\n" + texts[second];
        }

        private void ClearText()
        {
            shownFirst = -1;
            shownSecond = -1;
            SetText("");
        }

        private void SetText(string text)
        {
            if (text == current) return;
            current = text;
            textDirty = true;
            ApplyText();
        }

        // While the text is attached to the view, AsoOverlay shows it and the screens stay clear.
        private void ApplyText()
        {
            string shown = attach && inVr ? "" : current;
            for (int i = 0; i < baseSizes.Length; i++)
            {
                if (Utilities.IsValid(targets[i])) targets[i].text = shown;
            }
        }

        private void ApplySize()
        {
            for (int i = 0; i < baseSizes.Length; i++)
            {
                if (!Utilities.IsValid(targets[i])) continue;
                targets[i].fontSize = baseSizes[i] * size;
                // The text of the overlay part shrinks when it would leave the screen, and this is its largest size.
                targets[i].fontSizeMax = baseSizes[i] * size;
            }
        }

        private string UrlText(VRCUrl url)
        {
            if (url == null) return "";
            string text = url.Get();
            return text == null ? "" : text;
        }

        private string LanguageName(string code)
        {
            if (!Utilities.IsValid(strings)) return code;
            if (code == "") return strings._Get(AsoStr.SUBTITLES_LANGUAGE_UNKNOWN);
            string wanted = code.ToLowerInvariant();
            for (int i = 0; i < strings.LanguageCount; i++)
            {
                if (strings.LanguageCode(i).ToLowerInvariant() == wanted) return strings.LanguageName(i);
            }
            return code;
        }

        private string PlayerName(int playerId)
        {
            VRCPlayerApi author = VRCPlayerApi.GetPlayerById(playerId);
            return Utilities.IsValid(author) ? AsoText.CleanTitle(author.displayName) : "";
        }

        private int DownloadMessage()
        {
            if (blocked) return AsoStr.SUBTITLES_NOTICE_BLOCKED;
            if (errorCode == -1) return AsoStr.SUBTITLES_NOTICE_EMPTY;
            if (errorCode == 404 || errorCode == 410) return AsoStr.SUBTITLES_NOTICE_MISSING;
            if (errorCode >= 500 && errorCode < 600) return AsoStr.SUBTITLES_NOTICE_SERVER;
            return AsoStr.SUBTITLES_NOTICE_DOWNLOAD;
        }
    }
}
