// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.IO;
using Asoyon.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Networking;
using VRC.Editor;
using VRC.SDKBase.Editor;
using VRC.SDKBase.Editor.BuildPipeline;

namespace Asoyon.TestWorld
{
    // The SDK panel's local build without the panel, which needs an account. Builds for the active platform.
    public static class AsoTestWorldBundle
    {
        public static void Build()
        {
            if (ConfigureProject()) throw new InvalidOperationException("The SDK has set up the project for this platform. Start the build again, so that the editor compiles with its symbols.");
            // The SDK's own compile gives up here, because the test programs belong to no player, and old programs would be built in.
            AsoDevSkeleton.CompileUdon();
            EditorSceneManager.OpenScene(AsoTestWorldBuilder.ScenePath, OpenSceneMode.Single);
            if (!VRCBuildPipelineCallbacks.OnVRCSDKBuildRequested(VRCSDKRequestedBuildType.Scene)) throw new InvalidOperationException("A check stopped the build.");

            VRC_SdkBuilder.shouldBuildUnityPackage = false;
            VRC_SdkBuilder.PreBuildBehaviourPackaging();
            if (!VRC_SdkBuilder.RunExportSceneResource()) throw new InvalidOperationException("The SDK did not build the world.");
            string bundle = UnityWebRequest.UnEscapeURL(EditorPrefs.GetString("lastVRCPath"));
            Debug.Log("[asoyon] Test world for " + EditorUserBuildSettings.activeBuildTarget + ": " + bundle + ", " + new FileInfo(bundle).Length + " bytes.");
        }

        private static bool ConfigureProject()
        {
            NamedBuildTarget target = NamedBuildTarget.FromBuildTargetGroup(EditorUserBuildSettings.selectedBuildTargetGroup);
            string before = PlayerSettings.GetScriptingDefineSymbols(target);
            if (!UpdateLayers.AreLayersSetup()) UpdateLayers.SetupEditorLayers();
            if (!UpdateLayers.IsCollisionLayerMatrixSetup()) UpdateLayers.SetupCollisionLayerMatrix();
            EnvConfig.ConfigurePlayerSettings();
            AssetDatabase.SaveAssets();
            return PlayerSettings.GetScriptingDefineSymbols(target) != before;
        }
    }
}
