// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.IO;
using UdonSharp;
using UdonSharp.Compiler;
using UdonSharpEditor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Asoyon.Editor
{
    public static class AsoDevSkeleton
    {

        private static readonly string[] UdonAssemblies =
        {
            AsoAssets.Pkg + "/Runtime/Core/Asoyon.Core.asmdef",
            AsoAssets.Pkg + "/Runtime/Udon/Asoyon.Runtime.asmdef",
            AsoAssets.Pkg + "/Tests/Udon/Asoyon.Tests.Udon.asmdef",
            AsoAssets.Pkg + "/Samples/Demo/Asoyon.Demo.asmdef",
        };

        private const string TestBehaviours = AsoAssets.Pkg + "/Tests/Udon";

        private static readonly string[] BehaviourFolders = { AsoAssets.Pkg + "/Runtime/Udon", TestBehaviours, AsoAssets.Pkg + "/Samples/Demo" };

        public static void CreateMissingAssets()
        {
            int created = 0;
            foreach (string asmdefPath in UdonAssemblies)
            {
                string assetPath = Path.ChangeExtension(asmdefPath, ".asset");
                if (File.Exists(assetPath)) continue;
                AssemblyDefinitionAsset asmdef = AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(asmdefPath);
                if (asmdef == null) throw new InvalidOperationException("Missing asmdef " + asmdefPath);
                UdonSharpAssemblyDefinition definition = ScriptableObject.CreateInstance<UdonSharpAssemblyDefinition>();
                definition.sourceAssembly = asmdef;
                CreateInPackage(definition, assetPath);
                created++;
            }

            foreach (string guid in AssetDatabase.FindAssets("t:MonoScript", BehaviourFolders))
            {
                string scriptPath = AssetDatabase.GUIDToAssetPath(guid);
                MonoScript script = AssetDatabase.LoadAssetAtPath<MonoScript>(scriptPath);
                Type type = script != null ? script.GetClass() : null;
                if (type == null || type.IsAbstract || !typeof(UdonSharpBehaviour).IsAssignableFrom(type)) continue;
                string assetPath = Path.ChangeExtension(scriptPath, ".asset");
                if (File.Exists(assetPath))
                {
                    RaiseTestVersion(AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(assetPath), assetPath);
                    continue;
                }
                UdonSharpProgramAsset program = ScriptableObject.CreateInstance<UdonSharpProgramAsset>();
                program.sourceCsScript = script;
                RaiseTestVersion(program, assetPath);
                CreateInPackage(program, assetPath);
                created++;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[asoyon] Created " + created + " UdonSharp assets.");
        }

        // UdonSharp's upgrader leaves out test assemblies, and it refuses to copy the proxy of a program with an older script version.
        private static void RaiseTestVersion(UdonSharpProgramAsset program, string assetPath)
        {
            if (assetPath.StartsWith(TestBehaviours + "/")) program.ScriptVersion = UdonSharpProgramVersion.CurrentVersion;
        }

        public static void CompileUdon()
        {
            UdonSharpCompilerV1.CompileSync(new UdonSharpCompileOptions());
            bool failed = UdonSharpProgramAsset.AnyUdonSharpScriptHasError();
            if (failed) Debug.LogError("[asoyon] UdonSharp compile FAILED.");
            else Debug.Log("[asoyon] UdonSharp compile OK: " + UdonSharpProgramAsset.GetAllUdonSharpPrograms().Length + " programs.");
            if (failed && Application.isBatchMode) EditorApplication.Exit(1);
        }

        // AssetDatabase.CreateAsset refuses paths under Packages, so the asset is created under Assets and moved.
        internal static void CreateInPackage(UnityEngine.Object asset, string assetPath)
        {
            string tempPath = "Assets/aso_" + Guid.NewGuid().ToString("N") + ".asset";
            AssetDatabase.CreateAsset(asset, tempPath);
            string error = AssetDatabase.MoveAsset(tempPath, assetPath.Replace('\\', '/'));
            if (string.IsNullOrEmpty(error)) return;
            AssetDatabase.DeleteAsset(tempPath);
            throw new InvalidOperationException("Could not create " + assetPath + ": " + error);
        }
    }
}
