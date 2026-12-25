// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using Asoyon.Core;
using TMPro;
using UdonSharp;
using UnityEngine;
using UnityEngine.UI;
using VRC.SDKBase;

namespace Asoyon
{
    [UdonBehaviourSyncMode(BehaviourSyncMode.None)]
    public class AsoUIRow : UdonSharpBehaviour
    {
        private const int TAG_NONE = 0;
        private const int TAG_LANGUAGE = 1;
        private const int TAG_LIVE = 2;
        private const int TAG_FAILED = 3;

        // Text starts and ends this far from the edge of the row.
        private const float PAD = 12f;
        // Left edge of the ink in the lead icons, of 24.
        private const float INK_PLAYING = 7.5f;
        private const float INK_CHECK = 4f;
        private const float INK_WARNING = 1.7f;
        private const string SEMIBOLD = "<font-weight=600>";

        public AsoUI ui;
        public Button button;
        public RectTransform body;
        public Image fill;
        public Image leadIcon;
        public TextMeshProUGUI leadText;
        public TextMeshProUGUI title;
        public TextMeshProUGUI sub;
        public Image tagIcon;
        public Image tagDot;
        public TextMeshProUGUI tagText;
        public Image chevron;
        public Image statusIcon;
        public TextMeshProUGUI status;

        // Geometry of this layout, set by the builder.
        public float width;
        public float leadWidth;
        public float titleLine;
        public float subLine;
        public float subSize;
        public float languageWidth;
        public float liveWidth;
        public float failedWidth;
        public float statusWidth;
        public float statusGap;
        public float iconSize;

        private int kind;
        private int index;
        private int tagKind;
        private string number;
        private bool now;
        private bool chosen;
        private bool heading;
        private bool selected;
        private bool warn;

        public void _UI_Press()
        {
            ui._PressRow(kind, index);
        }

        public void _Place(float y)
        {
            body.anchoredPosition = new Vector2(body.anchoredPosition.x, y);
        }

        public void _Shape(float height, float titleSize, float secondSize)
        {
            body.sizeDelta = new Vector2(body.sizeDelta.x, height);
            subSize = secondSize;
            titleLine = Mathf.Round(titleSize * 1.28f);
            subLine = Mathf.Round(subSize * 1.3f);
            _Size(title, titleSize);
            _Size(sub, subSize);
            _Limit(status, subSize);
        }

        private void _Size(TMP_Text label, float size)
        {
            label.fontSize = size;
        }

        private void _Limit(TMP_Text label, float size)
        {
            label.fontSizeMax = size;
        }

        // Only a bold title reads tags: a name, a title or a link may look like one.
        private void _Rich(TMP_Text label, bool rich)
        {
            label.richText = rich;
        }

        public void _Bind(int rowKind, int rowIndex)
        {
            kind = rowKind;
            index = rowIndex;
            tagKind = TAG_NONE;
            now = false;
            chosen = false;
            heading = false;
            selected = false;
            warn = false;
            number = "";
            Status("", -1);

            if (kind == AsoUI.ROW_QUEUE) BindQueue();
            else if (kind == AsoUI.ROW_HISTORY) BindHistory();
            else if (kind == AsoUI.ROW_PLAYLIST) BindPlaylist();
            else if (kind == AsoUI.ROW_TRACK) BindTrack();
            else if (kind == AsoUI.ROW_LANGUAGE) BindLanguage();
            else if (kind == AsoUI.ROW_SUBTITLE) BindSubtitle();
            else BindPlayer();

            Paint();
        }

        private void BindQueue()
        {
            AsoQueueStore queue = ui.player.Queue;
            int at = index - ui._QueueLead();
            if (at < 0)
            {
                AsoPlayer player = ui.player;
                Now(ui._NowTitle());
                Tag(player.IsLive ? TAG_LIVE : TAG_LANGUAGE, player.SubtitleUrlCount > 0 ? player.SubtitleLangAt(0) : "");
                return;
            }
            selected = queue.IdAt(at) == ui.SelectedEntry;
            Fill(Name(queue.TitleAt(at), queue.MainAt(at)), Added(queue.AddedByAt(at), queue.FlagsAt(at)));
            number = (at + 1).ToString();
            Tag((queue.FlagsAt(at) & AsoK.EF_LIVE) != 0 ? TAG_LIVE : TAG_LANGUAGE, queue.SubtitleLangAt(at));
        }

        private void BindHistory()
        {
            AsoHistoryStore history = ui.player.History;
            int flags = history.FlagsAt(index);
            warn = (flags & AsoK.EF_FAILED) != 0;
            selected = ui.SelectedHistory != 0 && history.IdAt(index) == ui.SelectedHistory;
            Fill(Name(history.TitleAt(index), history.MainAt(index)), Added(history.AddedByAt(index), flags));
            if (!warn) number = (index + 1).ToString();
            Tag(warn ? TAG_FAILED : (flags & AsoK.EF_LIVE) != 0 ? TAG_LIVE : TAG_LANGUAGE, history.SubtitleLangAt(index));
        }

        private void BindPlaylist()
        {
            AsoContent content = ui.player.Content;
            Fill(Plain(content.ListName(index)), ui.strings._Format1(AsoStr.UI_TRACKS, content.TrackCount(index).ToString()));
        }

        private void BindTrack()
        {
            AsoContent content = ui.player.Content;
            int list = ui.OpenList;
            int track = ui._TrackAt(index);
            selected = track == ui.SelectedTrack;
            string name = Name(content.TrackTitle(list, track), content.TrackMain(list, track));
            if (ui.player.ListIndex == list && ui.player.TrackIndex == track && ui.player.MediaId != 0 && ui.player.Queue.PlayingId == 0) Now(name);
            else
            {
                Fill(name, "");
                number = (track + 1).ToString();
            }
            bool live = (content.TrackFlags(list, track) & AsoK.EF_LIVE) != 0;
            Tag(live ? TAG_LIVE : TAG_LANGUAGE, content.SubtitleTrackCount(list, track) > 0 ? content.SubtitleLang(list, track, 0) : "");
        }

        private void BindLanguage()
        {
            AsoStrings strings = ui.strings;
            int language = ui._LanguageAt(index);
            if (language == AsoUI.LANGUAGE_HEADING)
            {
                heading = true;
                Fill("", strings._Get(AsoStr.UI_LANGUAGE_DRAFT));
                return;
            }
            if (language != AsoUI.LANGUAGE_AUTO)
            {
                chosen = strings.LanguageIsManual && strings.LanguageIndex == language;
                Fill(strings.LanguageName(language), "");
                return;
            }
            chosen = !strings.LanguageIsManual;
            string name = strings.LanguageName(strings.LanguageIndex);
            Fill(strings._Get(AsoStr.UI_VALUE_AUTO), "");
            if (chosen) Status(strings.LanguageIsFallback ? name : strings._Format1(AsoStr.UI_LANGUAGE_AUTO, name), -1);
        }

        private void BindSubtitle()
        {
            AsoSubtitles subs = ui.player.Subtitles;
            // When no track is in the viewer's language, nothing is checked, not even "Off".
            chosen = index == 0 ? !subs.Enabled : index - 1 == subs.SelectedTrack;
            if (index == 0)
            {
                Fill(ui.strings._Get(AsoStr.UI_VALUE_OFF), "");
                return;
            }
            Fill(Plain(subs.TrackName(index - 1)), "");
            int url = subs.TrackUrlIndex(index - 1);
            Status(url < 0 ? ui.strings._Get(AsoStr.UI_TRACK_FROMLIST) : Added(ui.player.SubtitleAddedByAt(url), 0), -1);
        }

        // See AsoDiagnostics.RollSummary: the state after the line break starts with '!' for attention, '~' while still working.
        private void BindPlayer()
        {
            int id = ui._RosterId(index);
            selected = id == ui.SelectedPlayer;
            string may = ui.player.IsGranted(id) ? ui.strings._Get(AsoStr.UI_HOST_MAY) : "";
            AsoDiagnostics diagnostics = ui.player.diagnostics;
            if (!ui.RollStarted || !Utilities.IsValid(diagnostics))
            {
                Fill(ui._PlayerName(id), may);
                return;
            }
            bool answered = diagnostics.RollAnswered(id);
            string detail = diagnostics.RollSummary(id);
            string state = "";
            int cut = detail.IndexOf('\n');
            if (cut >= 0)
            {
                state = detail.Substring(cut + 1);
                detail = detail.Substring(0, cut);
            }
            if (!answered && ui._Rolling()) state = "~";
            else if (!answered && state == "") state = "!" + ui.strings._Get(AsoStr.UI_HOST_NOANSWER);
            warn = state.IndexOf('!') == 0;
            bool busy = state.IndexOf('~') == 0;
            if (warn || busy) state = state.Substring(1);
            Status(state, warn ? AsoUI.IC_WARNING : busy ? AsoUI.IC_WAIT : -1);
            Fill(ui._PlayerName(id), may != "" && detail != "" ? may + " \u00B7 " + detail : may + detail);
        }

        private void Now(string name)
        {
            now = true;
            Fill(name, ui.strings._Get(AsoStr.UI_NOWPLAYING));
        }

        private string Plain(string text)
        {
            return text == null ? "" : text.Replace("\u200B", "");
        }

        private string Name(string text, VRCUrl url)
        {
            return string.IsNullOrEmpty(text) ? ui._LinkName(url) : Plain(text);
        }

        private string Added(int playerId, int flags)
        {
            string who = ui._PlayerName(playerId);
            if (who != "") return ui.strings._Format1(AsoStr.UI_ADDED, who);
            return (flags & AsoK.EF_PLAYLIST) != 0 ? ui.strings._Get(AsoStr.UI_FROMLIST) : "";
        }

        private void Fill(string first, string second)
        {
            bool bold = now || chosen;
            _Rich(title, bold);
            title.text = bold ? SEMIBOLD + ui._Safe(first) : first;
            sub.text = heading || now ? SEMIBOLD + second : second;
            _Rich(sub, heading || now);
            sub.gameObject.SetActive(second != "");
        }

        private void Status(string text, int icon)
        {
            status.gameObject.SetActive(text != "" || icon >= 0);
            status.text = warn ? SEMIBOLD + text : text;
            statusIcon.gameObject.SetActive(icon >= 0);
            if (icon >= 0) statusIcon.sprite = ui.icons[icon];
        }

        // Udon exposes no rectTransform or preferredWidth on a TextMeshPro text.
        private RectTransform _Rect(TextMeshProUGUI label)
        {
            return (RectTransform)label.transform;
        }

        private float _Wide(TextMeshProUGUI label)
        {
            return LayoutUtility.GetPreferredWidth((RectTransform)label.transform);
        }

        private void Tag(int wanted, string language)
        {
            if (wanted == TAG_LANGUAGE && string.IsNullOrEmpty(language)) return;
            tagKind = wanted;
            if (tagKind == TAG_LIVE) tagText.text = SEMIBOLD + ui.strings._Get(AsoStr.UI_LIVE);
            else if (tagKind == TAG_FAILED) tagText.text = SEMIBOLD + ui.strings._Get(AsoStr.UI_FAILED);
            else
            {
                int dash = language.IndexOf('-');
                tagText.text = (dash > 0 ? language.Substring(0, dash) : language).ToUpperInvariant();
            }
        }

        private void Paint()
        {
            Color back = ui.palette[selected || chosen ? AsoUI.PAL_SEL : AsoUI.PAL_KEY];
            if (!now && !selected && !chosen) back.a = 0f;
            fill.color = back;
            button.interactable = !heading;
            chevron.gameObject.SetActive(kind == AsoUI.ROW_PLAYLIST);
            // Set once, because an unchanged value does not rebuild the list.
            leadText.text = number;
            sub.color = ui.palette[now ? AsoUI.PAL_LIT : AsoUI.PAL_SOFT];
            PaintLead();

            bool two = title.text != "" && sub.gameObject.activeSelf;
            bool wide = heading || kind == AsoUI.ROW_PLAYLIST || kind == AsoUI.ROW_PLAYER;
            float left = wide ? PAD : PAD + leadWidth;
            float right = width - PAD;
            float titleEnd = right;
            float subEnd = right;
            float second = two ? -titleLine * 0.5f : 0f;
            float tag = PaintTag(right, second);
            if (tag > 0f)
            {
                subEnd -= tag + PAD;
                if (!two) titleEnd -= tag + PAD;
            }
            if (kind == AsoUI.ROW_PLAYLIST)
            {
                titleEnd -= iconSize + PAD;
                subEnd = titleEnd;
            }
            if (status.gameObject.activeSelf) titleEnd -= PaintStatus(right, two ? subLine * 0.5f : 0f) + PAD;
            Lay(title, left, titleEnd - left, two ? subLine * 0.5f : 0f);
            Lay(sub, left, subEnd - left, second);
        }

        private void Lay(TextMeshProUGUI label, float x, float room, float y)
        {
            RectTransform rect = _Rect(label);
            rect.anchoredPosition = new Vector2(x, y);
            rect.sizeDelta = new Vector2(room, rect.sizeDelta.y);
        }

        private void PaintLead()
        {
            // The state of a player stands at the right end.
            int icon = now ? AsoUI.IC_PLAYING : chosen ? AsoUI.IC_CHECK : warn && kind != AsoUI.ROW_PLAYER ? AsoUI.IC_WARNING : -1;
            leadIcon.gameObject.SetActive(icon >= 0);
            if (icon < 0) return;
            float size = Mathf.Round(subSize * (warn ? 1.35f : 1.6f));
            float ink = now ? INK_PLAYING : chosen ? INK_CHECK : INK_WARNING;
            leadIcon.sprite = ui.icons[icon];
            leadIcon.color = ui.palette[now ? AsoUI.PAL_LIT : chosen ? AsoUI.PAL_TEXT : AsoUI.PAL_WARN];
            leadIcon.rectTransform.sizeDelta = new Vector2(size, size);
            leadIcon.rectTransform.anchoredPosition = new Vector2(PAD + size * (0.5f - ink / 24f), 0f);
        }

        // The width of the tag, or 0.
        private float PaintTag(float right, float y)
        {
            bool shown = tagKind != TAG_NONE;
            bool live = tagKind == TAG_LIVE;
            bool language = tagKind == TAG_LANGUAGE;
            tagText.gameObject.SetActive(shown);
            tagDot.gameObject.SetActive(live);
            tagIcon.gameObject.SetActive(language);
            if (!shown) return 0f;
            float w = live ? liveWidth : language ? languageWidth : failedWidth;
            float icon = tagIcon.rectTransform.sizeDelta.x;
            float dot = tagDot.rectTransform.sizeDelta.x;
            float lead = live ? dot * 1.8f : language ? icon : 0f;
            tagText.color = ui.palette[live ? AsoUI.PAL_TEXT : language ? AsoUI.PAL_SOFT : AsoUI.PAL_WARN];
            Lay(tagText, right - w + lead, w - lead, y);
            tagIcon.rectTransform.anchoredPosition = new Vector2(right - w + icon * 0.5f, y);
            tagDot.rectTransform.anchoredPosition = new Vector2(right - Mathf.Min(_Wide(tagText), w - lead) - dot * 1.3f, y);
            return w;
        }

        // The width of the state of a player, or of what belongs to a single line.
        private float PaintStatus(float right, float y)
        {
            bool icon = statusIcon.gameObject.activeSelf;
            float w = kind != AsoUI.ROW_PLAYER ? subSize * 11f : icon ? statusWidth * 2f : statusWidth;
            float size = statusIcon.rectTransform.sizeDelta.x;
            float lead = icon ? size + statusGap : 0f;
            Color colour = ui.palette[warn ? AsoUI.PAL_WARN : AsoUI.PAL_SOFT];
            status.color = colour;
            statusIcon.color = colour;
            Lay(status, right - w + lead, w - lead, y);
            statusIcon.rectTransform.anchoredPosition = new Vector2(right - Mathf.Min(_Wide(status), w - lead) - statusGap - size * 0.5f, y);
            return w;
        }
    }
}
