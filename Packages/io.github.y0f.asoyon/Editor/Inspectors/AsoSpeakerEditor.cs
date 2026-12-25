// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    [CustomEditor(typeof(AsoSpeaker))]
    [CanEditMultipleObjects]
    public class AsoSpeakerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            AsoSpeaker speaker = (AsoSpeaker)target;
            AsoGui.Title("Speaker", "Plays the sound of the video from this object. The viewer sets the volume, the Audio Source sets the distance.");
            AsoScreenEditor.Link(serializedObject, speaker, speaker.config);
            if (speaker.GetComponent<AudioSource>() == null) AsoGui.Note("This object has no Audio Source.", MessageType.Error, "Add it", () => Undo.AddComponent<AudioSource>(speaker.gameObject));

            AsoGui.Section("Sound");
            AsoGui.Field(serializedObject, "backends", "Used by", "The two video backends of VRChat. Each needs at least one speaker");
            if (speaker.backends == 0) AsoGui.Note("Pick a backend, or this speaker stays silent.", MessageType.Warning);
            if ((speaker.backends & AsoSpeakerBackends.AVPro) != 0) AsoGui.Field(serializedObject, "channel", "Channel", "What the speaker plays with AVPro. Stereo Mix is everything; the numbers are for surround sound");
            if ((speaker.backends & AsoSpeakerBackends.Unity) != 0) AsoGui.Help("The Unity backend always sends its full sound.");

            if (speaker.audioLinkRole != AsoAudioLinkRole.Tap) AsoGui.Field(serializedObject, "level", "Level", "How loud this speaker is next to the others. The volume of the Audio Source is not used");

            AsoGui.Section("AudioLink");
            AsoGui.Field(serializedObject, "audioLinkRole", "Role", "Main and Right feed lights and shaders. Tap is an extra, nearly silent source that keeps lights moving when a viewer mutes");
            if (speaker.audioLinkRole == AsoAudioLinkRole.Tap) Tap(speaker);
            serializedObject.ApplyModifiedProperties();
            AsoGui.Credit();
        }

        private static void Tap(AsoSpeaker speaker)
        {
            AudioSource source = speaker.GetComponent<AudioSource>();
            if (source == null || (source.spatialBlend == 0f && source.volume > 0f && source.volume <= 0.011f)) return;
            AsoGui.Note("A tap must sound the same everywhere and be almost silent: Spatial Blend 0, Volume 0.01.", MessageType.Warning, "Set it", () =>
            {
                Undo.RecordObject(source, "Set up tap");
                source.spatialBlend = 0f;
                source.volume = 0.01f;
            });
        }

        public static string Describe(AsoSpeaker speaker)
        {
            AsoSpeakerBackends backends = speaker.backends & AsoSpeakerBackends.Both;
            if (backends == 0) return "not used";
            string text = backends == AsoSpeakerBackends.Both ? "both backends" : backends.ToString();
            if ((backends & AsoSpeakerBackends.AVPro) != 0) text += ", " + ObjectNames.NicifyVariableName(speaker.channel.ToString()).ToLowerInvariant();
            return speaker.audioLinkRole == AsoAudioLinkRole.None ? text : text + ", AudioLink " + speaker.audioLinkRole.ToString().ToLowerInvariant();
        }
    }
}
