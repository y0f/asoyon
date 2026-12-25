// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;

namespace Asoyon.Core
{
    public static class AsoHost
    {
        public const int MODE_OFF = 0;
        public const int MODE_ALLOW = 1;
        public const int MODE_BLOCK = 2;

        // Lower-case host of an absolute URL, an IPv6 literal with its brackets; null when invalid.
        public static string Host(string text)
        {
            if (AsoUrl.Scheme(text).Length == 0) return null;
            char[] chars = text.ToCharArray();
            int start = text.IndexOf("://", StringComparison.Ordinal) + 3;
            int length = chars.Length;
            for (; length > start; length--)
            {
                int c = chars[length - 1];
                if (c > ' ') break;
            }
            int end = start;
            int userEnd = -1;
            for (; end < length; end++)
            {
                int c = chars[end];
                if (c == '/' || c == '?' || c == '#') break;
                if (c <= ' ' || c == 0x7F || c == '\\') return null;
                if (c == '@') userEnd = end;
            }
            if (userEnd >= 0) start = userEnd + 1;
            int hostEnd;
            int first = start < end ? chars[start] : 0;
            if (first == '[')
            {
                for (hostEnd = start + 1; hostEnd < end; hostEnd++)
                {
                    int c = chars[hostEnd];
                    if (c == ']') break;
                    if (!IsHex(c) && c != ':' && c != '.') return null;
                }
                if (hostEnd == end || hostEnd == start + 1) return null;
                hostEnd++;
                if (hostEnd < end)
                {
                    int c = chars[hostEnd];
                    if (c != ':' || !IsPort(chars, hostEnd + 1, end)) return null;
                }
            }
            else
            {
                hostEnd = end;
                for (int i = end - 1; i >= start; i--)
                {
                    int c = chars[i];
                    if (c != ':') continue;
                    if (!IsPort(chars, i + 1, end)) return null;
                    hostEnd = i;
                    break;
                }
                int last = hostEnd > start ? chars[hostEnd - 1] : 0;
                if (last == '.') hostEnd--;
                // An empty label ("", ".a.com", "a..com") names no host.
                bool labelStart = true;
                for (int i = start; i < hostEnd; i++)
                {
                    int c = chars[i];
                    if (c == '.' && labelStart) return null;
                    if (!IsHex(c) && (c < 'g' || c > 'z') && (c < 'G' || c > 'Z') && c != '.' && c != '-') return null;
                    labelStart = c == '.';
                }
                if (labelStart) return null;
            }
            return text.Substring(start, hostEnd - start).ToLowerInvariant();
        }

        // host is a result of Host. A rule is a host, or "*.base" for the base and every name below it.
        public static bool Matches(string host, string rule)
        {
            if (host == null || rule == null || host.Length == 0) return false;
            rule = rule.Trim().ToLowerInvariant();
            // Host drops one trailing dot, so a rule such as "a.com." must lose it too.
            int dot = rule.Length - 1;
            if (dot > 0 && rule.LastIndexOf('.') == dot) rule = rule.Substring(0, dot);
            if (rule.IndexOf("*.", StringComparison.Ordinal) != 0) return host == rule;
            string name = rule.Substring(2);
            if (name.Length == 0) return false;
            if (host == name) return true;
            int cut = host.Length - name.Length - 1;
            return cut > 0 && host.Substring(cut) == "." + name;
        }

        public static bool InList(string host, string[] rules)
        {
            if (rules == null) return false;
            for (int i = 0; i < rules.Length; i++)
            {
                if (Matches(host, rules[i])) return true;
            }
            return false;
        }

        public static int Filter(string text, int mode, string[] rules)
        {
            string host = Host(text);
            if (host == null) return AsoK.RES_INVALID;
            if (mode == MODE_OFF) return AsoK.RES_OK;
            if (mode == MODE_BLOCK) return InList(host, rules) ? AsoK.RES_FILTER : AsoK.RES_OK;
            // An unknown mode refuses like an allow list without rules.
            return mode == MODE_ALLOW && InList(host, rules) ? AsoK.RES_OK : AsoK.RES_FILTER;
        }

        static bool IsHex(int c)
        {
            return (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
        }

        static bool IsPort(char[] chars, int from, int to)
        {
            for (int i = from; i < to; i++)
            {
                int c = chars[i];
                if (c < '0' || c > '9') return false;
            }
            return true;
        }
    }
}
