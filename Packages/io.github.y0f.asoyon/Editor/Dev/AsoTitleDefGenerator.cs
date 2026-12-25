// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Asoyon.Core;
using UnityEditor;
using UnityEngine;

namespace Asoyon.Editor
{
    // The bake reads titles.json with JsonUtility.FromJsonOverwrite on an AsoTitles: its keys are the fields there.
    public static class AsoTitleDefGenerator
    {
        public const string SourcePath = "Packages/io.github.y0f.asoyon/Runtime/Data/titles.source.json";
        public const string DataPath = "Packages/io.github.y0f.asoyon/Runtime/Data/titles.json";
        public const int DefaultMaxChars = 4000000;

        private static readonly Regex DateRule = new Regex(@"^20\d\d-(0[1-9]|1[0-2])-(0[1-9]|[12]\d|3[01])$");
        private static readonly Regex HostRule = new Regex(@"^(\*\.)?[a-z0-9-]+(\.[a-z0-9-]+)+$");

        [Serializable]
        private class Source
        {
            public Definition[] definitions = new Definition[0];
        }

        [Serializable]
        private class Definition
        {
            public string name = "";
            public string[] hosts = new string[0];
            public string before = "";
            public string after = "";
            public int maxChars = DefaultMaxChars;
            public string reviewed = "";
            public string sample = "";
            public string expect = "";
        }

        [Serializable]
        private class Data
        {
            public string[] defHost;
            public string[] defBefore;
            public string[] defAfter;
            public int[] defMaxChars;
        }

        [MenuItem("Tools/asoyon/Dev/Regenerate title definitions")]
        public static void Generate()
        {
            File.WriteAllText(DataPath, Build());
            AssetDatabase.ImportAsset(DataPath);
        }

        public static string Build()
        {
            return Build(File.ReadAllText(SourcePath));
        }

        public static string Build(string source)
        {
            Source parsed = JsonUtility.FromJson<Source>(source);
            List<string> hosts = new List<string>();
            List<string> before = new List<string>();
            List<string> after = new List<string>();
            List<int> maxChars = new List<int>();
            foreach (Definition definition in parsed.definitions)
            {
                Check(definition);
                foreach (string host in definition.hosts)
                {
                    CheckHost(definition, host, hosts);
                    hosts.Add(host);
                    before.Add(definition.before);
                    after.Add(definition.after);
                    maxChars.Add(definition.maxChars);
                }
            }
            if (hosts.Count == 0) throw new FormatException("No title definitions");
            Data data = new Data { defHost = hosts.ToArray(), defBefore = before.ToArray(), defAfter = after.ToArray(), defMaxChars = maxChars.ToArray() };
            return JsonUtility.ToJson(data, true).Replace("\r\n", "\n") + "\n";
        }

        private static void Check(Definition definition)
        {
            if (string.IsNullOrEmpty(definition.name)) throw new FormatException("A definition has no name");
            if (definition.hosts.Length == 0) throw Problem(definition, "has no host");
            if (definition.before.Length == 0 || definition.after.Length == 0) throw Problem(definition, "has an empty marker");
            if (definition.maxChars <= 0) throw Problem(definition, "needs a size cap above 0");
            if (!DateRule.IsMatch(definition.reviewed)) throw Problem(definition, "needs the date of its last review as yyyy-mm-dd");
            string title = AsoTitleParse.Extract(definition.sample, definition.before, definition.after, definition.maxChars);
            if (title.Length == 0 || title != definition.expect)
            {
                throw Problem(definition, "reads '" + title + "' from its sample, not '" + definition.expect + "'");
            }
        }

        // The first match wins at runtime, so a host behind a wildcard that covers it would never be used.
        private static void CheckHost(Definition definition, string host, List<string> earlier)
        {
            if (!HostRule.IsMatch(host)) throw Problem(definition, "has the invalid host '" + host + "'");
            string name = host.StartsWith("*.", StringComparison.Ordinal) ? host.Substring(2) : host;
            foreach (string rule in earlier)
            {
                if (rule == host || AsoHost.Matches(name, rule)) throw Problem(definition, "has the host '" + host + "', which '" + rule + "' before it already covers");
            }
        }

        private static FormatException Problem(Definition definition, string what)
        {
            return new FormatException("Title definition '" + definition.name + "' " + what);
        }
    }
}
