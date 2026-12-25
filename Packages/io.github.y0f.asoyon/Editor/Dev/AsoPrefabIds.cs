// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;

namespace Asoyon.Editor
{
    // Unity numbers the objects of a new prefab at random, and overrides name their object by that number.
    // Here a rebuilt prefab gets its numbers from the names of its objects, so overrides survive an update.
    public static class AsoPrefabIds
    {
        private const string Reference = @"\{fileID: (-?\d+)\}";

        private static readonly Regex Start = new Regex(@"^(?=--- !u!)", RegexOptions.Multiline);
        private static readonly Regex Header = new Regex(@"^--- !u!(\d+) &(-?\d+)( stripped)?");
        private static readonly Regex Local = new Regex(Reference);

        private sealed class Part
        {
            public int type;
            public long id;
            public bool stripped;
            public string text, path;

            public long Points(string field)
            {
                Match match = Regex.Match(text, @"^ +" + field + ": " + Reference, RegexOptions.Multiline);
                return match.Success ? long.Parse(match.Groups[1].Value) : 0;
            }

            public long[] List(string field, string item)
            {
                Match match = Regex.Match(text, @"^  " + field + @":\r?\n((  - .*\r?\n)*)", RegexOptions.Multiline);
                return Regex.Matches(match.Groups[1].Value, item + Reference).Cast<Match>().Select(m => long.Parse(m.Groups[1].Value)).ToArray();
            }

            public string Field(string field)
            {
                return Regex.Match(text, @"^ +" + field + @": (.*?)\r?$", RegexOptions.Multiline).Groups[1].Value;
            }

            // The guid of the script or the nested prefab.
            public string Asset(string field)
            {
                return Regex.Match(text, field + @": \{fileID: -?\d+,\s+guid: (\w+)").Groups[1].Value;
            }
        }

        public static void Apply(string path)
        {
            File.WriteAllText(path, ByName(File.ReadAllText(path)));
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        public static string ByName(string prefab)
        {
            string[] texts = Start.Split(prefab);
            List<Part> parts = texts.Skip(1).Select(Read).ToList();
            Dictionary<long, Part> byId = parts.ToDictionary(p => p.id);
            Dictionary<long, Part> transforms = parts.Where(p => p.type == 4 || p.type == 224).ToDictionary(p => p.stripped ? p.Points("m_PrefabInstance") : p.Points("m_GameObject"));
            foreach (Part root in parts.Where(p => p.type == 1 && transforms[p.id].Points("m_Father") == 0)) Name(root, root.Field("m_Name"), byId, transforms);

            Dictionary<long, long> renumbered = new Dictionary<long, long>();
            foreach (Part part in parts.Where(p => !p.stripped))
            {
                if (part.path == null) throw new InvalidOperationException("No name for object " + part.id);
                renumbered.Add(part.id, Number(part.path));
            }
            // Unity finds an object of a nested prefab by the XOR of its number there and that of the nesting.
            foreach (Part part in parts.Where(p => p.stripped))
            {
                long source = long.Parse(Regex.Match(part.text, @"m_CorrespondingSourceObject: \{fileID: (-?\d+)").Groups[1].Value);
                renumbered.Add(part.id, (renumbered[part.Points("m_PrefabInstance")] ^ source) & long.MaxValue);
            }
            if (renumbered.Values.Distinct().Count() != parts.Count) throw new InvalidOperationException("Two objects got the same number");

            // The order in which Unity writes them.
            List<Part> order = new List<Part>();
            foreach (Part item in parts.Where(p => p.type == 1 && !p.stripped).OrderBy(p => renumbered[p.id]))
            {
                order.Add(item);
                order.AddRange(item.List("m_Component", "component: ").Select(id => byId[id]));
            }
            order.AddRange(parts.Where(p => p.type == 1001).OrderBy(p => renumbered[p.id]).SelectMany(p => parts.Where(s => s == p || s.stripped && s.Points("m_PrefabInstance") == p.id).OrderBy(s => s.stripped)));
            if (order.Count != parts.Count) throw new InvalidOperationException("An object belongs to nothing");

            StringBuilder result = new StringBuilder(texts[0]);
            foreach (Part part in order)
            {
                string text = Header.Replace(part.text, m => "--- !u!" + part.type + " &" + renumbered[part.id] + m.Groups[3].Value);
                result.Append(Local.Replace(text, m => renumbered.TryGetValue(long.Parse(m.Groups[1].Value), out long id) ? "{fileID: " + id + "}" : m.Value));
            }
            return result.ToString();
        }

        private static Part Read(string text)
        {
            Match header = Header.Match(text);
            return new Part { type = int.Parse(header.Groups[1].Value), id = long.Parse(header.Groups[2].Value), stripped = header.Groups[3].Success, text = text };
        }

        // Repeated names under one parent and repeated component types get a counter.
        private static void Name(Part item, string path, Dictionary<long, Part> byId, Dictionary<long, Part> transforms)
        {
            item.path = path;
            Dictionary<string, int> seen = new Dictionary<string, int>();
            string Once(string name)
            {
                seen.TryGetValue(name, out int count);
                seen[name] = count + 1;
                return count == 0 ? name : name + "#" + count;
            }

            foreach (long id in item.List("m_Component", "component: "))
            {
                Part component = byId[id];
                component.path = Once(path + "|" + component.type + component.Asset("m_Script"));
            }
            foreach (long id in transforms[item.id].List("m_Children", ""))
            {
                Part child = byId[id];
                if (child.stripped)
                {
                    Part nested = byId[child.Points("m_PrefabInstance")];
                    nested.path = Once(path + "/|" + nested.Asset("m_SourcePrefab"));
                    continue;
                }
                Part below = byId[child.Points("m_GameObject")];
                Name(below, Once(path + "/" + below.Field("m_Name")), byId, transforms);
            }
        }

        // FNV-1a with 64 bits, kept positive.
        public static long Number(string name)
        {
            ulong hash = 14695981039346656037;
            foreach (byte b in Encoding.UTF8.GetBytes(name)) hash = unchecked((hash ^ b) * 1099511628211);
            return (long)(hash & long.MaxValue);
        }
    }
}
