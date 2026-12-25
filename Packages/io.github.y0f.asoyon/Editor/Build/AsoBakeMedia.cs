// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using Asoyon.Core;
using UdonSharpEditor;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Components;
using VRC.SDK3.Video.Components;
using VRC.SDK3.Video.Components.AVPro;
using VRC.SDK3.Video.Components.Base;

namespace Asoyon.Editor
{
    public static class AsoBakeMedia
    {
        public const float MobileGlobalInterval = 1f / 30f;

        private const string FrameProperty = "_MainTex";
        private const string GlobalProperty = "_Udon_VideoTex";

        public static void Bake(AsoPlayerParts parts, AsoSceneLinks.Links links, AsoTextureClaims claims, bool mobile)
        {
            Backends(parts, links, mobile);
            Audio(parts, links);
            Output(parts, links, claims, mobile);
        }

        private static void Backends(AsoPlayerParts parts, AsoSceneLinks.Links links, bool mobile)
        {
            AsoConfig config = parts.Config;
            int resolution = mobile ? config.defaultMaxResolutionMobile : config.defaultMaxResolution;

            AsoBackendUnity unity = parts.Unity;
            unity.kind = AsoK.BACKEND_UNITY;
            unity.videoPlayer = unity.GetComponent<VRCUnityVideoPlayer>();
            unity.captureRenderer = Capture(unity.gameObject);
            unity.animator = Animate(unity.gameObject, AsoAssets.UnityController);
            unity.textureProperty = FrameProperty;
            unity.defaultMaxResolution = resolution;
            unity.defaultLowLatency = config.defaultLowLatency;
            if (unity.videoPlayer != null)
            {
                SerializedObject data = Quiet(unity.videoPlayer, resolution);
                Enum(data, "renderMode", "MaterialOverride");
                Get(data, "targetMaterialRenderer").objectReferenceValue = unity.captureRenderer;
                Get(data, "targetMaterialProperty").stringValue = FrameProperty;
                AudioSource[] targets = Sources(links, AsoSpeakerBackends.Unity).Select(speaker => speaker.GetComponent<AudioSource>()).ToArray();
                SerializedProperty list = Get(data, "targetAudioSources");
                list.arraySize = targets.Length;
                for (int i = 0; i < targets.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = targets[i];
                data.ApplyModifiedPropertiesWithoutUndo();
            }

            AsoBackendAVPro avpro = parts.AVPro;
            avpro.kind = AsoK.BACKEND_AVPRO;
            avpro.videoPlayer = avpro.GetComponent<VRCAVProVideoPlayer>();
            avpro.captureRenderer = Capture(avpro.gameObject);
            avpro.animator = Animate(avpro.gameObject, AsoAssets.AVProController);
            avpro.textureProperty = FrameProperty;
            avpro.defaultMaxResolution = resolution;
            avpro.defaultLowLatency = config.defaultLowLatency;
            if (avpro.videoPlayer != null)
            {
                SerializedObject data = Quiet(avpro.videoPlayer, resolution);
                Get(data, "useLowLatency").boolValue = config.defaultLowLatency;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            VRCAVProVideoScreen screen = avpro.GetComponent<VRCAVProVideoScreen>();
            if (screen != null)
            {
                SerializedObject data = new SerializedObject(screen);
                Get(data, "videoPlayer").objectReferenceValue = avpro.videoPlayer;
                Get(data, "materialIndex").intValue = 0;
                Get(data, "textureProperty").stringValue = FrameProperty;
                Get(data, "useSharedMaterial").boolValue = true;
                data.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static SerializedObject Quiet(BaseVRCVideoPlayer video, int resolution)
        {
            SerializedObject data = new SerializedObject(video);
            Get(data, "autoPlay").boolValue = false;
            Get(data, "loop").boolValue = false;
            Get(data, "EnableAutomaticResync").boolValue = false;
            Get(data, "maximumResolution").intValue = resolution;
            return data;
        }

        // One material per backend and player, because AVPro writes the frame into it.
        private static Renderer Capture(GameObject backend)
        {
            Renderer renderer = backend.GetComponent<Renderer>();
            if (renderer == null) return null;
            renderer.sharedMaterial = new Material(AsoAssets.Load<Shader>(AsoAssets.CaptureShader)) { name = "asoyon Capture" };
            renderer.enabled = false;
            return renderer;
        }

        private static Animator Animate(GameObject backend, string controller)
        {
            Animator animator = backend.GetComponent<Animator>();
            if (animator == null) return null;
            animator.runtimeAnimatorController = AsoAssets.Load<RuntimeAnimatorController>(controller);
            // The capture renderer is disabled, so a culled Animator would stop writing the speed.
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
            return animator;
        }

        private static IEnumerable<AsoSpeaker> Sources(AsoSceneLinks.Links links, AsoSpeakerBackends backend)
        {
            return links.Speakers.Where(speaker => (speaker.backends & backend) != 0 && speaker.GetComponent<AudioSource>() != null);
        }

        // "Everything" in Unity's popup sets all 32 bits.
        private static int BackendMask(AsoSpeaker speaker)
        {
            return (int)(speaker.backends & AsoSpeakerBackends.Both);
        }

        private static void Audio(AsoPlayerParts parts, AsoSceneLinks.Links links)
        {
            foreach (AsoSpeaker speaker in links.Speakers)
            {
                if (speaker.GetComponent<AudioSource>() == null) continue;
                VRCAVProVideoSpeaker output = speaker.GetComponent<VRCAVProVideoSpeaker>();
                bool used = (speaker.backends & AsoSpeakerBackends.AVPro) != 0;
                if (output == null && used) output = speaker.gameObject.AddComponent<VRCAVProVideoSpeaker>();
                if (output == null) continue;
                SerializedObject data = new SerializedObject(output);
                Get(data, "videoPlayer").objectReferenceValue = used ? parts.AVPro.videoPlayer : null;
                Get(data, "mode").intValue = (int)speaker.channel;
                data.ApplyModifiedPropertiesWithoutUndo();
            }

            AsoConfig config = parts.Config;
            AsoAudio audio = parts.Audio;
            AsoSpeaker[] speakers = links.Speakers.Where(speaker => BackendMask(speaker) != 0 && speaker.GetComponent<AudioSource>() != null).ToArray();
            audio.speakers = speakers.Select(speaker => speaker.GetComponent<AudioSource>()).ToArray();
            audio.speakerBackends = speakers.Select(BackendMask).ToArray();
            audio.speakerAudioLinkRole = speakers.Select(speaker => (int)speaker.audioLinkRole).ToArray();
            audio.speakerSides = speakers.Select(Side).ToArray();
            audio.speakerLevels = speakers.Select(speaker => speaker.level).ToArray();
            audio.speakerReach = speakers.Select(Reach).ToArray();
            audio.defaultVolume = config.defaultVolume;
            audio.defaultSpatial = config.defaultSpatialAudio;
            audio.bgmSources = AsoBakePlayer.Present(config.bgmSources);
            audio.bgmFadeSeconds = config.bgmFadeSeconds;
            audio.bgmResumeDelay = config.bgmResumeDelay;
            audio.muteAudioLinkDuringSilence = config.muteAudioLinkDuringSilence;
        }

        // Only AVPro splits the channels; a speaker that also serves the Unity backend gets both.
        private static int Side(AsoSpeaker speaker)
        {
            if (BackendMask(speaker) != 1 << AsoK.BACKEND_AVPRO) return 0;
            return speaker.channel == AsoSpeakerChannel.Left ? -1 : speaker.channel == AsoSpeakerChannel.Right ? 1 : 0;
        }

        private static float Reach(AsoSpeaker speaker)
        {
            VRCSpatialAudioSource spatial = speaker.GetComponent<VRCSpatialAudioSource>();
            return spatial != null && !spatial.UseAudioSourceVolumeCurve ? spatial.Far : speaker.GetComponent<AudioSource>().maxDistance;
        }

        private static void Output(AsoPlayerParts parts, AsoSceneLinks.Links links, AsoTextureClaims claims, bool mobile)
        {
            AsoConfig config = parts.Config;
            AsoOutput output = parts.Output;
            output.outputTexture = claims.Claim(AsoPlayerTextures.Output(config));
            output.globalTexture = claims.Claim(AsoPlayerTextures.Global(config));
            output.rawTexture = AsoTextureReaders.Any(config.gameObject.scene, AsoPlayerTextures.Raw(config)) ? claims.Claim(AsoPlayerTextures.Raw(config)) : null;
            output.stateTextures = StateTextures(config);
            output.outputUnread = !config.outputAlwaysLive && !ReadsOutput(parts, links);
            output.publishGlobals = config.publishGlobals && (!mobile || config.publishGlobalsMobile || AsoTextureReaders.InShaders(config.gameObject.scene, GlobalProperty));
            output.globalInterval = mobile ? MobileGlobalInterval : 0f;
            output.defaultFit = (int)config.defaultFit;
            output.matchVideoResolution = config.matchVideoResolution;
            output.giInterval = config.giInterval;
            // A copy per player, because AsoOutput writes the frame into it.
            output.skyboxMaterial = new Material(AsoAssets.Load<Material>(AsoAssets.Skybox));

            List<AsoScreen> screens = new List<AsoScreen>();
            foreach (AsoScreen screen in links.Screens)
            {
                Renderer renderer = screen.GetComponent<Renderer>();
                if (renderer != null && screen.materialIndex >= 0 && screen.materialIndex < renderer.sharedMaterials.Length) screens.Add(screen);
                else Debug.LogWarning("[asoyon] The screen '" + AsoPlayerParts.PathOf(screen) + "' has no renderer with material " + screen.materialIndex + " and stays dark.", screen);
            }
            output.screenRenderers = screens.Select(screen => screen.GetComponent<Renderer>()).ToArray();
            output.screenMaterialIndex = screens.Select(screen => screen.materialIndex).ToArray();
            output.screenTextureProperty = screens.Select(Property).ToArray();
            output.screenMode = screens.Select(screen => (int)screen.mode).ToArray();
            output.screenFit = screens.Select(screen => (int)screen.fit).ToArray();
            output.screenKind = screens.Select(screen => (int)screen.kind).ToArray();
            output.screenAspect = screens.Select(AsoScreenShape.Aspect).ToArray();
            output.screenGI = screens.Select(screen => screen.realtimeGI).ToArray();
            output.screenSubtitles = screens.Select(screen => screen.showSubtitles).ToArray();
            foreach (AsoScreen screen in screens) Dress(screen, output.outputTexture);
        }

        private static bool ReadsOutput(AsoPlayerParts parts, AsoSceneLinks.Links links)
        {
            return links.Screens.Any(screen => screen.mode == AsoScreenMode.OutputTexture)
                || links.Listeners.Any(AsoTextureReaders.HearsTexture)
                || AsoTextureReaders.Any(parts.Config.gameObject.scene, AsoPlayerTextures.Output(parts.Config), parts.Output, UdonSharpEditorUtility.GetBackingUdonBehaviour(parts.Output));
        }

        private static string Property(AsoScreen screen)
        {
            return string.IsNullOrWhiteSpace(screen.textureProperty) ? FrameProperty : screen.textureProperty.Trim();
        }

        private static void Dress(AsoScreen screen, Texture frame)
        {
            Renderer renderer = screen.GetComponent<Renderer>();
            Material[] materials = renderer.sharedMaterials;
            Material material = materials[screen.materialIndex];
            if (screen.mode == AsoScreenMode.Direct)
            {
                material = AsoScreenShape.MaterialFor(screen, material);
                if (!screen.readableInMirrors) material = AsoScreenShape.WithoutMirrorFlip(material);
            }
            else if (material != null)
            {
                bool fits = material.HasProperty(Property(screen));
                if (fits && material.GetTexture(Property(screen)) == frame) return;
                material = new Material(material);
                if (fits) material.SetTexture(Property(screen), frame);
                else Debug.LogWarning("[asoyon] The material of the screen '" + AsoPlayerParts.PathOf(screen) + "' has no texture " + Property(screen) + ".", screen);
            }
            if (material == materials[screen.materialIndex]) return;
            materials[screen.materialIndex] = material;
            renderer.sharedMaterials = materials;
        }

        private static Texture[] StateTextures(AsoConfig config)
        {
            Texture[] textures = new Texture[AsoAssets.StateTextures.Length];
            for (int i = 0; i < textures.Length; i++)
            {
                Texture own = config.stateTextures != null && i < config.stateTextures.Length ? config.stateTextures[i] : null;
                textures[i] = own != null ? own : AsoAssets.Load<Texture>(AsoAssets.StateTextures[i]);
            }
            return textures;
        }

        private static void Enum(SerializedObject data, string name, string value)
        {
            SerializedProperty property = Get(data, name);
            int index = Array.IndexOf(property.enumNames, value);
            if (index < 0) throw new InvalidOperationException("[asoyon] " + data.targetObject.GetType().Name + "." + name + " has no value " + value + ": this VRChat SDK is not supported.");
            property.enumValueIndex = index;
        }

        private static SerializedProperty Get(SerializedObject data, string name)
        {
            SerializedProperty property = data.FindProperty(name);
            if (property == null) throw new InvalidOperationException("[asoyon] " + data.targetObject.GetType().Name + " has no field " + name + ": this VRChat SDK is not supported.");
            return property;
        }
    }
}
