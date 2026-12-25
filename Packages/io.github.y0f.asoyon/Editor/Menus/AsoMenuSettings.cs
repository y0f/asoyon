// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    public static class AsoMenuSettings
    {
        public const string MENU = "Tools/asoyon/Settings";
        public const string PAGE = "Preferences/asoyon";

        [MenuItem(MENU, false, 2000)]
        private static void Open()
        {
            SettingsService.OpenUserPreferences(PAGE);
        }

        [SettingsProvider]
        private static SettingsProvider Provider()
        {
            return new SettingsProvider(PAGE, SettingsScope.User)
            {
                label = "asoyon",
                guiHandler = Draw,
                keywords = new[] { "asoyon", "video", "URL", "resolver", "yt-dlp" },
            };
        }

        private static void Draw(string search)
        {
            EditorGUIUtility.labelWidth = 220f;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Editor URL resolver", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("In play mode the Unity backend only plays direct file links. The resolver turns a page URL into one with yt-dlp, as the VRChat client does. These settings are stored for this computer, not in the project.", MessageType.None);

            bool enabled = EditorGUILayout.Toggle("Resolve page URLs in play mode", AsoEditorUrlResolver.Enabled);
            if (enabled != AsoEditorUrlResolver.Enabled) AsoEditorUrlResolver.Enabled = enabled;

            using (new EditorGUI.DisabledScope(!enabled))
            {
                DrawBinary();
            }
            if (!enabled) return;

            string binary = AsoYtDlp.Find();
            if (AsoEditorUrlResolver.Displaced)
                EditorGUILayout.HelpBox("Another script has set the URL resolver of the video player, so asoyon leaves it alone.", MessageType.Info);
            else if (binary.Length == 0)
                EditorGUILayout.HelpBox(AsoYtDlp.CustomPath.Length > 0
                    ? "There is no file at this path. Page URLs are passed on unresolved."
                    : "yt-dlp was not found at " + AsoYtDlp.ClientPath + ". Start the VRChat client once or pick a binary. Page URLs are passed on unresolved.", MessageType.Warning);
            else
                EditorGUILayout.HelpBox("Using " + binary, MessageType.None);
        }

        private static void DrawBinary()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                string before = AsoYtDlp.CustomPath;
                string path = EditorGUILayout.DelayedTextField(new GUIContent("yt-dlp binary", "Empty uses the copy that the VRChat client installs."), before);
                if (GUILayout.Button("Browse...", GUILayout.Width(80f)))
                {
                    string start = before.Length > 0 ? Path.GetDirectoryName(before) : "";
                    string picked = EditorUtility.OpenFilePanel("yt-dlp binary", start, "");
                    if (picked.Length > 0) path = picked;
                }
                if (GUILayout.Button("Default", GUILayout.Width(80f))) path = "";
                if (path != before) AsoYtDlp.CustomPath = path.Trim();
            }
        }
    }
}
