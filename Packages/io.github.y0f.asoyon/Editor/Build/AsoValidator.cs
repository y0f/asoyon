// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDKBase.Editor.BuildPipeline;

namespace Asoyon.Editor
{
    // Stops a VRChat SDK build while the scene has an error. Warnings do not stop it.
    public class AsoValidator : IVRCSDKBuildRequestedCallback
    {
        public int callbackOrder => 50;

        // Findings of one player, including those of the whole scene.
        public static IEnumerable<AsoFinding> Of(AsoConfig config)
        {
            return AsoValidatorRules.Check(config.gameObject.scene, EditorUserBuildSettings.activeBuildTarget).Where(finding => finding.Player == null || finding.Player == config);
        }

        // Implement both overloads: the interface's default body for a missing one allows the build.
        bool IVRCSDKBuildRequestedCallback.OnBuildRequested(VRCSDKRequestedBuildType type)
        {
            return Allow(type, EditorUserBuildSettings.activeBuildTarget);
        }

        bool IVRCSDKBuildRequestedCallback.OnBuildRequested(VRCSDKRequestedBuildType type, BuildTarget target)
        {
            return Allow(type, target);
        }

        private static bool Allow(VRCSDKRequestedBuildType type, BuildTarget target)
        {
            if (type != VRCSDKRequestedBuildType.Scene) return true;
            AsoValidatorScene scene = new AsoValidatorScene(EditorSceneManager.GetActiveScene(), target);
            if (scene.Players.Count > 0) Debug.Log("[asoyon] " + AsoAssets.Credit + ", version " + AsoAssets.Version + ", " + AsoAssets.Home);
            List<AsoFinding> findings = AsoValidatorRules.Check(scene);
            foreach (AsoFinding finding in findings)
            {
                string line = "[asoyon] " + finding.Code + ": " + finding.Message + "\n" + AsoValidatorCodes.Page(finding.Code);
                if (finding.Severity == MessageType.Error) Debug.LogError(line, finding.Target);
                else Debug.LogWarning(line, finding.Target);
            }
            if (findings.All(finding => finding.Severity != MessageType.Error)) return true;
            if (!Application.isBatchMode) AsoValidatorWindow.Open(target);
            return false;
        }
    }
}
