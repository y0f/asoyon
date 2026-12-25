// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using VRC.SDKBase;

namespace Asoyon.Editor
{
    // Reads and writes the asoyon playlist file, one line per video, so files are easy to compare and edit.
    public static class AsoPlaylistJson
    {
        public const int VERSION = 1;

        private static readonly string[] BackendNames = { "auto", "unity", "avpro" };
        private static readonly AsoBackendChoice[] Backends = { AsoBackendChoice.Auto, AsoBackendChoice.Unity, AsoBackendChoice.AVPro };
        private static readonly string[] PlatformNames = { "pc", "android", "ios" };
        private static readonly AsoPlatforms[] Platforms = { AsoPlatforms.PC, AsoPlatforms.Android, AsoPlatforms.IOS };

        public static string Write(IEnumerable<AsoPlaylist> playlists)
        {
            return Write(playlists.Select(list => new KeyValuePair<string, IEnumerable<AsoPlaylistEntry>>(AsoBakeContent.NameOf(list), list.entries ?? new AsoPlaylistEntry[0])));
        }

        public static string Write(IEnumerable<KeyValuePair<string, IEnumerable<AsoPlaylistEntry>>> playlists)
        {
            StringBuilder json = new StringBuilder("{ \"asoyon\": " + VERSION + ", \"playlists\": [");
            json.Append(string.Join(",", playlists.Select(list => "\n  { \"name\": " + AsoJson.Quote(list.Key) + ", \"entries\": ["
                + string.Join(",", list.Value.Select(entry => "\n    " + Entry(entry))) + " ] }")));
            return json.Append(" ] }\n").ToString();
        }

        private static string Entry(AsoPlaylistEntry entry)
        {
            StringBuilder json = new StringBuilder("{ \"title\": " + AsoJson.Quote(entry.title ?? "") + ", \"url\": " + Url(entry.url) + ", \"urlMobile\": " + Url(entry.urlMobile)
                + ", \"live\": " + Flag(entry.live) + ", \"backend\": " + Backend(entry.backend));
            json.Append(", \"variants\": [").Append(string.Join(",", (entry.variants ?? new AsoPlaylistVariant[0]).Select(variant => " { \"url\": " + Url(variant.url)
                + ", \"platforms\": [" + string.Join(", ", PlatformNames.Where((name, i) => (variant.platforms & Platforms[i]) != 0).Select(AsoJson.Quote)) + "]"
                + ", \"backend\": " + Backend(variant.backend) + ", \"maxResolution\": " + variant.maxResolution + ", \"lowLatency\": " + Flag(variant.lowLatency) + " }"))).Append(" ]");
            json.Append(", \"subtitles\": [").Append(string.Join(",", (entry.subtitles ?? new AsoPlaylistSubtitle[0]).Select(track => " { \"lang\": " + AsoJson.Quote(track.lang ?? "")
                + ", \"label\": " + AsoJson.Quote(track.label ?? "") + ", \"file\": " + AsoJson.Quote(SubtitlePath(track)) + ", \"url\": " + Url(track.url) + " }"))).Append(" ]");
            return json.Append(" }").ToString();
        }

        // The format cannot store an encoding, so a file with an explicit encoding is written as its UTF-8 copy.
        private static string SubtitlePath(AsoPlaylistSubtitle track)
        {
            if (track.source != null && track.encoding == AsoTextEncoding.Auto) return AssetDatabase.GetAssetPath(track.source);
            return track.file != null ? AssetDatabase.GetAssetPath(track.file) : "";
        }

        private static string Url(VRCUrl url)
        {
            return AsoJson.Quote(AsoBakePlayer.Url(url).Get() ?? "");
        }

        private static string Flag(bool value)
        {
            return value ? "true" : "false";
        }

        private static string Backend(AsoBackendChoice backend)
        {
            return AsoJson.Quote(BackendNames[Array.IndexOf(Backends, backend)]);
        }

        public static AsoImportResult ReadFile(string path)
        {
            try
            {
                return Read(File.ReadAllText(path), Path.GetFileName(path), Path.GetDirectoryName(path));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return AsoImportResult.Failed("The file could not be opened: " + e.Message);
            }
        }

        // folder is an extra place to look for subtitle files; empty when the text did not come from a file.
        public static AsoImportResult Read(string json, string source, string folder)
        {
            object root;
            try
            {
                root = AsoJson.Parse(json);
            }
            catch (FormatException e)
            {
                return AsoImportResult.Failed(source + " is not valid JSON, " + e.Message + ". Correct that line or export the file again.");
            }

            AsoImportResult result = new AsoImportResult();
            object version = AsoJson.Get(root, "asoyon");
            if (version == null) return AsoImportResult.Failed(source + " is not a playlist file. Choose one that was made with Export.");
            if (!(version is double) || (double)version > VERSION) return AsoImportResult.Failed(source + " was made by a newer version of asoyon. Update the package and import it again.");
            if (!(AsoJson.Get(root, "playlists") is List<object> lists)) return AsoImportResult.Failed(source + " holds no \"playlists\". Export the file again.");
            foreach (object list in lists) result.Playlists.Add(Playlist(list, folder));

            foreach (AsoImportedPlaylist list in result.Playlists)
            {
                list.Source = source;
                list.NoteEmpty();
            }
            if (result.Playlists.Count == 0) result.Error = source + " holds no playlist.";
            return result;
        }

        private static AsoImportedPlaylist Playlist(object json, string folder)
        {
            AsoImportedPlaylist list = new AsoImportedPlaylist { Name = AsoJson.Text(AsoJson.Get(json, "name")).Trim() };
            foreach (object item in Items(json, "entries"))
            {
                AsoPlaylistEntry entry = list.Add(Text(item, "title"), Text(item, "url"), Text(item, "urlMobile"), ReadBackend(list, item));
                if (entry == null) continue;
                // An export says what the creator chose, also for a link that looks like a stream.
                if (AsoJson.Get(item, "live") is bool live) entry.live = live;
                entry.variants = Items(item, "variants").Where(variant => Text(variant, "url").Length > 0).Select(variant => new AsoPlaylistVariant
                {
                    url = new VRCUrl(Text(variant, "url")),
                    platforms = ReadPlatforms(list, variant),
                    backend = ReadBackend(list, variant),
                    maxResolution = AsoJson.Get(variant, "maxResolution") is double height && height > 0 && height <= 100000 ? (int)height : 0,
                    lowLatency = Is(variant, "lowLatency"),
                }).ToArray();
                entry.subtitles = Items(item, "subtitles").Select(track => Subtitle(list, track, folder)).Where(track => track != null).ToArray();
            }
            return list;
        }

        private static AsoPlaylistSubtitle Subtitle(AsoImportedPlaylist list, object json, string folder)
        {
            AsoPlaylistSubtitle track = new AsoPlaylistSubtitle { lang = Text(json, "lang"), label = Text(json, "label"), url = new VRCUrl(Text(json, "url")) };
            string file = Text(json, "file").Replace('\\', '/');
            string path = FindFile(file, folder);
            if (path.Length > 0) list.SubtitleFiles[track] = path;
            else if (file.Length > 0) list.Notes.Add("The subtitles " + file + " were not found. Put the file next to the playlist file and import again, or drop it on the video afterwards.");
            return path.Length > 0 || track.url.Get().Length > 0 ? track : null;
        }

        // Playlist files are untrusted, so they may only name subtitles in this project or in their own folder.
        private static string FindFile(string file, string folder)
        {
            string extension = Path.GetExtension(file).ToLowerInvariant();
            if (!AsoSubtitleImport.Accepts(file) && extension != ".txt") return "";
            if (file.Contains(":") || file.StartsWith("/", StringComparison.Ordinal) || file.Split('/').Contains("..")) return "";
            if ((file.StartsWith("Assets/", StringComparison.Ordinal) || file.StartsWith("Packages/", StringComparison.Ordinal)) && File.Exists(file)) return file;
            if (string.IsNullOrEmpty(folder)) return "";
            foreach (string candidate in new[] { Path.Combine(folder, file), Path.Combine(folder, Path.GetFileName(file)) })
            {
                if (File.Exists(candidate)) return candidate.Replace('\\', '/');
            }
            return "";
        }

        private static AsoBackendChoice ReadBackend(AsoImportedPlaylist list, object json)
        {
            string name = Text(json, "backend").ToLowerInvariant();
            int index = Array.IndexOf(BackendNames, name);
            if (index < 0 && name.Length > 0) list.Notes.Add("The backend \"" + name + "\" is not known; the video is set to Auto.");
            return index < 0 ? AsoBackendChoice.Auto : Backends[index];
        }

        private static AsoPlatforms ReadPlatforms(AsoImportedPlaylist list, object json)
        {
            AsoPlatforms platforms = AsoPlatforms.Any;
            foreach (object item in Items(json, "platforms"))
            {
                int index = Array.IndexOf(PlatformNames, AsoJson.Text(item).ToLowerInvariant());
                if (index >= 0) platforms |= Platforms[index];
                else list.Notes.Add("The device \"" + AsoJson.Text(item) + "\" is not known and was left out. Use pc, android or ios.");
            }
            return platforms;
        }

        private static List<object> Items(object json, string key)
        {
            return AsoJson.Get(json, key) as List<object> ?? new List<object>();
        }

        private static string Text(object json, string key)
        {
            return AsoJson.Text(AsoJson.Get(json, key)).Trim();
        }

        private static bool Is(object json, string key)
        {
            return AsoJson.Get(json, key) is bool value && value;
        }
    }
}
