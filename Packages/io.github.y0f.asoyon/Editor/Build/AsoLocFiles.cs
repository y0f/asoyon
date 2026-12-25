// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Asoyon.Editor
{
    public static class AsoLocFiles
    {
        public const string LocalizationPath = "Packages/io.github.y0f.asoyon/Runtime/Localization";
        public const string Reference = "en";
        public const string MetaFile = "_meta.json";

        public static readonly string[] Languages =
        {
            "en", "ja", "ko", "zh-CN", "zh-HK", "es", "fr", "de", "it", "pt", "pt-BR", "ru", "pl", "nl", "uk", "tr", "th", "id", "vi",
        };

        private static readonly Regex KeyRule = new Regex(@"^[a-z][a-z0-9]*(\.[a-z0-9]+)+$");

        public static string ConstName(string key)
        {
            if (!KeyRule.IsMatch(key)) throw new FormatException("Invalid key '" + key + "': lower-case letters and digits in segments joined by dots, the module name first");
            return key.Replace('.', '_').ToUpperInvariant();
        }

        // Modules in ordinal order of their file names, keys in file order.
        public static List<KeyValuePair<string, string>> ReadLanguage(string folder)
        {
            string[] files = Directory.GetFiles(folder, "*.json");
            Array.Sort(files, StringComparer.Ordinal);
            List<KeyValuePair<string, string>> texts = new List<KeyValuePair<string, string>>();
            foreach (string file in files)
            {
                if (Path.GetFileName(file) == MetaFile) continue;
                string module = Path.GetFileNameWithoutExtension(file);
                foreach (KeyValuePair<string, string> entry in Parse(File.ReadAllText(file), file))
                {
                    ConstName(entry.Key);
                    if (!entry.Key.StartsWith(module + ".", StringComparison.Ordinal))
                    {
                        throw new FormatException(file + ": key '" + entry.Key + "' must start with '" + module + ".'");
                    }
                    texts.Add(entry);
                }
            }
            return texts;
        }

        public static string[][] LoadTable(string root, out string[] codes, out string[] names, out bool[] draft)
        {
            return LoadTable(root, AsoStr.Keys, out codes, out names, out draft);
        }

        // One row per language, English first, indexed by string id. Missing or empty texts fall back to English; removed keys are null.
        public static string[][] LoadTable(string root, IList<string> keys, out string[] codes, out string[] names, out bool[] draft)
        {
            List<string> folders = LanguageFolders(root);
            Dictionary<string, string> reference = ToMap(ReadLanguage(Path.Combine(root, Reference)));
            string[][] table = new string[folders.Count][];
            codes = new string[folders.Count];
            names = new string[folders.Count];
            draft = new bool[folders.Count];
            for (int i = 0; i < folders.Count; i++)
            {
                string folder = Path.Combine(root, folders[i]);
                Dictionary<string, string> meta = ToMap(Parse(File.ReadAllText(Path.Combine(folder, MetaFile)), folder + "/" + MetaFile));
                codes[i] = folders[i];
                names[i] = meta.TryGetValue("name", out string name) && name != "" ? name : folders[i];
                draft[i] = !meta.TryGetValue("review", out string review) || review != "reviewed";

                Dictionary<string, string> texts = ToMap(ReadLanguage(folder));
                table[i] = new string[keys.Count];
                for (int id = 0; id < keys.Count; id++)
                {
                    if (keys[id] == null) continue;
                    if (!texts.TryGetValue(keys[id], out string text) || text == "") reference.TryGetValue(keys[id], out text);
                    table[i][id] = text;
                }
            }
            return table;
        }

        // Compares the files of every language with English.
        public static List<string> Check(string root)
        {
            List<string> problems = new List<string>();
            Dictionary<string, string> reference = ToMap(ReadLanguage(Path.Combine(root, Reference)));
            foreach (string code in LanguageFolders(root))
            {
                string folder = Path.Combine(root, code);
                Dictionary<string, string> meta = ToMap(Parse(File.ReadAllText(Path.Combine(folder, MetaFile)), folder + "/" + MetaFile));
                if (!meta.TryGetValue("name", out string name) || name == "") problems.Add(code + ": " + MetaFile + " has no name");
                bool reviewed = meta.TryGetValue("review", out string review) && review == "reviewed";
                if (!reviewed && review != "draft") problems.Add(code + ": review must be 'reviewed' or 'draft'");
                if (code == Reference && !reviewed) problems.Add(code + ": the reference language must be reviewed");

                Dictionary<string, string> texts = ToMap(ReadLanguage(folder));
                foreach (KeyValuePair<string, string> entry in texts)
                {
                    if (!reference.TryGetValue(entry.Key, out string english)) problems.Add(code + ": key '" + entry.Key + "' is not in " + Reference);
                    else if (entry.Value != "" && entry.Value.Contains("{0}") != english.Contains("{0}")) problems.Add(code + ": '" + entry.Key + "' and its English text disagree about {0}");
                }
                if (!reviewed) continue;
                foreach (string key in reference.Keys)
                {
                    if (!texts.TryGetValue(key, out string text) || text == "") problems.Add(code + ": reviewed, but '" + key + "' is missing");
                }
            }
            return problems;
        }

        // Parses a flat JSON object of strings in file order. Anything else, including a repeated key, is an error.
        public static List<KeyValuePair<string, string>> Parse(string json, string source)
        {
            List<KeyValuePair<string, string>> entries = new List<KeyValuePair<string, string>>();
            HashSet<string> seen = new HashSet<string>();
            int at = json.Length > 0 && json[0] == '\uFEFF' ? 1 : 0;
            Expect(json, ref at, '{', source);
            SkipSpace(json, ref at);
            if (at < json.Length && json[at] == '}')
            {
                at++;
            }
            else
            {
                while (true)
                {
                    string key = ReadString(json, ref at, source);
                    if (!seen.Add(key)) throw new FormatException(source + ": duplicate key '" + key + "'");
                    Expect(json, ref at, ':', source);
                    entries.Add(new KeyValuePair<string, string>(key, ReadString(json, ref at, source)));
                    SkipSpace(json, ref at);
                    if (at < json.Length && json[at] == ',')
                    {
                        at++;
                        continue;
                    }
                    Expect(json, ref at, '}', source);
                    break;
                }
            }
            SkipSpace(json, ref at);
            if (at != json.Length) throw Error(source, json, at, "text after the object");
            return entries;
        }

        private static List<string> LanguageFolders(string root)
        {
            List<string> folders = new List<string>();
            foreach (string folder in Directory.GetDirectories(root))
            {
                if (File.Exists(Path.Combine(folder, MetaFile))) folders.Add(Path.GetFileName(folder));
            }
            folders.Sort((a, b) =>
            {
                int byRank = Rank(a).CompareTo(Rank(b));
                return byRank != 0 ? byRank : string.CompareOrdinal(a, b);
            });
            return folders;
        }

        private static int Rank(string code)
        {
            int rank = Array.IndexOf(Languages, code);
            return rank < 0 ? Languages.Length : rank;
        }

        private static Dictionary<string, string> ToMap(List<KeyValuePair<string, string>> entries)
        {
            Dictionary<string, string> map = new Dictionary<string, string>();
            foreach (KeyValuePair<string, string> entry in entries) map.Add(entry.Key, entry.Value);
            return map;
        }

        private static void SkipSpace(string json, ref int at)
        {
            while (at < json.Length && (json[at] == ' ' || json[at] == '\t' || json[at] == '\n' || json[at] == '\r')) at++;
        }

        private static void Expect(string json, ref int at, char wanted, string source)
        {
            SkipSpace(json, ref at);
            if (at >= json.Length || json[at] != wanted) throw Error(source, json, at, "expected '" + wanted + "'");
            at++;
        }

        private static string ReadString(string json, ref int at, string source)
        {
            Expect(json, ref at, '"', source);
            StringBuilder text = new StringBuilder();
            while (true)
            {
                if (at >= json.Length) throw Error(source, json, at, "unterminated string");
                char c = json[at++];
                if (c == '"') return text.ToString();
                if (c < ' ') throw Error(source, json, at - 1, "control character in a string");
                if (c != '\\')
                {
                    text.Append(c);
                    continue;
                }
                if (at >= json.Length) throw Error(source, json, at, "unterminated escape");
                char escape = json[at++];
                switch (escape)
                {
                    case '"': text.Append('"'); break;
                    case '\\': text.Append('\\'); break;
                    case '/': text.Append('/'); break;
                    case 'b': text.Append('\b'); break;
                    case 'f': text.Append('\f'); break;
                    case 'n': text.Append('\n'); break;
                    case 'r': text.Append('\r'); break;
                    case 't': text.Append('\t'); break;
                    case 'u':
                        if (at + 4 > json.Length || !ushort.TryParse(json.Substring(at, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort unit))
                        {
                            throw Error(source, json, at, "invalid \\u escape");
                        }
                        text.Append((char)unit);
                        at += 4;
                        break;
                    default: throw Error(source, json, at - 1, "invalid escape");
                }
            }
        }

        private static FormatException Error(string source, string json, int at, string message)
        {
            int line = 1;
            for (int i = 0; i < at && i < json.Length; i++)
            {
                if (json[i] == '\n') line++;
            }
            return new FormatException(source + " line " + line + ": " + message);
        }
    }
}
