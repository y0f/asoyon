// asoyon by y0f (jonathan)
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // A playing world resizes the render textures and fills their materials. Both are assets, so what play mode wrote would
    // stay in the project after every test of a world.
    [InitializeOnLoad]
    public static class AsoPlayModeAssets
    {
        // Entering play mode reloads the domain, and only the session outlives that.
        private const string Key = "Asoyon.AsoPlayModeAssets";

        [Serializable]
        private class Kept
        {
            public List<string> paths = new List<string>();
            public List<string> states = new List<string>();
        }

        static AsoPlayModeAssets()
        {
            EditorApplication.playModeStateChanged += Changed;
        }

        private static void Changed(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode) Keep();
            else if (change == PlayModeStateChange.EnteredEditMode) PutBack();
        }

        private static void Keep()
        {
            Kept kept = new Kept();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded) continue;
                foreach (Object asset in AsoSceneProcessor.InScene<AsoConfig>(scene).SelectMany(AsoPlayerTextures.Textures))
                {
                    string path = AssetDatabase.GetAssetPath(asset);
                    if (path == "" || kept.paths.Contains(path)) continue;
                    kept.paths.Add(path);
                    kept.states.Add(EditorJsonUtility.ToJson(asset));
                }
            }
            SessionState.SetString(Key, JsonUtility.ToJson(kept));
        }

        private static void PutBack()
        {
            string text = SessionState.GetString(Key, "");
            if (text == "") return;
            SessionState.EraseString(Key);
            Kept kept = JsonUtility.FromJson<Kept>(text);
            for (int i = 0; i < kept.paths.Count; i++)
            {
                Object asset = AssetDatabase.LoadMainAssetAtPath(kept.paths[i]);
                if (asset == null) continue;
                if (asset is RenderTexture texture) texture.Release();
                EditorJsonUtility.FromJsonOverwrite(kept.states[i], asset);
            }
        }
    }
}
