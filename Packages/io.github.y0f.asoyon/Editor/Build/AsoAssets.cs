// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    // Defaults for a player whose settings name no other asset.
    public static class AsoAssets
    {
        public const string Pkg = "Packages/io.github.y0f.asoyon";
        public const string Home = "https://github.com/y0f/asoyon";
        public const string Credit = "asoyon by y0f (jonathan)";

        public static string Version => UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(AsoAssets).Assembly).version;

        public const string OutputTexture = Pkg + "/Runtime/RenderTextures/asoyon Output.asset";
        public const string GlobalTexture = Pkg + "/Runtime/RenderTextures/asoyon Global.asset";
        public const string RawTexture = Pkg + "/Runtime/RenderTextures/asoyon Raw.asset";
        public const string Screen = Pkg + "/Runtime/Materials/asoyon Screen.mat";
        public const string ScreenGI = Pkg + "/Runtime/Materials/asoyon Screen GI.mat";
        public const string Screen360 = Pkg + "/Runtime/Materials/asoyon Screen 360.mat";
        public const string Skybox = Pkg + "/Runtime/Materials/asoyon Skybox.mat";
        public const string CaptureShader = Pkg + "/Runtime/Shaders/Capture.shader";
        public const string UnityController = Pkg + "/Runtime/Animators/asoyon Unity.controller";
        public const string AVProController = Pkg + "/Runtime/Animators/asoyon AVPro.controller";

        // In the order of AsoK.TEX_*.
        public static readonly string[] StateTextures =
        {
            Pkg + "/Runtime/Textures/asoyon Standby.png",
            Pkg + "/Runtime/Textures/asoyon Loading.png",
            Pkg + "/Runtime/Textures/asoyon Error.png",
            Pkg + "/Runtime/Textures/asoyon Blocked.png",
            Pkg + "/Runtime/Textures/asoyon Rate Limited.png",
            Pkg + "/Runtime/Textures/asoyon Audio Only.png",
        };

        public static T Load<T>(string path) where T : Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null) throw new FileNotFoundException("[asoyon] The package is incomplete, reinstall it. Missing: " + path);
            return asset;
        }
    }
}
