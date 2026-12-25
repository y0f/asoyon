// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Editor
{
    // TreeView draws only visible rows, so long playlists stay fast.
    public sealed class AsoPlaylistTable : TreeView
    {
        // A video id is the playlist number shifted by VideoBits plus the video index. A playlist id is only its number.
        private const int VideoBits = 20;
        private const string DragKey = "Asoyon.PlaylistRows";

        private static readonly string[] NoWords = new string[0];

        private enum Column
        {
            Title,
            Link,
            Mobile,
            Live,
            Backend,
            Extras,
            State,
        }

        private sealed class Item : TreeViewItem
        {
            public AsoPlaylist List;
            // -1 for the playlist row.
            public int Index;
            public string Extras = "";
            public bool Repeat;
        }

        public Action<GenericMenu> Menu;
        public Action SelectionMoved;
        public Action Edited;
        public Action<AsoPlaylistRow, string[]> SubtitlesDropped;
        // The last check result of a link, or null.
        public Func<string, AsoLinkAnswer> Answer = url => null;

        private AsoPlaylist[] lists = new AsoPlaylist[0];
        private string[] words = NoWords;
        private AsoPlaylistFilter filter;
        private GUIStyle quiet;

        public AsoPlaylistTable(TreeViewState state, MultiColumnHeader header) : base(state, header)
        {
            rowHeight = 20f;
            showAlternatingRowBackgrounds = true;
            showBorder = true;
            header.canSort = false;
            Reload();
        }

        public static MultiColumnHeaderState CreateHeader()
        {
            return new MultiColumnHeaderState(new[]
            {
                Head("Title", "Shown to visitors. Double-click a title to change it", 230f, 130f, true),
                Head("Link", "The video", 230f, 100f, true),
                Head("Mobile link", "Another link for Quest and phones", 100f, 76f, true),
                Head("Live", "A live stream without an end", 36f, 36f, false),
                Head("Backend", "Auto is right for almost every link", 60f, 50f, false),
                Head("Extras", "Subtitles and other versions. Select the video to see them", 120f, 50f, false),
                Head("Check", "Repeats and missing links, and the result of Check links", 90f, 60f, false),
            });
        }

        private static MultiColumnHeaderState.Column Head(string name, string tooltip, float width, float least, bool grows)
        {
            return new MultiColumnHeaderState.Column
            {
                headerContent = new GUIContent(name, tooltip),
                headerTextAlignment = TextAlignment.Left,
                width = width,
                minWidth = least,
                autoResize = grows,
                canSort = false,
                allowToggleVisibility = name != "Title",
            };
        }

        public bool Filtered
        {
            get { return words.Length > 0 || filter != AsoPlaylistFilter.All; }
        }

        // The number of videos that pass the filter, including those in collapsed playlists.
        public int Shown { get; private set; }

        public void Show(AsoPlaylist[] playlists, string search, AsoPlaylistFilter only)
        {
            foreach (AsoPlaylist list in playlists)
            {
                // Playlists that are new to the table start expanded.
                if (Array.IndexOf(lists, list) < 0) SetExpanded(Array.IndexOf(playlists, list) + 1, true);
            }
            lists = playlists;
            words = search.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            filter = only;
            Reload();
        }

        public List<AsoPlaylistRow> SelectedVideos()
        {
            return GetSelection().OrderBy(id => id).Where(id => id >> VideoBits > 0).Select(RowOf).Where(row => row.Entry != null).ToList();
        }

        public List<AsoPlaylist> SelectedPlaylists()
        {
            return GetSelection().OrderBy(id => id).Where(id => id > 0 && id <= lists.Length).Select(id => lists[id - 1]).Where(list => list != null).ToList();
        }

        public void Select(IEnumerable<AsoPlaylistRow> rows)
        {
            List<int> ids = rows.Select(IdOf).Where(id => id != 0).ToList();
            foreach (int list in ids.Select(id => id >> VideoBits).Distinct()) SetExpanded(list, true);
            SetSelection(ids, TreeViewSelectionOptions.FireSelectionChanged | (ids.Count > 0 ? TreeViewSelectionOptions.RevealAndFrame : TreeViewSelectionOptions.None));
        }

        public void Select(AsoPlaylist list)
        {
            SetSelection(new[] { Array.IndexOf(lists, list) + 1 }, TreeViewSelectionOptions.FireSelectionChanged | TreeViewSelectionOptions.RevealAndFrame);
        }

        private AsoPlaylistRow RowOf(int id)
        {
            int list = (id >> VideoBits) - 1;
            return new AsoPlaylistRow(list < lists.Length ? lists[list] : null, id & ((1 << VideoBits) - 1));
        }

        private int IdOf(AsoPlaylistRow row)
        {
            int list = Array.IndexOf(lists, row.List);
            return list < 0 ? 0 : (list + 1) << VideoBits | row.Index;
        }

        protected override TreeViewItem BuildRoot()
        {
            TreeViewItem root = new TreeViewItem(0, -1) { children = new List<TreeViewItem>() };
            if (lists == null) return root;
            HashSet<AsoPlaylistRow> repeats = new HashSet<AsoPlaylistRow>(AsoPlaylistEdit.Repeats(lists.Where(list => list != null)));
            for (int n = 0; n < lists.Length; n++)
            {
                AsoPlaylist list = lists[n];
                if (list == null) continue;
                Item head = new Item { id = n + 1, depth = 0, displayName = AsoBakeContent.NameOf(list), List = list, Index = -1, children = new List<TreeViewItem>() };
                foreach (AsoPlaylistRow row in AsoPlaylistEdit.Rows(list))
                {
                    head.AddChild(new Item { id = IdOf(row), depth = 1, displayName = row.Entry.title ?? "", List = list, Index = row.Index, Extras = ExtrasOf(row.Entry), Repeat = repeats.Contains(row) });
                }
                root.AddChild(head);
            }
            return root;
        }

        protected override IList<TreeViewItem> BuildRows(TreeViewItem root)
        {
            if (!Filtered)
            {
                Shown = root.children.Sum(head => head.children.Count);
                return base.BuildRows(root);
            }
            List<TreeViewItem> rows = new List<TreeViewItem>();
            foreach (Item head in root.children)
            {
                List<TreeViewItem> found = head.children.Where(child => Matches((Item)child)).ToList();
                if (found.Count == 0) continue;
                rows.Add(head);
                rows.AddRange(found);
            }
            Shown = rows.Count(row => ((Item)row).Index >= 0);
            return rows;
        }

        private bool Matches(Item item)
        {
            AsoPlaylistEntry entry = item.List.entries[item.Index];
            string url = AsoPlaylistEdit.Text(entry.url), mobile = AsoPlaylistEdit.Text(entry.urlMobile);
            if (filter == AsoPlaylistFilter.WithoutTitle && !string.IsNullOrWhiteSpace(entry.title)) return false;
            if (filter == AsoPlaylistFilter.Repeats && !item.Repeat) return false;
            if (filter == AsoPlaylistFilter.Problems && Problem(entry) == null) return false;
            return words.All(word => Has(entry.title, word) || Has(url, word) || Has(mobile, word));
        }

        private static bool Has(string text, string word)
        {
            return text != null && text.IndexOf(word, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        private static string ExtrasOf(AsoPlaylistEntry entry)
        {
            int subtitles = entry.subtitles != null ? entry.subtitles.Length : 0, versions = entry.variants != null ? entry.variants.Length : 0;
            string text = subtitles == 0 ? "" : subtitles == 1 ? "1 subtitle" : subtitles + " subtitles";
            if (versions == 0) return text;
            return text + (text.Length > 0 ? ", " : "") + (versions == 1 ? "1 version" : versions + " versions");
        }

        // The message of the first broken link, or null.
        public string Problem(AsoPlaylistEntry entry)
        {
            if (AsoPlaylistEdit.Text(entry.url).Trim().Length == 0) return "This video has no link. Paste one, or remove the video.";
            AsoLinkAnswer broken = LinksOf(entry).Select(Answer).FirstOrDefault(answer => answer != null && answer.State == AsoLinkState.Broken);
            return broken?.Message;
        }

        public static IEnumerable<string> LinksOf(AsoPlaylistEntry entry)
        {
            IEnumerable<string> links = new[] { AsoPlaylistEdit.Text(entry.url), AsoPlaylistEdit.Text(entry.urlMobile) };
            if (entry.variants != null) links = links.Concat(entry.variants.Select(variant => AsoPlaylistEdit.Text(variant.url)));
            return links.Select(link => link.Trim()).Where(link => link.Length > 0);
        }

        protected override void RowGUI(RowGUIArgs args)
        {
            Item item = (Item)args.item;
            if (item.List == null) return;
            if (item.Index < 0)
            {
                Rect line = args.rowRect;
                line.xMin += GetContentIndent(item);
                int count = AsoPlaylistEdit.Count(item.List);
                GUI.Label(line, item.displayName + "   " + (count == 1 ? "1 video" : count + " videos") + (AsoBakeContent.SwitchedOff(item.List) ? ", " + AsoBakeContent.OffLabel : ""), EditorStyles.boldLabel);
                return;
            }
            // Undo can remove a video before the table is rebuilt.
            if (item.List.entries == null || item.Index >= item.List.entries.Length) return;
            AsoPlaylistEntry entry = item.List.entries[item.Index];
            for (int i = 0; i < args.GetNumVisibleColumns(); i++)
            {
                Rect cell = args.GetCellRect(i);
                CenterRectUsingSingleLineHeight(ref cell);
                Cell(cell, (Column)args.GetColumn(i), item, entry, args.isRenaming);
            }
        }

        private void Cell(Rect cell, Column column, Item item, AsoPlaylistEntry entry, bool renaming)
        {
            switch (column)
            {
                case Column.Title:
                    cell.xMin += GetContentIndent(item);
                    Quiet(new Rect(cell.x, cell.y, 38f, cell.height), (item.Index + 1).ToString());
                    cell.xMin += 40f;
                    if (renaming) break;
                    if (string.IsNullOrWhiteSpace(entry.title)) Quiet(cell, "No title");
                    else GUI.Label(cell, entry.title);
                    break;
                case Column.Link:
                    Link(cell, entry.url);
                    break;
                case Column.Mobile:
                    Link(cell, entry.urlMobile);
                    break;
                case Column.Live:
                    cell.xMin += 8f;
                    bool live = EditorGUI.Toggle(cell, entry.live);
                    if (live == entry.live) break;
                    AsoPlaylistEdit.Change(item.List, "Change live", () => entry.live = live);
                    Edited?.Invoke();
                    break;
                case Column.Backend:
                    if (entry.backend == AsoBackendChoice.Auto) Quiet(cell, "Auto");
                    else GUI.Label(cell, entry.backend.ToString());
                    break;
                case Column.Extras:
                    GUI.Label(cell, item.Extras);
                    break;
                case Column.State:
                    State(cell, item, entry);
                    break;
            }
        }

        private void State(Rect cell, Item item, AsoPlaylistEntry entry)
        {
            string url = AsoPlaylistEdit.Text(entry.url).Trim();
            string problem = Problem(entry);
            AsoLinkAnswer answer = Answer(url);
            if (problem != null) Mark(cell, "console.erroricon.sml", url.Length == 0 ? "No link" : "Broken", problem);
            else if (item.Repeat) Mark(cell, "console.warnicon.sml", "Repeat", "An earlier video of this playlist has the same link.");
            else if (answer != null) Mark(cell, answer.State == AsoLinkState.Works ? "TestPassed" : "TestIgnored", answer.State == AsoLinkState.Works ? "Works" : "Not tested", answer.Message);
        }

        private static void Mark(Rect cell, string icon, string word, string message)
        {
            GUI.Label(new Rect(cell.x, cell.y, 18f, cell.height), EditorGUIUtility.IconContent(icon).image);
            cell.xMin += 20f;
            GUI.Label(cell, new GUIContent(word, message));
        }

        private static void Link(Rect cell, VRCUrl url)
        {
            string text = AsoPlaylistEdit.Text(url);
            GUI.Label(cell, new GUIContent(text, text));
        }

        private void Quiet(Rect cell, string text)
        {
            if (quiet == null) quiet = new GUIStyle(EditorStyles.centeredGreyMiniLabel) { alignment = TextAnchor.MiddleLeft };
            GUI.Label(cell, text, quiet);
        }

        protected override bool CanRename(TreeViewItem item)
        {
            return true;
        }

        protected override Rect GetRenameRect(Rect rowRect, int row, TreeViewItem item)
        {
            Rect cell = multiColumnHeader.IsColumnVisible(0) ? multiColumnHeader.GetCellRect(multiColumnHeader.GetVisibleColumnIndex(0), rowRect) : rowRect;
            cell.xMin += GetContentIndent(item) + (((Item)item).Index < 0 ? 0f : 40f);
            CenterRectUsingSingleLineHeight(ref cell);
            return cell;
        }

        protected override void RenameEnded(RenameEndedArgs args)
        {
            if (!args.acceptedRename || args.newName == args.originalName) return;
            Item item = FindItem(args.itemID, rootItem) as Item;
            if (item == null || item.List == null) return;
            if (item.Index < 0) AsoPlaylistEdit.Change(item.List, "Rename playlist", () => item.List.playlistName = args.newName.Trim());
            else if (item.Index < AsoPlaylistEdit.Count(item.List)) AsoPlaylistEdit.Change(item.List, "Rename video", () => item.List.entries[item.Index].title = args.newName.Trim());
            Edited?.Invoke();
        }

        protected override void DoubleClickedItem(int id)
        {
            TreeViewItem item = FindItem(id, rootItem);
            if (item != null) BeginRename(item);
        }

        protected override void SelectionChanged(IList<int> selected)
        {
            SelectionMoved?.Invoke();
        }

        protected override void ContextClickedItem(int id)
        {
            GenericMenu menu = new GenericMenu();
            Menu?.Invoke(menu);
            if (menu.GetItemCount() == 0) return;
            menu.ShowAsContext();
            Event.current.Use();
        }

        // A filtered table hides rows, so a drop would land in an unexpected place.
        protected override bool CanStartDrag(CanStartDragArgs args)
        {
            return !Filtered && (args.draggedItemIDs.All(id => id >> VideoBits > 0) || (args.draggedItemIDs.Count == 1 && !AsoPlaylistEdit.IsFixed(lists[args.draggedItemIDs[0] - 1])));
        }

        protected override void SetupDragAndDrop(SetupDragAndDropArgs args)
        {
            DragAndDrop.PrepareStartDrag();
            DragAndDrop.objectReferences = new UnityEngine.Object[0];
            DragAndDrop.SetGenericData(DragKey, args.draggedItemIDs.OrderBy(id => id).ToArray());
            DragAndDrop.StartDrag(args.draggedItemIDs.Count == 1 ? "Move" : "Move " + args.draggedItemIDs.Count + " videos");
        }

        protected override bool CanBeParent(TreeViewItem item)
        {
            return !(item is Item row) || row.Index < 0 || Subtitles().Length > 0;
        }

        private static string[] Subtitles()
        {
            return DragAndDrop.paths == null ? NoWords : DragAndDrop.paths.Where(AsoSubtitleImport.Accepts).ToArray();
        }

        protected override DragAndDropVisualMode HandleDragAndDrop(DragAndDropArgs args)
        {
            Item parent = args.parentItem as Item;
            string[] subtitles = Subtitles();
            if (subtitles.Length > 0)
            {
                if (args.dragAndDropPosition != DragAndDropPosition.UponItem || parent == null || parent.Index < 0) return DragAndDropVisualMode.Rejected;
                if (args.performDrop) SubtitlesDropped?.Invoke(new AsoPlaylistRow(parent.List, parent.Index), subtitles);
                return DragAndDropVisualMode.Copy;
            }
            if (!(DragAndDrop.GetGenericData(DragKey) is int[] ids) || Filtered) return DragAndDropVisualMode.None;
            if (ids[0] >> VideoBits == 0) return MovePlaylist(ids[0], args);
            if (parent == null || parent.Index >= 0) return DragAndDropVisualMode.Rejected;
            if (args.performDrop) Drop(ids, parent.List, args.dragAndDropPosition == DragAndDropPosition.BetweenItems ? args.insertAtIndex : -1);
            return DragAndDropVisualMode.Move;
        }

        private void Drop(int[] ids, AsoPlaylist target, int at)
        {
            List<AsoPlaylistRow> rows = ids.Select(RowOf).Where(row => row.Entry != null).ToList();
            if (rows.Count == 0) return;
            List<AsoPlaylistRow> moved = AsoPlaylistEdit.Move(rows, target, at);
            Edited?.Invoke();
            Select(moved);
        }

        private DragAndDropVisualMode MovePlaylist(int id, DragAndDropArgs args)
        {
            if (args.parentItem != null && args.parentItem != rootItem) return DragAndDropVisualMode.Rejected;
            AsoPlaylist before = args.dragAndDropPosition == DragAndDropPosition.BetweenItems && args.insertAtIndex < lists.Length ? lists[args.insertAtIndex] : null;
            if (before != null && AsoPlaylistEdit.IsFixed(before)) return DragAndDropVisualMode.Rejected;
            if (!args.performDrop) return DragAndDropVisualMode.Move;
            AsoPlaylist list = lists[id - 1];
            if (before == list) return DragAndDropVisualMode.Move;
            AsoPlaylistEdit.MovePlaylist(list, before);
            Edited?.Invoke();
            Select(list);
            return DragAndDropVisualMode.Move;
        }
    }
}
