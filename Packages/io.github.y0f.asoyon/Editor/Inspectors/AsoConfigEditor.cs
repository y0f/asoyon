// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using Asoyon.Core;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    [CustomEditor(typeof(AsoConfig))]
    public class AsoConfigEditor : UnityEditor.Editor
    {
        private const string TabKey = "Asoyon.ConfigTab";
        private const int TabColumns = 3;
        // Shown above the tabs, because nothing plays without a scheduler.
        private const string Scheduler = "ASO0005";

        private static readonly string[] TabNames = Enum.GetNames(typeof(AsoConfigTab));
        private static readonly string[] ResolutionNames = { "144p", "240p", "360p", "480p", "720p", "1080p", "1440p", "2160p (4K)", "4320p (8K)" };

        private static readonly string[] ActionNames =
        {
            "Play a link", "Play from the queue", "Play from a playlist", "Add to the queue", "Remove own queue entry", "Remove any queue entry",
            "Reorder the queue", "Clear the queue", "Play and pause", "Seek", "Change speed", "Set an A-B loop", "Next and previous", "Stop",
            "Change repeat", "Change shuffle", "Change 3D and 360", "Choose the backend", "Add subtitles", "Change the title",
            "Lock and unlock", "Give someone control", "Reload for everyone", "Check who can see it",
        };

        private static readonly string[] LanguageNames =
        {
            "English", "Japanese", "Korean", "Chinese (Simplified)", "Chinese (Traditional)", "Spanish", "French", "German", "Italian", "Portuguese",
            "Portuguese (Brazil)", "Russian", "Polish", "Dutch", "Ukrainian", "Turkish", "Thai", "Indonesian", "Vietnamese",
        };

        private const string BuiltInAssets = "Resources/unity_builtin_extra";

        private static string version;

        private readonly List<AsoFinding> findings = new List<AsoFinding>();
        private double nextCheck;

        private AsoConfig Config => (AsoConfig)target;

        public static AsoConfigTab Tab
        {
            get => (AsoConfigTab)Mathf.Clamp(SessionState.GetInt(TabKey, 0), 0, TabNames.Length - 1);
            set => SessionState.SetInt(TabKey, (int)value);
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            Refresh();
            Banner();
            int tab = GUILayout.SelectionGrid((int)Tab, TabLabels(), TabColumns, EditorStyles.miniButton);
            if (tab != (int)Tab)
            {
                Tab = (AsoConfigTab)tab;
                GUI.FocusControl(null);
            }
            EditorGUILayout.Space(6);
            foreach (AsoFinding finding in findings.Where(finding => finding.Tab == Tab && finding.Code != Scheduler).ToArray()) Show(finding);

            switch (Tab)
            {
                case AsoConfigTab.Playback: Playback(); break;
                case AsoConfigTab.Content: Content(); break;
                case AsoConfigTab.Screens: Screens(); break;
                case AsoConfigTab.Audio: Audio(); break;
                case AsoConfigTab.Permissions: Permissions(); break;
                case AsoConfigTab.Subtitles: Subtitles(); break;
                case AsoConfigTab.Integrations: Integrations(); break;
                case AsoConfigTab.Appearance: Appearance(); break;
                default: Advanced(); break;
            }
            serializedObject.ApplyModifiedProperties();
            AsoGui.Credit();
        }

        // The rules walk the whole scene, so run them once a second instead of every repaint.
        private void Refresh()
        {
            if (Event.current.type != EventType.Layout || EditorApplication.timeSinceStartup < nextCheck) return;
            nextCheck = EditorApplication.timeSinceStartup + 1.0;
            findings.Clear();
            if (InScene) findings.AddRange(AsoValidator.Of(Config));
        }

        private bool InScene => Config.gameObject.scene.IsValid() && !EditorUtility.IsPersistent(Config) && UnityEditor.SceneManagement.PrefabStageUtility.GetPrefabStage(Config.gameObject) == null;

        private GUIContent[] TabLabels()
        {
            GUIContent[] labels = new GUIContent[TabNames.Length];
            for (int i = 0; i < labels.Length; i++)
            {
                int count = findings.Count(finding => (int)finding.Tab == i && finding.Code != Scheduler);
                labels[i] = new GUIContent(count > 0 ? TabNames[i] + " (" + count + ")" : TabNames[i], count > 0 ? count + " to look at" : "");
            }
            return labels;
        }

        private void Show(AsoFinding finding)
        {
            string message = finding.Message + " (" + finding.Code + ")";
            if (finding.Fix != null) AsoGui.Note(message, finding.Severity, string.IsNullOrEmpty(finding.FixLabel) ? "Fix" : finding.FixLabel, () =>
            {
                serializedObject.ApplyModifiedProperties();
                nextCheck = 0.0;
                finding.Fix();
            });
            else if (finding.Target != null) AsoGui.Note(message, finding.Severity, "Select", () => Selection.activeObject = finding.Target);
            else AsoGui.Note(message, finding.Severity);
        }

        private void Banner()
        {
            if (version == null) version = AsoAssets.Version;
            AsoGui.Title("asoyon " + version, "Set up the player here. The rest of its objects need no changes.");
            if (!InScene) return;

            AsoFinding scheduler = findings.FirstOrDefault(finding => finding.Code == Scheduler);
            if (scheduler != null) Show(scheduler);

            string[] found = AsoIntegrationSetup.All.Where(package => package.Installed).Select(package => package.Name).ToArray();
            AsoGui.Help((scheduler == null ? "Load scheduler: ready. " : "") + (found.Length > 0 ? "Found: " + string.Join(", ", found) + "." : "No lighting or sound packages found."));
        }

        private void Field(string path, string label, string tooltip)
        {
            AsoGui.Field(serializedObject, path, label, tooltip);
        }

        private void Playback()
        {
            AsoGui.Section("When the world opens", "What the first visitor of an instance sees.");
            Field("autoplay", "Start with", "Nothing, one video, or a playlist");
            AsoAutoplay autoplay = (AsoAutoplay)serializedObject.FindProperty("autoplay").intValue;
            if (autoplay == AsoAutoplay.DefaultUrl)
            {
                AsoGui.Url(serializedObject, "defaultUrl", "Video link", "A YouTube, Twitch, VRCDN or direct link");
                AsoGui.Url(serializedObject, "defaultUrlMobile", "Link for Quest and phones", "Optional. Used on Android and iOS in place of the first link");
            }
            if (autoplay == AsoAutoplay.Playlist) PlaylistChoice();
            Field("defaultRepeat", "Repeat", "None stops at the end, One repeats the video, All starts the list, the queue or a single video again");
            Field("defaultShuffle", "Shuffle", "Play playlists in random order");

            Field("viewerWait", "Wait for slower viewers (seconds)", "Once a video is ready, it waits up to this long for people who are still loading it. 0 starts it at once");

            AsoGui.Section("Queue");
            Field("queueCap", "Videos in the queue", "The most videos that can wait");
            int entries = Mathf.Max(serializedObject.FindProperty("queueByteBudget").intValue / 200, 1);
            if (entries < serializedObject.FindProperty("queueCap").intValue) AsoGui.Help("About " + entries + " typical links fit in the size limit under Advanced, so the queue is full before it reaches this number.");
            Field("queuePerPlayerLimit", "Per person", "The most videos one person can have waiting. 0 means no limit");
            Field("queueRemoveOnLeave", "Remove when someone leaves", "Take a person's waiting videos out of the queue when they leave");
            Field("historyCap", "Videos in the history", "How many played videos the history list keeps");

            AsoGui.Section("Quality", "Viewers can change this for themselves.");
            AsoGui.Choice(serializedObject, "defaultMaxResolution", "Highest resolution on PC", "The player asks for the best version up to this size", ResolutionNames, AsoBakeContent.Tiers);
            AsoGui.Choice(serializedObject, "defaultMaxResolutionMobile", "On Quest and phones", "720p is a safe choice for Quest", ResolutionNames, AsoBakeContent.Tiers);

            AsoGui.Section("Video backend", "VRChat has two. AVPro plays streams and most sites. Unity handles plain video files and is the only one that works in the editor.");
            Field("defaultBackend", "Backend", "Auto picks the right one for each link");
            Field("preferUnityForFiles", "Unity for video files", "With Auto, play .mp4 and .webm links on the Unity backend");
            Field("defaultLowLatency", "Low latency streams", "Less delay for live streams, but they stop sooner on a bad connection");

            AsoGui.Section("Speed");
            Field("speedMin", "Slowest", "The lowest speed viewers can pick");
            Field("speedMax", "Fastest", "The highest speed viewers can pick");
            if (Config.speedMin > Config.speedMax) AsoGui.Note("The slowest speed is above the fastest one.", MessageType.Error);
            else if (Config.speedMin > 1f || Config.speedMax < 1f) AsoGui.Note("Normal speed, 1, is not between these two.", MessageType.Warning);
        }

        private void PlaylistChoice()
        {
            AsoPlaylist[] lists = AsoBakeContent.Playlists(Config);
            if (lists.Length == 0)
            {
                AsoGui.Note("This player has no playlist yet.", MessageType.Warning, "Add one", () => AddPlaylist(Config));
                return;
            }
            SerializedProperty chosen = serializedObject.FindProperty("autoplayPlaylist");
            int current = Array.IndexOf(lists, chosen.objectReferenceValue as AsoPlaylist);
            GUIContent[] names = lists.Select(list => new GUIContent(AsoBakeContent.NameOf(list) + (AsoBakeContent.SwitchedOff(list) ? " (switched off)" : ""))).ToArray();
            int picked = EditorGUILayout.Popup(new GUIContent("Playlist", "The playlist that starts"), current, names);
            if (picked != current && picked >= 0) chosen.objectReferenceValue = lists[picked];
            AsoPlaylist start = chosen.objectReferenceValue as AsoPlaylist;
            if (start == null) AsoGui.Note("Pick the playlist that should start.", MessageType.Warning);
            else if (AsoBakeContent.SwitchedOff(start)) AsoGui.Note("This playlist is switched off, so nothing starts.", MessageType.Warning, "Switch it on", () => AsoValidatorFixes.Activate(start.transform));
        }

        public static AsoPlaylist AddPlaylist(AsoConfig config)
        {
            Transform parent = config.transform.Find("Content");
            GameObject child = new GameObject(GameObjectUtility.GetUniqueNameForSibling(parent, "Playlist"));
            Undo.RegisterCreatedObjectUndo(child, "Add playlist");
            Undo.SetTransformParent(child.transform, parent, "Add playlist");
            child.transform.localPosition = Vector3.zero;
            AsoPlaylist list = Undo.AddComponent<AsoPlaylist>(child);
            list.playlistName = child.name;
            Selection.activeObject = child;
            return list;
        }

        private void Content()
        {
            AsoGui.Section("Playlists", "Each playlist is an object under Content. Select one to edit its videos.");
            AsoPlaylist[] lists = AsoBakeContent.Playlists(Config);
            foreach (AsoPlaylist list in lists) AsoGui.ObjectRow(list, AsoBakeContent.NameOf(list) + ", " + Count(list.entries == null ? 0 : list.entries.Length, "video") + (AsoBakeContent.SwitchedOff(list) ? ", " + AsoBakeContent.OffLabel : ""));
            if (lists.Length == 0) AsoGui.Help("No playlists yet. Visitors can still enter their own links.");
            if (GUILayout.Button("Add playlist", GUILayout.Width(120)))
            {
                AddPlaylist(Config);
                GUIUtility.ExitGUI();
            }

            AsoGui.Section("Titles");
            Field("automaticTitles", "Look up titles", "Shows the name of a video that someone enters by link. It works for people who allow untrusted URLs in VRChat");

            AsoGui.Section("Links");
            Field("showLink", "Show the video link", "Viewers on desktop can copy the link of what plays from the settings. Turn it off to keep the links of your playlists out of sight");
        }

        private void Screens()
        {
            AsoGui.Section("Screens", "Any object with a mesh can be a screen: add the component Aso Screen to it.");
            AsoScreen[] screens = Linked<AsoScreen>(screen => screen.config);
            foreach (AsoScreen screen in screens) AsoGui.ObjectRow(screen, screen.mode == AsoScreenMode.Direct ? "sharpest picture" : "uses the shared texture");
            if (screens.Length == 0) AsoGui.Help("No screen yet. The player will only be heard.");
            Renderer added = (Renderer)EditorGUILayout.ObjectField(new GUIContent("Add a screen", "Drop an object here to show the video on it"), null, typeof(Renderer), true);
            if (added != null) AddScreen(Config, added);

            Field("defaultFit", "Fit", "Contain shows the whole picture with bars, Cover fills the screen and cuts the edges, Stretch distorts");
            Field("giInterval", "Light update (seconds)", "For screens with realtime light. Longer costs less");

            AsoGui.Section("Shared video texture", "Lighting, mirrors, other shaders and screens in Output Texture mode read this texture.");
            Field("outputAspect", "Shape", "Auto takes the shape of the first screen that uses the texture");
            if (Config.outputAspect == AsoOutputAspect.Custom) Field("outputAspectCustom", "Width divided by height", "1.78 is 16:9, 2.33 is 21:9");
            Field("outputMipmaps", "Mipmaps", "Needed by LTCGI and Light Volumes. Auto turns them on when one of them uses the texture");
            Field("matchVideoResolution", "Follow the video size", "Give the texture the size of each video. Off keeps it at 1080 lines");
            Field("outputAlwaysLive", "Always update", "Off draws the texture only while the scene, a script or fullscreen reads it. Turn it on when something added at runtime shows a still picture");
            Textures();
            Field("publishGlobals", "Share with avatars", "Sets _Udon_VideoTex, which many avatars and shaders read. Only one player in a scene should do this");
            if (Config.publishGlobals) Field("publishGlobalsMobile", "Also on Quest and phones", "Avatars cannot read it there, and it costs performance. It is on by itself when a shader in the scene reads _Udon_VideoTex");

            if (AsoGui.Foldout("Asoyon.StateTextures", "Pictures for waiting and errors"))
            {
                AsoGui.Help("Empty uses the picture of the package.");
                string[] names = { "Standby", "Loading", "Error", "Needs untrusted URLs", "Rate limited", "Audio only" };
                SerializedProperty textures = serializedObject.FindProperty("stateTextures");
                if (textures.arraySize < names.Length) textures.arraySize = names.Length;
                for (int i = 0; i < names.Length; i++) EditorGUILayout.PropertyField(textures.GetArrayElementAtIndex(i), new GUIContent(names[i]));
            }
            if (AsoGui.Foldout("Asoyon.Textures", "Render textures"))
            {
                AsoGui.Help("Empty uses the textures of the package.");
                Field("outputTexture", "Output", "The shared video texture");
                Field("globalTexture", "Global", "What _Udon_VideoTex shows");
                Field("rawTexture", "Raw", "Unchanged picture, for DMX over video");
            }
        }

        private void Textures()
        {
            if (!InScene) return;
            Vector2Int size = AsoPlayerTextures.WantedSize(Config);
            AsoGui.Help("Size: " + size.x + " x " + size.y + ".");
        }

        public static AsoScreen AddScreen(AsoConfig config, Renderer renderer)
        {
            AsoScreen screen = renderer.GetComponent<AsoScreen>();
            if (screen == null) screen = Undo.AddComponent<AsoScreen>(renderer.gameObject);
            else Undo.RecordObject(screen, "Add screen");
            screen.config = config;
            Material material = renderer.sharedMaterials.ElementAtOrDefault(screen.materialIndex);
            // A new Unity object comes with a lit default material, which nobody chose for a video.
            bool untouched = material != null && AssetDatabase.GetAssetPath(material) == BuiltInAssets;
            bool own = material == null || untouched || material.shader.name.StartsWith("asoyon/Screen", StringComparison.Ordinal);
            screen.mode = own ? AsoScreenMode.Direct : AsoScreenMode.OutputTexture;
            if (untouched) AsoScreenEditor.Assign(screen, AsoScreenShape.MaterialFor(screen, null));
            else AsoScreenEditor.Dress(screen);
            if (screen.showSubtitles && AsoScreenEditor.LacksOverlay(screen)) AsoScreenEditor.AddOverlay(screen);
            EditorUtility.SetDirty(screen);
            return screen;
        }

        private void Audio()
        {
            AsoGui.Section("Volume", "Viewers set their own volume. This is where it starts.");
            Field("defaultVolume", "Volume", "0 is silent, 1 is full");
            Field("defaultSpatialAudio", "3D sound", "On: the sound comes from the speakers and is louder nearby. Off: the same everywhere");

            AsoGui.Section("Speakers", "Any object with an Audio Source can be a speaker: add the component Aso Speaker to it.");
            AsoSpeaker[] speakers = Linked<AsoSpeaker>(speaker => speaker.config);
            foreach (AsoSpeaker speaker in speakers) AsoGui.ObjectRow(speaker, AsoSpeakerEditor.Describe(speaker));
            AudioSource added = (AudioSource)EditorGUILayout.ObjectField(new GUIContent("Add a speaker", "Drop an audio source here"), null, typeof(AudioSource), true);
            if (added != null) AddSpeaker(Config, added);

            AsoGui.Section("Background music", "Fades out while a video plays and comes back afterwards.");
            Field("bgmSources", "Music", "The audio sources that play your music");
            Field("bgmFadeSeconds", "Fade (seconds)", "How long the music takes to fade");
            Field("bgmResumeDelay", "Returns after (seconds)", "Silence before the music returns");

            AsoGui.Section("AudioLink");
            Field("muteAudioLinkDuringSilence", "Rest when nothing plays", "Keeps lights from reacting to noise between videos");
        }

        public static AsoSpeaker AddSpeaker(AsoConfig config, AudioSource source)
        {
            AsoSpeaker speaker = source.GetComponent<AsoSpeaker>();
            if (speaker == null) speaker = Undo.AddComponent<AsoSpeaker>(source.gameObject);
            else Undo.RecordObject(speaker, "Add speaker");
            speaker.config = config;
            EditorUtility.SetDirty(speaker);
            return speaker;
        }

        private void Permissions()
        {
            AsoGui.Section("Lock", "While the player is locked, only trusted people control it. Unlocked, everyone can.");
            Field("defaultLocked", "Locked at the start", "The player is locked when an instance opens");
            Field("lockTier", "Who can lock and unlock", "People at this level and above. They keep control while the player is locked");
            Field("lockedAllowsEnqueue", "Others can still queue", "Everyone may add videos to the queue while the player is locked");
            AsoGui.Help("Levels, from low to high: Everyone, Granted (someone gave them control), Master, Instance Owner, Allowlist.");

            AsoGui.Section("Trusted people");
            Field("masterCounts", "Instance master", "The person who has been in the instance longest");
            Field("instanceOwnerCounts", "Instance owner", "The person who opened the instance. Public and group instances have none");
            Field("allowlistNames", "Allowlist", "VRChat display names, exactly as shown in game. They always have full control");
            Field("grantTier", "Who can give control", "People at this level can hand control to others in the instance. Below the level that can unlock, that control ends when the player is locked");
            Field("rollCallTier", "Who can check viewers", "People at this level can ask every viewer whether the video plays for them");
            Field("transferRule", "Host change", "Open lets another viewer take over as host at any time. Strict only when the host has left or is away");

            AsoGui.Section("Allowed links");
            Field("domainFilterMode", "Filter", "Off accepts every link. Allow List accepts only the sites below, Block List refuses them");
            if (Config.domainFilterMode != AsoDomainFilter.Off) Domains();

            if (AsoGui.Foldout("Asoyon.Actions", "Every action"))
            {
                AsoGui.Help("Auto follows the settings above.");
                Actions();
            }
        }

        private void Domains()
        {
            Field("domainList", "Sites", "For example youtube.com, or *.youtube.com to include every name below it");
            AsoGui.Help("The filter sees the link that was entered, not where it leads. A short link or a redirect on an allowed site can still open something else.");
        }

        private void Actions()
        {
            int[] unlocked = AsoBakePlayer.Tiers(Config, AsoBakePlayer.Ints(Config));
            float width = Mathf.Max((EditorGUIUtility.currentViewWidth - 178f) / 2f, 70f);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("", GUILayout.Width(146));
                GUILayout.Label("Unlocked", EditorStyles.miniBoldLabel, GUILayout.Width(width));
                GUILayout.Label("Locked", EditorStyles.miniBoldLabel, GUILayout.Width(width));
            }
            for (int action = 0; action < AsoK.ACT_COUNT; action++)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(ActionNames[action], GUILayout.Width(146));
                    Cell("actionTiersUnlocked", action, unlocked[action], width);
                    Cell("actionTiersLocked", action, unlocked[AsoK.ACT_COUNT + action], width);
                }
            }
        }

        private void Cell(string row, int action, int resolved, float width)
        {
            SerializedProperty tiers = serializedObject.FindProperty(row);
            while (tiers.arraySize <= action)
            {
                tiers.arraySize++;
                tiers.GetArrayElementAtIndex(tiers.arraySize - 1).intValue = (int)AsoActionTier.Default;
            }
            SerializedProperty cell = tiers.GetArrayElementAtIndex(action);
            string byDefault = ObjectNames.NicifyVariableName(((AsoActionTier)(cell.intValue < 0 ? resolved : 0)).ToString());
            GUIContent[] names = Enum.GetNames(typeof(AsoActionTier)).Select(name => new GUIContent(ObjectNames.NicifyVariableName(name))).ToArray();
            int[] values = Enum.GetValues(typeof(AsoActionTier)).Cast<int>().ToArray();
            if (cell.intValue < 0) names[Array.IndexOf(values, -1)] = new GUIContent(byDefault + " (auto)");
            Rect rect = EditorGUILayout.GetControlRect(GUILayout.Width(width));
            EditorGUI.IntPopup(rect, cell, names, values, GUIContent.none);
        }

        private void Subtitles()
        {
            AsoGui.Section("Subtitles", "Add .srt or .vtt files to the videos of a playlist. Viewers can also bring their own link to a subtitle file.");
            Field("subtitlesDefaultOn", "On from the start", "Viewers can switch subtitles on and off for themselves");
            foreach (AsoScreen screen in Linked<AsoScreen>(screen => screen.config))
            {
                bool overlay = screen.transform.Find(AsoBakeText.OverlayName) != null;
                AsoGui.ObjectRow(screen, !screen.showSubtitles ? "subtitles off" : overlay ? "shows subtitles" : "has no subtitle text");
            }

            AsoGui.Section("Languages of the controls", "The player starts in the language of the viewer's VRChat. English is always included.");
            SerializedProperty languages = serializedObject.FindProperty("languages");
            int flags = languages.intValue;
            for (int i = 1; i < LanguageNames.Length; i += 2)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    for (int k = i; k < Mathf.Min(i + 2, LanguageNames.Length); k++)
                    {
                        bool on = EditorGUILayout.ToggleLeft(LanguageNames[k], (flags & (1 << k)) != 0, GUILayout.MinWidth(60));
                        flags = on ? flags | (1 << k) : flags & ~(1 << k);
                    }
                }
            }
            flags |= (int)AsoLanguages.English;
            if (flags != languages.intValue) languages.intValue = flags;
        }

        private void Integrations()
        {
            AsoGui.Section("Works with", "asoyon finds these packages by itself. Set Up connects them to this player.");
            foreach (AsoIntegration package in AsoIntegrationSetup.All)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(package.Name, EditorStyles.boldLabel, GUILayout.Width(130));
                    GUILayout.Label((package.Installed ? "Installed. " : "Not installed. ") + package.Purpose, AsoGui.HelpStyle);
                }
            }
            using (new EditorGUI.DisabledScope(!AsoIntegrationSetup.All.Any(package => package.Installed)))
            {
                if (GUILayout.Button("Set up", GUILayout.Width(120))) AsoIntegrationWindow.Open(Config);
            }

            AsoGui.Section("Your own scripts", "UdonSharp behaviours that react to the player. Listeners under the player are found by themselves. Add hooks and link filters here.");
            Field("listeners", "Listeners", "Extend AsoListener: told when something happens, such as a new video");
            Field("hooks", "Hooks", "Extend AsoHook: asked before an action, and can stop it");
            Field("urlFilters", "Link filters", "Extend AsoUrlFilter: decide whether a link may play");
        }

        private void Appearance()
        {
            AsoGui.Section("Colours of the controls", "Start from one of these or pick three. The other tones follow from them.");
            EditorGUILayout.BeginHorizontal();
            Preset("Grayish black", AsoPalette.Black);
            Preset("Light", AsoPalette.Light);
            Preset("Pink", AsoPalette.Pink);
            Preset("Green", AsoPalette.Green);
            EditorGUILayout.EndHorizontal();
            Field("theme.accent", "Accent", "Play button, progress and whatever is on");
            Field("theme.background", "Background", "The panel. A light colour gives a light theme");
            Field("theme.text", "Text", "Text and icons");
            Field("theme.cornerStyle", "Corners", "How round panels and buttons are");

            AsoThemePreview.Draw(AsoPalette.Derive(Config.theme), Config.theme.cornerStyle);
        }

        private void Preset(string name, AsoTheme preset)
        {
            if (!GUILayout.Button(name)) return;
            serializedObject.FindProperty("theme.accent").colorValue = preset.accent;
            serializedObject.FindProperty("theme.background").colorValue = preset.background;
            serializedObject.FindProperty("theme.text").colorValue = preset.text;
        }

        private void Advanced()
        {
            AsoGui.Help("The defaults are right for almost every world.");
            AsoGui.Section("Distance");
            Field("nearRadius", "Near the screen (m)", "Within this distance a person counts as watching");
            Field("shortcutRadius", "Keyboard shortcuts (m)", "Within this distance the keys F6 to F8, [ ] and \\ work");

            AsoGui.Section("Saved settings");
            Field("persistenceScope", "Save name", "Volume, language and other choices are saved per world. Players with a different save name keep separate settings. It is put in front of each key as it is, so end it with a separator, such as lobby:");

            AsoGui.Section("Sizes", "Limits on what is sent over the network.");
            Field("maxUrlLength", "Longest link", "Characters. Longer links are refused");
            Field("maxSubtitleUrlLength", "Longest subtitle link", "Characters");
            Field("queueByteBudget", "Queue (bytes)", "A typical link takes about 200");
            Field("historyByteBudget", "History (bytes)", "The oldest entries are dropped to stay below this");

            AsoGui.Section("Diagnostics");
            Field("debugPanel", "Debug panel", "Shows what the player is doing, to track down a problem");

            if (AsoGui.Foldout("Asoyon.Timing", "Timing"))
            {
                AsoGui.Note("These numbers keep viewers in step. Change one only when a bug report asks for it.", MessageType.Warning, "Reset all", () =>
                {
                    Undo.RecordObject(Config, "Reset timing");
                    Config.timing = new AsoTiming();
                    EditorUtility.SetDirty(Config);
                });
                SerializedProperty timing = serializedObject.FindProperty("timing");
                SerializedProperty end = timing.GetEndProperty();
                timing.NextVisible(true);
                while (!SerializedProperty.EqualContents(timing, end))
                {
                    EditorGUILayout.PropertyField(timing);
                    if (!timing.NextVisible(false)) break;
                }
            }
        }

        private T[] Linked<T>(Func<T, AsoConfig> reference) where T : Component
        {
            if (!InScene) return Config.GetComponentsInChildren<T>(true);
            return AsoSceneProcessor.InScene<T>(Config.gameObject.scene).Where(item => Owner(item, reference(item)) == Config).ToArray();
        }

        public static AsoConfig Owner(Component item, AsoConfig reference)
        {
            if (reference != null) return reference;
            AsoConfig above = item.GetComponentInParent<AsoConfig>(true);
            if (above != null || !item.gameObject.scene.IsValid()) return above;
            List<AsoConfig> all = AsoSceneProcessor.InScene<AsoConfig>(item.gameObject.scene);
            return all.Count == 1 ? all[0] : null;
        }

        private static string Count(int count, string noun)
        {
            return count + " " + noun + (count == 1 ? "" : "s");
        }
    }
}
