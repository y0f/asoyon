// asoyon by y0f (jonathan)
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

        public AsoUI ui;
        public RectTransform body;
        public Image fill;
        public Image bar;
        public Image leadIcon;
        public TextMeshProUGUI leadText;
        public TextMeshProUGUI title;
        public TextMeshProUGUI sub;
        public Image tagFill;
        public Image tagIcon;
        public TextMeshProUGUI tagText;
        public Image chevron;
        public Image granted;
        public TextMeshProUGUI status;

        // Geometry of this layout, from the builder.
        public float width;
        public float textLeft;
        public float leadWidth;
        public float titleLine;
        public float subLine;
        public float tagWidth;
        public float tagWideWidth;
        public float statusWidth;
        public float iconSize;
        public float tagGap;

        private int kind;
        private int index;
        private int tagKind;
        private bool now;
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

        public void _Shape(float height, float titleSize, float subSize)
        {
            body.sizeDelta = new Vector2(body.sizeDelta.x, height);
            titleLine = Mathf.Round(titleSize * 1.28f);
            subLine = Mathf.Round(subSize * 1.3f);
            _Size(title, titleSize);
            _Size(sub, subSize);
            _Limit(status, subSize);
            float lead = Mathf.Round(subSize * 1.35f);
            leadIcon.rectTransform.sizeDelta = new Vector2(lead, lead);
            float mark = Mathf.Round(subSize * 1.5f);
            granted.rectTransform.sizeDelta = new Vector2(mark, mark);
        }

        private void _Size(TMP_Text label, float size)
        {
            label.fontSize = size;
        }

        private void _Limit(TMP_Text label, float size)
        {
            label.fontSizeMax = size;
        }

        public void _Bind(int rowKind, int rowIndex)
        {
            kind = rowKind;
            index = rowIndex;
            tagKind = TAG_NONE;
            now = false;
            selected = false;
            warn = false;
            chevron.gameObject.SetActive(kind == AsoUI.ROW_PLAYLIST);
            granted.gameObject.SetActive(false);
            status.gameObject.SetActive(false);
            leadText.text = "";
            leadIcon.gameObject.SetActive(false);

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
            leadText.text = (at + 1).ToString();
            Tag((queue.FlagsAt(at) & AsoK.EF_LIVE) != 0 ? TAG_LIVE : TAG_LANGUAGE, queue.SubtitleLangAt(at));
        }

        private void BindHistory()
        {
            AsoHistoryStore history = ui.player.History;
            int flags = history.FlagsAt(index);
            warn = (flags & AsoK.EF_FAILED) != 0;
            selected = ui.SelectedHistory != 0 && history.IdAt(index) == ui.SelectedHistory;
            Fill(Name(history.TitleAt(index), history.MainAt(index)), Added(history.AddedByAt(index), flags));
            if (warn) Lead(AsoUI.IC_WARNING);
            else leadText.text = (index + 1).ToString();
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
            selected = index == ui.SelectedTrack;
            string name = Name(content.TrackTitle(list, index), content.TrackMain(list, index));
            if (ui.player.ListIndex == list && ui.player.TrackIndex == index && ui.player.MediaId != 0 && ui.player.Queue.PlayingId == 0) Now(name);
            else
            {
                Fill(name, "");
                leadText.text = (index + 1).ToString();
            }
            bool live = (content.TrackFlags(list, index) & AsoK.EF_LIVE) != 0;
            Tag(live ? TAG_LIVE : TAG_LANGUAGE, content.SubtitleTrackCount(list, index) > 0 ? content.SubtitleLang(list, index, 0) : "");
        }

        private void BindLanguage()
        {
            AsoStrings strings = ui.strings;
            bool current = index == 0 ? !strings.LanguageIsManual : strings.LanguageIsManual && strings.LanguageIndex == index - 1;
            if (current) Lead(AsoUI.IC_CHECK);
            if (index == 0)
            {
                Fill(strings._Get(AsoStr.UI_VALUE_AUTO), strings.LanguageIsManual ? "" : strings._Format1(AsoStr.UI_LANGUAGE_AUTO, strings.LanguageName(strings.LanguageIndex)));
                return;
            }
            Fill(strings.LanguageName(index - 1), strings.LanguageIsDraft(index - 1) ? strings._Get(AsoStr.UI_LANGUAGE_DRAFT) : "");
        }

        private void BindSubtitle()
        {
            AsoSubtitles subs = ui.player.Subtitles;
            // Without a track in the viewer's language nothing is chosen, "Off" included.
            if (index == 0 ? !subs.Enabled : index - 1 == subs.SelectedTrack) Lead(AsoUI.IC_CHECK);
            if (index == 0)
            {
                Fill(ui.strings._Get(AsoStr.UI_VALUE_OFF), "");
                return;
            }
            int url = subs.TrackUrlIndex(index - 1);
            Fill(Plain(subs.TrackName(index - 1)), url < 0 ? ui.strings._Get(AsoStr.UI_TRACK_FROMLIST) : Added(ui.player.SubtitleAddedByAt(url), 0));
        }

        // A summary is "platform and backend \n state"; a state that needs attention starts with '!', one that still works on it with '~'.
        private void BindPlayer()
        {
            int id = ui._RosterId(index);
            selected = id == ui.SelectedPlayer;
            granted.gameObject.SetActive(ui.player.IsGranted(id));
            AsoDiagnostics diagnostics = ui.player.diagnostics;
            if (!ui.RollStarted || !Utilities.IsValid(diagnostics))
            {
                Fill(ui._PlayerName(id), "");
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
            status.gameObject.SetActive(true);
            status.text = warn ? "<font-weight=600>" + state : state;
            status.color = ui.palette[warn ? AsoUI.PAL_WARN : AsoUI.PAL_SOFT];
            Fill(ui._PlayerName(id), detail);
            Lead(warn ? AsoUI.IC_WARNING : busy ? AsoUI.IC_WAIT : AsoUI.IC_CHECK);
        }

        private void Now(string name)
        {
            now = true;
            Fill(name, ui.strings._Get(AsoStr.UI_NOWPLAYING));
            Lead(AsoUI.IC_PLAY);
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
            title.text = first;
            sub.text = second;
            bool two = second != "";
            sub.gameObject.SetActive(two);
            _Rect(title).anchoredPosition = new Vector2(kind == AsoUI.ROW_PLAYLIST ? textLeft - leadWidth : textLeft, two ? subLine * 0.5f : 0f);
            _Rect(sub).anchoredPosition = new Vector2(_Rect(title).anchoredPosition.x, -titleLine * 0.5f);
        }

        // Udon has neither rectTransform nor preferredWidth of a TextMeshPro text.
        private RectTransform _Rect(TextMeshProUGUI label)
        {
            return (RectTransform)label.transform;
        }

        private float _Wide(TextMeshProUGUI label)
        {
            return LayoutUtility.GetPreferredWidth((RectTransform)label.transform);
        }

        private void Lead(int icon)
        {
            leadIcon.gameObject.SetActive(true);
            leadIcon.sprite = ui.icons[icon];
        }

        private void Tag(int wanted, string language)
        {
            if (wanted == TAG_LANGUAGE && string.IsNullOrEmpty(language)) return;
            tagKind = wanted;
            if (tagKind == TAG_LIVE) tagText.text = ui.strings._Get(AsoStr.UI_LIVE);
            else if (tagKind == TAG_FAILED) tagText.text = ui.strings._Get(AsoStr.UI_FAILED);
            else
            {
                int dash = language.IndexOf('-');
                tagText.text = (dash > 0 ? language.Substring(0, dash) : language).ToUpperInvariant();
            }
        }

        private void Paint()
        {
            Color back = ui.palette[now ? AsoUI.PAL_NOW : AsoUI.PAL_SEL];
            if (!now && !selected) back.a = 0f;
            fill.color = back;
            bar.enabled = now;
            sub.color = ui.palette[now ? AsoUI.PAL_NOWTEXT : AsoUI.PAL_SOFT];
            leadIcon.color = ui.palette[now ? AsoUI.PAL_ACCENT : warn ? AsoUI.PAL_WARN : AsoUI.PAL_SOFT];

            float right = width - 12f;
            tagFill.gameObject.SetActive(tagKind != TAG_NONE);
            if (tagKind != TAG_NONE)
            {
                PaintTag(right);
                right -= (tagKind == TAG_LANGUAGE ? tagWidth : tagWideWidth) + 12f;
            }
            if (kind == AsoUI.ROW_PLAYLIST) right -= iconSize + 12f;
            if (status.gameObject.activeSelf) right -= statusWidth + 12f;
            else if (kind == AsoUI.ROW_PLAYER) right -= 13f;
            if (granted.gameObject.activeSelf)
            {
                RectTransform mark = granted.rectTransform;
                mark.anchoredPosition = new Vector2(right + 2f - mark.sizeDelta.x * 0.4667f, mark.anchoredPosition.y);
                right -= mark.sizeDelta.x + 10f;
            }
            float room = right - _Rect(title).anchoredPosition.x;
            _Rect(title).sizeDelta = new Vector2(room, _Rect(title).sizeDelta.y);
            _Rect(sub).sizeDelta = new Vector2(room, _Rect(sub).sizeDelta.y);
        }

        private void PaintTag(float right)
        {
            bool language = tagKind == TAG_LANGUAGE;
            float w = language ? tagWidth : tagWideWidth;
            tagFill.color = ui.palette[tagKind == TAG_LIVE ? AsoUI.PAL_ACCENT : tagKind == TAG_FAILED ? AsoUI.PAL_WARN : now || selected ? AsoUI.PAL_PANEL : AsoUI.PAL_KEY];
            tagText.color = ui.palette[language ? AsoUI.PAL_SOFT : AsoUI.PAL_INK];
            tagFill.rectTransform.sizeDelta = new Vector2(w, tagFill.rectTransform.sizeDelta.y);
            tagFill.rectTransform.anchoredPosition = new Vector2(right - w, 0f);
            tagIcon.gameObject.SetActive(language);
            float icon = language ? tagIcon.rectTransform.sizeDelta.x + tagGap : 0f;
            float room = w - 6f - icon;
            float text = Mathf.Min(_Wide(tagText), room);
            float left = (w - icon - text) * 0.5f;
            tagIcon.rectTransform.anchoredPosition = new Vector2(left, 0f);
            _Rect(tagText).anchoredPosition = new Vector2(left + icon, 0f);
            _Rect(tagText).sizeDelta = new Vector2(text + 1f, _Rect(tagText).sizeDelta.y);
        }
    }
}
