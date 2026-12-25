// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using PackageInfo = UnityEditor.PackageManager.PackageInfo;

namespace Asoyon.Editor
{
    // The speed clip of the AVPro backend is bound to a class that exists only in the VRChat client; the stub supplies it.
    // Other player packages install the same stub to the same folder, so an existing type or file is never written twice.
    [InitializeOnLoad]
    public static class AsoAVProStubInstaller
    {
        public const string StubType = "RenderHeads.Media.AVProVideo.MediaPlayer, AVProVideo.Runtime";
        public const string Destination = "Assets/AvProVideo";

        private const string Source = "Samples~/AVProStubs";
        private const string Script = "Runtime/Scripts/Components/MediaPlayer.cs";
        private const string DoneKey = "Asoyon.AVProStub";

        static AsoAVProStubInstaller()
        {
            if (Application.isBatchMode) return;
            EditorApplication.delayCall += InstallOnce;
        }

        public static bool Present
        {
            get { return Type.GetType(StubType, false) != null; }
        }

        // Copying the stub starts a recompile, so never call this during a build.
        public static bool Install()
        {
            if (Present) return false;
            PackageInfo package = PackageInfo.FindForAssembly(typeof(AsoAVProStubInstaller).Assembly);
            if (!InstallFrom(package == null ? null : Path.Combine(package.resolvedPath, Source), Destination)) return false;
            AssetDatabase.Refresh();
            Debug.Log("[asoyon] Installed the AVPro stub to " + Destination + ".");
            return true;
        }

        // With compile errors the type is missing although the stub is on disk, so the file is checked too.
        // The .asmdef keeps the file name other packages use: Unity refuses two assembly definitions in one folder.
        public static bool InstallFrom(string source, string destination)
        {
            if (File.Exists(Path.Combine(destination, Script))) return false;
            if (source == null || !Directory.Exists(source))
            {
                Debug.LogWarning("[asoyon] The AVPro stub was not found in the package; speed on AVPro will not work.");
                return false;
            }
            Copy(source, destination);
            return true;
        }

        // Copies the .meta files too: the clip finds the class by the GUID in MediaPlayer.cs.meta.
        public static void Copy(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (string file in Directory.GetFiles(source))
            {
                string target = Path.Combine(destination, Path.GetFileName(file));
                if (!File.Exists(target)) File.Copy(file, target);
            }
            foreach (string directory in Directory.GetDirectories(source))
            {
                Copy(directory, Path.Combine(destination, Path.GetFileName(directory)));
            }
        }

        private static void InstallOnce()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                EditorApplication.delayCall += InstallOnce;
                return;
            }
            if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
            if (EditorUserSettings.GetConfigValue(DoneKey) == "1") return;
            EditorUserSettings.SetConfigValue(DoneKey, "1");
            Install();
        }
    }
}
