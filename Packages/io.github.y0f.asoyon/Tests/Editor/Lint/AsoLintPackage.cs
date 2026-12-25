using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using UnityEditor.Compilation;
using VRC.Udon.Editor;

namespace Asoyon.Tests
{
    // The lint input for the package as Unity sees it: the runtime source folders, the references and symbols of the
    // runtime assemblies, and the event names of the Udon node registry.
    public static class AsoLintPackage
    {
        public const string Root = "Packages/io.github.y0f.asoyon";

        private const string EventPrefix = "Event_";

        private static readonly string[] Folders = { "Runtime/Core", "Runtime/Udon" };
        private static readonly string[] Assemblies = { "Asoyon.Core", "Asoyon.Runtime" };

        private static List<MetadataReference> _references;
        private static List<string> _defines;
        private static HashSet<string> _events;
        private static List<AsoLintFinding> _findings;

        public static AsoLintInput Empty()
        {
            if (_references == null) Load();
            AsoLintInput input = new AsoLintInput();
            input.References.AddRange(_references);
            foreach (string name in _events) input.Events.Add(name);
            return input;
        }

        public static AsoLintInput Input()
        {
            AsoLintInput input = Empty();
            input.Defines.AddRange(_defines);
            foreach (string folder in Folders)
            {
                string path = Root + "/" + folder;
                foreach (string file in Directory.GetFiles(path, "*.cs", SearchOption.AllDirectories))
                {
                    string relative = file.Replace('\\', '/').Substring(Root.Length + 1);
                    input.Sources[relative] = File.ReadAllText(file);
                }
            }
            return input;
        }

        public static List<AsoLintFinding> Findings()
        {
            return _findings ?? (_findings = AsoLint.Run(Input()));
        }

        private static void Load()
        {
            HashSet<string> paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> defines = new List<string>();
            foreach (Assembly assembly in CompilationPipeline.GetAssemblies(AssembliesType.Editor))
            {
                if (!Assemblies.Contains(assembly.name)) continue;
                foreach (string reference in assembly.allReferences)
                {
                    if (!Assemblies.Contains(Path.GetFileNameWithoutExtension(reference))) paths.Add(Path.GetFullPath(reference));
                }
                foreach (string define in assembly.defines)
                {
                    if (!defines.Contains(define)) defines.Add(define);
                }
            }
            if (paths.Count == 0) throw new InvalidOperationException("The runtime assemblies of asoyon are not in the compilation pipeline.");

            // UdonNodeDefinition is in VRC.Udon.Graph.dll, which the asmdef does not reference, so it is read by reflection.
            HashSet<string> events = new HashSet<string>();
            object definitions = typeof(UdonEditorManager).GetMethod("GetNodeDefinitions", new[] { typeof(string) })
                .Invoke(UdonEditorManager.Instance, new object[] { EventPrefix });
            foreach (object definition in (IEnumerable)definitions)
            {
                Type type = definition.GetType();
                string name = (string)(type.GetField("fullName")?.GetValue(definition) ?? type.GetProperty("fullName").GetValue(definition));
                if (name != EventPrefix + "Custom") events.Add(name.Substring(EventPrefix.Length));
            }

            _references = paths.Select(p => (MetadataReference)MetadataReference.CreateFromFile(p)).ToList();
            _defines = defines;
            _events = events;
        }
    }
}
