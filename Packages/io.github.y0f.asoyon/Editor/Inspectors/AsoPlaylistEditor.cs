// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Editor
{
    [CustomEditor(typeof(AsoPlaylist))]
    public class AsoPlaylistEditor : UnityEditor.Editor
    {
        private const float Line = 20f;
        private const float Gap = 4f;
        private const float LiveWidth = 30f;
        private const float BackendWidth = 62f;

        private static readonly string[] ResolutionNames = { "Any", "144p", "240p", "360p", "480p", "720p", "1080p", "1440p", "2160p", "4320p" };

        private readonly HashSet<int> open = new HashSet<int>();
        private readonly Dictionary<string, string> previews = new Dictionary<string, string>();
        private ReorderableList list;
        private string template = "";

        private AsoPlaylist Playlist => (AsoPlaylist)target;

        private void OnEnable()
        {
            list = new ReorderableList(serializedObject, serializedObject.FindProperty("entries"), true, true, true, true)
            {
                drawHeaderCallback = Columns,
                drawElementCallback = Entry,
                elementHeightCallback = Height,
                onAddCallback = Add,
                onReorderCallback = changed => open.Clear(),
                onRemoveCallback = Remove,
            };
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            AsoGui.Title("Playlist", "The videos visitors can pick. Drag a row to change the order; open it for subtitles and other versions.");
            AsoGui.Field(serializedObject, "playlistName", "Name", "Shown in the list of playlists. Empty uses the name of this object");
            if (AsoBakeContent.SwitchedOff(Playlist)) AsoGui.Note("This playlist is " + AsoBakeContent.OffLabel + ".", MessageType.Info);
            EditorGUILayout.Space(4);
            list.DoLayoutList();
            serializedObject.ApplyModifiedProperties();

            Buttons();
            if (AsoGui.Foldout("Asoyon.MobileTemplate", "Make links for Quest and phones")) Template();
            AsoGui.Credit();
        }

        public void Open(int index)
        {
            open.Add(index);
        }

        // Used by the playlist window.
        public float DetailsHeight(int index)
        {
            serializedObject.Update();
            open.Add(index);
            return Height(index) - Line - 2f;
        }

        public void DrawDetails(Rect area, int index)
        {
            serializedObject.Update();
            if (index < list.serializedProperty.arraySize) Details(area, list.serializedProperty.GetArrayElementAtIndex(index), index);
            serializedObject.ApplyModifiedProperties();
        }

        private static float[] Split(Rect rect)
        {
            float flexible = rect.width - LiveWidth - BackendWidth - Gap * 5f - 14f;
            return new[] { flexible * 0.32f, flexible * 0.38f, flexible * 0.30f, LiveWidth, BackendWidth };
        }

        private static void Columns(Rect rect)
        {
            rect.xMin += 14f;
            GUIContent[] names =
            {
                new GUIContent("Title", "Shown to visitors. Empty looks the title up when the video plays"),
                new GUIContent("Link", "The video"),
                new GUIContent("Mobile link", "Optional. Another link for Quest and phones"),
                new GUIContent("Live", "A live stream without an end"),
                new GUIContent("Backend", "Auto is right for almost every link"),
            };
            float[] widths = Split(rect);
            float x = rect.x + 14f;
            for (int i = 0; i < names.Length; i++)
            {
                GUI.Label(new Rect(x, rect.y, widths[i], rect.height), names[i], EditorStyles.miniLabel);
                x += widths[i] + Gap;
            }
        }

        private void Entry(Rect rect, int index, bool active, bool focused)
        {
            SerializedProperty entry = list.serializedProperty.GetArrayElementAtIndex(index);
            rect.y += 1f;
            float[] widths = Split(rect);
            Rect cell = new Rect(rect.x, rect.y, 14f, EditorGUIUtility.singleLineHeight);
            bool expanded = EditorGUI.Foldout(cell, open.Contains(index), GUIContent.none);
            if (expanded) open.Add(index);
            else open.Remove(index);

            cell.x += 14f;
            cell.width = widths[0];
            Text(cell, entry.FindPropertyRelative("title"));
            cell.x += widths[0] + Gap;
            cell.width = widths[1];
            AsoGui.Url(cell, entry.FindPropertyRelative("url"), GUIContent.none);
            cell.x += widths[1] + Gap;
            cell.width = widths[2];
            AsoGui.Url(cell, entry.FindPropertyRelative("urlMobile"), GUIContent.none);
            cell.x += widths[2] + Gap;
            cell.width = widths[3];
            EditorGUI.PropertyField(cell, entry.FindPropertyRelative("live"), GUIContent.none);
            cell.x += widths[3] + Gap;
            cell.width = widths[4];
            EditorGUI.PropertyField(cell, entry.FindPropertyRelative("backend"), GUIContent.none);
            if (expanded) Details(new Rect(rect.x + 14f, rect.y + Line + 2f, rect.width - 14f, rect.height), entry, index);
        }

        private float Height(int index)
        {
            if (!open.Contains(index) || index >= list.serializedProperty.arraySize) return Line + 2f;
            SerializedProperty entry = list.serializedProperty.GetArrayElementAtIndex(index);
            float height = Line * 6f + 14f;
            int variants = entry.FindPropertyRelative("variants").arraySize;
            if (variants > 0) height += Line - 4f + variants * (Line * 2f + 4f);
            SerializedProperty subtitles = entry.FindPropertyRelative("subtitles");
            for (int i = 0; i < subtitles.arraySize; i++) height += TrackHeight(subtitles.GetArrayElementAtIndex(i));
            return height;
        }

        private void Details(Rect area, SerializedProperty entry, int index)
        {
            Rect row = new Rect(area.x, area.y, area.width, EditorGUIUtility.singleLineHeight);
            SerializedProperty subtitles = entry.FindPropertyRelative("subtitles");
            EditorGUI.LabelField(row, "Subtitles", EditorStyles.boldLabel);
            row.y += Line;
            for (int i = 0; i < subtitles.arraySize; i++)
            {
                if (Track(ref row, subtitles, i, index)) return;
            }
            Drop(new Rect(row.x, row.y, row.width - 84f, Line + 8f), index);
            if (GUI.Button(new Rect(row.xMax - 80f, row.y, 80f, Line), new GUIContent("Add link", "Subtitles that viewers download from a web address")))
            {
                subtitles.arraySize++;
                Clear(subtitles.GetArrayElementAtIndex(subtitles.arraySize - 1));
            }
            row.y += Line + 14f;

            SerializedProperty variants = entry.FindPropertyRelative("variants");
            EditorGUI.LabelField(row, new GUIContent("Other versions", "Extra links for some viewers. The version that fits a viewer best plays in place of the link above"), EditorStyles.boldLabel);
            row.y += Line;
            if (variants.arraySize > 0) Conditions(ref row);
            for (int i = 0; i < variants.arraySize; i++)
            {
                if (Variant(ref row, variants, i)) return;
            }
            if (GUI.Button(new Rect(row.x, row.y, 100f, Line), "Add version"))
            {
                variants.arraySize++;
                SerializedProperty added = variants.GetArrayElementAtIndex(variants.arraySize - 1);
                added.FindPropertyRelative("url.url").stringValue = "";
                added.FindPropertyRelative("platforms").intValue = 0;
                added.FindPropertyRelative("backend").intValue = 0;
                added.FindPropertyRelative("maxResolution").intValue = 0;
                added.FindPropertyRelative("lowLatency").boolValue = false;
            }
        }

        private static void Conditions(ref Rect row)
        {
            GUIContent[] names =
            {
                new GUIContent("Device", "Which viewers get this version"),
                new GUIContent("Backend", "Only when the video plays on this backend"),
                new GUIContent("Quality from", "Only for viewers whose highest resolution is this or more"),
            };
            float quarter = (row.width - Gap * 3f) / 4f;
            for (int i = 0; i < names.Length; i++) GUI.Label(new Rect(row.x + i * (quarter + Gap), row.y, quarter, row.height), names[i], EditorStyles.miniLabel);
            row.y += Line - 4f;
        }

        private bool Variant(ref Rect row, SerializedProperty variants, int i)
        {
            SerializedProperty variant = variants.GetArrayElementAtIndex(i);
            AsoGui.Url(new Rect(row.x, row.y, row.width - 28f, row.height), variant.FindPropertyRelative("url"), GUIContent.none);
            if (GUI.Button(new Rect(row.xMax - 24f, row.y, 24f, row.height), Trash("Remove this version")))
            {
                variants.DeleteArrayElementAtIndex(i);
                return true;
            }
            row.y += Line;
            float quarter = (row.width - Gap * 3f) / 4f;
            Rect cell = new Rect(row.x, row.y, quarter, row.height);
            EditorGUI.PropertyField(cell, variant.FindPropertyRelative("platforms"), GUIContent.none);
            cell.x += quarter + Gap;
            EditorGUI.PropertyField(cell, variant.FindPropertyRelative("backend"), GUIContent.none);
            cell.x += quarter + Gap;
            SerializedProperty resolution = variant.FindPropertyRelative("maxResolution");
            int[] values = new[] { 0 }.Concat(AsoBakeContent.Tiers).ToArray();
            resolution.intValue = EditorGUI.IntPopup(cell, resolution.intValue, ResolutionNames, values);
            cell.x += quarter + Gap;
            SerializedProperty low = variant.FindPropertyRelative("lowLatency");
            low.boolValue = EditorGUI.ToggleLeft(cell, new GUIContent("Low latency", "Only for viewers who turned on low latency"), low.boolValue);
            row.y += Line + 4f;
            return false;
        }

        private float TrackHeight(SerializedProperty track)
        {
            return track.FindPropertyRelative("source").objectReferenceValue != null ? Line * 4f + 10f : Line * 2f + 4f;
        }

        private bool Track(ref Rect row, SerializedProperty tracks, int i, int entry)
        {
            SerializedProperty track = tracks.GetArrayElementAtIndex(i);
            float third = (row.width - 28f - Gap) / 3f;
            Hinted(new Rect(row.x, row.y, third, row.height), track.FindPropertyRelative("lang"), "Language, e.g. ja");
            Hinted(new Rect(row.x + third + Gap, row.y, third * 2f - Gap, row.height), track.FindPropertyRelative("label"), "Name in the list, e.g. Japanese (songs)");
            if (GUI.Button(new Rect(row.xMax - 24f, row.y, 24f, row.height), Trash("Remove these subtitles")))
            {
                tracks.DeleteArrayElementAtIndex(i);
                return true;
            }
            row.y += Line;
            UnityEngine.Object source = track.FindPropertyRelative("source").objectReferenceValue;
            if (source == null)
            {
                if (track.FindPropertyRelative("file").objectReferenceValue != null) EditorGUI.PropertyField(row, track.FindPropertyRelative("file"), new GUIContent("File"));
                else AsoGui.Url(row, track.FindPropertyRelative("url"), new GUIContent("Link", "A .srt or .vtt file in UTF-8. Viewers need untrusted URLs unless it is on GitHub Pages, Gist, Pastebin or VRCDN"));
                row.y += Line + 4f;
                return false;
            }

            SerializedProperty encoding = track.FindPropertyRelative("encoding");
            EditorGUI.BeginChangeCheck();
            EditorGUI.PropertyField(new Rect(row.x, row.y, row.width - 84f, row.height), encoding, new GUIContent(source.name, "The encoding of the file. Change it when the text below is garbled"));
            bool changed = EditorGUI.EndChangeCheck();
            if (GUI.Button(new Rect(row.xMax - 80f, row.y, 80f, row.height), new GUIContent("Read again", "Press this after you edited the file")) || changed)
            {
                serializedObject.ApplyModifiedProperties();
                AsoSubtitleImport.Convert(Playlist.entries[entry].subtitles[i]);
                Changed();
                return true;
            }
            row.y += Line;
            Rect preview = new Rect(row.x, row.y, row.width, Line * 2f);
            EditorGUI.HelpBox(preview, Preview(source, (AsoTextEncoding)encoding.intValue), MessageType.None);
            row.y += Line * 2f + 10f;
            return false;
        }

        private string Preview(UnityEngine.Object source, AsoTextEncoding encoding)
        {
            string path = AssetDatabase.GetAssetPath(source);
            string key = path + "|" + encoding;
            if (previews.TryGetValue(key, out string text)) return text;
            string decoded = AsoSubtitleImport.Decode(File.ReadAllBytes(path), encoding, out bool sure);
            text = sure ? AsoSubtitleImport.Preview(decoded, 2) : "This file is not UTF-8. Pick the encoding until this reads well:\n" + AsoSubtitleImport.Preview(decoded, 1);
            previews[key] = text;
            return text;
        }

        private void Drop(Rect area, int entry)
        {
            GUI.Box(area, "Drop .srt or .vtt files here", EditorStyles.helpBox);
            Event current = Event.current;
            if ((current.type != EventType.DragUpdated && current.type != EventType.DragPerform) || !area.Contains(current.mousePosition)) return;
            string[] files = DragAndDrop.paths.Where(AsoSubtitleImport.Accepts).ToArray();
            DragAndDrop.visualMode = files.Length > 0 ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
            if (current.type == EventType.DragPerform && files.Length > 0)
            {
                DragAndDrop.AcceptDrag();
                AddFiles(entry, files);
                GUIUtility.ExitGUI();
            }
            current.Use();
        }

        public void AddFiles(int entry, string[] files)
        {
            serializedObject.ApplyModifiedProperties();
            Undo.RecordObject(Playlist, "Add subtitles");
            foreach (string file in files)
            {
                // Read a known file again with its chosen encoding.
                AsoPlaylistSubtitle known = Array.Find(Playlist.entries[entry].subtitles, item => item.source != null && AssetDatabase.GetAssetPath(item.source) == file.Replace('\\', '/'));
                if (known != null)
                {
                    AsoSubtitleImport.Convert(known);
                    continue;
                }
                AsoPlaylistSubtitle track = new AsoPlaylistSubtitle();
                AsoSubtitleImport.Import(track, file);
                ArrayUtility.Add(ref Playlist.entries[entry].subtitles, track);
            }
            Changed();
        }

        private void Changed()
        {
            previews.Clear();
            EditorUtility.SetDirty(Playlist);
            PrefabUtility.RecordPrefabInstancePropertyModifications(Playlist);
            serializedObject.Update();
        }

        // Unity copies the previous row into a new one, so add an empty video here.
        private void Add(ReorderableList changed)
        {
            serializedObject.ApplyModifiedProperties();
            Undo.RecordObject(Playlist, "Add video");
            if (Playlist.entries == null) Playlist.entries = new AsoPlaylistEntry[0];
            ArrayUtility.Add(ref Playlist.entries, new AsoPlaylistEntry());
            Changed();
            changed.index = Playlist.entries.Length - 1;
        }

        private void Remove(ReorderableList changed)
        {
            open.Clear();
            ReorderableList.defaultBehaviours.DoRemoveButton(changed);
        }

        private void Buttons()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                Command("Import...", "Paste links, or read a YouTube playlist or a file", AsoPlaylistActions.Import, null);
                Command("Fetch titles", "Look up the titles that are empty", AsoPlaylistActions.FetchTitles, "asoyon will contact the sites of these links to read the titles.");
                Command("Check links", "Test whether each link still works", AsoPlaylistActions.CheckLinks, "asoyon will contact the sites of these links to test them.");
            }
        }

        private void Command(string name, string tooltip, Action<AsoPlaylist> action, string warning)
        {
            if (action == null || !GUILayout.Button(new GUIContent(name, tooltip))) return;
            if (warning != null && !EditorUtility.DisplayDialog(name, warning, "Continue", "Cancel")) return;
            action(Playlist);
            Changed();
            GUIUtility.ExitGUI();
        }

        private void Template()
        {
            AsoGui.Help("Fills the empty links of the third column. {url} stands for the link of the row, {encoded} for the same link inside another address.");
            template = EditorGUILayout.TextField(new GUIContent("Template", "For example https://proxy.example/?u={encoded}"), template);
            using (new EditorGUI.DisabledScope(!ValidTemplate(template)))
            {
                if (GUILayout.Button("Generate mobile URLs from template"))
                {
                    Undo.RecordObject(Playlist, "Generate mobile URLs");
                    ApplyTemplate(Playlist, template);
                    Changed();
                }
            }
        }

        public static bool ValidTemplate(string template)
        {
            return template.Contains("{url}") || template.Contains("{encoded}");
        }

        public static string FillTemplate(string template, string url)
        {
            return template.Trim().Replace("{encoded}", Uri.EscapeDataString(url)).Replace("{url}", url);
        }

        public static int ApplyTemplate(AsoPlaylist playlist, string template)
        {
            int filled = 0;
            foreach (AsoPlaylistEntry entry in playlist.entries)
            {
                string url = AsoBakePlayer.Url(entry.url).Get();
                if (url.Length == 0 || AsoBakePlayer.Url(entry.urlMobile).Get().Length > 0) continue;
                entry.urlMobile = new VRCUrl(FillTemplate(template, url));
                filled++;
            }
            return filled;
        }

        private static void Text(Rect rect, SerializedProperty text)
        {
            text.stringValue = EditorGUI.TextField(rect, text.stringValue);
        }

        private static void Hinted(Rect rect, SerializedProperty text, string hint)
        {
            Text(rect, text);
            if (text.stringValue.Length > 0 || Event.current.type != EventType.Repaint) return;
            using (new EditorGUI.DisabledScope(true)) GUI.Label(rect, hint, EditorStyles.miniLabel);
        }

        private static GUIContent Trash(string tooltip)
        {
            return new GUIContent(EditorGUIUtility.IconContent("TreeEditor.Trash").image, tooltip);
        }

        private static void Clear(SerializedProperty track)
        {
            track.FindPropertyRelative("lang").stringValue = "";
            track.FindPropertyRelative("label").stringValue = "";
            track.FindPropertyRelative("file").objectReferenceValue = null;
            track.FindPropertyRelative("source").objectReferenceValue = null;
            track.FindPropertyRelative("encoding").intValue = 0;
            track.FindPropertyRelative("url.url").stringValue = "";
        }
    }
}
