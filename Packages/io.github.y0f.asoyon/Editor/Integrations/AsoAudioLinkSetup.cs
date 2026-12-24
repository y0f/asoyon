// asoyon by y0f (jonathan)
using System.Collections.Generic;
using System.Linq;
using UdonSharp;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Components;
using VRC.SDK3.Video.Components.AVPro;

namespace Asoyon.Editor
{
    // AsoAudio does the rest while the world runs.
    public sealed class AsoAudioLinkSetup : AsoIntegration
    {
        public const string TapName = "AudioLink Tap";
        public const float TapVolume = 0.01f;

        public override string Name => "AudioLink";
        public override string Type => "AudioLink.AudioLink";
        public override string Purpose => "Lights and shaders react to the sound.";

        public Component InSceneOf(AsoConfig config)
        {
            return AsoForeign.InScene(SceneOf(config), Type).FirstOrDefault();
        }

        public override List<string> Open(AsoConfig config)
        {
            List<string> open = new List<string>();
            if (SpeakersOf(config).Length == 0) return open;
            Component link = InSceneOf(config);
            if (link == null)
            {
                open.Add("This scene has no AudioLink object yet.");
                return open;
            }
            AsoAudio audio = AudioOf(config);
            if (audio == null) return open;
            if (audio.audioLink != link || !audio.claimsAudioLink || Rivals(config).Any())
            {
                AsoConfig rival = Rivals(config).FirstOrDefault();
                open.Add(rival != null ? "AudioLink listens to '" + rival.name + "'." : "AudioLink does not listen to this player.");
            }
            else if (Main(config) == null) open.Add("No speaker of this player is marked for AudioLink.");
            else if (!AsoForeign.Is(link, "audioSource", Main(config)) || !AsoForeign.Is(link, "optionalRightAudioSource", Right(config))) open.Add("AudioLink listens to another sound source.");
            if (AsoForeign.Get(link, "autoSetMediaState").boolValue) open.Add("AudioLink guesses whether something plays. The player knows it.");
            return open;
        }

        public override List<string> Notes(AsoConfig config)
        {
            List<string> notes = new List<string>();
            if (AsoForeign.InScene(SceneOf(config), Type).Count(link => link.gameObject.activeInHierarchy) > 1) notes.Add("There is more than one AudioLink in this scene. Keep one.");
            if (InSceneOf(config) != null && !InSceneOf(config).gameObject.activeInHierarchy) notes.Add("The AudioLink object is switched off, so nothing reacts to the sound.");
            if (SpeakersOf(config).Length == 0) notes.Add("This player has no speakers, so there is no sound to follow.");
            return notes;
        }

        public override void Setup(AsoConfig config)
        {
            AsoAudio audio = AudioOf(config);
            // AudioLink keeps the source it has when this player has none to offer.
            if (audio == null || SpeakersOf(config).Length == 0) return;
            Component link = InSceneOf(config);
            if (link == null) link = AsoForeign.AddPrefab(SceneOf(config), "AudioLink", Type);

            // The automatic mode takes the time from the clip of the source, which a video does not have.
            AsoForeign.Set(link, "autoSetMediaState", false);
            MarkSpeakers(config);
            Wire(audio, (UdonSharpBehaviour)link, true);
            foreach (AsoConfig rival in Rivals(config).ToArray())
            {
                AsoAudio other = AudioOf(rival);
                Wire(other, other.audioLink, false);
            }
            AsoForeign.Set(link, "audioSource", Main(config));
            AsoForeign.Set(link, "optionalRightAudioSource", Right(config));
        }

        public override bool Uses(AsoConfig config)
        {
            return Claims(config);
        }

        public static bool Claims(AsoConfig config)
        {
            AsoAudio audio = AudioOf(config);
            return audio != null && audio.audioLink != null && audio.claimsAudioLink;
        }

        private static void Wire(AsoAudio audio, UdonSharpBehaviour link, bool claims)
        {
            if (audio.audioLink == link && audio.claimsAudioLink == claims) return;
            Record(audio, "Connect AudioLink");
            audio.audioLink = link;
            audio.claimsAudioLink = claims;
            Changed(audio);
        }

        public override void DrawOptions(AsoConfig config)
        {
            bool has = Taps(config).Length > 0;
            bool wants = EditorGUILayout.ToggleLeft(new GUIContent("Keep lights moving when a viewer mutes", "Adds a nearly silent speaker that only AudioLink hears"), has);
            AsoGui.Help("For videos and streams that play with AVPro, which is most of them. Files that play with the Unity player go quiet with the viewer.");
            if (wants == has) return;
            KeepWhenMuted(config, wants);
            GUIUtility.ExitGUI();
        }

        // Only for AVPro. The Unity player hands each further AudioSource the next audio track of the file, not a copy of the first one,
        // so a tap would hear nothing there.
        public void KeepWhenMuted(AsoConfig config, bool on)
        {
            Undo.SetCurrentGroupName(on ? "Add AudioLink tap" : "Remove AudioLink tap");
            int group = Undo.GetCurrentGroup();
            if (!on)
            {
                foreach (AsoSpeaker tap in Taps(config))
                {
                    if (tap.name == TapName) Undo.DestroyObjectImmediate(tap.gameObject);
                    else
                    {
                        Record(tap, "Remove AudioLink tap");
                        tap.audioLinkRole = AsoAudioLinkRole.None;
                        Changed(tap);
                    }
                }
            }
            else if (Taps(config).Length == 0) AddTap(config);
            if (AudioOf(config) != null && AudioOf(config).claimsAudioLink) Setup(config);
            Undo.CollapseUndoOperations(group);
        }

        private static void AddTap(AsoConfig config)
        {
            Transform parent = config.transform.Find("Audio");
            GameObject tap = new GameObject(TapName);
            Undo.RegisterCreatedObjectUndo(tap, "Add AudioLink tap");
            Undo.SetTransformParent(tap.transform, parent != null ? parent : config.transform, "Add AudioLink tap");
            tap.transform.localPosition = Vector3.zero;
            AudioSource source = Undo.AddComponent<AudioSource>(tap);
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.volume = TapVolume;
            // Without this component VRChat adds one with its own distance and gain.
            VRCSpatialAudioSource spatial = Undo.AddComponent<VRCSpatialAudioSource>(tap);
            spatial.EnableSpatialization = false;
            spatial.Gain = 0f;
            Undo.AddComponent<VRCAVProVideoSpeaker>(tap);
            AsoSpeaker speaker = Undo.AddComponent<AsoSpeaker>(tap);
            speaker.config = config;
            speaker.backends = AsoSpeakerBackends.AVPro;
            speaker.channel = AsoSpeakerChannel.StereoMix;
            speaker.audioLinkRole = AsoAudioLinkRole.Tap;
        }

        public AsoSpeaker[] Taps(AsoConfig config)
        {
            return SpeakersOf(config).Where(speaker => speaker.audioLinkRole == AsoAudioLinkRole.Tap).ToArray();
        }

        // Speakers a creator added have no role yet. A backend without one would leave AudioLink on the other backend's silence.
        private static void MarkSpeakers(AsoConfig config)
        {
            foreach (AsoSpeakerBackends backend in new[] { AsoSpeakerBackends.Unity, AsoSpeakerBackends.AVPro })
            {
                AsoSpeaker[] speakers = On(config, backend);
                if (speakers.Any(speaker => speaker.audioLinkRole == AsoAudioLinkRole.Tap || speaker.audioLinkRole == AsoAudioLinkRole.Main)) continue;
                bool channels = backend == AsoSpeakerBackends.AVPro;
                AsoSpeaker main = channels ? speakers.FirstOrDefault(speaker => speaker.channel == AsoSpeakerChannel.StereoMix) : null;
                AsoSpeaker left = channels ? speakers.FirstOrDefault(speaker => speaker.channel == AsoSpeakerChannel.Left) : null;
                if (main == null) main = left != null ? left : speakers.FirstOrDefault();
                if (main == null) continue;
                Mark(main, AsoAudioLinkRole.Main);
                AsoSpeaker right = main == left ? speakers.FirstOrDefault(speaker => speaker.channel == AsoSpeakerChannel.Right) : null;
                if (right != null) Mark(right, AsoAudioLinkRole.Right);
            }
        }

        private static void Mark(AsoSpeaker speaker, AsoAudioLinkRole role)
        {
            if (speaker.audioLinkRole == role) return;
            Record(speaker, "Mark speaker for AudioLink");
            speaker.audioLinkRole = role;
            Changed(speaker);
        }

        // The starting value. Auto plays with AVPro. A player may have speakers for the other backend only.
        private static AsoSpeakerBackends First(AsoConfig config)
        {
            AsoSpeakerBackends wanted = config.defaultBackend == AsoBackendChoice.Unity ? AsoSpeakerBackends.Unity : AsoSpeakerBackends.AVPro;
            return On(config, wanted).Length > 0 ? wanted : AsoSpeakerBackends.Both & ~wanted;
        }

        public static AudioSource Main(AsoConfig config)
        {
            AsoSpeaker tap = On(config, First(config)).FirstOrDefault(speaker => speaker.audioLinkRole == AsoAudioLinkRole.Tap);
            AsoSpeaker main = On(config, First(config)).FirstOrDefault(speaker => speaker.audioLinkRole == AsoAudioLinkRole.Main);
            AsoSpeaker found = tap != null ? tap : main;
            return found != null ? found.GetComponent<AudioSource>() : null;
        }

        public static AudioSource Right(AsoConfig config)
        {
            AsoSpeaker[] speakers = On(config, First(config));
            if (speakers.Any(speaker => speaker.audioLinkRole == AsoAudioLinkRole.Tap)) return null;
            AsoSpeaker right = speakers.FirstOrDefault(speaker => speaker.audioLinkRole == AsoAudioLinkRole.Right);
            return right != null ? right.GetComponent<AudioSource>() : null;
        }

        private static AsoSpeaker[] On(AsoConfig config, AsoSpeakerBackends backend)
        {
            return SpeakersOf(config).Where(speaker => (speaker.backends & backend) != 0).ToArray();
        }

        private static AsoSpeaker[] SpeakersOf(AsoConfig config)
        {
            return Parts<AsoSpeaker>(config, speaker => speaker.config).Where(speaker => (speaker.backends & AsoSpeakerBackends.Both) != 0 && speaker.GetComponent<AudioSource>() != null).ToArray();
        }

        private static AsoAudio AudioOf(AsoConfig config)
        {
            return new AsoPlayerParts(config).Audio;
        }

        // The other players that take AudioLink when the world starts. Only one can have it.
        private static IEnumerable<AsoConfig> Rivals(AsoConfig config)
        {
            return AsoSceneProcessor.InScene<AsoConfig>(SceneOf(config)).Where(other => other != config && Claims(other));
        }
    }
}
