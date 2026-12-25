// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Asoyon.Editor
{
    public class AsoIntegrationWindow : EditorWindow
    {
        // Cached because reading it searches the whole scene.
        private sealed class State
        {
            public bool Installed;
            public List<string> Missing = new List<string>();
            public List<string> Notes = new List<string>();
            public string Failure;
        }

        [SerializeField] private AsoConfig config;
        private Vector2 scroll;
        private AsoConfig[] players;
        private Dictionary<AsoIntegration, State> states;
        private bool shared;

        public static AsoIntegrationWindow Open(AsoConfig player)
        {
            AsoIntegrationWindow window = GetWindow<AsoIntegrationWindow>("Integrations");
            window.minSize = new Vector2(400f, 320f);
            if (player != null) window.config = player;
            window.Refresh();
            return window;
        }

        private void OnEnable()
        {
            ObjectChangeEvents.changesPublished += Changed;
            Undo.undoRedoPerformed += Refresh;
            EditorApplication.playModeStateChanged += PlayMode;
        }

        private void OnDisable()
        {
            ObjectChangeEvents.changesPublished -= Changed;
            Undo.undoRedoPerformed -= Refresh;
            EditorApplication.playModeStateChanged -= PlayMode;
        }

        private void Changed(ref ObjectChangeEventStream stream)
        {
            Refresh();
        }

        private void PlayMode(PlayModeStateChange change)
        {
            Refresh();
        }

        private void OnFocus()
        {
            Refresh();
        }

        private void OnHierarchyChange()
        {
            Refresh();
        }

        private void OnProjectChange()
        {
            Refresh();
        }

        private void Refresh()
        {
            states = null;
            Repaint();
        }

        private void OnGUI()
        {
            // Read only in Layout: Unity needs the same controls in every event of one repaint.
            if (Event.current.type == EventType.Layout && states == null) Read();
            if (states == null) return;
            using (EditorGUILayout.ScrollViewScope view = new EditorGUILayout.ScrollViewScope(scroll))
            {
                scroll = view.scrollPosition;
                using (new EditorGUILayout.VerticalScope(new GUIStyle { padding = new RectOffset(10, 10, 8, 10) }))
                {
                    Draw();
                    AsoGui.Credit();
                }
            }
        }

        private void Read()
        {
            players = Players().ToArray();
            if (!players.Contains(config)) config = players.FirstOrDefault();
            shared = config != null && AsoPlayerTextures.Shared(config);
            states = AsoIntegrationSetup.All.ToDictionary(package => package, package => config != null ? StateOf(package) : new State());
        }

        private State StateOf(AsoIntegration package)
        {
            State state = new State { Installed = package.Installed };
            if (!state.Installed) return state;
            try
            {
                state.Missing = package.Missing(config);
                state.Notes = package.Notes(config);
                if (state.Missing.Count > 0) state.Failure = package.Problem(config);
            }
            catch (AsoForeign.Unsupported failure)
            {
                state.Missing.Clear();
                state.Failure = failure.Message;
            }
            return state;
        }

        // Players of all open scenes, the active scene first.
        public static IEnumerable<AsoConfig> Players()
        {
            Scene active = SceneManager.GetActiveScene();
            return Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).Where(scene => scene.isLoaded)
                .OrderBy(scene => scene == active ? 0 : 1).SelectMany(AsoSceneProcessor.InScene<AsoConfig>);
        }

        private void Draw()
        {
            AsoGui.Title("Set up integrations", "Connects your video player to the lighting and sound packages in this project. You can run it again at any time.");
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                AsoGui.Note("Leave Play mode first. What you change now would be lost when you do.", MessageType.Info);
                return;
            }
            if (players.Length == 0)
            {
                AsoGui.Note("This scene has no asoyon player yet.", MessageType.Info, "Add one", () => Selection.activeGameObject = AsoMenuSetup.Create(AsoMenuSetup.PrefabPath, null));
                return;
            }
            if (config == null)
            {
                Refresh();
                return;
            }
            if (players.Length > 1)
            {
                int picked = EditorGUILayout.Popup(new GUIContent("Player", "AudioLink and LTCGI follow one player at a time"), System.Array.IndexOf(players, config), Names(players));
                if (players[picked] != config)
                {
                    config = players[picked];
                    Refresh();
                    GUIUtility.ExitGUI();
                }
            }

            if (shared)
            {
                AsoGui.Note("Another player in this scene draws into the same textures.", MessageType.Error, "Make own copies", () =>
                {
                    AsoPlayerTextures.MakeOwn(config);
                    Refresh();
                });
            }

            if (!states.Values.Any(state => state.Installed)) AsoGui.Note("None of the four packages is installed. Add them with the VRChat Creator Companion, then come back here.", MessageType.Info);
            foreach (AsoIntegration package in AsoIntegrationSetup.All) Row(package, states[package]);

            EditorGUILayout.Space(10);
            using (new EditorGUI.DisabledScope(states.Values.All(state => state.Missing.Count == 0)))
            {
                if (GUILayout.Button("Set up everything", GUILayout.Height(28)))
                {
                    AsoIntegrationSetup.SetupAll(config);
                    Refresh();
                    GUIUtility.ExitGUI();
                }
            }
        }

        // A popup turns a slash into a submenu and shows equal names once.
        public static GUIContent[] Names(AsoConfig[] players)
        {
            string[] names = System.Array.ConvertAll(players, player => player.name.Replace('/', '\u2215'));
            return names.Select((name, i) => new GUIContent(names.Count(other => other == name) > 1 ? name + " [" + (names.Take(i).Count(other => other == name) + 1) + "]" : name)).ToArray();
        }

        private void Row(AsoIntegration package, State state)
        {
            AsoGui.Section(package.Name, package.Purpose);
            if (!state.Installed)
            {
                AsoGui.Help("Not installed.");
                return;
            }
            if (state.Failure != null) AsoGui.Note(state.Failure, MessageType.Error);
            if (state.Missing.Count > 0) AsoGui.Note(string.Join("\n", state.Missing), MessageType.Warning, "Set up", () =>
            {
                AsoIntegrationSetup.Setup(package, config);
                Refresh();
            });
            foreach (string note in state.Notes) AsoGui.Note(note, MessageType.Info);
            if (state.Failure != null && state.Missing.Count == 0) return;
            if (state.Missing.Count == 0 && state.Notes.Count == 0) Ready();
            package.DrawOptions(config);
        }

        private static void Ready()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(EditorGUIUtility.IconContent("TestPassed"), GUILayout.Width(20), GUILayout.Height(18));
                GUILayout.Label("Connected to this player.");
            }
        }
    }
}
