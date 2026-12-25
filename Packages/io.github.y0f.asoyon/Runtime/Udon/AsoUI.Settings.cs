// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using Asoyon.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDK3.Components;
using VRC.SDKBase;

namespace Asoyon
{
    public partial class AsoUI
    {
        public const int W_SPATIAL = 0;
        public const int W_FOLLOW = 1;
        public const int W_LATENCY = 2;
        public const int W_SUBTITLES = 3;
        public const int W_ATTACH = 4;
        public const int W_HIDE_VIEWER = 5;
        public const int W_SWAP = 6;
        public const int W_FULL = 7;
        public const int W_LIVE = 8;
        public const int W_COUNT = 9;

        public const int HAND_OFF = 0;
        public const int HAND_LEFT = 1;
        public const int HAND_RIGHT = 2;

        public const float REMOTE_REACH = 2f;
        public const float USER_OFFSET_STEP = 0.05f;
        public const float SUB_OFFSET_STEP = 0.1f;
        public const float SUB_SIZE_STEP = 0.25f;
        public const float BRIGHTNESS_STEP = 0.1f;

        // [layout * W_COUNT + W_*]
        public Button[] switchButton;
        public Image[] switchTrack;
        public Image[] switchHead;
        public Image[] switchDot;
        public TextMeshProUGUI[] switchLabel;
        public Image[] noticeIcon;
        public RectTransform[] offerKey;
        public TextMeshProUGUI[] offerLabel;

        private bool subtitleFromTracks;
        private int subtitleLanguage = -1;
        private int[] roster = new int[0];
        private int rosterCount;
        private int selectedPlayer;
        private bool rollStarted;
        private float rollUntil;
        private float rollAgainAt;
        private int hand;
        private bool remoteTicking;
        // The scene is painted in the colours of the world.
        private int colours = AsoColours.WORLD;

        public int RosterCount => rosterCount;
        public int SelectedPlayer => selectedPlayer;
        public bool RollStarted => rollStarted;
        public int Hand => hand;
        public int Colours => colours;

        private void InitSettings()
        {
            _ReadRoster();
        }

        private void _DrawSettings()
        {
            if (page < PG_GENERAL) return;
            if (page == PG_ADD_LINK) _DrawLink();
            else if (page == PG_HOST) _DrawHost();
            else if (page == PG_TRACKS) _DrawTracksStrip();
            else if (page == PG_ADD_SUBTITLE) _DrawAddSubtitle();
            else if (page != PG_LANGUAGE) _DrawViewer();

            if (page == PG_LANGUAGE) _PageTitle(AsoStr.UI_SET_LANGUAGE);
            else if (page == PG_TRACKS) _PageTitle(AsoStr.UI_TRACK_TITLE);
            else if (page == PG_ADD_SUBTITLE) _PageTitle(AsoStr.UI_SUB_TITLE);
            else if (page == PG_ADD_LINK) _PageTitle(AsoStr.UI_ADDLINK);
        }

        private void _PageTitle(int stringId)
        {
            _TextOrRefusal(T_PAGE_TITLE, strings._Get(stringId), PAL_TEXT);
        }

        // The status line of the phone is on the main page, so the other pages show a refusal in a line of their own.
        private void _TextOrRefusal(int id, string usual, int token)
        {
            TextMeshProUGUI line = texts[slot * T_COUNT + id];
            if (!Utilities.IsValid(line)) return;
            bool refused = slot == LAYOUT_MOBILE && refusal != "";
            line.color = palette[refused ? PAL_WARN : token];
            _Text(id, refused ? refusal : usual);
        }

        private void _DrawViewer()
        {
            AsoAudio audioOut = player.Audio;
            AsoSubtitles subs = player.Subtitles;
            _Switch(W_SPATIAL, Utilities.IsValid(audioOut) && audioOut.Spatial, Utilities.IsValid(audioOut));
            _Switch(W_FOLLOW, player.FollowsShared, true);
            _Switch(W_LATENCY, player.LocalLowLatency, true);

            int offset = Mathf.RoundToInt(player.UserOffset * 100f);
            _Step(S_OFFSET, _Signed(offset, false), offset > -AsoPlayer.USER_OFFSET_MAX * 100f, offset < AsoPlayer.USER_OFFSET_MAX * 100f);
            float brightness = _Brightness();
            _Step(S_BRIGHTNESS, _Percent(brightness), brightness > BRIGHTNESS_STEP * 1.5f, brightness < 0.999f);
            int resolution = player.LocalMaxResolution;
            _Step(S_RESOLUTION, resolution <= 0 ? strings._Get(AsoStr.UI_VALUE_AUTO) : resolution.ToString() + "p", resolution > 0, resolution < 4320);
            int backend = player.LocalBackend;
            string backendName = backend == AsoK.BACKEND_UNITY ? "Unity" : backend == AsoK.BACKEND_AVPRO ? "AVPro" : strings._Get(AsoStr.UI_VALUE_AUTO);
            _Step(S_BACKEND, backendName, backend > AsoK.BACKEND_AUTO, backend < AsoK.BACKEND_AVPRO);
            int choice = player.UrlChoice;
            int choiceText = choice == AsoK.URL_MAIN ? AsoStr.UI_VALUE_MAIN : choice == AsoK.URL_ALT ? AsoStr.UI_VALUE_ALTERNATE : AsoStr.UI_VALUE_AUTO;
            _Step(S_URL, strings._Get(choiceText), choice > AsoK.URL_AUTO, choice < AsoK.URL_ALT);
            int wantedHand = _WantedHand();
            int handText = wantedHand == HAND_LEFT ? AsoStr.UI_VALUE_LEFT : wantedHand == HAND_RIGHT ? AsoStr.UI_VALUE_RIGHT : AsoStr.UI_VALUE_OFF;
            _Step(S_REMOTE, strings._Get(handText), wantedHand > HAND_OFF, wantedHand < HAND_RIGHT);
            _Text(T_LANGUAGE, strings.LanguageName(strings.LanguageIndex));
            _DrawCurrentLink();
            _DrawColours(AsoColours.WORLD, AsoStr.UI_VALUE_WORLD);
            _DrawColours(AsoColours.DARK, AsoStr.UI_VALUE_DARK);
            _DrawColours(AsoColours.LIGHT, AsoStr.UI_VALUE_LIGHT);

            bool has = Utilities.IsValid(subs);
            _Switch(W_SUBTITLES, has && subs.Enabled, has);
            _Switch(W_ATTACH, has && subs.AttachToView, has && _InVr());
            _Switch(W_HIDE_VIEWER, has && subs.HideViewerTracks, has);
            _Text(T_TRACK, _TrackValue(subs));
            float size = has ? subs.Size : 1f;
            _Step(S_SUB_SIZE, _Percent(size), has && size > AsoSubtitles.SIZE_MIN + 0.01f, has && size < AsoSubtitles.SIZE_MAX - 0.01f);
            int late = has ? Mathf.RoundToInt(subs.Offset * 100f) : 0;
            _Step(S_SUB_OFFSET, _Signed(late, true), has && late > -AsoSubtitles.OFFSET_MAX * 100f, has && late < AsoSubtitles.OFFSET_MAX * 100f);
            _Key(K_SUB_ROW, _MayAddSubtitle() ? 0 : ST_OFF);
        }

        // A world cannot write to the clipboard, so the viewer copies the link from a field that cannot be edited.
        private void _DrawCurrentLink()
        {
            VRCUrlInputField input = field[slot * F_COUNT + F_CURRENT];
            if (!Utilities.IsValid(input)) return;
            VRCUrl url = _Idle() ? VRCUrl.Empty : player.UrlMain;
            // Setting the same text again would drop the selection.
            if (Utilities.IsValid(url) && url.Get() != _FieldText(F_CURRENT)) input.SetUrl(url);
            _DrawField(F_CURRENT, true, false);
        }

        private string _TrackValue(AsoSubtitles subs)
        {
            if (!Utilities.IsValid(subs) || !subs.Enabled) return strings._Get(AsoStr.UI_VALUE_OFF);
            if (subs.SelectedTrack >= 0) return _Plain(subs.TrackLabel(subs.SelectedTrack));
            return subs.TrackCount > 0 ? strings._Get(AsoStr.UI_TRACK_NOMATCH) : "\u2013";
        }

        private bool _MayAddSubtitle()
        {
            return Utilities.IsValid(player.Subtitles) && player.CanDo(AsoK.ACT_SUBTITLE);
        }

        private string _Signed(int hundredths, bool tenths)
        {
            string text = _Hundredths(hundredths);
            if (tenths) text = text.Substring(0, text.Length - 1);
            return (hundredths > 0 ? "+" : "") + text + "\u00A0s";
        }

        private bool _InVr()
        {
            VRCPlayerApi local = Networking.LocalPlayer;
            return Utilities.IsValid(local) && local.IsUserInVR();
        }

        private float _Brightness()
        {
            return Utilities.IsValid(player.prefs) ? player.prefs._GetFloat(AsoPrefs.KEY_BRIGHTNESS, 1f) : 1f;
        }

        private int _WantedHand()
        {
            return Utilities.IsValid(player.prefs) ? player.prefs._GetInt(AsoPrefs.KEY_UI_REMOTE, HAND_OFF) : HAND_OFF;
        }

        private void _Step(int s, string value, bool less, bool more)
        {
            _Text(T_STEP + s, value);
            TextMeshProUGUI label = texts[slot * T_COUNT + T_STEP + s];
            if (Utilities.IsValid(label)) label.color = palette[less || more ? PAL_TEXT : PAL_OFF];
            _Key(K_STEP + 2 * s, less ? 0 : ST_OFF);
            _Key(K_STEP + 2 * s + 1, more ? 0 : ST_OFF);
        }

        private void _Switch(int w, bool on, bool usable)
        {
            int i = slot * W_COUNT + w;
            Button button = switchButton[i];
            if (!Utilities.IsValid(button)) return;
            button.interactable = usable;
            Image track = switchTrack[i];
            Image head = switchHead[i];
            track.color = palette[!usable ? PAL_KEY : on ? PAL_ACCENT : PAL_TRACK];
            head.color = palette[!usable ? PAL_OFF : on ? PAL_INK : PAL_TEXT];
            RectTransform at = head.rectTransform;
            float travel = track.rectTransform.sizeDelta.x - at.sizeDelta.x - 8f;
            at.anchoredPosition = new Vector2(on ? 4f + travel : 4f, at.anchoredPosition.y);
            if (Utilities.IsValid(switchDot[i])) switchDot[i].enabled = _Pending(K_COUNT + w);
            if (Utilities.IsValid(switchLabel[i])) switchLabel[i].color = palette[usable ? PAL_TEXT : PAL_OFF];
        }

        public void _UI_Spatial()
        {
            AsoAudio audioOut = player.Audio;
            if (Utilities.IsValid(audioOut)) audioOut._SetSpatial(!audioOut.Spatial);
            _Mark(D_SETTINGS);
        }

        public void _UI_Follow()
        {
            player.SetFollowShared(!player.FollowsShared);
            _Mark(D_MAIN | D_SETTINGS);
        }

        public void _UI_Latency()
        {
            player.SetLocalVariant(player.LocalMaxResolution, !player.LocalLowLatency);
            _Mark(D_SETTINGS);
        }

        public void _UI_Attach()
        {
            if (!Utilities.IsValid(player.Subtitles) || !_InVr()) return;
            player.Subtitles._SetAttachToView(!player.Subtitles.AttachToView);
            _Mark(D_SETTINGS);
        }

        public void _UI_HideViewer()
        {
            if (!Utilities.IsValid(player.Subtitles)) return;
            player.Subtitles._SetHideViewerTracks(!player.Subtitles.HideViewerTracks);
            _Mark(D_SETTINGS | D_LIST);
        }

        public void _UI_OffsetMinus() { _StepOffset(-USER_OFFSET_STEP); }
        public void _UI_OffsetPlus() { _StepOffset(USER_OFFSET_STEP); }

        private void _StepOffset(float by)
        {
            player.SetUserOffset(_Snap(player.UserOffset + by, USER_OFFSET_STEP, -AsoPlayer.USER_OFFSET_MAX, AsoPlayer.USER_OFFSET_MAX));
            _Mark(D_SETTINGS);
        }

        private float _Snap(float value, float step, float least, float most)
        {
            return Mathf.Clamp(Mathf.Round(value / step) * step, least, most);
        }

        public void _UI_BrightnessMinus() { _StepBrightness(-BRIGHTNESS_STEP); }
        public void _UI_BrightnessPlus() { _StepBrightness(BRIGHTNESS_STEP); }

        private void _StepBrightness(float by)
        {
            float value = _Snap(_Brightness() + by, BRIGHTNESS_STEP, BRIGHTNESS_STEP, 1f);
            if (Utilities.IsValid(player.Output)) player.Output._SetBrightness(value);
            if (Utilities.IsValid(player.prefs)) player.prefs._SetFloat(AsoPrefs.KEY_BRIGHTNESS, value);
            _Mark(D_SETTINGS);
        }

        public void _UI_ResolutionMinus() { _StepResolution(-1); }
        public void _UI_ResolutionPlus() { _StepResolution(1); }

        private void _StepResolution(int by)
        {
            int[] sizes = new int[] { 0, 144, 240, 360, 480, 720, 1080, 1440, 2160, 4320 };
            int now = 0;
            for (int i = 0; i < sizes.Length; i++)
            {
                if (sizes[i] <= player.LocalMaxResolution) now = i;
            }
            player.SetLocalVariant(sizes[Mathf.Clamp(now + by, 0, sizes.Length - 1)], player.LocalLowLatency);
            _Mark(D_SETTINGS);
        }

        public void _UI_BackendMinus() { _StepBackend(-1); }
        public void _UI_BackendPlus() { _StepBackend(1); }

        private void _StepBackend(int by)
        {
            player.SetLocalBackend(Mathf.Clamp(player.LocalBackend + by, AsoK.BACKEND_AUTO, AsoK.BACKEND_AVPRO));
            _Mark(D_SETTINGS);
        }

        public void _UI_UrlMinus() { _StepUrl(-1); }
        public void _UI_UrlPlus() { _StepUrl(1); }

        private void _StepUrl(int by)
        {
            player.SetUrlChoice(Mathf.Clamp(player.UrlChoice + by, AsoK.URL_AUTO, AsoK.URL_ALT));
            _Mark(D_SETTINGS);
        }

        public void _UI_SubSizeMinus() { _StepSubSize(-SUB_SIZE_STEP); }
        public void _UI_SubSizePlus() { _StepSubSize(SUB_SIZE_STEP); }

        private void _StepSubSize(float by)
        {
            if (!Utilities.IsValid(player.Subtitles)) return;
            player.Subtitles._SetSize(_Snap(player.Subtitles.Size + by, SUB_SIZE_STEP, AsoSubtitles.SIZE_MIN, AsoSubtitles.SIZE_MAX));
            _Mark(D_SETTINGS);
        }

        public void _UI_SubOffsetMinus() { _StepSubOffset(-SUB_OFFSET_STEP); }
        public void _UI_SubOffsetPlus() { _StepSubOffset(SUB_OFFSET_STEP); }

        private void _StepSubOffset(float by)
        {
            if (!Utilities.IsValid(player.Subtitles)) return;
            player.Subtitles._SetOffset(_Snap(player.Subtitles.Offset + by, SUB_OFFSET_STEP, -AsoSubtitles.OFFSET_MAX, AsoSubtitles.OFFSET_MAX));
            _Mark(D_SETTINGS);
        }

        public void _UI_Language() { _ShowPage(PG_LANGUAGE); }

        public void _UI_OfferedLanguage()
        {
            int offered = strings.OfferedLanguage;
            if (offered >= 0) strings._SetLanguage(strings.LanguageCode(offered));
            _Mark(D_ALL);
        }

        // A viewer who cannot read English finds the draft in their language by its own name.
        private void _DrawOffer()
        {
            if (offerKey == null || slot >= offerKey.Length || !Utilities.IsValid(offerKey[slot])) return;
            RectTransform key = offerKey[slot];
            int offered = strings.OfferedLanguage;
            key.gameObject.SetActive(offered >= 0);
            string name = strings.LanguageName(offered);
            if (offered >= 0 && offerLabel[slot].text != name)
            {
                offerLabel[slot].text = name;
                _Refit(offerLabel[slot]);
            }
            if (slot != LAYOUT_DESKTOP) return;
            // On desktop the key takes the end of the title.
            RectTransform title = _Rect(texts[slot * T_COUNT + T_TITLE]);
            float end = key.anchoredPosition.x + (offered >= 0 ? -12f : key.sizeDelta.x);
            title.sizeDelta = new Vector2(end - title.anchoredPosition.x, title.sizeDelta.y);
        }

        public void _UI_Tracks() { _ShowPage(PG_TRACKS); }
        public void _UI_SubRow() { _OpenAddSubtitle(false); }
        public void _UI_SubPage() { _OpenAddSubtitle(true); }

        private void _OpenAddSubtitle(bool fromTracks)
        {
            subtitleFromTracks = fromTracks;
            _ShowPage(PG_ADD_SUBTITLE);
        }

        private void _PressPick(int kind, int index)
        {
            if (kind == ROW_LANGUAGE)
            {
                int language = _LanguageAt(index);
                strings._SetLanguage(language == LANGUAGE_AUTO ? "" : strings.LanguageCode(language));
                _Mark(D_ALL);
            }
            else if (kind == ROW_SUBTITLE)
            {
                if (Utilities.IsValid(player.Subtitles)) player.Subtitles._SelectTrack(index - 1);
                _Mark(D_MAIN);
            }
            else if (kind == ROW_PLAYER)
            {
                int id = _RosterId(index);
                selectedPlayer = id == selectedPlayer ? 0 : id;
            }
        }

        private int _SelectedSubtitleUrl()
        {
            AsoSubtitles subs = player.Subtitles;
            if (!Utilities.IsValid(subs) || subs.SelectedTrack < 0) return -1;
            return subs.TrackUrlIndex(subs.SelectedTrack);
        }

        private void _DrawTracksStrip()
        {
            int url = _SelectedSubtitleUrl();
            VRCPlayerApi local = Networking.LocalPlayer;
            bool own = url >= 0 && Utilities.IsValid(local) && player.SubtitleAddedByAt(url) == local.playerId;
            _Key(K_SUB_REMOVE, url >= 0 && (own || player.CanDo(AsoK.ACT_SUBTITLE)) ? 0 : ST_OFF);
            _Key(K_SUB_PAGE, _MayAddSubtitle() ? 0 : ST_OFF);
        }

        public void _UI_SubRemove()
        {
            int url = _SelectedSubtitleUrl();
            if (url >= 0) _Track(player.RemoveSubtitleUrl(url), K_SUB_REMOVE);
        }

        private void _DrawAddSubtitle()
        {
            if (subtitleLanguage < 0) subtitleLanguage = strings.LanguageIndex;
            int used = player.SubtitleUrlCount;
            bool usable = used < AsoK.SUB_URL_MAX && !player.IsLive && _MayAddSubtitle();
            bool link = _HoldsLink(F_SUBTITLE);
            int fault = _LinkFault(F_SUBTITLE);
            _DrawField(F_SUBTITLE, usable, usable && fault >= 0);
            _Step(S_SUB_LANGUAGE, strings.LanguageName(subtitleLanguage), usable && subtitleLanguage > 0, usable && subtitleLanguage < strings.LanguageCount - 1);
            texts[slot * T_COUNT + T_SUB_LANGUAGE].color = palette[usable ? PAL_TEXT : PAL_OFF];
            _Key(K_SUB_ADD, usable && link ? 0 : ST_OFF);
            _Text(T_SUB_USED, strings._Format1(AsoStr.UI_SUB_USED, used.ToString()));

            TextMeshProUGUI line = texts[slot * T_COUNT + T_SUB_NOTICE];
            int text = -1;
            if (player.IsLive) text = AsoStr.SUBTITLES_NOTICE_LIVE;
            else if (used >= AsoK.SUB_URL_MAX) text = AsoStr.UI_SUB_FULL;
            else if (link && AsoHost.InList(AsoHost.Host(_FieldText(F_SUBTITLE)), player.cfgTrustedHosts)) text = AsoStr.UI_SUB_TRUSTED;
            else if (link) text = AsoStr.UI_SUB_UNTRUSTED;
            else if (usable) text = fault;
            line.gameObject.SetActive(text >= 0);
            noticeIcon[slot].gameObject.SetActive(text >= 0 && text != AsoStr.UI_SUB_TRUSTED && !player.IsLive);
            if (text < 0) return;
            line.text = strings._Get(text);
            _Refit(line);
        }

        public void _UI_SubLanguageMinus() { _StepSubLanguage(-1); }
        public void _UI_SubLanguagePlus() { _StepSubLanguage(1); }

        private void _StepSubLanguage(int by)
        {
            subtitleLanguage = Mathf.Clamp(subtitleLanguage + by, 0, strings.LanguageCount - 1);
            _Mark(D_SETTINGS);
        }

        public void _UI_SubAdd()
        {
            if (!_HoldsLink(F_SUBTITLE) || _Pending(K_SUB_ADD)) return;
            _Track(player.AddSubtitleUrl(_Link(F_SUBTITLE), strings.LanguageCode(subtitleLanguage)), K_SUB_ADD);
        }

        private bool _MayHost()
        {
            return player.CanDo(AsoK.ACT_VIDEO_MODE) || player.CanDo(AsoK.ACT_GRANT) || player.CanDo(AsoK.ACT_RELOAD_ALL) || player.CanDo(AsoK.ACT_ROLL_CALL);
        }

        private int _StereoBase()
        {
            int mode = player.StereoMode;
            if (mode == AsoK.STEREO_SBS || mode == AsoK.STEREO_SBS_SWAPPED) return 1;
            return mode == AsoK.STEREO_OU || mode == AsoK.STEREO_OU_SWAPPED ? 2 : 0;
        }

        private bool _StereoSwapped()
        {
            return player.StereoMode == AsoK.STEREO_SBS_SWAPPED || player.StereoMode == AsoK.STEREO_OU_SWAPPED;
        }

        private void _DrawHost()
        {
            bool mode = player.CanDo(AsoK.ACT_VIDEO_MODE);
            int stereo = _StereoBase();
            int stereoText = stereo == 1 ? AsoStr.UI_HOST_SBS : stereo == 2 ? AsoStr.UI_HOST_OU : AsoStr.UI_VALUE_OFF;
            _Step(S_STEREO, strings._Get(stereoText), mode && stereo > 0, mode && stereo < 2);
            _DrawStereo(W_SWAP, K_SWAP, _StereoSwapped(), mode && stereo > 0);
            _DrawStereo(W_FULL, K_FULL, player.StereoFull, mode && stereo > 0);
            int projection = player.Projection;
            string projectionText = projection == AsoK.PROJECTION_360 ? "360\u00B0" : projection == AsoK.PROJECTION_180 ? "180\u00B0" : strings._Get(AsoStr.UI_HOST_FLAT);
            _Step(S_PROJECTION, projectionText, mode && projection > AsoK.PROJECTION_FLAT, mode && projection < AsoK.PROJECTION_180);

            AsoDiagnostics diagnostics = player.diagnostics;
            bool diagnosable = Utilities.IsValid(diagnostics);
            _Key(K_RELOAD_ALL, _Allow(AsoK.ACT_RELOAD_ALL));
            _Key(K_ROLL_CALL, (diagnosable ? 0 : ST_OFF) | _Allow(AsoK.ACT_ROLL_CALL) | (_Rolling() ? ST_PENDING : _MayRoll() ? 0 : ST_OFF));
            _Key(K_DIAGNOSTICS, (diagnosable ? 0 : ST_OFF) | (diagnosable && diagnostics.PanelVisible ? ST_ON : 0));
            string total = rosterCount.ToString();
            _TextOrRefusal(T_ANSWERED, rollStarted && diagnosable
                ? strings._Format1(AsoStr.UI_HOST_ANSWERED, diagnostics.RollAnswerCount.ToString()).Replace("{1}", total)
                : strings._Format1(AsoStr.UI_HOST_PLAYERS, total), PAL_SOFT);
            _DrawGrant();
        }

        // A switch on desktop, a key in the other layouts.
        private void _DrawStereo(int w, int k, bool on, bool usable)
        {
            _Switch(w, on, usable);
            _Key(k, (on ? ST_ON : 0) | (usable ? 0 : ST_OFF) | (_Pending(K_COUNT + w) ? ST_PENDING : 0));
        }

        private bool _MayRoll()
        {
            return !rollStarted || Time.realtimeSinceStartup >= rollAgainAt;
        }

        // True while answers can still arrive.
        public bool _Rolling()
        {
            AsoDiagnostics diagnostics = player.diagnostics;
            return rollStarted && Time.realtimeSinceStartup < rollUntil && Utilities.IsValid(diagnostics) && !diagnostics.RollCallDone;
        }

        private void _DrawGrant()
        {
            VRCPlayerApi who = selectedPlayer > 0 ? VRCPlayerApi.GetPlayerById(selectedPlayer) : null;
            if (!Utilities.IsValid(who))
            {
                selectedPlayer = 0;
                _KeyIcon(K_GRANT, IC_GRANT);
                _KeyText(K_GRANT, strings._Get(AsoStr.UI_HOST_PICK));
                _Key(K_GRANT, ST_OFF);
                return;
            }
            bool granted = player.IsGranted(selectedPlayer);
            bool above = player.TierOf(who) > AsoK.TIER_GRANTED;
            _KeyIcon(K_GRANT, granted ? IC_REVOKE : IC_GRANT);
            _KeyText(K_GRANT, strings._Format1(granted ? AsoStr.UI_HOST_STOP : AsoStr.UI_HOST_LET, _Safe(who.displayName)));
            _Key(K_GRANT, _Allow(AsoK.ACT_GRANT) | (above && !granted ? ST_OFF : 0));
        }

        private void _SetVideoMode(int stereo, bool swapped, bool full, int projection, int k)
        {
            int mode = AsoK.STEREO_NONE;
            if (stereo == 1) mode = swapped ? AsoK.STEREO_SBS_SWAPPED : AsoK.STEREO_SBS;
            else if (stereo == 2) mode = swapped ? AsoK.STEREO_OU_SWAPPED : AsoK.STEREO_OU;
            _Track(player.SetVideoMode(mode, full && stereo > 0, projection), k);
        }

        public void _UI_StereoMinus() { _StepStereo(-1); }
        public void _UI_StereoPlus() { _StepStereo(1); }

        private void _StepStereo(int by)
        {
            int k = K_STEP + 2 * S_STEREO + (by > 0 ? 1 : 0);
            _SetVideoMode(Mathf.Clamp(_StereoBase() + by, 0, 2), _StereoSwapped(), player.StereoFull, player.Projection, k);
        }

        public void _UI_ProjectionMinus() { _StepProjection(-1); }
        public void _UI_ProjectionPlus() { _StepProjection(1); }

        private void _StepProjection(int by)
        {
            int k = K_STEP + 2 * S_PROJECTION + (by > 0 ? 1 : 0);
            int next = Mathf.Clamp(player.Projection + by, AsoK.PROJECTION_FLAT, AsoK.PROJECTION_180);
            _SetVideoMode(_StereoBase(), _StereoSwapped(), player.StereoFull, next, k);
        }

        public void _UI_Swap() { _SetVideoMode(_StereoBase(), !_StereoSwapped(), player.StereoFull, player.Projection, K_COUNT + W_SWAP); }
        public void _UI_Full() { _SetVideoMode(_StereoBase(), _StereoSwapped(), !player.StereoFull, player.Projection, K_COUNT + W_FULL); }
        public void _UI_ReloadAll() { _Track(player._ReloadForEveryone(), K_RELOAD_ALL); }

        public void _UI_Grant()
        {
            VRCPlayerApi who = selectedPlayer > 0 ? VRCPlayerApi.GetPlayerById(selectedPlayer) : null;
            if (Utilities.IsValid(who)) _Track(player.Grant(who, !player.IsGranted(selectedPlayer)), K_GRANT);
        }

        public void _UI_Diagnostics()
        {
            AsoDiagnostics diagnostics = player.diagnostics;
            if (Utilities.IsValid(diagnostics)) diagnostics._SetPanelVisible(!diagnostics.PanelVisible);
            _Mark(D_SETTINGS);
        }

        // Answers to a roll call raise no callback, so the page redraws every second while they can still arrive.
        public void _UI_RollCall()
        {
            if (!Utilities.IsValid(player.diagnostics) || !player.CanDo(AsoK.ACT_ROLL_CALL)) return;
            if (!_MayRoll()) return;
            player.diagnostics._StartRollCall();
            rollStarted = true;
            rollUntil = Time.realtimeSinceStartup + (float)AsoDiagnostics.ROLL_WINDOW;
            rollAgainAt = Time.realtimeSinceStartup + (float)AsoPlayer.ROLL_CALL_INTERVAL;
            _ReadRoster();
            _Mark(D_SETTINGS | D_LIST);
            SendCustomEventDelayedSeconds(nameof(_RollTick), 1f);
        }

        public void _RollTick()
        {
            if (!rollStarted) return;
            _Mark(D_SETTINGS | D_LIST);
            if (!_MayRoll()) SendCustomEventDelayedSeconds(nameof(_RollTick), 1f);
        }

        public override void OnPlayerJoined(VRCPlayerApi who)
        {
            EnsureInit();
            _ReadRoster();
            _Mark(D_SETTINGS | D_LIST);
        }

        public override void OnPlayerLeft(VRCPlayerApi who)
        {
            EnsureInit();
            _ReadRoster();
            // The leaving player is still in the list during this event.
            if (Utilities.IsValid(who))
            {
                int kept = 0;
                for (int i = 0; i < rosterCount; i++)
                {
                    if (roster[i] != who.playerId) roster[kept++] = roster[i];
                }
                rosterCount = kept;
                if (selectedPlayer == who.playerId) selectedPlayer = 0;
            }
            _Mark(D_ALL);
        }

        private void _ReadRoster()
        {
            VRCPlayerApi[] players = VRCPlayerApi.GetPlayers(new VRCPlayerApi[VRCPlayerApi.GetPlayerCount()]);
            roster = new int[players.Length];
            rosterCount = 0;
            for (int i = 0; i < players.Length; i++)
            {
                if (Utilities.IsValid(players[i])) roster[rosterCount++] = players[i].playerId;
            }
        }

        public int _RosterId(int index)
        {
            return index >= 0 && index < rosterCount ? roster[index] : 0;
        }

        public void _UI_ColoursWorld() { _SetColours(AsoColours.WORLD); }
        public void _UI_ColoursDark() { _SetColours(AsoColours.DARK); }
        public void _UI_ColoursLight() { _SetColours(AsoColours.LIGHT); }

        private void _DrawColours(int choice, int stringId)
        {
            bool on = colours == choice;
            _Key(K_COLOURS + choice, on ? ST_ON : 0);
            _KeyText(K_COLOURS + choice, (on ? SEMIBOLD : "") + strings._Get(stringId));
        }

        // The personal settings tell every panel of the player, this one included.
        public void _SetColours(int choice)
        {
            if (Utilities.IsValid(player.prefs)) player.prefs._SetColours(choice);
        }

        public void _OnAsoColoursChanged()
        {
            EnsureInit();
            _TakeColours();
            // Not in the next frame: until then what is on would have the colours of what is off.
            _Flush();
        }

        private void _TakeColours()
        {
            if (!Utilities.IsValid(player) || !Utilities.IsValid(player.prefs)) return;
            int wanted = player.prefs._GetInt(AsoPrefs.KEY_UI_COLOURS, AsoColours.WORLD);
            if (wanted == colours) return;
            Color[] chosen = AsoColours.Of(palettes, wanted);
            if (chosen == null) return;
            colours = wanted;
            _Paint(chosen);
            _SharePanelTone();
            _ForgetKeys();
            dirty |= D_ALL;
        }

        // The shader fills a pressed key with it, because a sprite has only one colour, that of its ring.
        private void _SharePanelTone()
        {
            if (palette == null || palette.Length <= PAL_PANEL) return;
            Color tone = palette[PAL_PANEL];
            VRCShader.SetGlobalVector(VRCShader.PropertyToID("_Udon_AsoPanelTone"), new Vector4(tone.r, tone.g, tone.b, 1f));
        }

        public void _Paint(Color[] wanted)
        {
            palette = wanted;
            AsoColours.Paint(paint, paintToken, palette);
            if (field == null) return;
            for (int i = 0; i < field.Length; i++)
            {
                if (!Utilities.IsValid(field[i])) continue;
                field[i].caretColor = palette[PAL_LIT];
                field[i].selectionColor = palette[PAL_SEL];
            }
            for (int i = 0; i < searchField.Length; i++)
            {
                if (!Utilities.IsValid(searchField[i])) continue;
                searchField[i].caretColor = palette[PAL_LIT];
                searchField[i].selectionColor = palette[PAL_SEL];
            }
        }

        // The hand-held remote is a second AsoUI with one layout. It returns to the chosen hand's side when left behind.

        public void _UI_RemoteMinus() { _StepRemote(-1); }
        public void _UI_RemotePlus() { _StepRemote(1); }

        private void _StepRemote(int by)
        {
            int next = Mathf.Clamp(_WantedHand() + by, HAND_OFF, HAND_RIGHT);
            if (Utilities.IsValid(player.prefs)) player.prefs._SetInt(AsoPrefs.KEY_UI_REMOTE, next);
            if (Utilities.IsValid(remote)) remote._SetHand(next);
            _Mark(D_SETTINGS);
        }

        private void _RestoreRemote()
        {
            if (handheld || !Utilities.IsValid(remote) || !Utilities.IsValid(player)) return;
            VRCPlayerApi local = Networking.LocalPlayer;
            remote._SetHand(Utilities.IsValid(local) && local.IsUserInVR() ? _WantedHand() : HAND_OFF);
        }

        public void _SetHand(int wanted)
        {
            EnsureInit();
            hand = wanted;
            bool shown = hand != HAND_OFF;
            vrRoot.SetActive(shown);
            if (Utilities.IsValid(pickup))
            {
                if (!shown) pickup.Drop();
                pickup.pickupable = shown;
            }
            if (!shown) return;
            _PlaceRemote();
            _Mark(D_ALL);
            if (remoteTicking) return;
            remoteTicking = true;
            SendCustomEventDelayedSeconds(nameof(_RemoteTick), 1f);
        }

        public void _RemoteTick()
        {
            remoteTicking = false;
            VRCPlayerApi local = Networking.LocalPlayer;
            if (hand == HAND_OFF || !Utilities.IsValid(local)) return;
            bool held = Utilities.IsValid(pickup) && pickup.IsHeld;
            if (!held && Vector3.Distance(transform.position, local.GetTrackingData(VRCPlayerApi.TrackingDataType.Head).position) > REMOTE_REACH) _PlaceRemote();
            remoteTicking = true;
            SendCustomEventDelayedSeconds(nameof(_RemoteTick), 1f);
        }

        private void _PlaceRemote()
        {
            VRCPlayerApi local = Networking.LocalPlayer;
            if (!Utilities.IsValid(local)) return;
            VRCPlayerApi.TrackingData head = local.GetTrackingData(VRCPlayerApi.TrackingDataType.Head);
            Vector3 ahead = head.rotation * Vector3.forward;
            ahead.y = 0f;
            ahead = ahead.sqrMagnitude < 0.01f ? Vector3.forward : ahead.normalized;
            Vector3 side = Vector3.Cross(Vector3.up, ahead) * (hand == HAND_LEFT ? -0.2f : 0.2f);
            Vector3 at = head.position + ahead * 0.45f + side + Vector3.down * 0.2f;
            transform.SetPositionAndRotation(at, Quaternion.LookRotation(at - head.position));
        }
    }
}
