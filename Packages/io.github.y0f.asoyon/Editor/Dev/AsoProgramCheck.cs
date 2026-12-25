// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using VRC.Udon;
using VRC.Udon.Common.Interfaces;
using VRC.Udon.Serialization.OdinSerializer;
using Debug = UnityEngine.Debug;
using SerializationUtility = VRC.Udon.Serialization.OdinSerializer.SerializationUtility;

namespace Asoyon.Editor
{
    // UdonSharp numbers parameters and orders fields differently in each compile, so programs change without a change in the source.
    // Check, for CI, fails only on a program that does something else. DropNoise, before a commit, restores what is the same.
    public static class AsoProgramCheck
    {
        private const string Assets = "Assets";

        private static readonly Regex Number = new Regex(@"(?<=_)\d+(?=_|$)");
        private static readonly Regex ParameterName = new Regex(@"__\d+_(?=\w+__(param|ret)\b)");
        private static readonly Regex Compressed = new Regex(@"^  serializedProgramCompressedBytes: ([0-9a-f]+)\r?$", RegexOptions.Multiline);
        private static readonly Regex Node = new Regex(@"^    - Name: ?(?<name>.*)\r?\n      Entry: (?<entry>\d+)\r?\n      Data: ?(?<data>.*(\r?\n        .*)*)", RegexOptions.Multiline);

        public static void Check()
        {
            int stale = Compare().stale;
            if (stale > 0) Debug.LogError("[asoyon] " + stale + " serialized programs do not belong to their source. Compile and commit them.");
            if (stale > 0 && Application.isBatchMode) EditorApplication.Exit(1);
        }

        // One program sets the parameters of another by their numbered names, so the programs are restored together or not at all.
        [MenuItem("Tools/asoyon/Dev/Drop compile noise")]
        public static void DropNoise()
        {
            (List<string> same, int stale, int stalePrograms) = Compare();
            foreach (string path in same.Where(p => stalePrograms == 0 || !IsProgram(p))) Git("checkout -- \"" + path + "\"");
        }

        private static bool IsProgram(string path)
        {
            Type type = AssetDatabase.GetMainAssetTypeAtPath(path);
            return typeof(AbstractUdonProgramSource).IsAssignableFrom(type) || typeof(AbstractSerializedUdonProgramAsset).IsAssignableFrom(type);
        }

        private static (List<string> same, int stale, int stalePrograms) Compare()
        {
            string[] changed = Git("diff --name-only -z -- " + Assets + " " + AsoAssets.Pkg).Split('\0').Where(p => p.EndsWith(".asset", StringComparison.Ordinal) && File.Exists(p)).ToArray();
            List<string> same = new List<string>();
            int stale = 0;
            int stalePrograms = 0;
            foreach (string path in changed)
            {
                string difference = Difference(Git("show \":" + path + "\""), File.ReadAllText(path));
                if (difference == null)
                {
                    same.Add(path);
                    continue;
                }
                stale++;
                if (IsProgram(path)) stalePrograms++;
                Debug.Log("[asoyon] " + path + " differs: " + difference);
            }
            Debug.Log("[asoyon] " + (changed.Length - stale) + " of " + changed.Length + " changed assets differ only in what a compile renumbers.");
            return (same, stale, stalePrograms);
        }

        // The first real difference between two versions of an asset, or null.
        public static string Difference(string before, string after)
        {
            using (IEnumerator<string> a = Describe(before).GetEnumerator())
            using (IEnumerator<string> b = Describe(after).GetEnumerator())
            {
                while (true)
                {
                    bool more = a.MoveNext();
                    if (more != b.MoveNext()) return more ? "without " + a.Current : "with " + b.Current;
                    if (!more) return null;
                    if (a.Current != b.Current) return a.Current + " became " + b.Current;
                }
            }
        }

        public static IEnumerable<string> Describe(string asset)
        {
            Match program = Compressed.Match(asset);
            if (program.Success)
            {
                foreach (string line in Program(Unpack(program.Groups[1].Value))) yield return line;
                asset = ParameterName.Replace(asset.Remove(program.Index, program.Length), "__#_");
            }
            MatchCollection nodes = Node.Matches(asset);
            if (nodes.Count > 0)
            {
                foreach (string line in Tree(nodes).Replace("{$k=", "\n{$k=").Split('\n')) yield return line;
                asset = Node.Replace(asset, "");
            }
            foreach (string line in asset.Split('\n')) yield return line.TrimEnd('\r');
        }

        private static IUdonProgram Unpack(string hex)
        {
            byte[] bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            using (GZipStream zip = new GZipStream(new MemoryStream(bytes), CompressionMode.Decompress))
            using (MemoryStream plain = new MemoryStream())
            {
                zip.CopyTo(plain);
                return SerializationUtility.DeserializeValue<IUdonProgram>(plain.ToArray(), DataFormat.Binary);
            }
        }

        // The code in the order in which it is reached from its events. Fields and methods have no fixed order: a heap address is
        // named by its first use, where the variable is described, and a code address by the order of the places jumped to.
        private static IEnumerable<string> Program(IUdonProgram program)
        {
            yield return program.InstructionSetIdentifier + " " + program.InstructionSetVersion + " order " + program.UpdateOrder;
            Dictionary<uint, Variable> heap = Variables(program);
            Dictionary<uint, int> used = new Dictionary<uint, int>();
            Dictionary<uint, int> places = new Dictionary<uint, int>();
            Dictionary<uint, int> reached = new Dictionary<uint, int>();
            Queue<uint> open = new Queue<uint>();
            string Place(uint address)
            {
                if (!places.TryGetValue(address, out int place))
                {
                    places.Add(address, place = places.Count);
                    open.Enqueue(address);
                }
                return "@" + place;
            }

            string Use(uint operand)
            {
                if (used.TryGetValue(operand, out int id)) return "#" + id;
                used.Add(operand, used.Count);
                return "#" + used[operand] + " " + (heap.TryGetValue(operand, out Variable variable) ? variable.text + string.Join(",", variable.code.Select(Place)) : "nothing");
            }

            string Known(uint operand)
            {
                return used.TryGetValue(operand, out int id) ? "#" + id : heap.TryGetValue(operand, out Variable variable) ? variable.text : "nothing";
            }

            byte[] code = program.ByteCode;
            foreach (string name in program.EntryPoints.GetSymbols().OrderBy(Plain, StringComparer.Ordinal))
            {
                yield return "entry " + Plain(name) + (program.EntryPoints.HasExportedSymbol(name) ? " exported " : " ") + Place(program.EntryPoints.GetAddressFromSymbol(name));
                while (open.Count > 0)
                {
                    uint at = open.Dequeue();
                    yield return Place(at) + ":";
                    while (at < code.Length)
                    {
                        if (reached.TryGetValue(at, out int before))
                        {
                            yield return "on at " + before;
                            break;
                        }
                        List<Copy> copies = Copies(code, at, a => reached.ContainsKey(a) || places.ContainsKey(a));
                        if (copies.Count > 1)
                        {
                            for (int i = 0; i < copies.Count * 3; at += i % 3 == 2 ? 4u : 8u, i++) reached.Add(at, reached.Count);
                            foreach (Copy copy in copies.OrderBy(c => Known(c.to) + " from " + Known(c.from), StringComparer.Ordinal).ToArray())
                            {
                                string from = Use(copy.from);
                                yield return "copy " + from + " to " + Use(copy.to);
                            }
                            continue;
                        }
                        reached.Add(at, reached.Count);
                        uint operation = Word(code, at);
                        at += 4;
                        string line = operation.ToString(CultureInfo.InvariantCulture);
                        if (Operands(operation))
                        {
                            uint operand = Word(code, at);
                            at += 4;
                            line += " " + (operation == JUMP || operation == JUMP_IF_FALSE ? Place(operand) : Use(operand));
                        }
                        yield return line;
                        if (operation == JUMP || operation == JUMP_INDIRECT) break;
                    }
                }
            }

            List<string> rest = heap.Where(v => !used.ContainsKey(v.Key)).Select(v => "unused " + v.Value.text).ToList();
            for (uint at = 0; at < code.Length; at += Operands(Word(code, at)) ? 8u : 4u)
            {
                if (reached.ContainsKey(at)) continue;
                uint operation = Word(code, at);
                bool variable = Operands(operation) && operation != JUMP && operation != JUMP_IF_FALSE;
                rest.Add("unreached " + operation + (variable && heap.TryGetValue(Word(code, at + 4), out Variable of) ? " " + of.text : ""));
            }
            rest.Sort(StringComparer.Ordinal);
            foreach (string line in rest) yield return line;
        }

        private struct Copy
        {
            public uint from, to;
        }

        // UdonSharp writes the arguments of a call in no fixed order, so the copies that follow each other may trade places.
        private static List<Copy> Copies(byte[] code, uint at, Func<uint, bool> target)
        {
            List<Copy> run = new List<Copy>();
            for (uint start = at; at + 20 <= code.Length && (at == start || !target(at)); at += 20)
            {
                if (Word(code, at) != PUSH || Word(code, at + 8) != PUSH || Word(code, at + 16) != COPY) break;
                Copy next = new Copy { from = Word(code, at + 4), to = Word(code, at + 12) };
                if (run.Any(c => c.to == next.to || c.to == next.from || c.from == next.to)) break;
                run.Add(next);
            }
            return run;
        }

        private struct Variable
        {
            public string text;
            // Where calls return to and what a switch jumps to.
            public uint[] code;
        }

        private const uint PUSH = 1;
        private const uint JUMP_IF_FALSE = 4;
        private const uint JUMP = 5;
        private const uint EXTERN = 6;
        private const uint ANNOTATION = 7;
        private const uint JUMP_INDIRECT = 8;
        private const uint COPY = 9;

        private static bool Operands(uint operation)
        {
            return operation == PUSH || operation == JUMP_IF_FALSE || operation == JUMP || operation == EXTERN || operation == ANNOTATION || operation == JUMP_INDIRECT;
        }

        private static uint Word(byte[] code, uint at)
        {
            return (uint)(code[at] << 24 | code[at + 1] << 16 | code[at + 2] << 8 | code[at + 3]);
        }

        private static Dictionary<uint, Variable> Variables(IUdonProgram program)
        {
            Dictionary<string, string> synced = program.SyncMetadataTable.GetAllSyncMetadata()
                .ToDictionary(m => m.Name, m => " synced " + string.Join(",", m.Properties.Select(p => p.Name + "/" + p.InterpolationAlgorithm)));
            Dictionary<uint, string> names = program.SymbolTable.GetSymbols().ToDictionary(n => program.SymbolTable.GetAddressFromSymbol(n));
            List<(uint address, IStrongBox value, Type type)> values = new List<(uint, IStrongBox, Type)>();
            program.Heap.DumpHeapObjects(values);
            Dictionary<uint, Variable> found = new Dictionary<uint, Variable>();
            foreach ((uint address, IStrongBox value, Type type) in values)
            {
                string name = names.TryGetValue(address, out string known) ? known : "";
                Variable variable = new Variable { code = name.StartsWith(CODE_ADDRESS, StringComparison.Ordinal) ? value.Value as uint[] ?? new[] { (uint)value.Value } : new uint[0] };
                variable.text = Plain(name) + (name != "" && program.SymbolTable.HasExportedSymbol(name) ? " exported" : "") + (synced.TryGetValue(name, out string sync) ? sync : "")
                    + " " + type + " = " + (variable.code.Length > 0 ? "" : Written(value.Value));
                found.Add(address, variable);
            }
            return found;
        }

        private const string CODE_ADDRESS = "__gintnl_SystemUInt32";

        private static string Written(object value)
        {
            if (value == null) return "null";
            if (value is string text) return "\"" + ParameterName.Replace(text, "__#_") + "\"";
            if (value is bool) return value.ToString();
            if (value is IFormattable number) return number.ToString(null, CultureInfo.InvariantCulture);
            return ParameterName.Replace(Encoding.UTF8.GetString(SerializationUtility.SerializeValue(value, DataFormat.JSON)), "__#_");
        }

        // The compiler numbers its own names; those of fields and events have no leading "__".
        private static string Plain(string name)
        {
            return name.StartsWith("__", StringComparison.Ordinal) ? Number.Replace(name, "#") : name;
        }

        // Odin's node list as one text: the entries of a dictionary sorted, and a reference replaced by what it points to.
        private static string Tree(MatchCollection nodes)
        {
            Dictionary<string, string> known = new Dictionary<string, string>();
            Stack<List<string>> open = new Stack<List<string>>();
            Stack<string> heads = new Stack<string>();
            open.Push(new List<string>());
            foreach (Match node in nodes)
            {
                string name = node.Groups["name"].Value.Trim();
                string data = Regex.Replace(node.Groups["data"].Value, @"\s+", " ").Trim();
                switch (node.Groups["entry"].Value)
                {
                    case ENTRY_START_NODE:
                    case ENTRY_START_ARRAY:
                        open.Push(new List<string>());
                        heads.Push(node.Groups["entry"].Value + "|" + name + "|" + data);
                        break;
                    case ENTRY_END_NODE:
                    case ENTRY_END_ARRAY:
                        List<string> inside = open.Pop();
                        string[] head = heads.Pop().Split(new[] { '|' }, 3);
                        bool array = head[0] == ENTRY_START_ARRAY;
                        if (array && inside.All(i => i.StartsWith("{$k=", StringComparison.Ordinal))) inside.Sort(StringComparer.Ordinal);
                        int bar = head[2].IndexOf('|');
                        string text = "{" + string.Join(";", inside) + (array ? "" : "}" + head[2].Substring(bar + 1));
                        if (bar > 0) known[head[2].Substring(0, bar)] = text;
                        open.Peek().Add(head[1] == "" ? text : head[1] + "=" + text);
                        break;
                    case ENTRY_REFERENCE:
                        open.Peek().Add(name + "=" + (known.TryGetValue(data, out string there) ? there : "outer"));
                        break;
                    default:
                        open.Peek().Add(name + "=" + data);
                        break;
                }
            }
            return string.Join(";", open.Peek());
        }

        private const string ENTRY_START_NODE = "7";
        private const string ENTRY_END_NODE = "8";
        private const string ENTRY_REFERENCE = "9";
        private const string ENTRY_START_ARRAY = "12";
        private const string ENTRY_END_ARRAY = "13";

        public static string Git(string arguments)
        {
            ProcessStartInfo start = new ProcessStartInfo("git", arguments) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
            using (Process git = Process.Start(start))
            {
                string output = git.StandardOutput.ReadToEnd();
                git.WaitForExit();
                if (git.ExitCode != 0) throw new InvalidOperationException("git " + arguments + " failed with " + git.ExitCode);
                return output;
            }
        }
    }
}
