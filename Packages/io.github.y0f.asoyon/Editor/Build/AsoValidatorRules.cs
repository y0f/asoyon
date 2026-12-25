// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDK3.Components;
using VRC.SDK3.Video.Components;
using VRC.SDK3.Video.Components.AVPro;
using VRC.SDKBase;
using VRC.Udon;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // The rules of the scene check, shared by the window, the inspector and the build.
    public static partial class AsoValidatorRules
    {
        private static readonly Action<AsoValidatorScene>[] All =
        {
            Parts, SyncModes, VideoComponents, SpeakersOfBackends, Schedulers, SyncObject, SwitchedOff, Strays, Areas, EmptyLines, TestScripts,
            SharedTextures, Globals, BrokenTextures, DirectMaterials,
            Links, TrackCount, SubtitleFiles, SubtitleOverlays,
            Names, Locks, Limits, Sites,
            AudioLink, Ltcgi, LightVolumes, Vrsl, TextureShape, OtherPlayers,
            UnknownTexts, LanguageLetters, SubtitleLetters, Colours, TextMaterials,
            Stub, Sdk,
        };

        public static List<AsoFinding> Check(Scene scene, BuildTarget target)
        {
            return Check(new AsoValidatorScene(scene, target));
        }

        public static List<AsoFinding> Check(AsoValidatorScene scene)
        {
            foreach (Action<AsoValidatorScene> rule in All) rule(scene);
            return scene.Findings.OrderBy(finding => finding.Severity == MessageType.Error ? 0 : 1).ToList();
        }

        private static void Parts(AsoValidatorScene scene)
        {
            foreach (AsoPlayerParts parts in scene.Players)
            {
                UdonSharpBehaviour[] dead = Dead(parts);
                string[] missing = parts.Missing.Concat(dead.Select(script => "the Udon Behaviour of " + script.GetType().Name)).ToArray();
                if (missing.Length == 0) continue;
                scene.Error("ASO0001", AsoConfigTab.Playback, parts.Config, parts.Config, "'" + parts.Config.name + "' lacks " + string.Join(", ", missing) + ". The player cannot work without it.",
                    "Restore", () => AsoValidatorFixes.Restore(parts.Config, dead));
            }
        }

        // Unity's own Revert of a removed script can restore it without its UdonBehaviour.
        private static UdonSharpBehaviour[] Dead(AsoPlayerParts parts)
        {
            return parts.Own.Where(script => script != null && UdonSharpEditorUtility.GetBackingUdonBehaviour(script) == null).ToArray();
        }

        private static void SyncModes(AsoValidatorScene scene)
        {
            foreach (AsoPlayerParts parts in scene.Players)
            {
                UdonBehaviour[] wrong = Synced(parts).Select(UdonSharpEditorUtility.GetBackingUdonBehaviour).Where(udon => udon != null && udon.SyncMethod != Networking.SyncType.Manual).ToArray();
                if (wrong.Length == 0) continue;
                scene.Error("ASO0002", AsoConfigTab.Playback, parts.Config, wrong[0], "The scripts on 'Sync' must send their state with Manual sync. With another mode viewers drift apart or see nothing.", "Set to Manual", () =>
                {
                    foreach (UdonBehaviour udon in wrong) AsoValidatorFixes.Change(udon, () => udon.SyncMethod = Networking.SyncType.Manual);
                });
            }
        }

        private static UdonSharpBehaviour[] Synced(AsoPlayerParts parts)
        {
            return new UdonSharpBehaviour[] { parts.Player, parts.QueueStore, parts.HistoryStore }.Where(behaviour => behaviour != null).ToArray();
        }

        private static void VideoComponents(AsoValidatorScene scene)
        {
            foreach (AsoPlayerParts parts in scene.Players)
            {
                VideoComponents(scene, parts, parts.Unity, "Unity", typeof(VRCUnityVideoPlayer), typeof(MeshRenderer), typeof(Animator));
                VideoComponents(scene, parts, parts.AVPro, "AVPro", typeof(VRCAVProVideoPlayer), typeof(VRCAVProVideoScreen), typeof(MeshRenderer), typeof(Animator));
            }
        }

        private static void VideoComponents(AsoValidatorScene scene, AsoPlayerParts parts, AsoBackend backend, string name, params Type[] needed)
        {
            if (backend == null) return;
            string[] missing = needed.Where(type => backend.GetComponent(type) == null).Select(type => type.Name).ToArray();
            if (missing.Length == 0) return;
            scene.Error("ASO0003", AsoConfigTab.Playback, parts.Config, backend, "The " + name + " backend lacks " + string.Join(", ", missing) + ", so it cannot show a video.",
                "Restore", () => AsoValidatorFixes.Restore(parts.Config, "Backends/" + name));
        }

        private static void SpeakersOfBackends(AsoValidatorScene scene)
        {
            foreach (AsoPlayerParts parts in scene.Players)
            {
                AsoSpeaker[] speakers = scene.SpeakersOf(parts.Config).Where(speaker => speaker.GetComponent<AudioSource>() != null).ToArray();
                foreach (AsoSpeakerBackends backend in new[] { AsoSpeakerBackends.AVPro, AsoSpeakerBackends.Unity })
                {
                    if (speakers.Any(speaker => (speaker.backends & backend) != 0)) continue;
                    scene.Error("ASO0004", AsoConfigTab.Audio, parts.Config, parts.Config, "No speaker plays the sound of the " + backend + " backend, so its videos are silent.",
                        "Add default speakers", () => AsoValidatorFixes.AddSpeakers(parts.Config, backend));
                }
            }
        }

        private static void Schedulers(AsoValidatorScene scene)
        {
            AsoLoadScheduler[] found = scene.Behaviours.OfType<AsoLoadScheduler>().ToArray();
            if (found.Length == 0 && scene.Players.Count > 0)
            {
                scene.Error("ASO0005", AsoConfigTab.Playback, null, scene.First, "The scene has no load scheduler, so no video will load.", "Create it", () => AsoMenuSetup.EnsureScheduler(scene.Scene));
            }
            else if (found.Length > 1)
            {
                scene.Error("ASO0005", AsoConfigTab.Playback, null, found[1], "The scene has " + found.Length + " load schedulers. VRChat allows one load every five seconds, and only a single scheduler can keep to that.",
                    "Keep one", () => AsoValidatorFixes.MergeSchedulers(found));
            }
            else if (found.Length == 1 && !found[0].gameObject.activeInHierarchy)
            {
                scene.Error("ASO0005", AsoConfigTab.Playback, null, found[0], "The load scheduler is switched off, so no video will load.", "Switch it on", () => AsoValidatorFixes.Activate(found[0].transform));
            }
        }

        private static void SyncObject(AsoValidatorScene scene)
        {
            foreach (AsoPlayerParts parts in scene.Players.Where(parts => parts.Player != null))
            {
                GameObject sync = parts.Player.gameObject;
                HashSet<UdonBehaviour> own = new HashSet<UdonBehaviour>(Synced(parts).Select(UdonSharpEditorUtility.GetBackingUdonBehaviour));
                foreach (UdonBehaviour other in sync.GetComponents<UdonBehaviour>().Where(udon => !own.Contains(udon) && udon.SyncMethod != Networking.SyncType.None && !IsBridge(udon)))
                {
                    string name = other.programSource != null ? other.programSource.name : "Udon Behaviour";
                    scene.Error("ASO0010", AsoConfigTab.Playback, parts.Config, other, "'" + name + "' sends its own state on the Sync object. Move it to another object: both would fight over who owns the player.");
                }
                foreach (VRCObjectSync other in sync.GetComponents<VRCObjectSync>())
                {
                    scene.Error("ASO0010", AsoConfigTab.Playback, parts.Config, other, "The Sync object has a VRC Object Sync. Put it on the object that moves, not on Sync.");
                }
                foreach (AsoGraphBridge bridge in sync.GetComponents<AsoGraphBridge>())
                {
                    scene.Error("ASO0010", AsoConfigTab.Playback, parts.Config, bridge, "The graph bridge is on the Sync object. Move it to an object of its own.");
                }
            }
            foreach (IGrouping<AsoPlayer, AsoPlayerParts> shared in scene.Players.Where(parts => parts.Player != null).GroupBy(parts => parts.Player).Where(group => group.Count() > 1))
            {
                scene.Error("ASO0010", AsoConfigTab.Playback, shared.Last().Config, shared.Last().Config, "'" + shared.Last().Config.name + "' has two Aso Config components for one Sync object. Remove one of them.");
            }
        }

        private static bool IsBridge(UdonBehaviour udon)
        {
            return udon.GetComponents<AsoGraphBridge>().Any(bridge => UdonSharpEditorUtility.GetBackingUdonBehaviour(bridge) == udon);
        }

        private static void SwitchedOff(AsoValidatorScene scene)
        {
            foreach (AsoPlayerParts parts in scene.Players.Where(parts => parts.Player != null && !parts.Player.gameObject.activeInHierarchy))
            {
                scene.Warn("ASO0014", AsoConfigTab.Playback, parts.Config, parts.Player, "'" + parts.Config.name + "' is switched off in the saved scene. A viewer who joins may miss what is playing. Leave it on and hide the screen instead.",
                    "Switch it on", () => AsoValidatorFixes.Activate(parts.Player.transform));
            }
        }

        private static void Strays(AsoValidatorScene scene)
        {
            foreach (AsoScreen screen in scene.Screens) Stray(scene, screen, "screen", scene.Owner(screen, screen.config), screen.config);
            foreach (AsoSpeaker speaker in scene.Speakers) Stray(scene, speaker, "speaker", scene.Owner(speaker, speaker.config), speaker.config);
            foreach (AsoUI panel in scene.Behaviours.OfType<AsoUI>()) Stray(scene, panel, "control panel", scene.Owner(panel, panel.player), panel.player);
            foreach (AsoGraphBridge bridge in scene.Behaviours.OfType<AsoGraphBridge>()) Stray(scene, bridge, "graph bridge", scene.Owner(bridge, bridge.player), bridge.player);
            foreach (AsoArea area in scene.Behaviours.OfType<AsoArea>()) Stray(scene, area, "area", scene.Owner(area, area.player), area.player);
        }

        private static void Stray(AsoValidatorScene scene, Component item, string kind, AsoConfig owner, Component reference)
        {
            if (owner != null) return;
            string message = reference != null
                ? "The " + kind + " '" + item.name + "' belongs to a player that is not in this scene. Set its player again."
                : "The " + kind + " '" + item.name + "' belongs to no player. Set its player.";
            scene.Error("ASO0009", AsoConfigTab.Screens, null, item, message);
        }

        private static void Areas(AsoValidatorScene scene)
        {
            foreach (AsoArea area in scene.Behaviours.OfType<AsoArea>())
            {
                Collider[] colliders = area.GetComponents<Collider>();
                if (colliders.Any(collider => collider.isTrigger)) continue;
                AsoConfig owner = scene.Owner(area, area.player);
                if (colliders.Length == 0)
                {
                    scene.Error("ASO0017", AsoConfigTab.Screens, owner, area, "The area '" + area.name + "' has no collider, so it cannot tell who is inside. Add a collider to the same object and turn on Is Trigger.");
                }
                else
                {
                    scene.Error("ASO0017", AsoConfigTab.Screens, owner, area, "The collider of the area '" + area.name + "' is solid, so nobody can walk in and the area notices nobody. Turn on Is Trigger.",
                        "Turn on Is Trigger", () => AsoValidatorFixes.MakeTriggers(colliders));
                }
            }
        }

        private static void EmptyLines(AsoValidatorScene scene)
        {
            foreach (AsoConfig config in scene.Players.Select(parts => parts.Config))
            {
                Action clean = () => AsoValidatorFixes.Change(config, () =>
                {
                    config.listeners = AsoBakePlayer.Present(config.listeners);
                    config.hooks = AsoBakePlayer.Present(config.hooks);
                    config.urlFilters = AsoBakePlayer.Present(config.urlFilters);
                });
                string lost = ListsWith(config, line => line.objectReferenceInstanceIDValue != 0), empty = ListsWith(config, line => true);
                if (lost.Length > 0) scene.Error("ASO0011", AsoConfigTab.Integrations, config, config, "A script is missing in: " + lost + ". It may be deleted, and the player would run without it.", "Remove empty lines", clean);
                else if (empty.Length > 0) scene.Warn("ASO0011", AsoConfigTab.Integrations, config, config, "Empty lines in: " + empty + ". The build leaves them out.", "Remove empty lines", clean);
            }
        }

        // The names of the lists that have an empty line of this kind.
        private static string ListsWith(AsoConfig config, Func<SerializedProperty, bool> kind)
        {
            SerializedObject data = new SerializedObject(config);
            return string.Join(", ", new[] { "listeners", "hooks", "urlFilters" }.Select(data.FindProperty)
                .Where(list => Enumerable.Range(0, list.arraySize).Select(list.GetArrayElementAtIndex).Any(line => line.objectReferenceValue == null && kind(line)))
                .Select(list => list.name == "urlFilters" ? "Link filters" : list.displayName));
        }

        private static void TestScripts(AsoValidatorScene scene)
        {
            foreach (MonoBehaviour behaviour in scene.Behaviours.Where(behaviour => behaviour.GetType().Namespace == "Asoyon.Tests"))
            {
                scene.Error("ASO0019", AsoConfigTab.Advanced, null, behaviour, "'" + behaviour.GetType().Name + "' on '" + behaviour.name + "' is for testing asoyon and does not work in a world.", "Remove", () => AsoValidatorFixes.Remove(behaviour));
            }
        }

        private static void Stub(AsoValidatorScene scene)
        {
            if (scene.AVProStub || scene.Players.Count == 0) return;
            scene.Warn("ASO0015", AsoConfigTab.Playback, null, null, "A small helper file for AVPro is missing. Videos play, but the speed cannot be changed on AVPro.", "Install", () => AsoAVProStubInstaller.Install());
        }

        private static void Sdk(AsoValidatorScene scene)
        {
            if (!Version.TryParse(scene.Sdk.Split('-')[0], out Version version)) return;
            if (version < new Version(3, 10, 7)) scene.Error("ASO0060", AsoConfigTab.Advanced, null, null, "The VRChat Worlds SDK is " + scene.Sdk + ". asoyon needs 3.10.7. Update it in the Creator Companion.");
            else if (version >= new Version(3, 11)) scene.Warn("ASO0060", AsoConfigTab.Advanced, null, null, "The VRChat Worlds SDK is " + scene.Sdk + ". This version of asoyon was tested up to 3.10. Look for an update of Asoyon.");
        }
    }
}
