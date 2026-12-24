// asoyon by y0f (jonathan)
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VRC.SDKBase.Editor.BuildPipeline;

namespace Asoyon.Editor
{
    // Stops a build of the VRChat SDK while the scene has an error. A warning never stops it.
    public class AsoValidator : IVRCSDKBuildRequestedCallback
    {
        public int callbackOrder => 50;

        // What the inspector of one player shows.
        public static IEnumerable<AsoFinding> Of(AsoConfig config)
        {
            return AsoValidatorRules.Check(config.gameObject.scene, EditorUserBuildSettings.activeBuildTarget).Where(finding => finding.Player == null || finding.Player == config);
        }

        // Both are written out: with one missing, the default body of the interface would answer that all is well.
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
            List<AsoFinding> findings = AsoValidatorRules.Check(EditorSceneManager.GetActiveScene(), target);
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
