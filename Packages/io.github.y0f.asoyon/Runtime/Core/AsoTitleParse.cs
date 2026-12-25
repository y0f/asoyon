// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System;

namespace Asoyon.Core
{
    public static class AsoTitleParse
    {
        // Limits the entity loop on a runaway match; a title is cut to TITLE_MAX anyway.
        const int RAW_MAX = 1024;

        // maxPageChars <= 0 means no cap.
        public static string Extract(string page, string markerBefore, string markerAfter, int maxPageChars)
        {
            if (page == null || markerBefore == null || markerAfter == null) return "";
            if (markerBefore.Length == 0 || markerAfter.Length == 0) return "";
            if (maxPageChars > 0 && page.Length > maxPageChars) return "";
            int start = page.IndexOf(markerBefore, StringComparison.Ordinal);
            if (start < 0) return "";
            start += markerBefore.Length;
            int end = page.IndexOf(markerAfter, start, StringComparison.Ordinal);
            if (end < 0) return "";
            if (end - start > RAW_MAX) end = start + RAW_MAX;
            return AsoText.CleanTitle(Decode(page.Substring(start, end - start)));
        }

        // One pass, so "&amp;lt;" becomes "&lt;" and not "<".
        public static string Decode(string raw)
        {
            if (raw.IndexOf('&') < 0) return raw;
            char[] src = raw.ToCharArray();
            char[] dst = new char[src.Length];
            int n = 0;
            int i = 0;
            while (i < src.Length)
            {
                string decoded = null;
                int semi = -1;
                int c = src[i];
                if (c == '&') semi = raw.IndexOf(';', i);
                if (semi > i + 1 && semi - i <= 9) decoded = Entity(raw.Substring(i + 1, semi - i - 1));
                if (decoded == null)
                {
                    dst[n++] = src[i++];
                    continue;
                }
                char[] chars = decoded.ToCharArray();
                for (int k = 0; k < chars.Length; k++) dst[n++] = chars[k];
                i = semi + 1;
            }
            return new string(dst, 0, n);
        }

        static string Entity(string name)
        {
            if (name == "amp") return "&";
            if (name == "lt") return "<";
            if (name == "gt") return ">";
            if (name == "quot") return "\"";
            if (name == "apos") return "'";
            if (name == "nbsp") return " ";
            if (name == "AMP") return "&";
            if (name == "LT") return "<";
            if (name == "GT") return ">";
            if (name == "QUOT") return "\"";
            if (name == "ndash") return "\u2013";
            if (name == "mdash") return "\u2014";
            if (name == "hellip") return "\u2026";
            if (name == "lsquo") return "\u2018";
            if (name == "rsquo") return "\u2019";
            if (name == "ldquo") return "\u201C";
            if (name == "rdquo") return "\u201D";
            if (name == "laquo") return "\u00AB";
            if (name == "raquo") return "\u00BB";
            if (name == "middot") return "\u00B7";
            if (name == "bull") return "\u2022";
            if (name == "copy") return "\u00A9";
            if (name == "reg") return "\u00AE";
            if (name == "trade") return "\u2122";
            char[] chars = name.ToCharArray();
            if (chars.Length < 2) return null;
            int mark = chars[0];
            if (mark != '#') return null;
            mark = chars[1];
            bool hex = mark == 'x' || mark == 'X';
            int code = hex ? ParseHex(chars, 2) : AsoText.ParseInt(chars, 1, chars.Length);
            if (code <= 0 || code > 0x10FFFF || (code >= 0xD800 && code <= 0xDFFF)) return null;
            return char.ConvertFromUtf32(code);
        }

        static int ParseHex(char[] chars, int from)
        {
            if (from >= chars.Length || chars.Length - from > 6) return -1;
            int v = 0;
            for (int i = from; i < chars.Length; i++)
            {
                int c = chars[i];
                int d;
                if (c >= '0' && c <= '9') d = c - '0';
                else if (c >= 'a' && c <= 'f') d = c - 'a' + 10;
                else if (c >= 'A' && c <= 'F') d = c - 'A' + 10;
                else return -1;
                v = v * 16 + d;
            }
            return v;
        }
    }
}
