// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Globalization;

namespace Asoyon.Core
{
    public static class AsoText
    {
        public const int CUE_MAX = 200;
        public const int CUE_LINES = 3;

        // Udon runs a char loop slowly, so input far beyond the cap is cut before the loop.
        const int TITLE_SCAN = 320;
        const int CUE_SCAN = 1024;
        const string DIGITS = "0123456789";
        const char ZWSP = '\u200B';

        public static int ParseInt(char[] chars, int from, int to)
        {
            if (chars == null || from < 0 || to > chars.Length || from >= to) return -1;
            int v = 0;
            for (int i = from; i < to; i++)
            {
                int c = chars[i];
                int d = c - '0';
                if (d < 0 || d > 9) return -1;
                if (v > (int.MaxValue - d) / 10) return -1;
                v = v * 10 + d;
            }
            return v;
        }

        public static int ParseTimeMs(char[] chars, int from, int to)
        {
            if (chars == null || from < 0 || to > chars.Length || from >= to) return -1;
            for (int i = from; i < to; i++)
            {
                int c = chars[i];
                if (IsDigit(c)) continue;
                if (c == ':') return Clock(chars, from, to);
                if (c == '.') return Ms(ParseInt(chars, from, i), Fraction(chars, i + 1, to));
                return Units(chars, from, to);
            }
            return Ms(ParseInt(chars, from, to), 0);
        }

        // Invariant culture: numbers in the log must not depend on the client locale.
        public static string Int(int v)
        {
            return v.ToString(CultureInfo.InvariantCulture);
        }

        public static string Hex8(int v)
        {
            return v.ToString("x8", CultureInfo.InvariantCulture);
        }

        public static string FormatMs(int ms, bool withHours)
        {
            int s = ms / 1000;
            string sign = "";
            if (s < 0)
            {
                s = -s;
                sign = "-";
            }
            int m = s / 60;
            s %= 60;
            if (!withHours) return sign + Digits(m, 1) + ":" + Digits(s, 2);
            return sign + Digits(m / 60, 1) + ":" + Digits(m % 60, 2) + ":" + Digits(s, 2);
        }

        public static string CleanTitle(string text)
        {
            if (text == null) return "";
            if (text.Length > TITLE_SCAN) text = text.Substring(0, TITLE_SCAN);
            char[] src = text.ToCharArray();
            char[] dst = new char[AsoK.TITLE_MAX];
            int n = 0;
            bool space = false;
            bool ink = false;
            for (int i = 0; i < src.Length; i++)
            {
                int c = src[i];
                if (IsSpace(c))
                {
                    space = n > 0;
                    continue;
                }
                if (IsHidden(c)) continue;
                if (n + (space ? 1 : 0) + (c == '<' ? 2 : 1) > AsoK.TITLE_MAX) break;
                if (space) dst[n++] = ' ';
                space = false;
                dst[n++] = src[i];
                if (c == '<') dst[n++] = ZWSP;
                if (c != 0x200C && c != 0x200D) ink = true;
            }
            // Some scripts and emoji need joiners, but a title of joiners alone is blank.
            return ink ? new string(dst, 0, WholeLength(dst, n)) : "";
        }

        public static string SanitizeCue(string text)
        {
            if (text == null) return "";
            if (text.Length > CUE_SCAN) text = text.Substring(0, CUE_SCAN);
            char[] src = text.ToCharArray();
            char[] dst = new char[CUE_MAX];
            int n = 0;
            int i = 0;
            int lines = 1;
            int first = -1;
            int dead = 0;
            bool space = false;
            bool newline = false;
            while (i < src.Length)
            {
                int c = src[i];
                if (c == '\n')
                {
                    newline = first >= 0;
                    i++;
                    continue;
                }
                if (IsSpace(c))
                {
                    space = first >= 0;
                    i++;
                    continue;
                }
                int skipTo = -1;
                if (c == '<') skipTo = TagEnd(src, i);
                else if (IsHidden(c)) skipTo = i + 1;
                else if (c == '\\' && n > 0 && i >= dead && !space && !newline)
                {
                    // A block is found where its '{' and '\' meet in the output, so that a hidden character, a tag
                    // or another block dropped between them cannot keep it alive.
                    int last = dst[n - 1];
                    if (last == '{') skipTo = BlockEnd(src, i + 1);
                    if (skipTo < -1) dead = -skipTo;
                    if (skipTo > 0)
                    {
                        n--;
                        if (first == n) first = -1;
                        else last = dst[n - 1];
                        if (last == ' ')
                        {
                            n--;
                            space = true;
                        }
                        else if (last == '\n')
                        {
                            n--;
                            lines--;
                            newline = true;
                        }
                    }
                }
                if (skipTo > 0)
                {
                    // A kept tag goes out ahead of a pending space or line break: it renders the same
                    // and a line that holds only a tag never becomes an empty line.
                    if (c == '<' && IsKeptTag(src, i, skipTo) && n + skipTo - i <= CUE_MAX)
                    {
                        while (i < skipTo) dst[n++] = src[i++];
                    }
                    i = skipTo;
                    continue;
                }
                if (newline && lines == CUE_LINES) break;
                if (n + (newline || space ? 1 : 0) + (c == '<' ? 2 : 1) > CUE_MAX) break;
                if (newline)
                {
                    dst[n++] = '\n';
                    lines++;
                }
                else if (space)
                {
                    dst[n++] = ' ';
                }
                newline = false;
                space = false;
                if (first < 0) first = n;
                dst[n++] = src[i++];
                if (c == '<') dst[n++] = ZWSP;
            }
            return new string(dst, 0, WholeLength(dst, n));
        }

        static int Ms(double seconds, int ms)
        {
            if (seconds < 0.0 || ms < 0) return -1;
            double total = seconds * 1000.0 + ms;
            if (total > int.MaxValue) return -1;
            return AsoNum.ToIntSat(total);
        }

        // "h:mm:ss" or "m:ss", with an optional fraction after ',' or '.'.
        static int Clock(char[] chars, int from, int to)
        {
            int end = to;
            for (int i = from; i < to; i++)
            {
                int c = chars[i];
                if (c == ',' || c == '.')
                {
                    end = i;
                    break;
                }
            }
            double seconds = 0.0;
            int fields = 0;
            int start = from;
            for (int i = from; i <= end; i++)
            {
                int c = ':';
                if (i < end) c = chars[i];
                if (c != ':') continue;
                int v = ParseInt(chars, start, i);
                if (v < 0 || (fields > 0 && v > 59)) return -1;
                seconds = seconds * 60.0 + v;
                fields++;
                start = i + 1;
            }
            if (fields < 2 || fields > 3) return -1;
            return Ms(seconds, end < to ? Fraction(chars, end + 1, to) : 0);
        }

        // "1h2m3s": each unit at most once, in that order.
        static int Units(char[] chars, int from, int to)
        {
            double seconds = 0.0;
            int stage = 0;
            int start = from;
            for (int i = from; i < to; i++)
            {
                int c = chars[i];
                if (IsDigit(c)) continue;
                int scale;
                if (c == 'h' && stage < 1) { scale = 3600; stage = 1; }
                else if (c == 'm' && stage < 2) { scale = 60; stage = 2; }
                else if (c == 's' && stage < 3) { scale = 1; stage = 3; }
                else return -1;
                int v = ParseInt(chars, start, i);
                if (v < 0) return -1;
                seconds += v * (double)scale;
                start = i + 1;
            }
            if (start != to) return -1;
            return Ms(seconds, 0);
        }

        // Digits after the separator as milliseconds; digits beyond the third are dropped.
        static int Fraction(char[] chars, int from, int to)
        {
            if (from >= to) return -1;
            int ms = 0;
            int scale = 100;
            for (int i = from; i < to; i++)
            {
                int c = chars[i];
                int d = c - '0';
                if (d < 0 || d > 9) return -1;
                ms += d * scale;
                scale /= 10;
            }
            return ms;
        }

        static string Digits(int v, int width)
        {
            string text = "";
            do
            {
                text = DIGITS.Substring(v % 10, 1) + text;
                v /= 10;
                width--;
            }
            while (v > 0 || width > 0);
            return text;
        }

        static bool IsDigit(int c)
        {
            return c >= '0' && c <= '9';
        }

        static bool IsLetter(int c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
        }

        // Controls and every blank with a width (Unicode spaces, line and paragraph separators,
        // the blank braille pattern) count as a space. The early returns keep common text cheap in Udon.
        static bool IsSpace(int c)
        {
            if (c < 0x7F) return c <= ' ';
            if (c < 0x2000) return c <= 0xA0 || c == 0x1680;
            if (c > 0x3000) return false;
            return c <= 0x200A || c == 0x2028 || c == 0x2029 || c == 0x202F || c == 0x205F || c == 0x2800 || c == 0x3000;
        }

        // Characters that draw nothing or reorder text: soft hyphen, directional marks, embeddings,
        // overrides and isolates, zero-width space, word joiner, invisible operators, Hangul fillers,
        // byte-order mark. The joiners U+200C and U+200D are kept.
        static bool IsHidden(int c)
        {
            if (c < 0xAD) return false;
            if (c < 0x2000) return c == 0xAD || c == 0x61C || c == 0x115F || c == 0x1160 || c == 0x180E;
            if (c < 0x2070) return c == 0x200B || c == 0x200E || c == 0x200F || (c >= 0x202A && c <= 0x202E) || (c >= 0x2060 && c <= 0x2069);
            return c == 0x3164 || c == 0xFEFF || c == 0xFFA0;
        }

        // Index after the '>' when a rich-text or WebVTT tag starts at the '<', else -1.
        // "a < b" and "<3" are text; "<00:01:02.000>" is a WebVTT timestamp tag.
        static int TagEnd(char[] src, int at)
        {
            int first = at + 1;
            if (first >= src.Length) return -1;
            int c = src[first];
            if (c == '/')
            {
                first++;
                if (first >= src.Length) return -1;
                c = src[first];
            }
            bool numeric = IsDigit(c);
            if (!numeric && !IsLetter(c) && c != '#') return -1;
            for (int i = first; i < src.Length; i++)
            {
                c = src[i];
                if (c == '>') return i + 1;
                if (c == '<' || c == '\n') return -1;
                if (numeric && !IsDigit(c) && c != ':' && c != '.') return -1;
            }
            return -1;
        }

        static bool IsKeptTag(char[] src, int at, int end)
        {
            int c = src[at + 1];
            int name = c == '/' ? at + 2 : at + 1;
            if (end - name != 2) return false;
            c = src[name];
            return c == 'i' || c == 'b' || c == 'u' || c == 'I' || c == 'B' || c == 'U';
        }

        // Index after the '}' that closes an SSA override block such as {\an8}, scanning from 'from'.
        // Without one on the line: minus the index where the line ends, before which no later scan can succeed.
        static int BlockEnd(char[] src, int from)
        {
            for (int i = from; i < src.Length; i++)
            {
                int c = src[i];
                if (c == '}') return i + 1;
                if (c == '\n') return -i;
            }
            return -src.Length;
        }

        // A cut must not leave half of a surrogate pair at the end, nor the space or line break before it.
        static int WholeLength(char[] dst, int n)
        {
            while (n > 0)
            {
                int c = dst[n - 1];
                if (c != ' ' && c != '\n' && (c < 0xD800 || c > 0xDBFF)) break;
                n--;
            }
            return n;
        }
    }
}
