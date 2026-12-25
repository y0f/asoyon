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
        public const int PG_NONE = -1;
        public const int PG_QUEUE = 0;
        public const int PG_PLAYLISTS = 1;
        public const int PG_HISTORY = 2;
        public const int PG_PLAYLIST = 3;
        // Settings are one page on desktop and phone, and three pages in VR.
        public const int PG_GENERAL = 4;
        public const int PG_PICTURE = 5;
        public const int PG_SUBTITLES = 6;
        public const int PG_HOST = 7;
        public const int PG_LANGUAGE = 8;
        public const int PG_TRACKS = 9;
        public const int PG_ADD_SUBTITLE = 10;
        public const int PG_ADD_LINK = 11;

        public const int ROW_QUEUE = 0;
        public const int ROW_HISTORY = 1;
        public const int ROW_PLAYLIST = 2;
        public const int ROW_TRACK = 3;
        public const int ROW_LANGUAGE = 4;
        public const int ROW_SUBTITLE = 5;
        public const int ROW_PLAYER = 6;

        public const int POOL_LIST = 0;
        public const int POOL_PICK = 1;
        // Pages of the second pool. pickShape per page: top, pitch, visible rows, title size, second line size.
        public const int PICK_LANGUAGE = 0;
        public const int PICK_TRACKS = 1;
        public const int PICK_PLAYERS = 2;
        public const int PICK_COUNT = 3;

        public const int F_MAIN = 0;
        public const int F_ALTERNATE = 1;
        public const int F_SUBTITLE = 2;
        // Shows the link of what plays, to copy it.
        public const int F_CURRENT = 3;
        // Holds words and not a link, so it is in searchField.
        public const int F_SEARCH = 4;
        public const int F_COUNT = 5;

        // Tracks per frame.
        public const int SEARCH_SLICE = 200;

        // What _LanguageAt answers for a row without a language of its own.
        public const int LANGUAGE_AUTO = -1;
        public const int LANGUAGE_HEADING = -2;

        public const int TABS_LIST = 0;
        public const int TABS_SETTINGS = 1;
        public const int TABS_EACH = 4;

        public GameObject[] pageGroup;
        public int[] pageMask;
        public int[] groupStart;

        // [layout * 2 + POOL_*]
        public ScrollRect[] poolScroll;
        public RectTransform[] poolThumb;
        public AsoUIRow[] poolRows;
        public int[] poolStart;
        public float[] poolPitch;
        public int[] poolVisible;
        public float[] pickShape;

        // [(layout * 2 + TABS_*) * TABS_EACH + tab]; tabShape: x, width, gap, font size, smallest font size.
        public RectTransform[] tabRect;
        public TextMeshProUGUI[] tabLabel;
        public int[] tabPage;
        public float[] tabShape;
        public RectTransform[] tabMark;

        public GameObject[] stripRow;
        public GameObject[] stripRest;
        public GameObject[] linkErrorBox;
        // The desktop form at rest, with a link and with a refused one. linkShape per form: rows, y of the strip, y of the field.
        public RectTransform strips;
        public GameObject linkRest;
        public float[] linkShape;
        // The top of the list of each layout.
        public float[] listY;

        // [layout * F_COUNT + F_*]
        public VRCUrlInputField[] field;
        public Image[] fieldRing;
        public Image[] fieldIcon;
        public GameObject[] fieldHint;
        // The scene processor hides it in a world that does not show its links.
        public GameObject currentLinkRow;

        // One per layout, in the place of the first row while the open playlist is longer than a page.
        public InputField[] searchField;
        public GameObject[] searchNone;

        private int page = PG_NONE;
        private int homePage = PG_NONE;
        private int listCount;
        private int[] boundIndex;
        // The first visible row of each list page when it was left, and the one the next draw has to show, or -1.
        private float[] listTop;
        private float wantedTop = -1f;
        private int openList;
        private int selectedEntry;
        private int selectedHistory;
        private int selectedTrack = -1;
        private bool clearAsked;
        private float clearUntil;
        private bool linkLive;
        private bool linkKnownLive;
        private bool linkSent;
        private string linkError = "";
        // The refusal is about the link itself, so the same link cannot be sent again.
        private bool linkRefused;
        private int focused = -1;
        private int formRows;
        // The words to find, or null. trackHits: the tracks found among the first trackSearched.
        private string[] searchWords;
        private int[] trackHits;
        private int trackHitCount;
        private int trackSearched;
        private bool searchArmed;

        public int Page => page;
        public int OpenList => openList;
        public int SelectedEntry => selectedEntry;
        public int SelectedHistory => selectedHistory;
        public int SelectedTrack => selectedTrack;

        private void InitLists()
        {
            boundIndex = new int[poolRows.Length];
            for (int i = 0; i < boundIndex.Length; i++) boundIndex[i] = -1;
            listTop = new float[PG_PLAYLIST + 1];
        }

        private bool _IsListPage(int p)
        {
            return p >= PG_QUEUE && p <= PG_PLAYLIST;
        }

        public void _ShowPage(int wanted)
        {
            EnsureInit();
            bool jump = wanted != page;
            if (jump && wantedTop < 0f && _IsListPage(page)) listTop[page] = _TopRow(slot * 2 + POOL_LIST);
            page = wanted;
            if (page == PG_NONE || _IsListPage(page)) homePage = page;
            if (slot >= groupStart.Length - 1) return;
            for (int g = groupStart[slot]; g < groupStart[slot + 1]; g++)
            {
                pageGroup[g].SetActive(page != PG_NONE && (pageMask[g] & (1 << page)) != 0);
            }
            if (jump)
            {
                clearAsked = false;
                focused = -1;
                if (!linkRefused) linkError = "";
                // The next draw scrolls, because only then the list has its own height.
                wantedTop = _IsListPage(page) ? listTop[page] : 0f;
            }
            _PlacePick();
            _Mark(D_ALL);
        }

        public void _UI_List() { _ShowPage(_IsListPage(page) ? PG_NONE : PG_QUEUE); }
        public void _UI_Tab0() { _PressTab(0); }
        public void _UI_Tab1() { _PressTab(1); }
        public void _UI_Tab2() { _PressTab(2); }
        public void _UI_Tab3() { _PressTab(3); }
        public void _UI_Close() { _ShowPage(homePage); }
        public void _UI_AddLink() { _ShowPage(PG_ADD_LINK); }

        public void _UI_Settings()
        {
            bool open = page != PG_NONE && !_IsListPage(page);
            _ShowPage(slot == LAYOUT_DESKTOP && open ? homePage : PG_GENERAL);
        }

        public void _UI_Back()
        {
            if (page == PG_PLAYLIST) _ShowPage(PG_PLAYLISTS);
            else if (page == PG_ADD_LINK) _ShowPage(PG_QUEUE);
            else if (page == PG_ADD_SUBTITLE) _ShowPage(subtitleFromTracks ? PG_TRACKS : _SubtitlePage());
            else if (page == PG_TRACKS) _ShowPage(_SubtitlePage());
            else _ShowPage(PG_GENERAL);
        }

        private int _SubtitlePage()
        {
            return slot == LAYOUT_VR ? PG_SUBTITLES : PG_GENERAL;
        }

        private int _TabGroup()
        {
            if (page >= PG_QUEUE && page <= PG_HISTORY) return TABS_LIST;
            if (page >= PG_GENERAL && page <= PG_HOST) return TABS_SETTINGS;
            return -1;
        }

        private void _PressTab(int tab)
        {
            int group = _TabGroup();
            if (group < 0) return;
            _ShowPage(tabPage[(slot * 2 + group) * TABS_EACH + tab]);
        }

        // A row that is too wide first gets a smaller font size, then loses the count.
        private void _DrawTabs()
        {
            int group = _TabGroup();
            if (group < 0) return;
            if (page == PG_HOST && !_MayHost())
            {
                _ShowPage(PG_GENERAL);
                return;
            }
            int row = slot * 2 + group;
            float left = tabShape[row * 5];
            float width = tabShape[row * 5 + 1];
            float gap = tabShape[row * 5 + 2];
            float size = tabShape[row * 5 + 3];
            float smallest = tabShape[row * 5 + 4];

            TextMeshProUGUI count = group == TABS_LIST ? texts[slot * T_COUNT + T_QUEUE_COUNT] : null;
            int queued = _RowCount(ROW_QUEUE);
            bool counted = Utilities.IsValid(count) && queued > 0;
            if (Utilities.IsValid(count))
            {
                count.gameObject.SetActive(counted);
                if (counted) count.text = queued.ToString();
            }

            int shown = 0;
            for (int t = 0; t < TABS_EACH; t++)
            {
                int at = row * TABS_EACH + t;
                if (!Utilities.IsValid(tabRect[at])) break;
                bool visible = tabPage[at] != PG_HOST || _MayHost();
                tabRect[at].gameObject.SetActive(visible);
                if (!visible) break;
                bool active = tabPage[at] == page;
                tabLabel[at].text = (active ? SEMIBOLD : "") + strings._Get(_TabText(tabPage[at]));
                tabLabel[at].color = palette[active ? PAL_TEXT : PAL_SOFT];
                shown++;
            }

            float used = _MeasureTabs(row, shown, size, gap, counted ? count : null);
            float fitted = size;
            if (used > width) fitted = _ShrinkTabs(size, smallest, used, width, gap * (shown - 1));
            if (used > width && counted && _MeasureTabs(row, shown, fitted, gap, count) > width)
            {
                counted = false;
                count.gameObject.SetActive(false);
                used = _MeasureTabs(row, shown, size, gap, null);
                fitted = used > width ? _ShrinkTabs(size, smallest, used, width, gap * (shown - 1)) : size;
            }
            _MeasureTabs(row, shown, fitted, gap, counted ? count : null);

            float x = left;
            for (int t = 0; t < shown; t++)
            {
                int at = row * TABS_EACH + t;
                float text = _Wide(tabLabel[at]);
                float whole = text;
                _Rect(tabLabel[at]).sizeDelta = new Vector2(text + 1f, _Rect(tabLabel[at]).sizeDelta.y);
                if (t == 0 && counted)
                {
                    _Rect(count).anchoredPosition = new Vector2(x + text + fitted * 0.4f, _Rect(count).anchoredPosition.y);
                    whole += fitted * 0.4f + _Wide(count);
                }
                tabRect[at].anchoredPosition = new Vector2(x - gap * 0.5f, tabRect[at].anchoredPosition.y);
                tabRect[at].sizeDelta = new Vector2(whole + gap, tabRect[at].sizeDelta.y);
                if (tabPage[at] == page)
                {
                    tabMark[row].anchoredPosition = new Vector2(x, tabMark[row].anchoredPosition.y);
                    tabMark[row].sizeDelta = new Vector2(text, tabMark[row].sizeDelta.y);
                }
                x += whole + gap;
            }
        }

        private float _MeasureTabs(int row, int shown, float size, float gap, TextMeshProUGUI count)
        {
            float sum = gap * (shown - 1);
            for (int t = 0; t < shown; t++)
            {
                TextMeshProUGUI label = tabLabel[row * TABS_EACH + t];
                _Size(label, size);
                sum += _Wide(label);
            }
            if (!Utilities.IsValid(count)) return sum;
            _Size(count, size);
            return sum + size * 0.4f + _Wide(count);
        }

        private float _ShrinkTabs(float size, float smallest, float used, float width, float gaps)
        {
            return Mathf.Max(smallest, Mathf.Floor(size * (width - gaps) / (used - gaps) * 2f) * 0.5f);
        }

        private int _TabText(int p)
        {
            if (p == PG_QUEUE) return AsoStr.UI_QUEUE;
            if (p == PG_PLAYLISTS) return AsoStr.UI_PLAYLISTS;
            if (p == PG_HISTORY) return AsoStr.UI_HISTORY;
            if (p == PG_GENERAL) return slot == LAYOUT_VR ? AsoStr.UI_GENERAL : AsoStr.UI_SETTINGS;
            if (p == PG_PICTURE) return AsoStr.UI_PICTURE;
            if (p == PG_SUBTITLES) return AsoStr.UI_SUBTITLES;
            return AsoStr.UI_HOST;
        }

        // A pool holds one row more than is visible, and row = index % pool size, so scrolling by one row binds one row.

        private int _PoolOf(int p)
        {
            if (_IsListPage(p)) return POOL_LIST;
            return p == PG_LANGUAGE || p == PG_TRACKS || p == PG_HOST ? POOL_PICK : -1;
        }

        private int _RowKind()
        {
            if (page == PG_QUEUE) return ROW_QUEUE;
            if (page == PG_HISTORY) return ROW_HISTORY;
            if (page == PG_PLAYLISTS) return ROW_PLAYLIST;
            if (page == PG_PLAYLIST) return ROW_TRACK;
            if (page == PG_LANGUAGE) return ROW_LANGUAGE;
            return page == PG_TRACKS ? ROW_SUBTITLE : ROW_PLAYER;
        }

        // The queue lists only waiting entries; the playing entry gets a row of its own above them.
        public int _QueueLead()
        {
            return player.Queue.PlayingId != 0 ? 1 : 0;
        }

        private int _RowCount(int kind)
        {
            if (kind == ROW_QUEUE) return player.Queue.Count + _QueueLead();
            if (kind == ROW_HISTORY) return player.History.Count;
            if (kind == ROW_PLAYLIST) return player.Content.ListCount;
            if (kind == ROW_TRACK) return searchWords != null ? trackHitCount : player.Content.TrackCount(openList);
            if (kind == ROW_LANGUAGE) return strings.LanguageCount + (_Drafts() > 0 ? 2 : 1);
            if (kind == ROW_SUBTITLE) return Utilities.IsValid(player.Subtitles) ? player.Subtitles.TrackCount + 1 : 0;
            return RosterCount;
        }

        private int _Drafts()
        {
            int drafts = 0;
            for (int i = 0; i < strings.LanguageCount; i++)
            {
                if (strings.LanguageIsDraft(i)) drafts++;
            }
            return drafts;
        }

        // Automatic, the languages a speaker has read, a heading, and the drafts.
        public int _LanguageAt(int row)
        {
            if (row == 0) return LANGUAGE_AUTO;
            int read = strings.LanguageCount - _Drafts();
            if (row == read + 1) return LANGUAGE_HEADING;
            bool draft = row > read;
            int left = draft ? row - read - 2 : row - 1;
            for (int i = 0; i < strings.LanguageCount; i++)
            {
                if (strings.LanguageIsDraft(i) == draft && left-- == 0) return i;
            }
            return LANGUAGE_AUTO;
        }

        private void _PlacePick()
        {
            if (_PoolOf(page) != POOL_PICK) return;
            int shape = (slot * PICK_COUNT + (page == PG_LANGUAGE ? PICK_LANGUAGE : page == PG_TRACKS ? PICK_TRACKS : PICK_PLAYERS)) * 5;
            int pool = slot * 2 + POOL_PICK;
            float pitch = pickShape[shape + 1];
            poolPitch[pool] = pitch;
            poolVisible[pool] = Mathf.RoundToInt(pickShape[shape + 2]);
            RectTransform view = poolScroll[pool].GetComponent<RectTransform>();
            view.anchoredPosition = new Vector2(view.anchoredPosition.x, -pickShape[shape]);
            view.sizeDelta = new Vector2(view.sizeDelta.x, pitch * poolVisible[pool]);
            for (int r = poolStart[pool]; r < poolStart[pool + 1]; r++) poolRows[r]._Shape(pitch - 2f, pickShape[shape + 3], pickShape[shape + 4]);
        }

        private void _ScrollTo(int kind, float y)
        {
            ScrollRect scroll = poolScroll[slot * 2 + kind];
            if (!Utilities.IsValid(scroll)) return;
            scroll.StopMovement();
            scroll.content.anchoredPosition = new Vector2(0f, y);
        }

        private void _DrawList()
        {
            int which = _PoolOf(page);
            if (which < 0) return;
            int pool = slot * 2 + which;
            ScrollRect scroll = poolScroll[pool];
            if (!Utilities.IsValid(scroll)) return;
            _Validate();
            if (which == POOL_LIST) _PlaceList(pool);
            listCount = _RowCount(_RowKind());
            float pitch = poolPitch[pool];
            float most = Mathf.Max(0f, (listCount - poolVisible[pool]) * pitch);
            scroll.content.sizeDelta = new Vector2(scroll.content.sizeDelta.x, listCount * pitch);
            scroll.vertical = most > 0f;
            if (wantedTop >= 0f) _ScrollTo(which, Mathf.Min(wantedTop * pitch, most));
            else if (scroll.content.anchoredPosition.y > most) _ScrollTo(which, most);
            wantedTop = -1f;
            for (int r = poolStart[pool]; r < poolStart[pool + 1]; r++) boundIndex[r] = -1;
            _BindRows(pool);
            _DrawStrip();
        }

        public void _UI_ScrollList() { _Scrolled(POOL_LIST); }
        public void _UI_ScrollPick() { _Scrolled(POOL_PICK); }

        private void _Scrolled(int which)
        {
            if (!ready || slot < 0 || _PoolOf(page) != which || !Utilities.IsValid(player)) return;
            _BindRows(slot * 2 + which);
            if (page == PG_PLAYLIST) _DrawPageKeys();
        }

        private float _TopRow(int pool)
        {
            return Mathf.Max(0f, poolScroll[pool].content.anchoredPosition.y) / poolPitch[pool];
        }

        private void _DrawPageKeys()
        {
            int pool = slot * 2 + POOL_LIST;
            float top = _TopRow(pool);
            _Key(K_PAGE_UP, top > 0.01f ? 0 : ST_OFF);
            _Key(K_PAGE_DOWN, top < listCount - poolVisible[pool] - 0.01f ? 0 : ST_OFF);
        }

        public void _UI_PageUp() { _TurnPage(-1); }
        public void _UI_PageDown() { _TurnPage(1); }

        private void _TurnPage(int by)
        {
            int pool = slot * 2 + POOL_LIST;
            wantedTop = Mathf.Max(0f, Mathf.Round(_TopRow(pool)) + by * poolVisible[pool]);
            _Mark(D_LIST);
        }

        private void _BindRows(int pool)
        {
            float pitch = poolPitch[pool];
            int visible = poolVisible[pool];
            float offset = _TopRow(pool);
            int first = Mathf.Clamp(Mathf.FloorToInt(offset), 0, Mathf.Max(0, listCount - visible));
            int start = poolStart[pool];
            int size = poolStart[pool + 1] - start;
            int kind = _RowKind();
            for (int index = first; index < first + size; index++)
            {
                int r = start + index % size;
                bool used = index < listCount && index <= first + visible;
                int wanted = used ? index : -2;
                if (boundIndex[r] == wanted) continue;
                boundIndex[r] = wanted;
                AsoUIRow row = poolRows[r];
                row.gameObject.SetActive(used);
                if (!used) continue;
                row._Place(-index * pitch - 1f);
                row._Bind(kind, index);
            }

            RectTransform thumb = poolThumb[pool];
            bool longer = listCount > visible;
            thumb.gameObject.SetActive(longer);
            if (!longer) return;
            RectTransform view = poolScroll[pool].GetComponent<RectTransform>();
            float track = visible * pitch - 8f;
            float height = Mathf.Max(24f, track * visible / listCount);
            float y = Mathf.Min(track * offset / listCount, track - height);
            thumb.sizeDelta = new Vector2(thumb.sizeDelta.x, height);
            thumb.anchoredPosition = new Vector2(thumb.anchoredPosition.x, view.anchoredPosition.y - 4f - y);
        }

        // A selection belongs to an entry, not to a list position, and ends with the entry.
        private void _Validate()
        {
            if (selectedEntry != 0 && player.Queue.IndexOf(selectedEntry) < 0) selectedEntry = 0;
            if (selectedHistory != 0 && _HistoryIndex(selectedHistory) < 0) selectedHistory = 0;
        }

        private int _HistoryIndex(int id)
        {
            AsoHistoryStore history = player.History;
            for (int i = 0; i < history.Count; i++)
            {
                if (history.IdAt(i) == id) return i;
            }
            return -1;
        }

        public void _PressRow(int kind, int index)
        {
            if (kind == ROW_QUEUE)
            {
                int id = player.Queue.IdAt(index - _QueueLead());
                selectedEntry = id == selectedEntry ? 0 : id;
                clearAsked = false;
            }
            else if (kind == ROW_HISTORY)
            {
                int id = player.History.IdAt(index);
                selectedHistory = id == selectedHistory ? 0 : id;
            }
            else if (kind == ROW_PLAYLIST)
            {
                if (index != openList) _ClearSearch();
                // The playlist that plays opens with its current track in the middle.
                if (index == player.ListIndex && searchWords == null) listTop[PG_PLAYLIST] = Mathf.Max(0f, player.TrackIndex - poolVisible[slot * 2 + POOL_LIST] / 2);
                else if (index != openList) listTop[PG_PLAYLIST] = 0f;
                openList = index;
                selectedTrack = -1;
                _ShowPage(PG_PLAYLIST);
                return;
            }
            else if (kind == ROW_TRACK)
            {
                int track = _TrackAt(index);
                selectedTrack = track == selectedTrack ? -1 : track;
            }
            else
            {
                _PressPick(kind, index);
            }
            _Mark(D_LIST | D_SETTINGS);
        }

        // The search takes the place of the first row.
        private void _PlaceList(int pool)
        {
            int rows = poolStart[pool + 1] - poolStart[pool] - 1;
            int tracks = page == PG_PLAYLIST ? player.Content.TrackCount(openList) : 0;
            bool search = tracks > rows;
            searchField[slot].gameObject.SetActive(search);
            searchNone[slot].SetActive(search && searchWords != null && trackHitCount == 0 && trackSearched >= tracks);
            if (slot == LAYOUT_DESKTOP)
            {
                _PlaceForm();
                rows = formRows;
            }
            float pitch = poolPitch[pool];
            poolVisible[pool] = search ? rows - 1 : rows;
            RectTransform view = poolScroll[pool].GetComponent<RectTransform>();
            view.anchoredPosition = new Vector2(view.anchoredPosition.x, search ? -listY[slot] - pitch : -listY[slot]);
            view.sizeDelta = new Vector2(view.sizeDelta.x, pitch * poolVisible[pool]);
        }

        // The rest of the form opens once there is a link, and not while someone is still typing it.
        private void _PlaceForm()
        {
            if (focused == F_MAIN) return;
            bool error = _LinkError() != "";
            bool open = error || _HoldsText(F_MAIN) || _HoldsText(F_ALTERNATE);
            int form = (error ? 2 : open ? 1 : 0) * 3;
            linkErrorBox[slot].SetActive(error);
            linkRest.SetActive(open);
            formRows = Mathf.RoundToInt(linkShape[form]);
            strips.anchoredPosition = new Vector2(0f, -linkShape[form + 1]);
            RectTransform main = field[F_MAIN].GetComponent<RectTransform>();
            main.anchoredPosition = new Vector2(main.anchoredPosition.x, -linkShape[form + 2]);
        }

        private void _DrawStrip()
        {
            if (!_IsListPage(page)) return;
            _Key(K_ADD_LINK, player.CanDo(AsoK.ACT_ENQUEUE) || player.CanDo(AsoK.ACT_PLAY_URL) ? 0 : ST_OFF);
            if (slot == LAYOUT_DESKTOP) _DrawLink();
            if (page == PG_HISTORY)
            {
                _Key(K_HISTORY_PLAY, selectedHistory != 0 ? _Allow(AsoK.ACT_PLAY_ENTRY) : ST_OFF);
                _Key(K_HISTORY_ADD, selectedHistory != 0 ? _Allow(AsoK.ACT_ENQUEUE) : ST_OFF);
                return;
            }
            if (page == PG_PLAYLIST)
            {
                _Text(T_LIST_NAME, _Plain(player.Content.ListName(openList)));
                _Text(T_LIST_COUNT, strings._Format1(AsoStr.UI_TRACKS, player.Content.TrackCount(openList).ToString()));
                _Key(K_TRACK_PLAY, selectedTrack >= 0 ? _Allow(AsoK.ACT_PLAY_TRACK) : ST_OFF);
                _Key(K_TRACK_ADD, selectedTrack >= 0 ? _Allow(AsoK.ACT_ENQUEUE) : ST_OFF);
                _DrawField(F_SEARCH, true, false);
                _DrawPageKeys();
                return;
            }

            bool row = page == PG_QUEUE && selectedEntry != 0;
            stripRow[slot].SetActive(row);
            stripRest[slot].SetActive(!row);
            if (row) _DrawRowActions();
            _DrawRest();
        }

        private void _DrawRowActions()
        {
            AsoQueueStore queue = player.Queue;
            int at = queue.IndexOf(selectedEntry);
            VRCPlayerApi local = Networking.LocalPlayer;
            bool own = Utilities.IsValid(local) && queue.AddedByAt(at) == local.playerId;
            bool remove = player.CanDo(AsoK.ACT_QUEUE_REMOVE) || own && player.CanDo(AsoK.ACT_QUEUE_REMOVE_OWN);
            int move = _Allow(AsoK.ACT_QUEUE_MOVE);
            _Key(K_ROW_PLAY, _Allow(AsoK.ACT_PLAY_ENTRY));
            _Key(K_ROW_NEXT, move | (at <= 0 ? ST_OFF : 0));
            _Key(K_ROW_UP, move | (at <= 0 ? ST_OFF : 0));
            _Key(K_ROW_DOWN, move | (at >= queue.Count - 1 ? ST_OFF : 0));
            _Key(K_ROW_REMOVE, remove ? 0 : ST_OFF);
        }

        private void _DrawRest()
        {
            int next = _NextTrack();
            _Text(T_THEN_LIST, next >= 0 ? strings._Format1(AsoStr.UI_THEN_LIST, _Plain(player.Content.ListName(player.ListIndex))) : "");
            _Text(T_THEN_TRACK, next >= 0 ? strings._Format1(AsoStr.UI_THEN_TRACK, (next + 1).ToString()) : "");

            int waiting = player.Queue.Count;
            if (waiting == 0) clearAsked = false;
            // The desktop key is too narrow for the question and its icon.
            if (slot == LAYOUT_DESKTOP) keyIcon[slot * K_COUNT + K_CLEAR].gameObject.SetActive(!clearAsked);
            _KeyText(K_CLEAR, clearAsked ? strings._Format1(AsoStr.UI_CLEAR_CONFIRM, waiting.ToString()) : strings._Get(AsoStr.UI_CLEAR));
            _Key(K_CLEAR, (waiting > 0 ? 0 : ST_OFF) | (clearAsked ? ST_WARN : 0) | _Allow(AsoK.ACT_QUEUE_CLEAR));
        }

        public void _UI_RowPlay()
        {
            if (selectedEntry != 0) _Track(player.PlayEntry(selectedEntry), K_ROW_PLAY);
        }

        public void _UI_RowNext()
        {
            if (player.Queue.IndexOf(selectedEntry) > 0) _Track(player.QueueMove(selectedEntry, player.Queue.IdAt(0)), K_ROW_NEXT);
        }

        public void _UI_RowUp()
        {
            int at = player.Queue.IndexOf(selectedEntry);
            if (at > 0) _Track(player.QueueMove(selectedEntry, player.Queue.IdAt(at - 1)), K_ROW_UP);
        }

        public void _UI_RowDown()
        {
            AsoQueueStore queue = player.Queue;
            int at = queue.IndexOf(selectedEntry);
            if (at < 0 || at >= queue.Count - 1) return;
            _Track(player.QueueMove(selectedEntry, at + 2 < queue.Count ? queue.IdAt(at + 2) : 0), K_ROW_DOWN);
        }

        public void _UI_RowRemove()
        {
            if (selectedEntry != 0) _Track(player.QueueRemove(selectedEntry), K_ROW_REMOVE);
        }

        public void _UI_HistoryPlay()
        {
            if (selectedHistory != 0) _Track(player.PlayEntry(selectedHistory), K_HISTORY_PLAY);
        }

        public void _UI_HistoryAdd()
        {
            AsoHistoryStore history = player.History;
            int at = selectedHistory != 0 ? _HistoryIndex(selectedHistory) : -1;
            if (at < 0) return;
            int flags = history.FlagsAt(at) & AsoK.EF_REQUEST_MASK;
            _Track(player.EnqueueWithSubtitle(history.MainAt(at), history.AltAt(at), history.TitleAt(at), flags, history.SubtitleAt(at), history.SubtitleLangAt(at)), K_HISTORY_ADD);
        }

        public void _UI_TrackPlay()
        {
            if (selectedTrack >= 0) _Track(player.PlayTrack(openList, selectedTrack), K_TRACK_PLAY);
        }

        // AsoSubtitles finds the subtitles of the playlist by the link, so they are not sent along.
        public void _UI_TrackAdd()
        {
            if (selectedTrack < 0) return;
            AsoContent content = player.Content;
            int flags = content.TrackFlags(openList, selectedTrack) & AsoK.EF_REQUEST_MASK;
            _Track(player.Enqueue(content.TrackMain(openList, selectedTrack), content.TrackAlt(openList, selectedTrack), content.TrackTitle(openList, selectedTrack), flags), K_TRACK_ADD);
        }

        public void _UI_Clear()
        {
            if (clearAsked)
            {
                clearAsked = false;
                _Track(player._QueueClear(), K_CLEAR);
                return;
            }
            clearAsked = true;
            clearUntil = Time.realtimeSinceStartup + CLEAR_SECONDS;
            SendCustomEventDelayedSeconds(nameof(_ClearOver), CLEAR_SECONDS);
            _Mark(D_LIST);
        }

        public void _ClearOver()
        {
            if (!clearAsked || _Early(nameof(_ClearOver), clearUntil)) return;
            clearAsked = false;
            _Mark(D_LIST);
        }

        public void _UI_FocusMain() { _Focus(F_MAIN); }
        public void _UI_FocusAlternate() { _Focus(F_ALTERNATE); }
        public void _UI_FocusSubtitle() { _Focus(F_SUBTITLE); }
        public void _UI_FocusCurrent() { _Focus(F_CURRENT); }
        public void _UI_FocusSearch() { _Focus(F_SEARCH); }
        public void _UI_Blur() { _Focus(-1); }

        private void _Focus(int f)
        {
            focused = f;
            _Mark(D_LIST | D_SETTINGS);
        }

        public bool _Typing()
        {
            return focused >= 0;
        }

        public void _UI_SearchChanged()
        {
            // _ClearSearch raises this event too, while another page is still open.
            if (page != PG_PLAYLIST) return;
            string wanted = searchField[slot].text.Replace('\u3000', ' ').Trim();
            searchWords = wanted == "" ? null : wanted.Split(' ');
            // A track that is no longer in sight must not play.
            selectedTrack = -1;
            trackHitCount = 0;
            trackSearched = 0;
            wantedTop = 0f;
            _Mark(D_LIST);
            if (searchWords == null) return;
            trackHits = new int[player.Content.TrackCount(openList)];
            _Search();
        }

        private void _ClearSearch()
        {
            searchWords = null;
            for (int i = 0; i < searchField.Length; i++)
            {
                if (Utilities.IsValid(searchField[i])) searchField[i].text = "";
            }
        }

        private void _Search()
        {
            AsoContent content = player.Content;
            string[] titles = content.trackTitle;
            int first = content.listStart[openList];
            int until = Mathf.Min(trackSearched + SEARCH_SLICE, trackHits.Length);
            // More hits below the visible rows need no redraw until the end.
            bool draw = until == trackHits.Length || trackHitCount <= poolVisible[slot * 2 + POOL_LIST];
            for (int track = trackSearched; track < until; track++)
            {
                string title = titles[first + track];
                // A track without a title shows its link.
                title = title == "" ? _LinkName(content.TrackMain(openList, track)) : _Plain(title);
                if (_HasWords(title)) trackHits[trackHitCount++] = track;
            }
            trackSearched = until;
            if (draw) _Mark(D_LIST);
            if (searchArmed || until == trackHits.Length) return;
            searchArmed = true;
            SendCustomEventDelayedSeconds(nameof(_SearchOn), 0f);
        }

        public void _SearchOn()
        {
            searchArmed = false;
            if (searchWords != null && trackSearched < trackHits.Length) _Search();
        }

        private bool _HasWords(string title)
        {
            for (int i = 0; i < searchWords.Length; i++)
            {
                if (title.IndexOf(searchWords[i], System.StringComparison.OrdinalIgnoreCase) < 0) return false;
            }
            return true;
        }

        public int _TrackAt(int row)
        {
            return searchWords != null ? trackHits[row] : row;
        }

        public void _UI_LinkChanged()
        {
            // An answer to the link already sent must not clear the one typed since.
            linkSent = false;
            _ShowLinkError("", false);
            // Only a change of the answer moves the switch, so what the person chose for this link stays.
            bool known = AsoUrl.IsKnownLive(_FieldText(F_MAIN));
            if (known == linkKnownLive) return;
            linkKnownLive = known;
            linkLive = known;
        }

        public void _UI_LinkLive()
        {
            linkLive = !linkLive;
            _Mark(D_LIST | D_SETTINGS);
        }

        private string _FieldText(int f)
        {
            if (f == F_SEARCH) return searchField[slot].text;
            VRCUrlInputField input = field[slot * F_COUNT + f];
            if (!Utilities.IsValid(input)) return "";
            VRCUrl url = input.GetUrl();
            return Utilities.IsValid(url) ? url.Get() : "";
        }

        private bool _HoldsLink(int f)
        {
            return AsoHost.Host(_FieldText(f)) != null;
        }

        private bool _HoldsText(int f)
        {
            return _FieldText(f).Trim() != "";
        }

        // The string id of what is wrong with a text, or -1. A field in which someone is typing is not judged yet.
        private int _LinkFault(int f)
        {
            if (focused == f || !_HoldsText(f) || _HoldsLink(f)) return -1;
            return AsoUrl.Scheme(_FieldText(f)) == "" ? AsoStr.UI_LINK_SCHEME : AsoStr.UI_RES_INVALID;
        }

        private string _LinkError()
        {
            if (linkError != "") return linkError;
            int fault = _LinkFault(F_MAIN);
            if (fault < 0) fault = _LinkFault(F_ALTERNATE);
            return fault < 0 ? "" : strings._Get(fault);
        }

        private bool _LinksFit()
        {
            return !linkRefused && _HoldsLink(F_MAIN) && (_HoldsLink(F_ALTERNATE) || !_HoldsText(F_ALTERNATE));
        }

        private void _DrawField(int f, bool usable, bool error)
        {
            int i = slot * F_COUNT + f;
            Selectable input = f == F_SEARCH ? (Selectable)searchField[slot] : (Selectable)field[i];
            if (!Utilities.IsValid(input)) return;
            bool focus = focused == f && usable;
            input.interactable = usable;
            fieldRing[i].enabled = focus || error;
            fieldRing[i].color = palette[error ? PAL_WARN : PAL_LIT];
            fieldIcon[i].color = palette[error ? PAL_WARN : usable ? PAL_SOFT : PAL_OFF];
            fieldHint[i].SetActive(!focus && _FieldText(f) == "");
            fieldHint[i].GetComponent<TextMeshProUGUI>().color = palette[usable ? PAL_SOFT : PAL_OFF];
        }

        private void _DrawLink()
        {
            bool play = player.CanDo(AsoK.ACT_PLAY_URL);
            bool add = player.CanDo(AsoK.ACT_ENQUEUE);
            bool usable = play || add;
            bool good = _LinksFit();
            string error = _LinkError();
            _DrawField(F_MAIN, usable, linkRefused || _LinkFault(F_MAIN) >= 0);
            _DrawField(F_ALTERNATE, usable, _LinkFault(F_ALTERNATE) >= 0);
            _Switch(W_LIVE, linkLive, usable);
            _Key(K_LINK_PLAY, good && play ? 0 : ST_OFF);
            _Key(K_LINK_ADD, good && add ? 0 : ST_OFF);
            if (slot != LAYOUT_DESKTOP) linkErrorBox[slot].SetActive(error != "");
            TextMeshProUGUI line = texts[slot * T_COUNT + T_LINK_ERROR];
            if (error == "" || !Utilities.IsValid(line)) return;
            string text = SEMIBOLD + error;
            if (line.text == text) return;
            line.text = text;
            _Refit(line);
        }

        // The field keeps the link until the answer comes, so a second press would add it twice.
        private bool _StartSending()
        {
            if (!_LinksFit() || linkSent && (_Pending(K_LINK_PLAY) || _Pending(K_LINK_ADD))) return false;
            linkSent = true;
            _ShowLinkError("", false);
            return true;
        }

        public void _UI_LinkPlay()
        {
            if (!_StartSending()) return;
            _Track(player.PlayUrlAt(_Link(F_MAIN), _Link(F_ALTERNATE), linkLive ? AsoK.EF_LIVE : 0, -1f), K_LINK_PLAY);
        }

        public void _UI_LinkAdd()
        {
            if (!_StartSending()) return;
            _Track(player.Enqueue(_Link(F_MAIN), _Link(F_ALTERNATE), "", linkLive ? AsoK.EF_LIVE : 0), K_LINK_ADD);
        }

        private VRCUrl _Link(int f)
        {
            return _HoldsLink(f) ? field[slot * F_COUNT + f].GetUrl() : VRCUrl.Empty;
        }

        private void _LinkAccepted(int k)
        {
            if (k == K_SUB_ADD)
            {
                _ClearField(F_SUBTITLE);
                if (page == PG_ADD_SUBTITLE) _ShowPage(PG_TRACKS);
                return;
            }
            if (k != K_LINK_PLAY && k != K_LINK_ADD || !linkSent) return;
            linkSent = false;
            linkLive = false;
            linkKnownLive = false;
            _ShowLinkError("", false);
            _ClearField(F_MAIN);
            _ClearField(F_ALTERNATE);
            if (page == PG_ADD_LINK) _ShowPage(PG_QUEUE);
        }

        // True when the page with the link shows the refusal instead of the status line. The phone has no status line on that page.
        private bool _LinkRefused(int k, int result)
        {
            if (k != K_LINK_PLAY && k != K_LINK_ADD) return false;
            linkSent = false;
            bool aboutLink = result == AsoK.RES_FILTER || result == AsoK.RES_INVALID || result == AsoK.RES_QUEUE_BYTES;
            if (!aboutLink && !(slot == LAYOUT_MOBILE && page == PG_ADD_LINK)) return false;
            _ShowLinkError(strings._Get(_ResultText(result)), aboutLink);
            return slot == LAYOUT_DESKTOP ? _IsListPage(page) : page == PG_ADD_LINK;
        }

        public void _ShowLinkError(string text, bool aboutLink)
        {
            linkError = text;
            linkRefused = aboutLink;
            _Mark(D_LIST | D_SETTINGS);
        }

        private void _ClearField(int f)
        {
            VRCUrlInputField input = field[slot * F_COUNT + f];
            if (Utilities.IsValid(input)) input.SetUrl(VRCUrl.Empty);
        }
    }
}
