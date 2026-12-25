using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Asoyon.Editor;
using NUnit.Framework;
using UdonSharp;
using UdonSharpEditor;
using UnityEditor;
using UnityEditorInternal;

namespace Asoyon.Tests
{
    public class AsoAssetRuleTests
    {
        private const string Pkg = "Packages/io.github.y0f.asoyon";
        private const string Dev = "Assets/AsoyonDev";

        private static readonly string[] UdonAssemblies =
        {
            Pkg + "/Runtime/Core/Asoyon.Core.asmdef",
            Pkg + "/Runtime/Udon/Asoyon.Runtime.asmdef",
            Pkg + "/Tests/Udon/Asoyon.Tests.Udon.asmdef",
            Pkg + "/Samples/Demo/Asoyon.Demo.asmdef",
        };

        private static bool Hidden(string path)
        {
            string name = Path.GetFileName(path);
            return name.StartsWith(".") || name.EndsWith("~");
        }

        private static void Walk(string dir, List<string> entries)
        {
            foreach (string path in Directory.GetFileSystemEntries(dir))
            {
                if (Hidden(path)) continue;
                entries.Add(path.Replace('\\', '/'));
                if (Directory.Exists(path)) Walk(path, entries);
            }
        }

        [Test]
        public void EveryFileHasAMetaAndEveryMetaHasAFile()
        {
            List<string> entries = new List<string>();
            Walk(Pkg, entries);
            if (Directory.Exists(Dev)) Walk(Dev, entries);
            Assert.IsNotEmpty(entries);

            HashSet<string> all = new HashSet<string>(entries);
            List<string> problems = new List<string>();
            foreach (string path in entries)
            {
                if (path.EndsWith(".meta"))
                {
                    if (!all.Contains(path.Substring(0, path.Length - 5))) problems.Add("orphan meta: " + path);
                }
                else if (!all.Contains(path + ".meta"))
                {
                    problems.Add("no meta: " + path);
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        private static List<Type> BehaviourTypes()
        {
            List<Type> types = new List<Type>();
            foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name = assembly.GetName().Name;
                if (name != "Asoyon.Runtime" && name != "Asoyon.Tests.Udon" && name != "Asoyon.Demo") continue;
                types.AddRange(assembly.GetTypes().Where(t => typeof(UdonSharpBehaviour).IsAssignableFrom(t)));
            }
            return types;
        }

        [Test]
        public void EveryConcreteBehaviourHasExactlyOneProgramAssetAndAbstractOnesNone()
        {
            Dictionary<Type, List<string>> programs = new Dictionary<Type, List<string>>();
            List<string> problems = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:UdonSharpProgramAsset", new[] { Pkg }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                UdonSharpProgramAsset program = AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(path);
                Type type = program.sourceCsScript != null ? program.sourceCsScript.GetClass() : null;
                if (type == null)
                {
                    problems.Add("program asset without a behaviour class: " + path);
                    continue;
                }
                string expected = Path.ChangeExtension(AssetDatabase.GetAssetPath(program.sourceCsScript), ".asset");
                if (path != expected) problems.Add(path + " should be " + expected);
                if (!programs.ContainsKey(type)) programs[type] = new List<string>();
                programs[type].Add(path);
            }

            List<Type> types = BehaviourTypes();
            Assert.IsNotEmpty(types);
            foreach (Type type in types)
            {
                int count = programs.ContainsKey(type) ? programs[type].Count : 0;
                if (type.IsAbstract && count != 0) problems.Add("abstract " + type.Name + " has a program asset");
                if (!type.IsAbstract && count != 1) problems.Add(type.Name + " has " + count + " program assets");
            }
            foreach (Type type in programs.Keys)
            {
                if (!types.Contains(type)) problems.Add("program asset for a type outside the U# assemblies: " + type.FullName);
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void EveryUdonAssemblyHasItsDefinitionAsset()
        {
            foreach (string asmdefPath in UdonAssemblies)
            {
                AssemblyDefinitionAsset asmdef = AssetDatabase.LoadAssetAtPath<AssemblyDefinitionAsset>(asmdefPath);
                Assert.IsNotNull(asmdef, asmdefPath);
                UdonSharpAssemblyDefinition definition =
                    AssetDatabase.LoadAssetAtPath<UdonSharpAssemblyDefinition>(Path.ChangeExtension(asmdefPath, ".asset"));
                Assert.IsNotNull(definition, "no U# assembly definition next to " + asmdefPath);
                Assert.AreSame(asmdef, definition.sourceAssembly, asmdefPath);
            }

            string[] guids = AssetDatabase.FindAssets("t:UdonSharpAssemblyDefinition", new[] { Pkg });
            Assert.AreEqual(UdonAssemblies.Length, guids.Length);
        }

        [Test]
        public void EveryProgramAssetHasTheCurrentScriptVersion()
        {
            List<string> problems = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:UdonSharpProgramAsset", new[] { Pkg }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                UdonSharpProgramAsset program = AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(path);
                if (program.ScriptVersion != UdonSharpProgramVersion.CurrentVersion) problems.Add(path + " has script version " + program.ScriptVersion);
            }
            Assert.IsEmpty(problems, string.Join("\n", problems) + "\nRun Asoyon.Editor.AsoDevSkeleton.CreateMissingAssets.");
        }

        [Test]
        public void EverySerializedProgramOfThePackageIsTracked()
        {
            string[] tracked = AsoProgramCheck.Git("ls-files -- Assets/SerializedUdonPrograms").Split('\n');
            List<string> problems = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:UdonSharpProgramAsset", new[] { Pkg }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                SerializedObject program = new SerializedObject(AssetDatabase.LoadAssetAtPath<UdonSharpProgramAsset>(path));
                string serialized = AssetDatabase.GetAssetPath(program.FindProperty("serializedUdonProgramAsset").objectReferenceValue);
                string expected = "Assets/SerializedUdonPrograms/" + guid + ".asset";
                if (!tracked.Contains(expected) || !tracked.Contains(expected + ".meta")) problems.Add("git does not track " + expected + " for " + path);
                if (serialized != expected) problems.Add(path + " refers to '" + serialized + "' and not to " + expected);
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }
    }
}
