// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Asoyon.Editor
{
    public class AsoValidatorWindow : EditorWindow
    {
        private const double Pause = 0.5;

        private readonly List<AsoFinding> findings = new List<AsoFinding>();
        private BuildTarget platform;
        private BuildTarget active;
        private double next;
        private bool errors = true;
        private bool warnings = true;
        private bool stale = true;
        private Vector2 scroll;

        public IReadOnlyList<AsoFinding> Findings => findings;

        public static AsoValidatorWindow Open()
        {
            return Open(EditorUserBuildSettings.activeBuildTarget);
        }

        public static AsoValidatorWindow Open(BuildTarget target)
        {
            AsoValidatorWindow window = GetWindow<AsoValidatorWindow>("asoyon Check");
            window.minSize = new Vector2(380f, 260f);
            window.platform = target;
            window.active = EditorUserBuildSettings.activeBuildTarget;
            window.Run();
            return window;
        }

        public void Run()
        {
            if (active != EditorUserBuildSettings.activeBuildTarget) platform = active = EditorUserBuildSettings.activeBuildTarget;
            stale = false;
            next = EditorApplication.timeSinceStartup + Pause;
            findings.Clear();
            // In play mode the scene is a baked copy without the authoring components.
            if (!EditorApplication.isPlayingOrWillChangePlaymode) findings.AddRange(AsoValidatorRules.Check(EditorSceneManager.GetActiveScene(), platform));
            Repaint();
        }

        private void OnEnable()
        {
            // A recompile keeps the serialized fields but loses the findings.
            stale = true;
            next = 0.0;
            EditorApplication.hierarchyChanged += Changed;
            ObjectChangeEvents.changesPublished += ObjectsChanged;
            Undo.undoRedoPerformed += Changed;
            EditorApplication.playModeStateChanged += PlayModeChanged;
        }

        private void OnDisable()
        {
            EditorApplication.hierarchyChanged -= Changed;
            ObjectChangeEvents.changesPublished -= ObjectsChanged;
            Undo.undoRedoPerformed -= Changed;
            EditorApplication.playModeStateChanged -= PlayModeChanged;
        }

        private void OnFocus()
        {
            Changed();
        }

        private void OnInspectorUpdate()
        {
            if (stale) Repaint();
        }

        private void ObjectsChanged(ref ObjectChangeEventStream changes)
        {
            Changed();
        }

        private void PlayModeChanged(PlayModeStateChange change)
        {
            Changed();
        }

        private void Changed()
        {
            stale = true;
            Repaint();
        }

        private void OnGUI()
        {
            // Dragging a slider changes something every frame, so runs are rate-limited.
            if (stale && Event.current.type == EventType.Layout && EditorApplication.timeSinceStartup >= next) Run();
            EditorGUILayout.BeginVertical(EditorStyles.inspectorDefaultMargins);
            EditorGUILayout.Space(4);
            AsoGui.Title("Check the scene", "Errors stop a build of your world. Warnings do not, but look at them once.");
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                AsoGui.Note("Leave play mode to check the scene.", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }
            Bar();
            EditorGUILayout.EndVertical();

            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.BeginVertical(EditorStyles.inspectorDefaultMargins);
            AsoFinding[] shown = findings.Where(finding => finding.Severity == MessageType.Error ? errors : warnings).ToArray();
            foreach (AsoFinding finding in shown) Draw(finding);
            if (findings.Count == 0) AsoGui.Note(HasPlayer() ? "All good. The scene is ready to build." : "This scene has no asoyon player. Add one with GameObject > asoyon > Video Player.", MessageType.Info);
            else if (shown.Length == 0) AsoGui.Help("Nothing to show with these filters.");
            AsoGui.Credit();
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndScrollView();
        }

        private static bool HasPlayer()
        {
            return AsoSceneProcessor.InScene<AsoConfig>(EditorSceneManager.GetActiveScene()).Count > 0;
        }

        private void Bar()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                errors = GUILayout.Toggle(errors, Count(MessageType.Error, "error"), EditorStyles.miniButtonLeft, GUILayout.Width(90));
                warnings = GUILayout.Toggle(warnings, Count(MessageType.Warning, "warning"), EditorStyles.miniButtonRight, GUILayout.Width(100));
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Check again", EditorStyles.miniButton, GUILayout.Width(90))) Run();
            }
            AsoGui.Help("Checked for " + (platform == BuildTarget.Android ? "Android (Quest and phones)" : platform == BuildTarget.iOS ? "iOS" : "PC") + ".");
        }

        private string Count(MessageType severity, string noun)
        {
            int count = findings.Count(finding => finding.Severity == severity);
            return count + " " + noun + (count == 1 ? "" : "s");
        }

        private void Draw(AsoFinding finding)
        {
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    string icon = finding.Severity == MessageType.Error ? "console.erroricon" : "console.warnicon";
                    GUILayout.Label(EditorGUIUtility.IconContent(icon), GUILayout.Width(32), GUILayout.Height(32));
                    using (new EditorGUILayout.VerticalScope())
                    {
                        GUILayout.Label(AsoValidatorCodes.Title(finding.Code), Bold);
                        GUILayout.Label(finding.Message, EditorStyles.wordWrappedLabel);
                    }
                }
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(38);
                    if (GUILayout.Button(new GUIContent(finding.Code, "Open the page about this code"), EditorStyles.linkLabel, GUILayout.ExpandWidth(false))) Application.OpenURL(AsoValidatorCodes.Page(finding.Code));
                    GUILayout.FlexibleSpace();
                    if (finding.Target != null && GUILayout.Button(new GUIContent("Select", "Show it in the scene"), GUILayout.Width(70), GUILayout.Height(22))) Select(finding.Target);
                    if (finding.Fix != null && GUILayout.Button(string.IsNullOrEmpty(finding.FixLabel) ? "Fix" : finding.FixLabel, GUILayout.MinWidth(70), GUILayout.Height(22), GUILayout.ExpandWidth(false))) Fix(finding);
                }
            }
            EditorGUILayout.Space(2);
        }

        private static GUIStyle Bold => new GUIStyle(EditorStyles.boldLabel) { wordWrap = true };

        private static void Select(UnityEngine.Object target)
        {
            UnityEngine.Object shown = target is Component component ? component.gameObject : target;
            Selection.activeObject = shown;
            EditorGUIUtility.PingObject(shown);
        }

        private void Fix(AsoFinding finding)
        {
            finding.Fix();
            Changed();
            next = 0.0;
            // The layout of this event does not match the changed scene.
            GUIUtility.ExitGUI();
        }
    }
}
