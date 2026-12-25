// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // Each change is one undo step.
    public static class AsoPlaylistEdit
    {
        public static void Change(AsoPlaylist list, string name, Action change)
        {
            Undo.RecordObject(list, name);
            if (list.entries == null) list.entries = new AsoPlaylistEntry[0];
            change();
            EditorUtility.SetDirty(list);
            PrefabUtility.RecordPrefabInstancePropertyModifications(list);
        }

        // at < 0 appends.
        public static List<AsoPlaylistRow> Insert(AsoPlaylist list, int at, IList<AsoPlaylistEntry> entries, string name = "Add videos")
        {
            int count = Count(list);
            if (at < 0 || at > count) at = count;
            Change(list, name, () =>
            {
                List<AsoPlaylistEntry> all = list.entries.ToList();
                all.InsertRange(at, entries);
                list.entries = all.ToArray();
            });
            return Enumerable.Range(at, entries.Count).Select(i => new AsoPlaylistRow(list, i)).ToList();
        }

        public static void Remove(IEnumerable<AsoPlaylistRow> rows, string name = "Remove videos")
        {
            foreach (IGrouping<AsoPlaylist, AsoPlaylistRow> group in rows.GroupBy(row => row.List))
            {
                HashSet<int> gone = new HashSet<int>(group.Select(row => row.Index));
                Change(group.Key, name, () => group.Key.entries = group.Key.entries.Where((entry, i) => !gone.Contains(i)).ToArray());
            }
        }

        // at is an index in target before the move, so a drop directly below the selected rows changes nothing.
        public static List<AsoPlaylistRow> Move(IList<AsoPlaylistRow> rows, AsoPlaylist target, int at)
        {
            if (at < 0 || at > Count(target)) at = Count(target);
            List<AsoPlaylistEntry> moved = rows.Select(row => row.Entry).ToList();
            at -= rows.Count(row => row.List == target && row.Index < at);
            Remove(rows, "Move videos");
            return Insert(target, at, moved, "Move videos");
        }

        public static List<AsoPlaylistRow> Duplicate(IEnumerable<AsoPlaylistRow> rows)
        {
            List<AsoPlaylistRow> added = new List<AsoPlaylistRow>();
            foreach (IGrouping<AsoPlaylist, AsoPlaylistRow> group in rows.GroupBy(row => row.List))
            {
                added.AddRange(Insert(group.Key, group.Max(row => row.Index) + 1, group.OrderBy(row => row.Index).Select(row => Copy(row.Entry)).ToList(), "Duplicate videos"));
            }
            return added;
        }

        // VRCUrl is a class: a shared instance would change in both entries.
        public static AsoPlaylistEntry Copy(AsoPlaylistEntry entry)
        {
            return new AsoPlaylistEntry
            {
                title = entry.title,
                url = Copy(entry.url),
                urlMobile = Copy(entry.urlMobile),
                live = entry.live,
                backend = entry.backend,
                variants = (entry.variants ?? new AsoPlaylistVariant[0]).Select(variant => new AsoPlaylistVariant
                {
                    url = Copy(variant.url),
                    platforms = variant.platforms,
                    backend = variant.backend,
                    maxResolution = variant.maxResolution,
                    lowLatency = variant.lowLatency,
                }).ToArray(),
                subtitles = (entry.subtitles ?? new AsoPlaylistSubtitle[0]).Select(track => new AsoPlaylistSubtitle
                {
                    lang = track.lang,
                    label = track.label,
                    file = track.file,
                    source = track.source,
                    encoding = track.encoding,
                    url = Copy(track.url),
                }).ToArray(),
            };
        }

        private static VRCUrl Copy(VRCUrl url)
        {
            return new VRCUrl(Text(url));
        }

        public static string Text(VRCUrl url)
        {
            return url != null ? url.Get() ?? "" : "";
        }

        public static int Count(AsoPlaylist list)
        {
            return list.entries != null ? list.entries.Length : 0;
        }

        // A script can leave null rows. Unity saves them as empty entries, so they are shown as such.
        public static void FillEmpty(AsoPlaylist list)
        {
            for (int i = 0; i < Count(list); i++)
            {
                if (list.entries[i] == null) list.entries[i] = new AsoPlaylistEntry();
            }
        }

        public static IEnumerable<AsoPlaylistRow> Rows(AsoPlaylist list)
        {
            return Enumerable.Range(0, Count(list)).Select(i => new AsoPlaylistRow(list, i));
        }

        // Videos whose link occurs earlier in the same playlist. The same video in two playlists is allowed.
        public static List<AsoPlaylistRow> Repeats(IEnumerable<AsoPlaylist> lists)
        {
            List<AsoPlaylistRow> repeats = new List<AsoPlaylistRow>();
            foreach (AsoPlaylist list in lists)
            {
                HashSet<string> seen = new HashSet<string>();
                repeats.AddRange(Rows(list).Where(row => Text(row.Entry.url).Trim().Length > 0 && !seen.Add(AsoPlaylistLinks.Key(Text(row.Entry.url)))));
            }
            return repeats;
        }

        public static void Reverse(AsoPlaylist list)
        {
            Change(list, "Reverse playlist", () => Array.Reverse(list.entries));
        }

        // Videos without a title go last and keep their order.
        public static void SortByTitle(AsoPlaylist list)
        {
            Change(list, "Sort playlist", () => list.entries = list.entries.OrderBy(entry => string.IsNullOrWhiteSpace(entry.title)).ThenBy(entry => entry.title, StringComparer.CurrentCultureIgnoreCase).ToArray());
        }

        // Fills only empty titles.
        public static int SetTitles(IEnumerable<AsoPlaylist> lists, IDictionary<string, string> titles)
        {
            int count = 0;
            foreach (AsoPlaylist list in lists)
            {
                List<AsoPlaylistEntry> found = Rows(list).Select(row => row.Entry).Where(entry => string.IsNullOrWhiteSpace(entry.title) && titles.ContainsKey(Text(entry.url))).ToList();
                if (found.Count == 0) continue;
                Change(list, "Fetch titles", () => found.ForEach(entry => entry.title = titles[Text(entry.url)]));
                count += found.Count;
            }
            return count;
        }

        // Fills empty mobile links, or adds a version to each video that does not have it.
        public static int MakeLinks(IEnumerable<AsoPlaylistRow> rows, string template, bool asVersion)
        {
            int count = 0;
            foreach (IGrouping<AsoPlaylist, AsoPlaylistRow> group in rows.GroupBy(row => row.List))
            {
                Change(group.Key, "Make links", () =>
                {
                    foreach (AsoPlaylistEntry entry in group.Select(row => row.Entry))
                    {
                        string url = Text(entry.url);
                        if (url.Length == 0) continue;
                        string made = AsoPlaylistEditor.FillTemplate(template, url);
                        if (asVersion)
                        {
                            if (entry.variants != null && entry.variants.Any(variant => Text(variant.url) == made)) continue;
                            entry.variants = (entry.variants ?? new AsoPlaylistVariant[0]).Append(new AsoPlaylistVariant { url = new VRCUrl(made) }).ToArray();
                        }
                        else
                        {
                            if (Text(entry.urlMobile).Length > 0) continue;
                            entry.urlMobile = new VRCUrl(made);
                        }
                        count++;
                    }
                });
            }
            return count;
        }

        public static AsoPlaylist AddPlaylist(AsoConfig config, string name)
        {
            Object selected = Selection.activeObject;
            AsoPlaylist list = AsoConfigEditor.AddPlaylist(config);
            Selection.activeObject = selected;
            if (name.Length > 0)
            {
                list.playlistName = name;
                string wanted = name.Replace('/', '-');
                // Skipped when the name already fits, because the unique name check would count this object itself.
                if (list.name != wanted) list.name = GameObjectUtility.GetUniqueNameForSibling(list.transform.parent, wanted);
            }
            return list;
        }

        // Unity does not allow reordering prefab objects in an instance, but they can be removed.
        public static bool IsFixed(AsoPlaylist list)
        {
            return PrefabUtility.IsPartOfPrefabInstance(list) && !PrefabUtility.IsAddedGameObjectOverride(list.gameObject);
        }

        public static void RemovePlaylist(AsoPlaylist list)
        {
            Undo.DestroyObjectImmediate(list.gameObject);
        }

        // Moves list before another one, or last when before is null.
        public static void MovePlaylist(AsoPlaylist list, AsoPlaylist before)
        {
            Transform parent = list.transform.parent;
            Undo.RegisterFullObjectHierarchyUndo(parent.gameObject, "Move playlist");
            int from = list.transform.GetSiblingIndex();
            int to = before == null ? parent.childCount - 1 : before.transform.GetSiblingIndex();
            if (before != null && from < to) to--;
            list.transform.SetSiblingIndex(to);
        }

        // Without a target, each playlist becomes a new one.
        public static List<AsoPlaylistRow> Import(AsoConfig config, AsoPlaylist target, IList<AsoImportedPlaylist> playlists)
        {
            List<AsoPlaylistRow> added = new List<AsoPlaylistRow>();
            foreach (AsoImportedPlaylist imported in playlists)
            {
                foreach (KeyValuePair<AsoPlaylistSubtitle, string> pair in imported.SubtitleFiles) ReadSubtitles(pair.Key, pair.Value);
                AsoPlaylist list = target != null ? target : AddPlaylist(config, imported.Name);
                // Copied, so accepting the same result twice does not share entries.
                added.AddRange(Insert(list, -1, imported.Entries.Select(Copy).ToList(), "Import playlists"));
            }
            return added;
        }

        public static void ReadSubtitles(AsoPlaylistSubtitle track, string path)
        {
            if (AsoSubtitleImport.Accepts(path))
            {
                AsoSubtitleImport.Import(track, path);
                return;
            }
            // A UTF-8 copy is a TextAsset already; other subtitle files have to be imported.
            track.file = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            if (track.file == null) AsoSubtitleImport.Import(track, path);
        }
    }
}
