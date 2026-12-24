// asoyon by y0f (jonathan)
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UdonSharp;
using UnityEngine;

namespace Asoyon.Editor
{
    // Localisation, saved settings, subtitles and title definitions.
    public static class AsoBakeText
    {
        public const string OverlayName = "Subtitle Overlay";

        public static void Bake(AsoPlayerParts parts, AsoSceneLinks.Links links)
        {
            Strings(parts, links);
            Texts(parts, links);
            Subtitles(parts, links);

            AsoConfig config = parts.Config;
            AsoTitleDefs defs = AsoTitleDefs.Load();
            parts.Titles.titlesEnabled = config.automaticTitles;
            parts.Titles.defHost = defs.defHost;
            parts.Titles.defBefore = defs.defBefore;
            parts.Titles.defAfter = defs.defAfter;
            parts.Titles.defMaxChars = defs.defMaxChars;

            // The strings come first: the others read their language when they are told that the settings are back.
            parts.Prefs.scope = config.persistenceScope ?? "";
            parts.Prefs.subscribers = new UdonSharpBehaviour[] { parts.Strings, parts.Player, parts.Subtitles }.Concat(links.Panels).ToArray();
        }

        private static void Strings(AsoPlayerParts parts, AsoSceneLinks.Links links)
        {
            string[][] table = AsoLocFiles.LoadTable(AsoLocFiles.LocalizationPath, out string[] codes, out string[] names, out bool[] draft);
            int[] rows = Enumerable.Range(0, codes.Length).Where(row => Wanted(parts.Config.languages, codes[row])).ToArray();
            AsoStrings strings = parts.Strings;
            strings.table = rows.Select(row => table[row]).ToArray();
            strings.codes = rows.Select(row => codes[row]).ToArray();
            strings.names = rows.Select(row => names[row]).ToArray();
            strings.draft = rows.Select(row => draft[row]).ToArray();
            strings.subscribers = links.Panels.Cast<UdonSharpBehaviour>().Concat(new UdonSharpBehaviour[] { parts.Subtitles, parts.Diagnostics }).ToArray();
        }

        // English is the fallback of every other language, so it cannot be left out.
        public static bool Wanted(AsoLanguages languages, string code)
        {
            int bit = Array.IndexOf(AsoLocFiles.Languages, code);
            return code == AsoLocFiles.Reference || bit < 0 || ((int)languages & (1 << bit)) != 0;
        }

        private static void Texts(AsoPlayerParts parts, AsoSceneLinks.Links links)
        {
            Dictionary<AsoUI, List<AsoLocalizedText>> byPanel = links.Panels.ToDictionary(panel => panel, panel => new List<AsoLocalizedText>());
            foreach (AsoLocalizedText text in links.Texts)
            {
                // A text outside every panel (the debug panel, a subtitle notice) is switched by the first one.
                AsoUI panel = text.GetComponentInParent<AsoUI>(true);
                if (panel == null || !byPanel.ContainsKey(panel)) panel = links.Panels.FirstOrDefault();
                if (panel == null) continue;
                if (text.GetComponent<TMP_Text>() == null)
                {
                    Debug.LogError("[asoyon] AsoLocalizedText on '" + AsoPlayerParts.PathOf(text) + "' needs a TextMeshPro text next to it.", text);
                }
                else if (IdOf(text.key) < 0)
                {
                    Debug.LogError("[asoyon] ASO0050: '" + text.key + "' on '" + AsoPlayerParts.PathOf(text) + "' is not a known text.", text);
                }
                else
                {
                    byPanel[panel].Add(text);
                }
            }
            foreach (KeyValuePair<AsoUI, List<AsoLocalizedText>> entry in byPanel)
            {
                entry.Key.locTargets = entry.Value.Select(text => text.GetComponent<TMP_Text>()).ToArray();
                entry.Key.locKeys = entry.Value.Select(text => IdOf(text.key)).ToArray();
                entry.Key.locArgs = entry.Value.Select(text => text.formatArgument ?? "").ToArray();
            }
        }

        public static int IdOf(string key)
        {
            return string.IsNullOrEmpty(key) ? -1 : Array.IndexOf(AsoStr.Keys, key);
        }

        private static void Subtitles(AsoPlayerParts parts, AsoSceneLinks.Links links)
        {
            foreach (AsoScreen screen in links.Screens)
            {
                Transform overlay = screen.transform.Find(OverlayName);
                if (overlay != null) overlay.gameObject.SetActive(screen.showSubtitles);
            }
            List<TMP_Text> targets = SubtitleTexts(parts, links.Screens, links.Overlays);
            parts.Subtitles.defaultOn = parts.Config.subtitlesDefaultOn;
            parts.Subtitles.targets = targets.ToArray();
            parts.Subtitles.glyphRanges = AsoGlyphs.Ranges(targets.Select(text => text.font));
        }

        // The texts that show the subtitles of a player.
        public static List<TMP_Text> SubtitleTexts(AsoPlayerParts parts, IEnumerable<AsoScreen> screens, IEnumerable<AsoOverlay> views)
        {
            List<Transform> overlays = new List<Transform> { parts.Subtitles.transform };
            overlays.AddRange(screens.Where(screen => screen.showSubtitles).Select(screen => screen.transform.Find(OverlayName)).Where(overlay => overlay != null));
            // The fullscreen picture has a text of its own.
            overlays.AddRange(views.SelectMany(view => view.GetComponentsInChildren<Transform>(true)).Where(item => item.name == OverlayName));
            return overlays.SelectMany(overlay => overlay.GetComponentsInChildren<TMP_Text>(true)).Distinct().ToList();
        }
    }
}
