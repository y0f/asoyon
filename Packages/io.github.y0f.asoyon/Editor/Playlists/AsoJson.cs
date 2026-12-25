// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Asoyon.Editor
{
    // JSON as Dictionary<string, object>, List<object>, string, double, bool and null. Errors name the line.
    public static class AsoJson
    {
        private const int MAX_DEPTH = 256;

        public static object Parse(string json)
        {
            int at = json.Length > 0 && json[0] == '\uFEFF' ? 1 : 0;
            object value = Value(json, ref at, 0);
            Skip(json, ref at);
            if (at < json.Length) throw Error(json, at, "there is text after the end");
            return value;
        }

        // Reads one value and ignores the text after it, for JSON inside a web page.
        public static object ParseAt(string text, int at)
        {
            return Value(text, ref at, 0);
        }

        public static object Get(object map, string key)
        {
            return map is Dictionary<string, object> fields && fields.TryGetValue(key, out object value) ? value : null;
        }

        // Null when a key is missing.
        public static object Path(object value, params string[] keys)
        {
            foreach (string key in keys) value = Get(value, key);
            return value;
        }

        public static string Text(object value)
        {
            return value as string ?? "";
        }

        public static string Quote(string text)
        {
            StringBuilder quoted = new StringBuilder("\"");
            foreach (char c in text)
            {
                switch (c)
                {
                    case '"': quoted.Append("\\\""); break;
                    case '\\': quoted.Append("\\\\"); break;
                    case '\n': quoted.Append("\\n"); break;
                    case '\r': quoted.Append("\\r"); break;
                    case '\t': quoted.Append("\\t"); break;
                    default:
                        if (c < ' ') quoted.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else quoted.Append(c);
                        break;
                }
            }
            return quoted.Append('"').ToString();
        }

        private static object Value(string json, ref int at, int depth)
        {
            Skip(json, ref at);
            if (at >= json.Length) throw Error(json, at, "the text stops too early");
            if (depth > MAX_DEPTH) throw Error(json, at, "it is nested too deeply");
            char c = json[at];
            if (c == '{') return Map(json, ref at, depth);
            if (c == '[') return List(json, ref at, depth);
            if (c == '"') return String(json, ref at);
            if (Word(json, ref at, "true")) return true;
            if (Word(json, ref at, "false")) return false;
            if (Word(json, ref at, "null")) return null;
            int from = at;
            while (at < json.Length && (char.IsDigit(json[at]) || "+-.eE".IndexOf(json[at]) >= 0)) at++;
            if (at > from && double.TryParse(json.Substring(from, at - from), NumberStyles.Float, CultureInfo.InvariantCulture, out double number)) return number;
            throw Error(json, from, "a value was expected");
        }

        private static Dictionary<string, object> Map(string json, ref int at, int depth)
        {
            Dictionary<string, object> map = new Dictionary<string, object>();
            at++;
            if (End(json, ref at, '}')) return map;
            do
            {
                Skip(json, ref at);
                if (at >= json.Length || json[at] != '"') throw Error(json, at, "a name in quotes was expected");
                string key = String(json, ref at);
                Skip(json, ref at);
                if (at >= json.Length || json[at] != ':') throw Error(json, at, "a ':' was expected");
                at++;
                map[key] = Value(json, ref at, depth + 1);
            }
            while (More(json, ref at, '}'));
            return map;
        }

        private static List<object> List(string json, ref int at, int depth)
        {
            List<object> list = new List<object>();
            at++;
            if (End(json, ref at, ']')) return list;
            do list.Add(Value(json, ref at, depth + 1));
            while (More(json, ref at, ']'));
            return list;
        }

        private static bool End(string json, ref int at, char end)
        {
            Skip(json, ref at);
            if (at >= json.Length || json[at] != end) return false;
            at++;
            return true;
        }

        private static bool More(string json, ref int at, char end)
        {
            if (End(json, ref at, end)) return false;
            if (at >= json.Length || json[at] != ',') throw Error(json, at, "a ',' or '" + end + "' was expected");
            at++;
            return true;
        }

        private static bool Word(string json, ref int at, string word)
        {
            if (string.CompareOrdinal(json, at, word, 0, word.Length) != 0) return false;
            at += word.Length;
            return true;
        }

        private static string String(string json, ref int at)
        {
            int start = at++;
            int plain = at;
            while (at < json.Length && json[at] != '"' && json[at] != '\\' && json[at] >= ' ') at++;
            if (at < json.Length && json[at] == '"') return json.Substring(plain, at++ - plain);

            StringBuilder text = new StringBuilder(json, plain, at - plain, Math.Max(16, (at - plain) * 2));
            while (at < json.Length)
            {
                char c = json[at++];
                if (c == '"') return text.ToString();
                if (c < ' ') throw Error(json, at - 1, "a text runs over the end of the line");
                if (c != '\\')
                {
                    text.Append(c);
                    continue;
                }
                char escape = at < json.Length ? json[at++] : '\0';
                switch (escape)
                {
                    case '"':
                    case '\\':
                    case '/': text.Append(escape); break;
                    case 'b': text.Append('\b'); break;
                    case 'f': text.Append('\f'); break;
                    case 'n': text.Append('\n'); break;
                    case 'r': text.Append('\r'); break;
                    case 't': text.Append('\t'); break;
                    case 'u':
                        if (at + 4 > json.Length || !ushort.TryParse(json.Substring(at, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out ushort unit)) throw Error(json, at, "\\u needs four digits");
                        text.Append((char)unit);
                        at += 4;
                        break;
                    default: throw Error(json, at - 1, "'\\" + escape + "' is not known; write a backslash as \\\\");
                }
            }
            throw Error(json, start, "a text has no closing quote");
        }

        private static void Skip(string json, ref int at)
        {
            while (at < json.Length && (json[at] == ' ' || json[at] == '\t' || json[at] == '\n' || json[at] == '\r')) at++;
        }

        private static FormatException Error(string json, int at, string message)
        {
            int line = 1;
            for (int i = 0; i < at && i < json.Length; i++)
            {
                if (json[i] == '\n') line++;
            }
            return new FormatException("line " + line + ": " + message);
        }
    }
}
