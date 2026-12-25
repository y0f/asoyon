// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Asoyon.Editor
{
    public sealed class AsoPlaylistWindow : EditorWindow
    {
        public const string TITLE = "Playlists";

        private const float DetailsWidth = 330f;
        private const float LabelWidth = 90f;

        private const string ReadTitles = "asoyon will contact the sites of these links to read the titles.";
        private const string TestLinks = "asoyon will contact the sites of these links to test them.";

        private static readonly string[] FilterNames = { "All videos", "Without a title", "Repeats", "Problems" };

        [SerializeField] private AsoConfig player;
        // Set instead of player for a playlist that belongs to no player.
        [SerializeField] private AsoPlaylist single;
        [SerializeField] private TreeViewState tableState;
        [SerializeField] private MultiColumnHeaderState headerState;
        [SerializeField] private string search = "";
        [SerializeField] private AsoPlaylistFilter filter;

        private AsoPlaylistTable table;
        private SearchField searchField;
        private AsoImportPanel panel;
        private bool importing;
        private AsoLinkJob job;
        private AsoPlaylist[] lists = new AsoPlaylist[0];
        private readonly Dictionary<string, AsoLinkAnswer> checks = new Dictionary<string, AsoLinkAnswer>();
        private AsoPlaylistEditor details;
        private Vector2 detailsScroll;
        private string template = "";
        private bool templateAsVersion;
        private string message = "";
        private MessageType messageType;
        private int seenChanges = -1;
        private int repeats;
        private int videos;
        private bool stale = true;

        public AsoPlaylistTable Table
        {
            get { return table; }
        }

        public AsoImportPanel Panel
        {
            get { return panel; }
        }

        public AsoLinkJob Job
        {
            get { return job; }
        }

        public string Message
        {
            get { return message; }
        }

        // Opens the player of the selection, or the first player.
        public static AsoPlaylistWindow Open()
        {
            AsoPlaylistWindow window = GetWindow<AsoPlaylistWindow>(TITLE);
            window.Show();
            GameObject selected = Selection.activeGameObject;
            AsoPlaylist list = selected != null ? selected.GetComponentInParent<AsoPlaylist>(true) : null;
            AsoConfig config = selected != null ? selected.GetComponentInParent<AsoConfig>(true) : null;
            if (list != null) window.Show(list);
            else if (config != null) window.Show(config);
            else window.Find();
            return window;
        }

        public static AsoPlaylistWindow Open(AsoPlaylist list)
        {
            AsoPlaylistWindow window = GetWindow<AsoPlaylistWindow>(TITLE);
            window.Show();
            window.Show(list);
            return window;
        }

        public void Show(AsoConfig config)
        {
            player = config;
            single = null;
            importing = false;
            panel.Stop();
            Refresh();
        }

        public void Show(AsoPlaylist list)
        {
            AsoConfig config = list.GetComponentInParent<AsoConfig>(true);
            // Uses the search of the bake: a list it skips is not part of the player.
            bool belongs = config != null && Array.IndexOf(AsoBakeContent.Playlists(config), list) >= 0;
            Show(belongs ? config : null);
            if (!belongs) single = list;
            search = "";
            filter = AsoPlaylistFilter.All;
            Refresh();
            table.Select(list);
        }

        private void OnEnable()
        {
            minSize = new Vector2(720f, 380f);
            titleContent = new GUIContent(TITLE);
            wantsMouseMove = false;
            if (tableState == null) tableState = new TreeViewState();
            MultiColumnHeaderState fresh = AsoPlaylistTable.CreateHeader();
            bool first = headerState == null || !MultiColumnHeaderState.CanOverwriteSerializedFields(headerState, fresh);
            if (!first) MultiColumnHeaderState.OverwriteSerializedFields(headerState, fresh);
            headerState = fresh;
            MultiColumnHeader header = new MultiColumnHeader(headerState);
            if (first) header.ResizeToFit();
            table = new AsoPlaylistTable(tableState, header)
            {
                Menu = Menu,
                SelectionMoved = SelectionMoved,
                Edited = MarkStale,
                SubtitlesDropped = AddSubtitles,
                Answer = url => checks.TryGetValue(url, out AsoLinkAnswer answer) ? answer : null,
            };
            searchField = new SearchField();
            searchField.downOrUpArrowKeyPressed += table.SetFocusAndEnsureSelectedItem;
            panel = new AsoImportPanel { Close = () => importing = false, Added = Added, Repaint = Repaint };
            Undo.undoRedoPerformed += MarkStale;
            EditorApplication.hierarchyChanged += MarkStale;
            AssemblyReloadEvents.beforeAssemblyReload += StopWork;
            stale = true;
        }

        private void OnDisable()
        {
            StopWork();
            Undo.undoRedoPerformed -= MarkStale;
            EditorApplication.hierarchyChanged -= MarkStale;
            AssemblyReloadEvents.beforeAssemblyReload -= StopWork;
            if (details != null) DestroyImmediate(details);
        }

        private void StopWork()
        {
            job?.Stop();
            panel.Stop();
        }

        private void MarkStale()
        {
            stale = true;
            Repaint();
        }

        // Unity calls this about ten times a second, also without input.
        private void OnInspectorUpdate()
        {
            if (job != null || panel.Reading || Changes() != seenChanges) Repaint();
        }

        private static AsoConfig[] Players()
        {
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            IEnumerable<AsoConfig> found = stage != null ? stage.prefabContentsRoot.GetComponentsInChildren<AsoConfig>(true) : FindObjectsOfType<AsoConfig>(true);
            return found.OrderBy(config => config.gameObject.scene.name).ThenBy(config => config.transform.GetSiblingIndex()).ToArray();
        }

        private void Find()
        {
            if (player == null && single == null) player = Players().FirstOrDefault();
            Refresh();
        }

        // The dirty count also covers changes made by an inspector or a script.
        private int Changes()
        {
            int count = 0;
            foreach (AsoPlaylist list in lists) count += list != null ? EditorUtility.GetDirtyCount(list) + 1 : 0;
            return count;
        }

        public void Refresh()
        {
            stale = false;
            if (player == null && single == null) lists = new AsoPlaylist[0];
            else lists = player != null ? AsoBakeContent.Playlists(player) : new[] { single };
            foreach (AsoPlaylist list in lists) AsoPlaylistEdit.FillEmpty(list);
            table.Show(lists, search, filter);
            repeats = AsoPlaylistEdit.Repeats(lists).Count;
            videos = lists.Sum(AsoPlaylistEdit.Count);
            seenChanges = Changes();
        }

        private void OnGUI()
        {
            if (Event.current.type == EventType.Layout && (stale || Changes() != seenChanges || (player == null && single == null && lists.Length > 0))) Refresh();
            AsoPlaylist target = lists.FirstOrDefault();
            if (target == null && player == null)
            {
                Empty();
                return;
            }
            Toolbar();
            if (EditorApplication.isPlaying) AsoGui.Note("Unity forgets changes made in play mode when it ends. Stop play mode to keep them.", MessageType.Warning);
            if (importing) panel.Draw(player, lists);
            else
            {
                Commands();
                Body();
            }
            Status();
            FilesDropped();
        }

        private void Empty()
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.inspectorDefaultMargins))
            {
                AsoGui.Title(TITLE, "Here you edit all playlists of an asoyon player.", LabelWidth);
                EditorGUILayout.Space(4);
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    AsoGui.Note("Stop play mode to edit playlists.", MessageType.Info);
                    return;
                }
                if (Players().Length > 0)
                {
                    Find();
                    Repaint();
                    return;
                }
                AsoGui.Note("There is no asoyon player in this scene.", MessageType.Info, "Add a player", () => Show(AsoMenuSetup.Create(AsoMenuSetup.PrefabPath, null).GetComponent<AsoConfig>()));
            }
        }

        private void Toolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                AsoConfig[] players = player != null ? Players() : new AsoConfig[0];
                if (players.Length > 1)
                {
                    int current = Array.IndexOf(players, player);
                    int picked = EditorGUILayout.Popup(current, players.Select((config, i) => (i + 1) + "  " + config.name).ToArray(), EditorStyles.toolbarPopup, GUILayout.Width(150));
                    if (picked != current && picked >= 0)
                    {
                        Show(players[picked]);
                        GUIUtility.ExitGUI();
                    }
                }
                using (new EditorGUI.DisabledScope(importing))
                {
                    if (GUILayout.Button(new GUIContent("Add videos...", "Paste links, or read a YouTube playlist or a file"), EditorStyles.toolbarButton, GUILayout.Width(90)))
                    {
                        Import(AsoImportSource.Links, CurrentList());
                        GUIUtility.ExitGUI();
                    }
                    if (player != null && GUILayout.Button(new GUIContent("New playlist", "Adds an empty playlist to the player"), EditorStyles.toolbarButton, GUILayout.Width(84)))
                    {
                        NewPlaylist();
                        GUIUtility.ExitGUI();
                    }
                    using (new EditorGUI.DisabledScope(videos == 0))
                    {
                        if (GUILayout.Button(new GUIContent("Export...", "Saves all playlists to a file that asoyon can read in another project"), EditorStyles.toolbarButton, GUILayout.Width(64))) Export();
                    }
                    GUILayout.FlexibleSpace();
                    AsoPlaylistFilter only = (AsoPlaylistFilter)EditorGUILayout.Popup((int)filter, FilterNames, EditorStyles.toolbarPopup, GUILayout.Width(110));
                    string words = searchField.OnToolbarGUI(search, GUILayout.MinWidth(120), GUILayout.MaxWidth(240));
                    if (only != filter || words != search)
                    {
                        filter = only;
                        search = words;
                        table.Show(lists, search, filter);
                    }
                }
            }
        }

        private void Body()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                Rect area = GUILayoutUtility.GetRect(100f, 10000f, 100f, 10000f, GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
                table.OnGUI(area);
                if (table.Filtered && table.Shown == 0) Centered(area, "No video fits. Clear the search or choose All videos.");
                else if (!table.Filtered && videos == 0) Centered(area, "No videos yet. Press Add videos, or paste links here with Ctrl+V.");
                using (EditorGUILayout.ScrollViewScope view = new EditorGUILayout.ScrollViewScope(detailsScroll, GUILayout.Width(DetailsWidth)))
                {
                    detailsScroll = view.scrollPosition;
                    // A fixed width, so a wide field cannot push the others out of view.
                    using (new EditorGUILayout.VerticalScope(EditorStyles.inspectorDefaultMargins, GUILayout.Width(DetailsWidth - 14f))) Details();
                }
            }
        }

        private static void Centered(Rect area, string text)
        {
            GUI.Label(area, text, new GUIStyle(EditorStyles.centeredGreyMiniLabel) { fontSize = 12, wordWrap = true });
        }

        private void Details()
        {
            List<AsoPlaylistRow> rows = table.SelectedVideos();
            AsoPlaylist list = table.SelectedPlaylists().FirstOrDefault();
            if (rows.Count == 1) Video(rows[0]);
            else if (rows.Count > 1) Videos(rows);
            else if (list != null) Playlist(list);
            else
            {
                AsoGui.Title("Playlists", "Select a video to change its links, subtitles and other versions.", LabelWidth);
                AsoGui.Help("Drag videos to change their order or to put them in another playlist. Hold Ctrl or Shift to select several.");
                AsoGui.Help("Ctrl+V adds the links you copied, Ctrl+D duplicates the selected videos and Delete removes them. Ctrl+Z undoes every step.");
            }
        }

        private void Video(AsoPlaylistRow row)
        {
            if (details == null || details.target != row.List)
            {
                if (details != null) DestroyImmediate(details);
                details = (AsoPlaylistEditor)UnityEditor.Editor.CreateEditor(row.List);
            }
            AsoGui.Title("Video " + (row.Index + 1), "In the playlist " + AsoBakeContent.NameOf(row.List) + ".", LabelWidth);
            float height = details.DetailsHeight(row.Index);
            SerializedObject data = details.serializedObject;
            SerializedProperty entry = data.FindProperty("entries").GetArrayElementAtIndex(row.Index);
            EditorGUILayout.PropertyField(entry.FindPropertyRelative("title"), new GUIContent("Title", "Shown to visitors. Empty looks the title up when the video plays"));
            AsoGui.Url(EditorGUILayout.GetControlRect(), entry.FindPropertyRelative("url"), new GUIContent("Link", "The video"));
            AsoGui.Url(EditorGUILayout.GetControlRect(), entry.FindPropertyRelative("urlMobile"), new GUIContent("Mobile link", "Optional. Another link for Quest and phones"));
            EditorGUILayout.PropertyField(entry.FindPropertyRelative("live"), new GUIContent("Live", "A live stream without an end"));
            EditorGUILayout.PropertyField(entry.FindPropertyRelative("backend"), new GUIContent("Backend", "Auto is right for almost every link"));
            data.ApplyModifiedProperties();
            if (row.Entry == null) return;

            string problem = table.Problem(row.Entry);
            if (problem != null) AsoGui.Note(problem, MessageType.Error);
            string url = AsoPlaylistEdit.Text(row.Entry.url).Trim();
            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUI.DisabledScope(!AsoWeb.IsWebAddress(url)))
                {
                    if (GUILayout.Button(new GUIContent("Open", "Opens the link in your browser"))) Application.OpenURL(url);
                }
                Buttons(table.SelectedVideos());
            }
            EditorGUILayout.Space(6);
            details.DrawDetails(GUILayoutUtility.GetRect(100f, 10000f, height, height), row.Index);
        }

        private void Videos(List<AsoPlaylistRow> rows)
        {
            AsoGui.Title(rows.Count + " videos", "A change here is made to all of them.", LabelWidth);
            Shared("live", rows, row => row.Entry.live, value => EditorGUILayout.Toggle(new GUIContent("Live", "Live streams without an end"), value), (row, value) => row.Entry.live = value);
            Shared("backend", rows, row => row.Entry.backend, value => (AsoBackendChoice)EditorGUILayout.EnumPopup(new GUIContent("Backend", "Auto is right for almost every link"), value), (row, value) => row.Entry.backend = value);
            using (new EditorGUILayout.HorizontalScope()) Buttons(rows);
            using (new EditorGUILayout.HorizontalScope())
            {
                Ask("Fetch titles", "Look up the titles that are empty", ReadTitles, () => FetchTitles(rows));
                Ask("Check links", "Test whether each link still works", TestLinks, () => CheckLinks(rows));
            }

            AsoGui.Section("Make links", "Builds a link from the link of each video. {url} stands for that link, {encoded} for the same link inside another address.");
            template = EditorGUILayout.TextField(new GUIContent("Template", "For example https://proxy.example/?u={encoded}"), template);
            templateAsVersion = EditorGUILayout.Popup("Use as", templateAsVersion ? 1 : 0, new[] { "Mobile link, where it is empty", "Another version" }) == 1;
            using (new EditorGUI.DisabledScope(!AsoPlaylistEditor.ValidTemplate(template)))
            {
                if (GUILayout.Button("Make links"))
                {
                    int made = AsoPlaylistEdit.MakeLinks(rows, template, templateAsVersion);
                    Say(made == 0 ? "Every selected video already has this link." : made == 1 ? "Made 1 link." : "Made " + made + " links.", MessageType.Info);
                    MarkStale();
                }
            }
        }

        private static void Shared<T>(string name, List<AsoPlaylistRow> rows, Func<AsoPlaylistRow, T> get, Func<T, T> draw, Action<AsoPlaylistRow, T> set)
        {
            T first = get(rows[0]);
            EditorGUI.showMixedValue = rows.Any(row => !Equals(get(row), first));
            EditorGUI.BeginChangeCheck();
            T value = draw(first);
            bool changed = EditorGUI.EndChangeCheck();
            EditorGUI.showMixedValue = false;
            if (!changed) return;
            foreach (IGrouping<AsoPlaylist, AsoPlaylistRow> group in rows.GroupBy(row => row.List)) AsoPlaylistEdit.Change(group.Key, "Change " + name, () => group.ToList().ForEach(row => set(row, value)));
        }

        private void Buttons(List<AsoPlaylistRow> rows)
        {
            if (GUILayout.Button(new GUIContent("Duplicate", "Ctrl+D")))
            {
                Duplicate(rows);
                GUIUtility.ExitGUI();
            }
            if (GUILayout.Button(new GUIContent("Remove", "Delete")))
            {
                Remove(rows);
                GUIUtility.ExitGUI();
            }
        }

        private void Playlist(AsoPlaylist list)
        {
            AsoGui.Title(AsoBakeContent.NameOf(list), "A playlist that visitors can pick in the player.", LabelWidth);
            EditorGUI.BeginChangeCheck();
            string name = EditorGUILayout.TextField(new GUIContent("Name", "Shown in the list of playlists. Empty uses the name of the object"), list.playlistName);
            if (EditorGUI.EndChangeCheck()) AsoPlaylistEdit.Change(list, "Rename playlist", () => list.playlistName = name);
            EditorGUILayout.Space(4);
            if (GUILayout.Button(new GUIContent("Add videos...", "Paste links, or read a YouTube playlist or a file"))) Import(AsoImportSource.Links, list);
            if (GUILayout.Button(new GUIContent("Add an empty row", "Fill in the title and the link yourself"))) AddEmpty(list);

            List<AsoPlaylistRow> rows = AsoPlaylistEdit.Rows(list).ToList();
            using (new EditorGUI.DisabledScope(rows.Count == 0))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    Ask("Fetch titles", "Look up the titles that are empty", ReadTitles, () => FetchTitles(rows));
                    Ask("Check links", "Test whether each link still works", TestLinks, () => CheckLinks(rows));
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button(new GUIContent("Reverse order", "The last video becomes the first"))) Edit(() => AsoPlaylistEdit.Reverse(list));
                    if (GUILayout.Button(new GUIContent("Sort by title", "From A to Z; videos without a title go to the end"))) Edit(() => AsoPlaylistEdit.SortByTitle(list));
                }
            }
            EditorGUILayout.Space(8);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(new GUIContent("Show object", "Selects the object of this playlist in the hierarchy")))
                {
                    Selection.activeObject = list.gameObject;
                    EditorGUIUtility.PingObject(list);
                }
                using (new EditorGUI.DisabledScope(player == null))
                {
                    if (GUILayout.Button("Remove playlist"))
                    {
                        AsoPlaylistEdit.RemovePlaylist(list);
                        Refresh();
                        GUIUtility.ExitGUI();
                    }
                }
            }
            if (AsoPlaylistEdit.IsFixed(list)) AsoGui.Help("This playlist is part of the prefab, and Unity keeps its place in the order. To move it, right-click the player in the hierarchy, choose Prefab > Unpack, and come back.");
        }

        private void Edit(Action edit)
        {
            edit();
            MarkStale();
        }

        private void Ask(string name, string tooltip, string warning, Action start)
        {
            using (new EditorGUI.DisabledScope(job != null))
            {
                if (!GUILayout.Button(new GUIContent(name, tooltip))) return;
            }
            if (EditorUtility.DisplayDialog(name, warning, "Continue", "Cancel")) start();
            GUIUtility.ExitGUI();
        }

        private void Menu(GenericMenu menu)
        {
            List<AsoPlaylistRow> rows = table.SelectedVideos();
            if (rows.Count == 0) return;
            menu.AddItem(new GUIContent("Copy"), false, () => Copy(rows));
            menu.AddItem(new GUIContent("Copy links only"), false, () => EditorGUIUtility.systemCopyBuffer = string.Join("\n", rows.Select(row => AsoPlaylistEdit.Text(row.Entry.url))));
            menu.AddItem(new GUIContent("Paste below"), false, Paste);
            menu.AddItem(new GUIContent("Duplicate"), false, () => Duplicate(rows));
            menu.AddItem(new GUIContent("Remove"), false, () => Remove(rows));
            menu.AddSeparator("");
            foreach (AsoPlaylist list in lists)
            {
                AsoPlaylist target = list;
                menu.AddItem(new GUIContent("Move to/" + AsoBakeContent.NameOf(list).Replace('/', '\u2215')), false, () =>
                {
                    List<AsoPlaylistRow> moved = AsoPlaylistEdit.Move(rows, target, -1);
                    Refresh();
                    table.Select(moved);
                });
            }
        }

        // Ignored while a text field has the keyboard.
        private void Commands()
        {
            Event now = Event.current;
            if ((now.type != EventType.ValidateCommand && now.type != EventType.ExecuteCommand) || EditorGUIUtility.editingTextField) return;
            List<AsoPlaylistRow> rows = table.SelectedVideos();
            Action run = null;
            switch (now.commandName)
            {
                case "Delete":
                case "SoftDelete": run = () => Remove(rows); break;
                case "Duplicate": run = () => Duplicate(rows); break;
                case "Copy": run = () => Copy(rows); break;
                case "Paste": run = Paste; break;
                case "Find": run = searchField.SetFocus; break;
            }
            if (run == null || (rows.Count == 0 && now.commandName != "Paste" && now.commandName != "Find")) return;
            if (now.type == EventType.ExecuteCommand) run();
            now.Use();
        }

        private void Remove(List<AsoPlaylistRow> rows)
        {
            AsoPlaylistEdit.Remove(rows);
            Refresh();
            // Selects the next video, so Delete can be pressed again.
            AsoPlaylist list = rows[0].List;
            int next = Mathf.Min(rows[0].Index, AsoPlaylistEdit.Count(list) - 1);
            table.Select(next < 0 || rows.Count > 1 ? new AsoPlaylistRow[0] : new[] { new AsoPlaylistRow(list, next) });
        }

        private void Duplicate(List<AsoPlaylistRow> rows)
        {
            List<AsoPlaylistRow> added = AsoPlaylistEdit.Duplicate(rows);
            Refresh();
            table.Select(added);
        }

        private static void Copy(List<AsoPlaylistRow> rows)
        {
            EditorGUIUtility.systemCopyBuffer = AsoPlaylistJson.Write(new[] { new KeyValuePair<string, IEnumerable<AsoPlaylistEntry>>("", rows.Select(row => row.Entry)) });
        }

        private void Paste()
        {
            Paste(EditorGUIUtility.systemCopyBuffer);
        }

        // text is rows copied from this window, or any text with links.
        public void Paste(string text)
        {
            AsoPlaylist list = CurrentList();
            text = (text ?? "").Trim();
            List<AsoImportedPlaylist> found;
            if (text.StartsWith("{", StringComparison.Ordinal))
            {
                AsoImportResult read = AsoPlaylistJson.Read(text, "The copied text", "");
                if (read.Error.Length > 0)
                {
                    Say(read.Error, MessageType.Warning);
                    return;
                }
                found = read.Playlists;
            }
            else
            {
                List<string> ignored = new List<string>();
                found = new List<AsoImportedPlaylist> { AsoPlaylistLinks.Parse(text, ignored) };
            }
            string notes = string.Join(" ", found.SelectMany(imported => imported.Notes));
            if (found.Sum(imported => imported.Entries.Count) == 0)
            {
                Say(notes.Length > 0 ? notes : "There is no link in the text you copied. Copy one or more links and paste again.", MessageType.Warning);
                return;
            }
            Undo.IncrementCurrentGroup();
            if (list == null) list = AsoPlaylistEdit.AddPlaylist(player, "");
            List<AsoPlaylistRow> selected = table.SelectedVideos();
            int at = selected.Count > 0 ? selected[selected.Count - 1].Index + 1 : -1;
            List<AsoPlaylistEntry> entries = new List<AsoPlaylistEntry>();
            foreach (AsoImportedPlaylist imported in found)
            {
                foreach (KeyValuePair<AsoPlaylistSubtitle, string> pair in imported.SubtitleFiles) AsoPlaylistEdit.ReadSubtitles(pair.Key, pair.Value);
                entries.AddRange(imported.Entries);
            }
            List<AsoPlaylistRow> rows = AsoPlaylistEdit.Insert(list, at, entries, "Paste videos");
            Added(rows);
            if (notes.Length > 0) Say(message + " " + notes, MessageType.Warning);
        }

        // New videos go to the playlist of the selection, else the last one.
        private AsoPlaylist CurrentList()
        {
            List<AsoPlaylistRow> rows = table.SelectedVideos();
            if (rows.Count > 0) return rows[rows.Count - 1].List;
            return table.SelectedPlaylists().LastOrDefault() ?? lists.LastOrDefault();
        }

        private void Added(List<AsoPlaylistRow> rows)
        {
            search = "";
            filter = AsoPlaylistFilter.All;
            Refresh();
            table.Select(rows);
            Say(rows.Count == 1 ? "Added 1 video." : "Added " + rows.Count + " videos.", MessageType.Info);
        }

        private void AddEmpty(AsoPlaylist list)
        {
            List<AsoPlaylistRow> rows = AsoPlaylistEdit.Insert(list, -1, new[] { new AsoPlaylistEntry() });
            Refresh();
            table.Select(rows);
        }

        private void NewPlaylist()
        {
            AsoPlaylist list = AsoPlaylistEdit.AddPlaylist(player, "");
            search = "";
            filter = AsoPlaylistFilter.All;
            Refresh();
            table.Select(list);
        }

        private void AddSubtitles(AsoPlaylistRow row, string[] files)
        {
            AsoPlaylistEditor editor = (AsoPlaylistEditor)UnityEditor.Editor.CreateEditor(row.List);
            editor.AddFiles(row.Index, files);
            DestroyImmediate(editor);
            Refresh();
            table.Select(new[] { row });
        }

        private void SelectionMoved()
        {
            detailsScroll = Vector2.zero;
            // A focused text field would keep showing the text of the previous video.
            GUIUtility.keyboardControl = 0;
            EditorGUIUtility.editingTextField = false;
        }

        public void Import(AsoImportSource source, AsoPlaylist target)
        {
            panel.Open(source, target);
            importing = true;
            Repaint();
        }

        private void FilesDropped()
        {
            Event now = Event.current;
            if (now.type != EventType.DragUpdated && now.type != EventType.DragPerform) return;
            string file = DragAndDrop.paths == null ? null : DragAndDrop.paths.FirstOrDefault(path => Path.GetExtension(path).ToLowerInvariant() == ".json");
            if (file == null) return;
            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (now.type == EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                // With a player, dropped content goes to new playlists instead of an existing one.
                Import(AsoImportSource.File, player != null ? null : single);
                panel.ShowFile(file);
            }
            now.Use();
        }

        private void Export()
        {
            string path = EditorUtility.SaveFilePanel("Export playlists", "", player != null ? player.name + " playlists" : single.name, "json");
            if (path.Length > 0)
            {
                try
                {
                    File.WriteAllText(path, AsoPlaylistJson.Write(lists));
                    Say("Saved to " + path, MessageType.Info);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Say("The file could not be saved: " + e.Message + " Choose another folder.", MessageType.Error);
                }
            }
            GUIUtility.ExitGUI();
        }

        public void FetchTitles(IEnumerable<AsoPlaylistRow> rows)
        {
            string[] links = rows.Select(row => row.Entry).Where(entry => entry != null && string.IsNullOrWhiteSpace(entry.title)).Select(entry => AsoPlaylistEdit.Text(entry.url)).Where(url => url.Trim().Length > 0).ToArray();
            if (links.Length == 0)
            {
                Say("Every video with a link already has a title.", MessageType.Info);
                return;
            }
            // The window can show another player by the time the answers arrive.
            AsoPlaylist[] asked = lists;
            string binary = AsoYtDlp.Find();
            AsoTitleLookup lookup = new AsoTitleLookup(AsoTitleDefs.Load(), binary == AsoYtDlp.ClientPath ? "" : binary);
            Run(new AsoLinkJob("Fetching titles", links, AsoTitleLookup.AT_ONCE, lookup.Ask, done => TitlesFound(done, asked)));
        }

        private void TitlesFound(AsoLinkJob done, AsoPlaylist[] asked)
        {
            job = null;
            Dictionary<string, string> titles = done.Answers.Where(pair => pair.Value.Title.Length > 0).ToDictionary(pair => pair.Key, pair => pair.Value.Title);
            Undo.IncrementCurrentGroup();
            int count = AsoPlaylistEdit.SetTitles(asked.Where(list => list != null), titles);
            string text = count == 1 ? "Filled in 1 title." : "Filled in " + count + " titles.";
            List<AsoLinkAnswer> without = done.Answers.Values.Where(answer => answer.Title.Length == 0 && !answer.SlowDown).ToList();
            // Only the most common reason is shown.
            if (without.Count > 0) text += " " + (without.Count == 1 ? "1 link" : without.Count + " links") + " gave none: " + without.GroupBy(answer => answer.Message).OrderByDescending(group => group.Count()).First().Key;
            Report(done, text, without.Count > 0);
        }

        public void CheckLinks(IEnumerable<AsoPlaylistRow> rows)
        {
            List<string> links = rows.Select(row => row.Entry).Where(entry => entry != null).SelectMany(AsoPlaylistTable.LinksOf).Distinct().ToList();
            if (links.Count == 0)
            {
                Say("These videos have no links to test.", MessageType.Info);
                return;
            }
            // Skips links that already work, so a stopped job continues. When all work, it checks all again.
            List<string> left = links.Where(link => !checks.TryGetValue(link, out AsoLinkAnswer known) || known.State != AsoLinkState.Works).ToList();
            Run(new AsoLinkJob("Checking links", left.Count > 0 ? left : links, AsoLinkCheck.AT_ONCE, new AsoLinkCheck(AsoYtDlp.Find()).Ask, LinksChecked));
        }

        private void LinksChecked(AsoLinkJob done)
        {
            job = null;
            foreach (KeyValuePair<string, AsoLinkAnswer> answer in done.Answers) checks[answer.Key] = answer.Value;
            int works = done.Answers.Values.Count(answer => answer.State == AsoLinkState.Works), broken = done.Answers.Values.Count(answer => answer.State == AsoLinkState.Broken);
            int unknown = done.Answers.Count - works - broken;
            string text = works + " of " + done.Answers.Count + " links work";
            if (broken > 0) text += ", " + broken + (broken == 1 ? " is" : " are") + " broken. Choose Problems next to the search to see " + (broken == 1 ? "it" : "them");
            if (unknown > 0 && done.StopReason.Length == 0) text += (broken > 0 ? ". " : ", ") + unknown + " could not be tested: " + done.Answers.Values.First(answer => answer.State == AsoLinkState.Unknown).Message.TrimEnd('.');
            Report(done, text + ".", broken > 0 || unknown > 0);
        }

        private void Run(AsoLinkJob next)
        {
            job?.Stop();
            message = "";
            job = next;
            next.Start();
            Repaint();
        }

        private void Report(AsoLinkJob done, string text, bool warning)
        {
            if (done.StopReason.Length > 0) text += " " + done.StopReason;
            else if (done.Stopped) text = "Stopped after " + done.Done + " of " + done.Total + " links. " + text;
            Say(text, warning || done.StopReason.Length > 0 ? MessageType.Warning : MessageType.Info);
            MarkStale();
        }

        private void Say(string text, MessageType type)
        {
            message = text;
            messageType = type;
            Repaint();
        }

        private void Status()
        {
            if (message.Length > 0)
            {
                AsoGui.Note(message, messageType, "Close", () => message = "");
            }
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                if (job != null)
                {
                    Rect bar = GUILayoutUtility.GetRect(100f, 10000f, 16f, 16f);
                    EditorGUI.ProgressBar(new Rect(bar.x, bar.y + 1f, bar.width, 16f), (float)job.Done / job.Total, job.Name + ", " + job.Done + " of " + job.Total);
                    if (GUILayout.Button(new GUIContent("Stop", "Keeps what was found until now"), EditorStyles.toolbarButton, GUILayout.Width(60))) job.Stop();
                    return;
                }
                GUILayout.Label((lists.Length == 1 ? "1 playlist, " : lists.Length + " playlists, ") + (videos == 1 ? "1 video" : videos + " videos") + (table.Filtered ? ", " + table.Shown + " shown" : ""), EditorStyles.miniLabel);
                GUILayout.FlexibleSpace();
                if (repeats > 0 && !importing && GUILayout.Button(new GUIContent(repeats == 1 ? "Select 1 repeat" : "Select " + repeats + " repeats", "Videos that an earlier video of the same playlist already plays. Press Delete to remove them"), EditorStyles.toolbarButton)) SelectRepeats();
                AsoGui.Credit();
            }
        }

        public void SelectRepeats()
        {
            table.Select(AsoPlaylistEdit.Repeats(lists));
            table.SetFocus();
        }
    }
}
