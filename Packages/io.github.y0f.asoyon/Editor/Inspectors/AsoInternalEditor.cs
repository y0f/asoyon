// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using UdonSharp;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    // Inspector for behaviours a creator does not set up. AsoListener is left out so that a creator's own listeners keep Unity's inspector.
    public abstract class AsoInternalEditor : UnityEditor.Editor
    {
        private static readonly Dictionary<Type, string> Purpose = new Dictionary<Type, string>
        {
            { typeof(AsoPlayer), "Keeps the video in step for everyone." },
            { typeof(AsoQueueStore), "Shares the queue with everyone." },
            { typeof(AsoHistoryStore), "Shares the list of played videos." },
            { typeof(AsoBackendUnity), "Plays video files, and is the only backend that works in the editor." },
            { typeof(AsoBackendAVPro), "Plays streams and most sites." },
            { typeof(AsoLoadScheduler), "Spaces out video loads, because VRChat allows one every five seconds. Keep exactly one in the scene." },
            { typeof(AsoOutput), "Puts the picture on the screens." },
            { typeof(AsoAudio), "Controls the speakers and the background music." },
            { typeof(AsoContent), "Holds the playlists." },
            { typeof(AsoTitles), "Looks up the titles of videos." },
            { typeof(AsoSubtitles), "Loads and shows subtitles." },
            { typeof(AsoPrefs), "Remembers each viewer's settings." },
            { typeof(AsoStrings), "Holds the texts of the controls in every language." },
            { typeof(AsoDiagnostics), "Finds out what went wrong when a video does not play." },
            { typeof(AsoUI), "Runs a control panel." },
            { typeof(AsoUIRow), "Shows one row of a list." },
            { typeof(AsoShortcuts), "Keyboard shortcuts for desktop players near a screen. Set a key to None to turn it off." },
            { typeof(AsoOverlay), "Fullscreen on desktop." },
        };

        private static readonly string[][] Keys =
        {
            new[] { "fullscreenKey", "Fullscreen" },
            new[] { "resyncKey", "Resync" },
            new[] { "subtitlesKey", "Subtitles" },
            new[] { "volumeDownKey", "Volume down" },
            new[] { "volumeUpKey", "Volume up" },
            new[] { "muteKey", "Mute" },
        };

        private List<KeyValuePair<string, string>> values;
        private string problem;

        public override void OnInspectorGUI()
        {
            UdonSharpBehaviour behaviour = (UdonSharpBehaviour)target;
            AsoConfig config = behaviour.GetComponentInParent<AsoConfig>(true);
            AsoGui.Title(TitleOf(behaviour.GetType()), Purpose[behaviour.GetType()]);

            if (behaviour is AsoUI) Panel(config);
            if (behaviour is AsoShortcuts) Shortcuts();
            else AsoGui.Help("Managed by asoyon. There is nothing to set here.");

            if (config != null && GUILayout.Button("Open the player settings", GUILayout.Width(180))) Selection.activeObject = config.gameObject;
            if (behaviour is AsoLoadScheduler scheduler)
            {
                if (Application.isPlaying) EditorGUILayout.LabelField("Loads waiting", scheduler.PendingCount.ToString());
            }
            else if (config != null && !Application.isPlaying) Baked(behaviour);
            AsoGui.Credit();
        }

        public static string TitleOf(Type type)
        {
            return ObjectNames.NicifyVariableName(type.Name.Substring("Aso".Length)).Replace("AV Pro", "AVPro");
        }

        // A panel outside the player needs a reference to the player it controls.
        private void Panel(AsoConfig config)
        {
            if (config != null) return;
            serializedObject.Update();
            AsoGui.Field(serializedObject, "player", "Player", "The player this panel controls. Empty means the only one in the scene");
            serializedObject.ApplyModifiedProperties();
        }

        private void Shortcuts()
        {
            serializedObject.Update();
            AsoGui.Section("Keys");
            foreach (string[] key in Keys) AsoGui.Field(serializedObject, key[0], key[1], "");
            serializedObject.ApplyModifiedProperties();
        }

        private void Baked(UdonSharpBehaviour behaviour)
        {
            if (!AsoGui.Foldout("Asoyon.Baked", "Advanced"))
            {
                values = null;
                return;
            }
            if (values == null && Event.current.type == EventType.Layout) Load(behaviour);
            AsoGui.Help("The values this object gets when you build or press Play.");
            if (GUILayout.Button("Refresh", GUILayout.Width(80))) values = null;
            if (values == null) return;
            if (problem != null) AsoGui.Note(problem, MessageType.Error);
            foreach (KeyValuePair<string, string> value in values)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(value.Key, EditorStyles.miniLabel, GUILayout.Width(EditorGUIUtility.labelWidth));
                    GUILayout.Label(value.Value, AsoGui.HelpStyle);
                }
            }
        }

        private void Load(UdonSharpBehaviour behaviour)
        {
            problem = null;
            values = new List<KeyValuePair<string, string>>();
            try
            {
                values = AsoBakePreview.Of(behaviour);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, behaviour);
                problem = exception.Message;
            }
        }

        [CustomEditor(typeof(AsoPlayer))] private sealed class PlayerEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoQueueStore))] private sealed class QueueStoreEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoHistoryStore))] private sealed class HistoryStoreEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoBackendUnity))] private sealed class BackendUnityEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoBackendAVPro))] private sealed class BackendAVProEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoLoadScheduler))] private sealed class LoadSchedulerEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoOutput))] private sealed class OutputEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoAudio))] private sealed class AudioEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoContent))] private sealed class ContentEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoTitles))] private sealed class TitlesEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoSubtitles))] private sealed class SubtitlesEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoPrefs))] private sealed class PrefsEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoStrings))] private sealed class StringsEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoDiagnostics))] private sealed class DiagnosticsEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoUI))] private sealed class UIEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoUIRow))] private sealed class UIRowEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoShortcuts))] private sealed class ShortcutsEditor : AsoInternalEditor { }
        [CustomEditor(typeof(AsoOverlay))] private sealed class OverlayEditor : AsoInternalEditor { }
    }
}
