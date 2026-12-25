// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UdonSharp;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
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

            // Strings must be first: the others read their language when the settings are restored.
            parts.Prefs.scope = config.persistenceScope ?? "";
            parts.Prefs.subscribers = new UdonSharpBehaviour[] { parts.Strings, parts.Player, parts.Subtitles, parts.Diagnostics }.Concat(links.Panels).ToArray();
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
                // A text outside every panel (debug panel, subtitle notice) is updated by the first panel.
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
                if (overlay == null) continue;
                overlay.gameObject.SetActive(screen.showSubtitles);
                if (!screen.readableInMirrors) LeaveMirrored(overlay);
            }
            List<TMP_Text> targets = SubtitleTexts(parts, links.Screens, links.Overlays);
            parts.Subtitles.defaultOn = parts.Config.subtitlesDefaultOn;
            parts.Subtitles.targets = targets.ToArray();
            parts.Subtitles.glyphRanges = AsoGlyphs.Ranges(targets.Select(text => text.font));
        }

        // Through the serialized field, because the setter of TextMeshPro needs project settings that a world may lack.
        private static void LeaveMirrored(Transform overlay)
        {
            foreach (TMP_Text text in overlay.GetComponentsInChildren<TMP_Text>(true))
            {
                SerializedObject data = new SerializedObject(text);
                SerializedProperty material = data.FindProperty("m_sharedMaterial");
                material.objectReferenceValue = AsoScreenShape.WithoutMirrorFlip((Material)material.objectReferenceValue);
                data.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        public static List<TMP_Text> SubtitleTexts(AsoPlayerParts parts, IEnumerable<AsoScreen> screens, IEnumerable<AsoOverlay> views)
        {
            List<Transform> overlays = new List<Transform> { parts.Subtitles.transform };
            overlays.AddRange(screens.Where(screen => screen.showSubtitles).Select(screen => screen.transform.Find(OverlayName)).Where(overlay => overlay != null));
            // The fullscreen overlay has its own text.
            overlays.AddRange(views.SelectMany(view => view.GetComponentsInChildren<Transform>(true)).Where(item => item.name == OverlayName));
            return overlays.SelectMany(overlay => overlay.GetComponentsInChildren<TMP_Text>(true)).Distinct().ToList();
        }
    }
}
