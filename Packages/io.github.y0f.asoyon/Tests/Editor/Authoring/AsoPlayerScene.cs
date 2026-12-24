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
    // A new scene with players from the real prefab.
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

        // The authoring component is gone after the bake, so the player is found by its object.
        public static T Of<T>(GameObject player) where T : Component
        {
            return player.GetComponentInChildren<T>(true);
        }

        public static string[] Text(VRCUrl[] urls)
        {
            return urls.Select(url => url.Get()).ToArray();
        }

        // Assets the test made go, those of the project stay.
        public void Dispose()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (string path in Assets().OrderByDescending(path => path.Length))
            {
                if (!assets.Contains(path)) AssetDatabase.DeleteAsset(path);
            }
        }

        private static string[] Assets()
        {
            return AssetDatabase.GetAllAssetPaths().Where(path => path == AsoPlayerTextures.DataFolder || path.StartsWith(AsoPlayerTextures.DataFolder + "/")).ToArray();
        }
    }
}
