// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Asoyon.Editor
{
    // Play mode resizes the render textures and fills their materials. Both are assets, so the changes would persist without this.
    [InitializeOnLoad]
    public static class AsoPlayModeAssets
    {
        // SessionState survives the domain reload on entering play mode; static fields do not.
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
