// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Asoyon.Core;
using UnityEditor;
using UnityEngine;
using VRC.SDKBase;

namespace Asoyon.Editor
{
    public static partial class AsoValidatorRules
    {
        public const int ManyTracks = 5000;

        // VRChat's allowlist for text files. Video links have their own list, AsoTrustedHosts.
        public static readonly string[] TextHosts = { "*.github.io", "gist.githubusercontent.com", "pastebin.com", "*.vrcdn.cloud", "*.disbridge.com" };

        private static string[] videoHosts;

        private static void Links(AsoValidatorScene scene)
        {
            foreach (AsoConfig config in scene.Players.Select(parts => parts.Config))
            {
                StartLink(scene, config);
                foreach (AsoPlaylist list in AsoBakeContent.InWorld(config).Where(list => list.entries != null)) PlaylistLinks(scene, config, list);
                Hosts(scene, config);
            }
        }

        // These links load only when the player starts with a link; otherwise the inspector hides them.
        private static void StartLink(AsoValidatorScene scene, AsoConfig config)
        {
            if (config.autoplay != AsoAutoplay.DefaultUrl) return;
            string main = Text(config.defaultUrl), mobile = Text(config.defaultUrlMobile);
            Action open = () => AsoValidatorFixes.Open(config, AsoConfigTab.Playback);
            if (main.Length == 0) scene.Error("ASO0020", AsoConfigTab.Playback, config, config, "The player starts with a link, but the link is empty.", "Open Playback", open);
            if (main.Length > config.maxUrlLength || mobile.Length > config.maxUrlLength) scene.Error("ASO0021", AsoConfigTab.Playback, config, config, "The link the player starts with is longer than " + config.maxUrlLength + " characters.", "Open Playback", open);
            if (Insecure(main) || Insecure(mobile)) scene.Report("ASO0022", InsecureLevel(scene, main, mobile), AsoConfigTab.Playback, config, config, "The link the player starts with begins with http://. " + InsecureAdvice, "Open Playback", open);
        }

        private const string InsecureAdvice = "Quest and phones only play https:// links.";

        private static void PlaylistLinks(AsoValidatorScene scene, AsoConfig config, AsoPlaylist list)
        {
            string name = "the playlist '" + AsoBakeContent.NameOf(list) + "'";
            Entries(scene, "ASO0020", MessageType.Error, config, list, entry => Text(entry.url).Length == 0, which => which + " of " + name + " have no link.", which => which + " of " + name + " has no link.");
            Entries(scene, "ASO0021", MessageType.Error, config, list, entry => TooLong(config, entry), which => which + " of " + name + " have a link that is too long.", which => which + " of " + name + " has a link that is too long.");
            foreach (MessageType level in new[] { MessageType.Error, MessageType.Warning })
            {
                Entries(scene, "ASO0022", level, config, list, entry => InsecureEntry(entry) && InsecureLevel(scene, Text(entry.url), Text(entry.urlMobile)) == level,
                    which => which + " of " + name + " have a link with http://. " + InsecureAdvice, which => which + " of " + name + " has a link with http://. " + InsecureAdvice);
            }
            Entries(scene, "ASO0026", MessageType.Warning, config, list, LiveOnUnity, which => which + " of " + name + " are live streams set to Unity, which cannot play them.", which => which + " of " + name + " is a live stream set to Unity, which cannot play it.",
                "Set to AVPro", () => AsoValidatorFixes.Change(list, () =>
                {
                    foreach (AsoPlaylistEntry entry in list.entries)
                    {
                        if (PairOnUnity(entry)) entry.backend = AsoBackendChoice.AVPro;
                        foreach (AsoPlaylistVariant variant in Variants(entry).Where(variant => OnUnity(variant.url, variant.backend))) variant.backend = AsoBackendChoice.AVPro;
                    }
                }));
        }

        // One finding per playlist and problem, not one per video.
        private static void Entries(AsoValidatorScene scene, string code, MessageType level, AsoConfig config, AsoPlaylist list, Func<AsoPlaylistEntry, bool> wrong, Func<string, string> many, Func<string, string> one, string label = null, Action fix = null)
        {
            int[] rows = Enumerable.Range(0, list.entries.Length).Where(row => wrong(list.entries[row])).ToArray();
            if (rows.Length == 0) return;
            string which = Rows(rows);
            if (fix == null)
            {
                label = "Open video " + (rows[0] + 1);
                fix = () => AsoValidatorFixes.Open(list, rows[0]);
            }
            scene.Report(code, level, AsoConfigTab.Content, config, list, rows.Length == 1 ? one(which) : many(which), label, fix);
        }

        private static string Rows(int[] rows)
        {
            const int shown = 8;
            string numbers = string.Join(", ", rows.Take(shown).Select(row => (row + 1).ToString()));
            return (rows.Length == 1 ? "Video " : "Videos ") + numbers + (rows.Length > shown ? " and " + (rows.Length - shown) + " more" : "");
        }

        private static bool TooLong(AsoConfig config, AsoPlaylistEntry entry)
        {
            return new[] { entry.url, entry.urlMobile }.Concat(Variants(entry).Select(variant => variant.url)).Any(url => Text(url).Length > config.maxUrlLength)
                || Subtitles(entry).Any(track => Text(track.url).Length > config.maxSubtitleUrlLength);
        }

        private static bool InsecureEntry(AsoPlaylistEntry entry)
        {
            return Insecure(Text(entry.url)) || Insecure(Text(entry.urlMobile)) || Variants(entry).Any(variant => Insecure(Text(variant.url))) || Subtitles(entry).Any(track => Insecure(Text(track.url)));
        }

        private static bool Insecure(string url)
        {
            return AsoUrl.Scheme(url) == "http";
        }

        // A phone falls back from one link of the pair to the other, so one secure link is enough.
        private static MessageType InsecureLevel(AsoValidatorScene scene, string main, string mobile)
        {
            bool pair = Insecure(main) || Insecure(mobile);
            return scene.Mobile && pair && AsoUrl.Scheme(main) != "https" && AsoUrl.Scheme(mobile) != "https" ? MessageType.Error : MessageType.Warning;
        }

        private static bool LiveOnUnity(AsoPlaylistEntry entry)
        {
            return PairOnUnity(entry) || Variants(entry).Any(variant => OnUnity(variant.url, variant.backend));
        }

        private static bool PairOnUnity(AsoPlaylistEntry entry)
        {
            return OnUnity(entry.url, entry.backend) || OnUnity(entry.urlMobile, entry.backend);
        }

        private static bool OnUnity(VRCUrl url, AsoBackendChoice backend)
        {
            return backend == AsoBackendChoice.Unity && AsoUrl.IsLiveScheme(Text(url));
        }

        private static void Hosts(AsoValidatorScene scene, AsoConfig config)
        {
            if (videoHosts == null) videoHosts = AsoTrustedHosts.Load();
            AsoPlaylistEntry[] entries = AsoBakeContent.InWorld(config).Where(list => list.entries != null).SelectMany(list => list.entries).ToArray();
            IEnumerable<VRCUrl> videos = entries.SelectMany(entry => new[] { entry.url, entry.urlMobile }.Concat(Variants(entry).Select(variant => variant.url)));
            if (config.autoplay == AsoAutoplay.DefaultUrl) videos = videos.Concat(new[] { config.defaultUrl, config.defaultUrlMobile });
            string[] unknown = Unknown(videos, videoHosts).Concat(Unknown(entries.SelectMany(Subtitles).Select(track => track.url), TextHosts)).Distinct().OrderBy(host => host, StringComparer.Ordinal).ToArray();
            if (unknown.Length == 0) return;
            scene.Warn("ASO0023", AsoConfigTab.Content, config, config, "VRChat does not trust " + string.Join(", ", unknown.Take(6)) + (unknown.Length > 6 ? " and " + (unknown.Length - 6) + " more" : "")
                + ". Viewers need 'Allow Untrusted URLs' in their settings, and for public instances you add the sites to the world's allowed domains.",
                unknown.Length == 1 ? "Copy the site" : "Copy the sites", () => EditorGUIUtility.systemCopyBuffer = string.Join("\n", unknown));
        }

        private static IEnumerable<string> Unknown(IEnumerable<VRCUrl> urls, string[] trusted)
        {
            return urls.Select(url => AsoHost.Host(Text(url))).Where(host => host != null && !AsoHost.InList(host, trusted));
        }

        private static void TrackCount(AsoValidatorScene scene)
        {
            foreach (AsoConfig config in scene.Players.Select(parts => parts.Config))
            {
                int count = AsoBakeContent.InWorld(config).Sum(list => list.entries == null ? 0 : list.entries.Length);
                if (count > ManyTracks) scene.Warn("ASO0024", AsoConfigTab.Content, config, config, "'" + config.name + "' has " + count + " videos in its playlists. More than " + ManyTracks + " makes the world larger and slower to join.");
            }
        }

        private static void SubtitleFiles(AsoValidatorScene scene)
        {
            foreach (AsoConfig config in scene.Players.Select(parts => parts.Config))
            {
                foreach (AsoPlaylist list in AsoBakeContent.InWorld(config).Where(list => list.entries != null))
                {
                    for (int i = 0; i < list.entries.Length; i++)
                    {
                        int row = i;
                        foreach (AsoPlaylistSubtitle track in Subtitles(list.entries[i]))
                        {
                            string problem = Problem(track);
                            if (problem == null) continue;
                            scene.Error("ASO0027", AsoConfigTab.Subtitles, config, list, "The " + (string.IsNullOrWhiteSpace(track.lang) ? "" : track.lang.Trim() + " ") + "subtitles of video " + (row + 1) + " in '" + AsoBakeContent.NameOf(list) + "' " + problem,
                                "Open video " + (row + 1), () => AsoValidatorFixes.Open(list, row));
                        }
                    }
                }
            }
        }

        private static void SubtitleOverlays(AsoValidatorScene scene)
        {
            foreach (AsoConfig config in scene.Players.Select(parts => parts.Config))
            {
                if (!AsoBakeContent.InWorld(config).Where(list => list.entries != null).SelectMany(list => list.entries).SelectMany(Subtitles).Any()) continue;
                foreach (AsoScreen screen in scene.ScreensOf(config).Where(screen => screen.showSubtitles && AsoScreenEditor.LacksOverlay(screen)))
                {
                    scene.Warn("ASO0028", AsoConfigTab.Subtitles, config, screen, "The screen '" + screen.name + "' has no text for subtitles, so the subtitles of your videos do not show on it.",
                        "Add it", () => AsoScreenEditor.AddOverlay(screen));
                }
            }
        }

        private static string Problem(AsoPlaylistSubtitle track)
        {
            if (track.file == null) return Text(track.url).Length > 0 && track.source == null ? null : "have no file. Drop an .srt or .vtt file on them, or remove the line.";
            AsoValidatorSubtitle read = AsoValidatorSubtitle.Of(track.file);
            if (read.Bytes > AsoSubParse.MAX_CHARS) return "are larger than 512 KB. Split the file or remove styling.";
            if (!read.Utf8) return "are not UTF-8 text. Drop the original file on them again to convert it.";
            return read.Cues == 0 ? "have no line that can be read. The file must be .srt or .vtt text with times." : null;
        }

        private static string Text(VRCUrl url)
        {
            return AsoBakePlayer.Url(url).Get() ?? "";
        }

        private static AsoPlaylistVariant[] Variants(AsoPlaylistEntry entry)
        {
            return entry.variants ?? new AsoPlaylistVariant[0];
        }

        private static AsoPlaylistSubtitle[] Subtitles(AsoPlaylistEntry entry)
        {
            return entry.subtitles ?? new AsoPlaylistSubtitle[0];
        }
    }

    // What the player will find in a subtitle file. Cached per file version, because the inspector checks every second.
    public sealed class AsoValidatorSubtitle
    {
        private static readonly Dictionary<string, AsoValidatorSubtitle> Known = new Dictionary<string, AsoValidatorSubtitle>();

        public readonly int Bytes;
        public readonly bool Utf8;
        public readonly int Cues;
        public readonly HashSet<int> Letters = new HashSet<int>();

        private AsoValidatorSubtitle(byte[] bytes)
        {
            Bytes = bytes.Length;
            string text;
            try
            {
                text = new UTF8Encoding(false, true).GetString(bytes);
                Utf8 = text.IndexOf('\uFFFD') < 0;
            }
            catch (DecoderFallbackException)
            {
                return;
            }
            int[] starts = new int[AsoSubParse.MAX_CUES], ends = new int[AsoSubParse.MAX_CUES];
            string[] lines = new string[AsoSubParse.MAX_CUES];
            int[] state = AsoSubParse.Begin(text);
            while (!AsoSubParse.Step(state, text, 1000, starts, ends, lines)) { }
            Cues = AsoSubParse.Count(state);
            for (int i = 0; i < Cues; i++) Collect(lines[i]);
        }

        public static AsoValidatorSubtitle Of(TextAsset file)
        {
            string key = AssetDatabase.GetAssetPath(file) + "|" + AssetDatabase.GetAssetDependencyHash(AssetDatabase.GetAssetPath(file));
            if (!Known.TryGetValue(key, out AsoValidatorSubtitle read)) Known[key] = read = new AsoValidatorSubtitle(file.bytes);
            return read;
        }

        // Must skip the same undrawn characters as AsoSubtitles: joiners and variation selectors.
        private void Collect(string text)
        {
            for (int i = 0; i < text.Length; i++)
            {
                int code = char.IsSurrogatePair(text, i) ? char.ConvertToUtf32(text, i++) : text[i];
                if (code != '\n' && code != 0x200B && code != 0x200C && code != 0x200D && code != 0xFE0E && code != 0xFE0F) Letters.Add(code);
            }
        }
    }
}
