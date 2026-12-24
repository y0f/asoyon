// asoyon by y0f (jonathan)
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
    // The steps of a local build in the panel of the SDK, without the panel: it needs an account, these do not. Builds for the active platform.
    public static class AsoTestWorldBundle
    {
        public static void Build()
        {
            if (ConfigureProject()) throw new InvalidOperationException("The SDK has set up the project for this platform. Start the build again, so that the editor compiles with its symbols.");
            // The compile of the SDK gives up in this repository, because the programs of the tests belong to no player. Without this one, old programs go in.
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
