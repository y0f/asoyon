// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.Udon;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // Must run before UdonSharp copies its proxies into their UdonBehaviours.
    public class AsoSceneProcessor : IProcessSceneWithReport
    {
        public int callbackOrder => -1000;

        public void OnProcessScene(Scene scene, BuildReport report)
        {
            Process(scene, MobileTarget);
        }

        public static bool MobileTarget =>
            EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android || EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS;

        public static void Process(Scene scene, bool mobile)
        {
            HashSet<int> before = UdonBehaviours(scene);
            List<AsoConfig> configs = InScene<AsoConfig>(scene);
            List<AsoPlayerParts> players = new List<AsoPlayerParts>();
            foreach (AsoConfig config in configs)
            {
                AsoPlayerParts parts = new AsoPlayerParts(config);
                if (parts.Missing.Count > 0)
                {
                    throw new BuildFailedException("[asoyon] ASO0001: the player '" + AsoPlayerParts.PathOf(config) + "' lacks " + string.Join(", ", parts.Missing) + ". Restore them from asoyon.prefab.");
                }
                players.Add(parts);
            }

            if (players.Count > 0) Bake(scene, players, mobile);

            foreach (MonoBehaviour authoring in Authoring(scene)) Object.DestroyImmediate(authoring);

            List<MonoBehaviour> left = Authoring(scene);
            if (left.Count > 0)
            {
                throw new BuildFailedException("[asoyon] ASO0013: authoring components are still in the scene: " + string.Join(", ", left.Select(AsoPlayerParts.PathOf)));
            }
            if (!before.SetEquals(UdonBehaviours(scene)))
            {
                throw new BuildFailedException("[asoyon] ASO0016: scene processing changed the set of UdonBehaviours.");
            }
        }

        public static List<T> InScene<T>(Scene scene)
        {
            List<T> found = new List<T>();
            foreach (GameObject root in scene.GetRootGameObjects()) found.AddRange(root.GetComponentsInChildren<T>(true));
            return found;
        }

        private static void Bake(Scene scene, List<AsoPlayerParts> players, bool mobile)
        {
            AsoSceneLinks links = new AsoSceneLinks(scene, players);
            AsoLoadScheduler scheduler = InScene<AsoLoadScheduler>(scene).FirstOrDefault();
            // The validator reports this before a build, but does not run before play mode.
            if (scheduler == null) Debug.LogError("[asoyon] ASO0005: the scene has no load scheduler, so no video will load. Select the player and press 'Create it'.", players[0].Config);
            AsoTextureClaims claims = new AsoTextureClaims();
            foreach (AsoPlayerParts parts in players)
            {
                AsoSceneLinks.Links own = links.Of(parts);
                AsoBakePlayer.Bake(parts, own, scheduler);
                AsoBakeMedia.Bake(parts, own, claims, mobile);
                AsoBakeContent.Bake(parts);
                AsoBakeText.Bake(parts, own);
                AsoBakeInterface.Bake(parts, own, mobile);
            }
        }

        private static HashSet<int> UdonBehaviours(Scene scene)
        {
            return new HashSet<int>(InScene<UdonBehaviour>(scene).Select(udon => udon.GetInstanceID()));
        }

        private static List<MonoBehaviour> Authoring(Scene scene)
        {
            return InScene<MonoBehaviour>(scene).Where(b => b != null && b.GetType().Assembly == typeof(AsoConfig).Assembly).ToList();
        }
    }
}
