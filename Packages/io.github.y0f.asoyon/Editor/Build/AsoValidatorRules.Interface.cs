// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    public static partial class AsoValidatorRules
    {
        private const string MatchPresets = "m_matchMaterialPreset";
        private const string Fallbacks = "m_fallbackFontAssets";

        private static readonly Dictionary<string, List<string>> TextProblems = new Dictionary<string, List<string>>();
        private static readonly Dictionary<string, Dictionary<string, HashSet<int>>> Alphabets = new Dictionary<string, Dictionary<string, HashSet<int>>>();

        private static void UnknownTexts(AsoValidatorScene scene)
        {
            if (scene.Players.Count == 0) return;
            foreach (string problem in Once(TextProblems, scene.Texts, FindTextProblems)) scene.Error("ASO0050", AsoConfigTab.Advanced, null, null, problem + " Install the package again.");
            foreach (AsoLocalizedText text in scene.Behaviours.OfType<AsoLocalizedText>().Where(text => AsoBakeText.IdOf(text.key) < 0))
            {
                scene.Error("ASO0050", AsoConfigTab.Advanced, null, text, "The text '" + text.name + "' asks for '" + text.key + "', which does not exist.");
            }
        }

        private static List<string> FindTextProblems(string root)
        {
            try
            {
                AsoLocFiles.LoadTable(root, out _, out _, out _);
                HashSet<string> english = new HashSet<string>(AsoLocFiles.ReadLanguage(Path.Combine(root, AsoLocFiles.Reference)).Where(entry => entry.Value != "").Select(entry => entry.Key));
                HashSet<string> used = new HashSet<string>(AsoStr.Keys.Where(key => key != null));
                return used.Where(key => !english.Contains(key)).Select(key => "The English text '" + key + "' is missing.")
                    .Concat(english.Where(key => !used.Contains(key)).Select(key => "The English text '" + key + "' is not known to the player.")).ToList();
            }
            catch (Exception failure) when (failure is IOException || failure is FormatException)
            {
                return new List<string> { "The texts of the controls cannot be read: " + failure.Message + "." };
            }
        }

        // Cached until a file is written, because the inspector checks every second.
        private static T Once<T>(Dictionary<string, T> known, string root, Func<string, T> read)
        {
            string[] files = Directory.Exists(root) ? Directory.GetFiles(root, "*.json", SearchOption.AllDirectories) : new string[0];
            string key = root + "|" + files.Length + "|" + files.Select(file => File.GetLastWriteTimeUtc(file).Ticks).DefaultIfEmpty().Max();
            if (!known.TryGetValue(key, out T value)) known[key] = value = read(root);
            return value;
        }

        private static void LanguageLetters(AsoValidatorScene scene)
        {
            if (scene.Players.Count == 0 || Once(TextProblems, scene.Texts, FindTextProblems).Count > 0) return;
            foreach (AsoConfig config in scene.Players.Select(parts => parts.Config))
            {
                int[] ranges = AsoGlyphs.Ranges(scene.PanelsOf(config).SelectMany(panel => panel.GetComponentsInChildren<TMP_Text>(true)).Select(text => text.font));
                if (ranges.Length == 0) continue;
                string[] poor = Once(Alphabets, scene.Texts, ReadAlphabets).Where(entry => AsoBakeText.Wanted(config.languages, entry.Key) && Missing(entry.Value, ranges).Any()).Select(entry => entry.Key).ToArray();
                if (poor.Length > 0) scene.Warn("ASO0051", AsoConfigTab.Subtitles, config, config, "The font of the controls lacks letters of: " + string.Join(", ", poor) + ". They show as empty boxes. Use the fonts of asoyon or switch these languages off.");
            }
        }

        private static Dictionary<string, HashSet<int>> ReadAlphabets(string root)
        {
            string[][] table = AsoLocFiles.LoadTable(root, out string[] codes, out string[] names, out bool[] draft);
            return Enumerable.Range(0, codes.Length).ToDictionary(row => codes[row], row =>
            {
                HashSet<int> letters = new HashSet<int>();
                foreach (string text in table[row].Append(names[row]).Where(text => text != null))
                {
                    for (int i = 0; i < text.Length; i++) letters.Add(char.IsSurrogatePair(text, i) ? char.ConvertToUtf32(text, i++) : text[i]);
                }
                letters.RemoveWhere(code => code < ' ' || code == 0x200B);
                return letters;
            });
        }

        private static IEnumerable<int> Missing(IEnumerable<int> letters, int[] ranges)
        {
            return letters.Where(code => !Covered(ranges, code)).OrderBy(code => code);
        }

        private static bool Covered(int[] ranges, int code)
        {
            for (int i = 0; i + 1 < ranges.Length; i += 2)
            {
                if (code <= ranges[i + 1]) return code >= ranges[i];
            }
            return false;
        }

        private static void SubtitleLetters(AsoValidatorScene scene)
        {
            foreach (AsoPlayerParts parts in scene.Players.Where(parts => parts.Subtitles != null))
            {
                HashSet<int> letters = new HashSet<int>();
                foreach (AsoPlaylistSubtitle track in AsoBakeContent.InWorld(parts.Config).Where(list => list.entries != null).SelectMany(list => list.entries).SelectMany(Subtitles).Where(track => track.file != null))
                {
                    letters.UnionWith(AsoValidatorSubtitle.Of(track.file).Letters);
                }
                if (letters.Count == 0) continue;
                TMP_Text[] texts = AsoBakeText.SubtitleTexts(parts, scene.ScreensOf(parts.Config), scene.Behaviours.OfType<AsoOverlay>().Where(view => scene.Owner(view, view.player) == parts.Config)).ToArray();
                // No subtitle text with a font means nowhere to show subtitles.
                if (texts.All(text => text.font == null)) continue;
                int[] missing = Missing(letters, AsoGlyphs.Ranges(texts.Select(text => text.font))).ToArray();
                if (missing.Length == 0) continue;
                scene.Error("ASO0052", AsoConfigTab.Subtitles, parts.Config, parts.Config, "The subtitle font lacks " + missing.Length + (missing.Length == 1 ? " letter" : " letters") + " of your subtitles: " + string.Join(" ", missing.Take(50).Select(char.ConvertFromUtf32)) + (missing.Length > 50 ? " ..." : ""),
                    "Make a font", () => AsoValidatorFontWindow.Open(parts.Config, texts, missing));
            }
        }

        private static void Colours(AsoValidatorScene scene)
        {
            foreach (AsoConfig config in scene.Players.Select(parts => parts.Config))
            {
                foreach (string problem in AsoPalette.Problems(AsoPalette.Derive(config.theme)))
                {
                    scene.Warn("ASO0053", AsoConfigTab.Appearance, config, config, problem, "Open Appearance", () => AsoValidatorFixes.Open(config, AsoConfigTab.Appearance));
                }
            }
        }

        private static void TextMaterials(AsoValidatorScene scene)
        {
            if (scene.TextSettings == null || scene.Players.Count == 0) return;
            SerializedObject settings = new SerializedObject(scene.TextSettings);
            if (settings.FindProperty(Fallbacks).arraySize > 0)
            {
                scene.Warn("ASO0055", AsoConfigTab.Subtitles, null, scene.TextSettings, "The TextMesh Pro settings list fallback fonts. VRChat adds its own fonts only when that list is empty, and without them subtitles that visitors add can miss letters.",
                    "Empty the list", () => AsoValidatorFixes.Empty(scene.TextSettings, Fallbacks));
            }
            if (settings.FindProperty(MatchPresets).boolValue) return;
            scene.Warn("ASO0054", AsoConfigTab.Subtitles, null, scene.TextSettings, "'Match Material Presets' is off in the TextMesh Pro settings. Japanese, Chinese, Korean and Thai subtitles then have no outline and are hard to read on a bright picture.",
                "Turn it on", () => AsoValidatorFixes.Set(scene.TextSettings, MatchPresets, true));
        }
    }
}
