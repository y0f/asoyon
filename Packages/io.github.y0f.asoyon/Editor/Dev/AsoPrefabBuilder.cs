// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Rendering;
using VRC.SDK3.Components;
using VRC.SDK3.Video.Components.AVPro;
using VRC.SDK3.Video.Components.Base;
using VRC.SDKBase;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // Every step sets a state and creates only what is missing, so a rebuild keeps the object ids.
    public static class AsoPrefabBuilder
    {
        private const string Parts = AsoAssets.Pkg + "/Runtime/Prefabs/Parts/";

        // The renderers are disabled; the layer only keeps them out of the layer masks of a creator.
        private const int CaptureLayer = 21;

        private const float ScreenHeight = 1.9f;
        // The height of the origin of the controls.
        private const float ScreenBottom = 1f;
        private const float PackagedScreenHeight = 1.8f;
        public const float PackagedScreenWidth = 3.2f;

        [MenuItem("Tools/asoyon/Dev/Rebuild prefabs")]
        public static void Rebuild()
        {
            Edit(AsoMenuSetup.PrefabPath, Player);
            if (!AssetDatabase.IsValidFolder(AsoMenuSetup.PresetFolder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(AsoMenuSetup.PresetFolder).Replace('\\', '/'), Path.GetFileName(AsoMenuSetup.PresetFolder));
            Preset("Basic", root => { });
            Preset("With Playlist", WithPlaylist);
            Preset("Stream", Stream);
            Preset("Multi-screen", MultiScreen);
            Preset("Mobile-first", MobileFirst);
            Preset("Pickup Screen", PickupScreen);
            AssetDatabase.SaveAssets();
            Debug.Log("[asoyon] Rebuilt asoyon.prefab and the presets.");
        }

        private static void Edit(string path, Action<GameObject> change)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                DropLayout(root);
                change(root);
                // Overrides of parts that were removed would pile up.
                foreach (Transform part in root.GetComponentsInChildren<Transform>(true).Where(item => PrefabUtility.IsAnyPrefabInstanceRoot(item.gameObject)))
                {
                    PropertyModification[] changes = PrefabUtility.GetPropertyModifications(part.gameObject);
                    PropertyModification[] used = changes.Where(item => item.target != null).ToArray();
                    if (used.Length < changes.Length) PrefabUtility.SetPropertyModifications(part.gameObject, used);
                }
                PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        // Sliders and scroll views place their handles on every prefab load, and Unity would save that as a new override each time.
        public static void DropLayout(GameObject root)
        {
            foreach (RectTransform rect in root.GetComponentsInChildren<RectTransform>(true))
            {
                // The root of a part is placed by this class.
                RectTransform original = PrefabUtility.GetCorrespondingObjectFromOriginalSource(rect);
                if (original == null || original.parent == null) continue;
                SerializedObject data = new SerializedObject(rect);
                foreach (string name in new[] { "m_AnchorMin", "m_AnchorMax", "m_AnchoredPosition", "m_SizeDelta" })
                {
                    SerializedProperty property = Get(data, name);
                    if (property.prefabOverride) PrefabUtility.RevertPropertyOverride(property, InteractionMode.AutomatedAction);
                }
            }
        }

        private static void Preset(string name, Action<GameObject> change)
        {
            string path = AsoMenuSetup.Preset(name);
            if (!File.Exists(path))
            {
                GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(AsoAssets.Load<GameObject>(AsoMenuSetup.PrefabPath));
                PrefabUtility.SaveAsPrefabAsset(instance, path);
                Object.DestroyImmediate(instance);
            }
            Edit(path, change);
        }

        private static void Player(GameObject root)
        {
            AsoConfig config = root.GetComponent<AsoConfig>();
            config.theme = new AsoTheme();
            config.outputTexture = AsoAssets.Load<CustomRenderTexture>(AsoAssets.OutputTexture);
            config.globalTexture = AsoAssets.Load<CustomRenderTexture>(AsoAssets.GlobalTexture);
            config.rawTexture = AsoAssets.Load<CustomRenderTexture>(AsoAssets.RawTexture);
            config.stateTextures = Array.ConvertAll(AsoAssets.StateTextures, AsoAssets.Load<Texture>);

            Backend(Child(root, "Backends/Unity"), AsoAssets.UnityController);
            Backend(Child(root, "Backends/AVPro"), AsoAssets.AVProController);
            AVProScreen(Child(root, "Backends/AVPro"));

            Speaker(Child(root, "Audio/Left"), new Vector3(-1.8f, ScreenHeight, 0f), AsoSpeakerBackends.AVPro, AsoSpeakerChannel.Left, AsoAudioLinkRole.Main);
            Speaker(Child(root, "Audio/Right"), new Vector3(1.8f, ScreenHeight, 0f), AsoSpeakerBackends.AVPro, AsoSpeakerChannel.Right, AsoAudioLinkRole.Right);
            Speaker(Child(root, "Audio/Center"), new Vector3(0f, ScreenHeight, 0f), AsoSpeakerBackends.Unity, AsoSpeakerChannel.StereoMix, AsoAudioLinkRole.Main);

            GameObject screen = Child(root, "Screen");
            Dress(screen);
            screen.transform.localPosition = new Vector3(0f, ScreenHeight, 0f);
            Nest(root.transform, "Controls", Parts + "Controls.prefab");
            // Hidden until a VR player turns it on in the settings.
            Nest(root.transform, "Remote", Parts + "Remote.prefab");
            Transform debugPanel = Nest(Child(root, "Diagnostics").transform, "Debug Panel", Parts + "Debug Panel.prefab");
            if (debugPanel != null)
            {
                ((RectTransform)debugPanel).pivot = Vector2.one;
                // Left of the screen, because the lists open on the right.
                debugPanel.localPosition = new Vector3(-PackagedScreenWidth / 2f - 16f * AsoUiBuilder.DesktopScale, ScreenBottom + PackagedScreenHeight, 0f);
                debugPanel.localScale = Vector3.one * AsoUiBuilder.DesktopScale;
                AsoDebugPanelBuilder.Wire(root.GetComponentInChildren<AsoDiagnostics>(true), debugPanel.gameObject);
            }
            Child(root, "Controls").transform.localPosition = new Vector3(0f, ScreenBottom, 0f);
            Overlays(root);
        }

        private static void Backend(GameObject backend, string controller)
        {
            BaseVRCVideoPlayer video = backend.GetComponent<BaseVRCVideoPlayer>();
            if (video == null) throw new InvalidOperationException("No video player on " + backend.name);
            SerializedObject data = new SerializedObject(video);
            Get(data, "autoPlay").boolValue = false;
            Get(data, "loop").boolValue = false;
            Get(data, "EnableAutomaticResync").boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();

            backend.layer = CaptureLayer;
            Need<MeshFilter>(backend).sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            MeshRenderer capture = Need<MeshRenderer>(backend);
            capture.enabled = false;
            capture.shadowCastingMode = ShadowCastingMode.Off;
            capture.receiveShadows = false;

            Animator animator = Need<Animator>(backend);
            animator.runtimeAnimatorController = AsoAssets.Load<RuntimeAnimatorController>(controller);
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.applyRootMotion = false;
        }

        private static void AVProScreen(GameObject backend)
        {
            SerializedObject data = new SerializedObject(Need<VRCAVProVideoScreen>(backend));
            Get(data, "videoPlayer").objectReferenceValue = backend.GetComponent<VRCAVProVideoPlayer>();
            Get(data, "materialIndex").intValue = 0;
            Get(data, "textureProperty").stringValue = "_MainTex";
            Get(data, "useSharedMaterial").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Speaker(GameObject target, Vector3 position, AsoSpeakerBackends backends, AsoSpeakerChannel channel, AsoAudioLinkRole role)
        {
            GameObject part = AsoAssets.Load<GameObject>(Parts + "Speaker.prefab");
            EditorUtility.CopySerialized(part.GetComponent<AudioSource>(), Need<AudioSource>(target));
            EditorUtility.CopySerialized(part.GetComponent<VRCSpatialAudioSource>(), Need<VRCSpatialAudioSource>(target));
            target.transform.localPosition = position;
            AsoSpeaker speaker = target.GetComponent<AsoSpeaker>();
            speaker.backends = backends;
            speaker.channel = channel;
            speaker.audioLinkRole = role;
            if (backends == AsoSpeakerBackends.Unity) return;
            SerializedObject data = new SerializedObject(Need<VRCAVProVideoSpeaker>(target));
            Get(data, "videoPlayer").objectReferenceValue = target.transform.root.GetComponentInChildren<VRCAVProVideoPlayer>(true);
            Get(data, "mode").intValue = (int)channel;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Dress(GameObject screen)
        {
            GameObject part = AsoAssets.Load<GameObject>(Parts + "Screen.prefab");
            Need<MeshFilter>(screen).sharedMesh = part.GetComponent<MeshFilter>().sharedMesh;
            EditorUtility.CopySerialized(part.GetComponent<MeshRenderer>(), Need<MeshRenderer>(screen));
            screen.transform.localScale = part.transform.localScale;
        }

        // Replaces a plain object of that name, the placeholder of an unfinished part.
        public static Transform Nest(Transform parent, string name, string path)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Transform present = parent.Find(name);
            if (source == null)
            {
                Debug.LogWarning("[asoyon] " + path + " does not exist, so " + parent.name + " is saved without it.");
                return present;
            }
            if (present != null && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(present.gameObject) == path) return present;
            Transform nested = ((GameObject)PrefabUtility.InstantiatePrefab(source, parent)).transform;
            nested.name = name;
            if (present == null) return nested;
            nested.SetSiblingIndex(present.GetSiblingIndex());
            Object.DestroyImmediate(present.gameObject);
            return nested;
        }

        public static void Overlays(GameObject root, string part = AsoScreenEditor.OverlayPart)
        {
            foreach (AsoScreen screen in root.GetComponentsInChildren<AsoScreen>(true))
            {
                Transform overlay = Nest(screen.transform, AsoBakeText.OverlayName, part);
                if (overlay != null) AsoScreenEditor.FitOverlay(screen, overlay);
            }
            Transform view = root.transform.Find("Controls/Overlay/Subtitles");
            if (view != null) ViewLines(view, part);
        }

        // The picture of the fullscreen view is one unit high, and the text is drawn after it.
        public static void ViewLines(Transform view, string part = AsoScreenEditor.OverlayPart)
        {
            Transform lines = Nest(view, AsoBakeText.OverlayName, part);
            if (lines == null) return;
            lines.localScale = AssetDatabase.LoadAssetAtPath<GameObject>(part).transform.localScale / PackagedScreenHeight;
            lines.GetComponent<Canvas>().sortingOrder = AsoUiBuilder.OverlayOrder + 1;
        }

        // The presets play something before the creator adds videos.
        private static void WithPlaylist(GameObject root)
        {
            AsoPlaylist list = Need<AsoPlaylist>(Holder(root.transform.Find("Content"), "Playlist").gameObject);
            list.playlistName = "Blender films";
            list.entries = new[]
            {
                Film("Big Buck Bunny", "https://www.youtube.com/watch?v=aqz-KE-bpKQ"),
                Film("Sintel", "https://www.youtube.com/watch?v=eRsGyueVLvQ"),
                Film("Tears of Steel", "https://www.youtube.com/watch?v=R6MlUcmOul8"),
            };
            AsoConfig config = root.GetComponent<AsoConfig>();
            config.autoplayPlaylist = list;
            config.autoplay = AsoAutoplay.Playlist;
            config.defaultRepeat = AsoRepeat.All;
        }

        private static AsoPlaylistEntry Film(string title, string url)
        {
            return new AsoPlaylistEntry { title = title, url = new VRCUrl(url) };
        }

        private static void Stream(GameObject root)
        {
            AsoConfig config = root.GetComponent<AsoConfig>();
            config.defaultBackend = AsoBackendChoice.AVPro;
            config.defaultLowLatency = true;
            config.defaultLocked = true;
            config.lockTier = AsoTier.Master;
        }

        private static void MultiScreen(GameObject root)
        {
            // Clear of the side panel, which is a metre wide.
            SideScreen(root, "Screen Left", new Vector3(-4.1f, ScreenHeight, -0.9f), -35f);
            SideScreen(root, "Screen Right", new Vector3(4.1f, ScreenHeight, -0.9f), 35f);
            // The left screen takes the usual place of the debug panel, so the panel goes above the middle screen.
            RectTransform debugPanel = root.GetComponentsInChildren<RectTransform>(true).First(item => item.name == "Debug Panel");
            Vector2 size = debugPanel.rect.size * AsoUiBuilder.DesktopScale;
            debugPanel.localPosition = new Vector3(size.x / 2f, ScreenBottom + PackagedScreenHeight + 0.1f + size.y, 0f);
            Overlays(root);
        }

        private static void SideScreen(GameObject root, string name, Vector3 position, float turn)
        {
            Transform screen = root.transform.Find(name);
            if (screen == null)
            {
                screen = ((GameObject)PrefabUtility.InstantiatePrefab(AsoAssets.Load<GameObject>(Parts + "Screen.prefab"), root.transform)).transform;
                screen.name = name;
            }
            screen.localPosition = position;
            screen.localRotation = Quaternion.Euler(0f, turn, 0f);
        }

        private static void MobileFirst(GameObject root)
        {
            AsoConfig config = root.GetComponent<AsoConfig>();
            config.defaultMaxResolution = 720;
            config.defaultMaxResolutionMobile = 480;
            config.publishGlobals = false;
        }

        private static void PickupScreen(GameObject root)
        {
            GameObject screen = Child(root, "Screen");
            Vector2 size = new Vector2(0.96f, 0.54f);
            screen.transform.localScale = new Vector3(size.x, size.y, 1f);
            screen.transform.localPosition = new Vector3(0f, 1.3f, 0f);
            Transform controls = Child(root, "Controls").transform;
            controls.localPosition = new Vector3(0f, 1.3f - size.y / 2f, 0f);
            controls.localScale = Vector3.one * (size.x / PackagedScreenWidth);
            Transform edge = Holder(screen.transform, "Controls Anchor");
            edge.localPosition = new Vector3(0f, -0.5f, 0f);
            Follow(controls, edge);

            Transform audio = Child(root, "Audio").transform;
            audio.localPosition = screen.transform.localPosition;
            audio.Find("Left").localPosition = new Vector3(-size.x / 2f, 0f, 0f);
            audio.Find("Right").localPosition = new Vector3(size.x / 2f, 0f, 0f);
            audio.Find("Center").localPosition = Vector3.zero;
            Follow(audio, screen.transform);

            BoxCollider collider = Need<BoxCollider>(screen);
            collider.size = new Vector3(1f, 1f, 0.03f);
            collider.center = Vector3.zero;
            Rigidbody body = Need<Rigidbody>(screen);
            body.useGravity = false;
            body.isKinematic = true;
            VRCPickup pickup = Need<VRCPickup>(screen);
            pickup.orientation = VRC_Pickup.PickupOrientation.Any;
            pickup.AutoHold = VRC_Pickup.AutoHoldMode.No;
            pickup.InteractionText = "Move the screen";
            Need<VRCObjectSync>(screen);
            Overlays(root);
        }

        // The follower stands exactly on its leader, so no offset has to deal with the uneven scale of the screen.
        private static void Follow(Transform follower, Transform leader)
        {
            ParentConstraint constraint = Need<ParentConstraint>(follower.gameObject);
            constraint.SetSources(new List<ConstraintSource> { new ConstraintSource { sourceTransform = leader, weight = 1f } });
            constraint.translationOffsets = new Vector3[1];
            constraint.rotationOffsets = new Vector3[1];
            constraint.translationAtRest = follower.localPosition;
            constraint.rotationAtRest = follower.localEulerAngles;
            constraint.locked = true;
            constraint.constraintActive = true;
        }

        private static Transform Holder(Transform parent, string name)
        {
            Transform holder = parent.Find(name);
            if (holder != null) return holder;
            holder = new GameObject(name).transform;
            holder.SetParent(parent, false);
            return holder;
        }

        internal static T Need<T>(GameObject target) where T : Component
        {
            T found = target.GetComponent<T>();
            return found != null ? found : target.AddComponent<T>();
        }

        private static GameObject Child(GameObject root, string path)
        {
            Transform child = root.transform.Find(path);
            if (child == null) throw new InvalidOperationException("Missing " + path + " in " + root.name);
            return child.gameObject;
        }

        private static SerializedProperty Get(SerializedObject data, string name)
        {
            SerializedProperty property = data.FindProperty(name);
            if (property == null) throw new InvalidOperationException("No field " + name + " on " + data.targetObject.GetType().Name);
            return property;
        }
    }
}
