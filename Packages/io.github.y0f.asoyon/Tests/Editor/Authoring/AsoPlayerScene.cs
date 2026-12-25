using System;
using System.Collections.Generic;
using System.Linq;
using Asoyon.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.SDKBase;

namespace Asoyon.Tests
{
    public sealed class AsoPlayerScene : IDisposable
    {
        public readonly Scene Scene;

        private readonly HashSet<string> assets = new HashSet<string>(Assets());

        public AsoPlayerScene()
        {
            Scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        public AsoConfig Add(string path = AsoMenuSetup.PrefabPath)
        {
            return AsoMenuSetup.Create(path, null).GetComponent<AsoConfig>();
        }

        public void Bake(bool mobile = false)
        {
            AsoSceneProcessor.Process(Scene, mobile);
        }

        // The bake removes the authoring component, so the player is found by its object.
        public static T Of<T>(GameObject player) where T : Component
        {
            return player.GetComponentInChildren<T>(true);
        }

        public static string[] Text(VRCUrl[] urls)
        {
            return urls.Select(url => url.Get()).ToArray();
        }

        public void Dispose()
        {
            CleanUp(assets);
        }

        // Deletes only the assets that the test made.
        internal static void CleanUp(HashSet<string> before)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (string path in Assets().OrderByDescending(path => path.Length))
            {
                if (!before.Contains(path)) AssetDatabase.DeleteAsset(path);
            }
        }

        internal static string[] Assets()
        {
            return AssetDatabase.GetAllAssetPaths().Where(path => path == AsoPlayerTextures.DataFolder || path.StartsWith(AsoPlayerTextures.DataFolder + "/")).ToArray();
        }
    }
}
