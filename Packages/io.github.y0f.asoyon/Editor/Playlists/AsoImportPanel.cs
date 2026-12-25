// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    public sealed class AsoImportPanel
    {
        private const float LabelWidth = 120f;
        private const int Samples = 3;

        private static readonly GUIContent[] SourceNames =
        {
            new GUIContent("Paste links", "Any number of links, one per line"),
            new GUIContent("YouTube playlist", "All videos of a playlist on YouTube"),
            new GUIContent("File", "A playlist file made with Export, or a text or .csv file"),
        };

        public Action Close;
        public Action<List<AsoPlaylistRow>> Added;
        public Action Repaint = () => { };

        public AsoImportSource Source;
        // Null imports into new playlists.
        public AsoPlaylist Target;

        private string links = "";
        private string address = "";
        private AsoImportResult result;
        private readonly List<string> ignored = new List<string>();
        private readonly HashSet<AsoImportedPlaylist> skipped = new HashSet<AsoImportedPlaylist>();
        private Vector2 scroll;
        private Vector2 textScroll;
        private CancellationTokenSource reading;
        private volatile int readCount;

        public AsoImportResult Result
        {
            get { return result; }
        }

        public bool Reading
        {
            get { return reading != null; }
        }

        public void Open(AsoImportSource source, AsoPlaylist target)
        {
            Stop();
            Source = source;
            Target = target;
            links = "";
            Show(null);
        }

        public void Show(AsoImportResult found)
        {
            result = found;
            skipped.Clear();
            scroll = Vector2.zero;
            if (found == null) return;
            foreach (AsoImportedPlaylist list in found.Playlists.Where(list => list.Entries.Count == 0)) skipped.Add(list);
        }

        public void Stop()
        {
            reading?.Cancel();
            reading = null;
        }

        public void SetLinks(string text)
        {
            links = text;
            ignored.Clear();
            AsoImportedPlaylist list = AsoPlaylistLinks.Parse(text, ignored);
            list.Name = "Playlist";
            list.Source = "";
            AsoImportResult found = new AsoImportResult();
            if (list.Entries.Count > 0 || list.Notes.Count > 0) found.Playlists.Add(list);
            Show(found);
        }

        public void Draw(AsoConfig player, AsoPlaylist[] lists)
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            using (new EditorGUILayout.VerticalScope(EditorStyles.inspectorDefaultMargins))
            {
                AsoGui.Title("Add videos", "Pick where the videos come from. Nothing changes until you press Add at the bottom.", LabelWidth);
                EditorGUILayout.Space(4);
                AsoImportSource picked = (AsoImportSource)GUILayout.Toolbar((int)Source, SourceNames, GUILayout.Height(24));
                if (picked != Source)
                {
                    Stop();
                    Source = picked;
                    Show(null);
                    if (picked == AsoImportSource.Links) SetLinks(links);
                    GUIUtility.ExitGUI();
                }
                EditorGUILayout.Space(8);
                switch (Source)
                {
                    case AsoImportSource.Links: Links(); break;
                    case AsoImportSource.YouTube: YouTube(); break;
                    case AsoImportSource.File: ReadFile(); break;
                }
                if (result != null) Found();
            }
            EditorGUILayout.EndScrollView();
            Bottom(player, lists);
        }

        private void Links()
        {
            AsoGui.Help("One video per line. A title before the link is taken over, and a second link on the line is the one for Quest and phones. Rows copied from a spreadsheet work too.");
            textScroll = EditorGUILayout.BeginScrollView(textScroll, GUILayout.Height(170));
            EditorGUI.BeginChangeCheck();
            string text = EditorGUILayout.TextArea(links, GUILayout.ExpandHeight(true));
            if (EditorGUI.EndChangeCheck()) SetLinks(text);
            EditorGUILayout.EndScrollView();
            if (ignored.Count == 0) return;
            string shown = string.Join("\n", ignored.Take(5).Select(line => line.Length > 80 ? line.Substring(0, 80) + "..." : line));
            AsoGui.Note((ignored.Count == 1 ? "1 line has" : ignored.Count + " lines have") + " no link and will be left out:\n" + shown + (ignored.Count > 5 ? "\n..." : ""), MessageType.Warning);
        }

        private void YouTube()
        {
            AsoGui.Help("Open the playlist on YouTube and copy its address. The playlist has to be Public or Unlisted.");
            using (new EditorGUI.DisabledScope(Reading))
            {
                address = EditorGUILayout.TextField(new GUIContent("Playlist link", "For example https://www.youtube.com/playlist?list=..."), address);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (Reading)
                {
                    if (GUILayout.Button("Stop", GUILayout.Width(120))) Stop();
                    GUILayout.Label(readCount > 0 ? "Reading, " + readCount + " videos so far..." : "Reading the playlist...");
                    return;
                }
                using (new EditorGUI.DisabledScope(address.Trim().Length == 0))
                {
                    if (!GUILayout.Button("Read playlist", GUILayout.Width(120))) return;
                }
            }
            if (EditorUtility.DisplayDialog("Read playlist", "asoyon will contact YouTube to read the videos of this playlist.", "Continue", "Cancel")) Read(token => AsoYouTubeImport.Read(address, AsoYtDlp.Find(), AsoYouTubeImport.SITE, count => readCount = count, token));
            GUIUtility.ExitGUI();
        }

        public async void Read(Func<CancellationToken, Task<AsoImportResult>> read)
        {
            Stop();
            Show(null);
            readCount = 0;
            CancellationTokenSource mine = reading = new CancellationTokenSource();
            AsoImportResult found;
            try
            {
                found = await read(mine.Token);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                found = AsoImportResult.Failed("Reading failed: " + e.Message + ". The Console has the details.");
            }
            // Stopped, or replaced by a newer read.
            if (reading != mine) return;
            reading = null;
            Show(found);
            Repaint();
        }

        private void ReadFile()
        {
            AsoGui.Help("Reads a file made with Export, or a text or .csv file with one video per line.");
            if (!GUILayout.Button("Choose file...", GUILayout.Width(120))) return;
            string path = EditorUtility.OpenFilePanelWithFilters("Choose a playlist file", "", new[] { "Playlists", "json,txt,csv" });
            if (path.Length > 0) ShowFile(path);
            GUIUtility.ExitGUI();
        }

        public void ShowFile(string path)
        {
            Source = AsoImportSource.File;
            if (Path.GetExtension(path).ToLowerInvariant() == ".json")
            {
                Show(AsoPlaylistJson.ReadFile(path));
                return;
            }
            Show(Guard(() =>
            {
                List<string> lines = new List<string>();
                AsoImportedPlaylist list = AsoPlaylistLinks.Parse(Path.GetExtension(path).ToLowerInvariant() == ".csv" ? AsoPlaylistLinks.FromCsv(File.ReadAllText(path)) : File.ReadAllText(path), lines);
                list.Name = Path.GetFileNameWithoutExtension(path);
                list.Source = Path.GetFileName(path);
                if (lines.Count > 0) list.Notes.Add((lines.Count == 1 ? "1 line has" : lines.Count + " lines have") + " no link and will be left out.");
                if (list.Entries.Count == 0) return AsoImportResult.Failed(list.Source + " holds no links.");
                AsoImportResult found = new AsoImportResult();
                found.Playlists.Add(list);
                return found;
            }));
        }

        // A file can hold anything, so an unexpected error must still show a message.
        private static AsoImportResult Guard(Func<AsoImportResult> read)
        {
            try
            {
                return read();
            }
            catch (Exception e) when (!(e is ExitGUIException))
            {
                Debug.LogException(e);
                return AsoImportResult.Failed("Reading failed: " + e.Message + ". The Console has the details.");
            }
        }

        private void Found()
        {
            if (result.Error.Length > 0) AsoGui.Note(result.Error, MessageType.Error);
            foreach (string note in result.Notes) AsoGui.Note(note, MessageType.Info);
            if (result.Playlists.Count == 0 || Source == AsoImportSource.Links && result.Playlists[0].Entries.Count == 0 && result.Playlists[0].Notes.Count == 0) return;

            AsoGui.Section("Found");
            foreach (AsoImportedPlaylist list in result.Playlists)
            {
                string count = list.Entries.Count == 1 ? "1 video" : list.Entries.Count + " videos";
                string name = Source == AsoImportSource.Links ? count : list.Name + ", " + count + (list.Source.Length > 0 ? "  (" + list.Source + ")" : "");
                using (new EditorGUI.DisabledScope(list.Entries.Count == 0))
                {
                    bool on = EditorGUILayout.ToggleLeft(name, !skipped.Contains(list), EditorStyles.boldLabel);
                    if (on) skipped.Remove(list);
                    else skipped.Add(list);
                }
                foreach (AsoPlaylistEntry entry in list.Entries.Take(Samples)) AsoGui.Help("      " + (entry.title.Length > 0 ? entry.title : entry.url.Get()));
                if (list.Entries.Count > Samples) AsoGui.Help("      and " + (list.Entries.Count - Samples) + " more");
                foreach (string note in list.Notes) AsoGui.Note(note, MessageType.Warning);
            }
        }

        private List<AsoImportedPlaylist> Chosen()
        {
            return result == null ? new List<AsoImportedPlaylist>() : result.Playlists.Where(list => list.Entries.Count > 0 && !skipped.Contains(list)).ToList();
        }

        private void Bottom(AsoConfig player, AsoPlaylist[] lists)
        {
            List<AsoImportedPlaylist> chosen = Chosen();
            int count = chosen.Sum(list => list.Entries.Count);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                EditorGUIUtility.labelWidth = LabelWidth;
                List<GUIContent> names = lists.Select(list => new GUIContent(AsoBakeContent.NameOf(list).Replace('/', '\u2215'))).ToList();
                if (player != null) names.Insert(0, new GUIContent(chosen.Count > 1 ? "New playlists" : "A new playlist"));
                int offset = player != null ? 1 : 0;
                int current = Mathf.Max(0, Array.IndexOf(lists, Target) + offset);
                int picked = EditorGUILayout.Popup(new GUIContent("Add to", "The playlist that gets the videos, at its end"), current, names.ToArray());
                Target = picked >= offset && picked - offset < lists.Length ? lists[picked - offset] : null;

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Cancel", GUILayout.Width(100), GUILayout.Height(24)))
                    {
                        Stop();
                        Close();
                        GUIUtility.ExitGUI();
                    }
                    using (new EditorGUI.DisabledScope(count == 0 || (player == null && Target == null)))
                    {
                        if (GUILayout.Button(count == 0 ? "Add" : count == 1 ? "Add 1 video" : "Add " + count + " videos", GUILayout.Width(150), GUILayout.Height(24)))
                        {
                            Accept(player);
                            GUIUtility.ExitGUI();
                        }
                    }
                }
            }
        }

        public void Accept(AsoConfig player)
        {
            List<AsoImportedPlaylist> chosen = Chosen();
            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Add videos");
            int group = Undo.GetCurrentGroup();
            List<AsoPlaylistRow> rows = AsoPlaylistEdit.Import(player, Target, chosen);
            Undo.CollapseUndoOperations(group);
            Close();
            Added(rows);
        }
    }
}
