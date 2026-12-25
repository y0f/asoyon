// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.Linq;
using UdonSharpEditor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Asoyon.Editor
{
    public static class AsoMenuSetup
    {
        public const string PrefabPath = AsoAssets.Pkg + "/Runtime/Prefabs/asoyon.prefab";
        public const string PresetFolder = AsoAssets.Pkg + "/Runtime/Prefabs/Presets";
        public const string SchedulerName = "AsoyonScheduler";

        private const string Menu = "GameObject/asoyon/";
        private const float Distance = 5f;

        [MenuItem(Menu + "Video Player", false, 10)]
        private static void Player(MenuCommand command) { Create(PrefabPath, command); }

        [MenuItem(Menu + "Basic", false, 30)]
        private static void Basic(MenuCommand command) { Create(Preset("Basic"), command); }

        [MenuItem(Menu + "With Playlist", false, 31)]
        private static void WithPlaylist(MenuCommand command) { Create(Preset("With Playlist"), command); }

        [MenuItem(Menu + "Stream", false, 32)]
        private static void Stream(MenuCommand command) { Create(Preset("Stream"), command); }

        [MenuItem(Menu + "Multi-screen", false, 33)]
        private static void MultiScreen(MenuCommand command) { Create(Preset("Multi-screen"), command); }

        [MenuItem(Menu + "Mobile-first", false, 34)]
        private static void MobileFirst(MenuCommand command) { Create(Preset("Mobile-first"), command); }

        [MenuItem(Menu + "Pickup Screen", false, 35)]
        private static void PickupScreen(MenuCommand command) { Create(Preset("Pickup Screen"), command); }

        public static string Preset(string name)
        {
            return PresetFolder + "/" + name + ".prefab";
        }

        private static void Create(string path, MenuCommand command)
        {
            // From the hierarchy's context menu, Unity runs the command once per selected object.
            if (command.context != null && Selection.objects.Length > 1 && command.context != Selection.objects[0]) return;
            GameObject player = Create(path, command.context as GameObject);
            // The calls for the other selected objects still need the old selection.
            EditorApplication.delayCall += () => Finish(player);
        }

        private static void Finish(GameObject player)
        {
            if (player == null) return;
            Selection.activeGameObject = player;
            AsoValidatorWindow.Open();
        }

        public static GameObject Create(string path, GameObject parent)
        {
            Undo.SetCurrentGroupName("Create asoyon player");
            int group = Undo.GetCurrentGroup();
            GameObject player = (GameObject)PrefabUtility.InstantiatePrefab(AsoAssets.Load<GameObject>(path));
            Undo.RegisterCreatedObjectUndo(player, "Create asoyon player");
            GameObjectUtility.EnsureUniqueNameForSibling(player);
            StageUtility.PlaceGameObjectInCurrentStage(player);
            // An open prefab has one root and needs no scheduler: that belongs to the world scene.
            PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (parent == null && stage != null) parent = stage.prefabContentsRoot;
            if (parent != null) Undo.SetTransformParent(player.transform, parent.transform, "Create asoyon player");
            Place(player.transform, SceneView.lastActiveSceneView);

            AsoConfig config = player.GetComponent<AsoConfig>();
            if (stage == null) EnsureScheduler(player.scene);
            if (AsoPlayerTextures.Shared(config)) AsoPlayerTextures.MakeOwn(config);
            // Only one player may set the shader globals (ASO0007).
            bool taken = AsoSceneProcessor.InScene<AsoConfig>(player.scene).Any(other => other != config && other.publishGlobals);
            if (taken && config.publishGlobals)
            {
                Undo.RecordObject(config, "Create asoyon player");
                config.publishGlobals = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(config);
            }
            Undo.CollapseUndoOperations(group);
            return player;
        }

        public static AsoLoadScheduler EnsureScheduler(Scene scene)
        {
            List<AsoLoadScheduler> found = AsoSceneProcessor.InScene<AsoLoadScheduler>(scene);
            if (found.Count > 0) return found[0];
            GameObject holder = new GameObject(SchedulerName);
            SceneManager.MoveGameObjectToScene(holder, scene);
            Undo.RegisterCreatedObjectUndo(holder, "Create load scheduler");
            return UdonSharpUndo.AddComponent<AsoLoadScheduler>(holder);
        }

        // Places the player on the ground in front of the view. A quad is seen from its negative z side.
        private static void Place(Transform player, SceneView view)
        {
            if (view == null || view.camera == null) return;
            Transform camera = view.camera.transform;
            Vector3 forward = Vector3.ProjectOnPlane(camera.forward, Vector3.up);
            forward = forward.sqrMagnitude > 0.001f ? forward.normalized : Vector3.forward;
            Vector3 spot = camera.position + forward * Distance;
            float ground = Physics.RaycastAll(new Vector3(spot.x, camera.position.y, spot.z), Vector3.down, 50f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                .Where(hit => !hit.transform.IsChildOf(player)).Select(hit => hit.point.y).DefaultIfEmpty(float.NegativeInfinity).Max();
            spot.y = float.IsNegativeInfinity(ground) ? 0f : ground;
            player.SetPositionAndRotation(spot, Quaternion.LookRotation(forward, Vector3.up));
        }
    }
}
