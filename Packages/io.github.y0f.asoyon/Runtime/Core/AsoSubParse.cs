// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static class AsoSubParse
    {
        public const int MAX_CUES = 5000;
        public const int MAX_CHARS = 524288;
        public const int MAX_HOURS = 500;

        public const int S_POS = 0;
        public const int S_COUNT = 1;
        public const int S_DONE = 2;
        public const int S_CUT = 3;
        public const int S_VTT = 4;
        public const int S_LIMIT = 5;
        public const int S_PHASE = 6;
        public const int S_START = 7;
        public const int S_END = 8;
        public const int S_FROM = 9;
        public const int S_TO = 10;
        public const int S_T0 = 11;
        public const int S_T1 = 12;
        public const int S_SIZE = 13;

        public const int PH_SEEK = 0;
        public const int PH_TEXT = 1;
        public const int PH_SKIP = 2;

        private const int T_NONE = 0;
        private const int T_OK = 1;
        private const int T_BAD = 2;

        public static int[] Begin(string text)
        {
            int[] state = new int[S_SIZE];
            if (text == null)
            {
                state[S_DONE] = 1;
                return state;
            }
            int length = text.Length;
            int pos = 0;
            if (length > 0 && text.Substring(0, 1) == "\uFEFF") pos = 1;
            if (length - pos >= 6 && text.Substring(pos, 6) == "WEBVTT") state[S_VTT] = 1;
            state[S_POS] = pos;
            state[S_LIMIT] = length;
            if (length > MAX_CHARS)
            {
                state[S_LIMIT] = MAX_CHARS;
                state[S_CUT] = 1;
            }
            return state;
        }

        public static bool Step(int[] state, string text, int maxLines, int[] startsMs, int[] endsMs, string[] texts)
        {
            if (state[S_DONE] != 0) return true;
            int limit = state[S_LIMIT];
            bool ended = false;
            for (int n = 0; n < maxLines && state[S_DONE] == 0; n++)
            {
                int pos = state[S_POS];
                int newline = pos < limit ? text.IndexOf('\n', pos, limit - pos) : -1;
                // A line that crosses the size limit is dropped whole.
                if (pos >= limit || (newline < 0 && limit < text.Length))
                {
                    ended = true;
                    break;
                }
                int end = newline < 0 ? limit : newline;
                state[S_POS] = newline < 0 ? limit : newline + 1;
                if (end > pos && text.IndexOf('\r', end - 1, 1) >= 0) end--;
                Line(state, text, pos, end, startsMs, endsMs, texts);
            }
            if (state[S_DONE] != 0) return true;
            if (!ended && state[S_POS] < limit) return false;
            if (state[S_PHASE] == PH_TEXT) Emit(state, text, startsMs, endsMs, texts);
            state[S_DONE] = 1;
            return true;
        }

        public static int Count(int[] state)
        {
            return state[S_COUNT];
        }

        private static void Line(int[] state, string text, int pos, int end, int[] startsMs, int[] endsMs, string[] texts)
        {
            string line = text.Substring(pos, end - pos);
            int phase = state[S_PHASE];
            if (line.Trim().Length == 0)
            {
                if (phase == PH_TEXT) Emit(state, text, startsMs, endsMs, texts);
                state[S_PHASE] = PH_SEEK;
                return;
            }
            if (phase == PH_SKIP) return;
            if (line.Contains("-->"))
            {
                int timing = Timing(state, line);
                if (timing == T_OK)
                {
                    if (phase == PH_TEXT) Emit(state, text, startsMs, endsMs, texts);
                    state[S_START] = state[S_T0];
                    state[S_END] = state[S_T1];
                    state[S_FROM] = -1;
                    state[S_PHASE] = PH_TEXT;
                    return;
                }
                if (phase == PH_SEEK || timing == T_BAD)
                {
                    if (phase == PH_TEXT) Emit(state, text, startsMs, endsMs, texts);
                    state[S_PHASE] = PH_SKIP;
                    return;
                }
            }
            if (phase == PH_TEXT)
            {
                if (state[S_FROM] < 0) state[S_FROM] = pos;
                state[S_TO] = end;
                return;
            }
            if (state[S_VTT] != 0 && (IsBlock(line, "NOTE") || IsBlock(line, "STYLE") || IsBlock(line, "REGION"))) state[S_PHASE] = PH_SKIP;
        }

        private static bool IsBlock(string line, string word)
        {
            int n = word.Length;
            if (line.Length < n || line.Substring(0, n) != word) return false;
            if (line.Length == n) return true;
            string next = line.Substring(n, 1);
            return next == " " || next == "\t";
        }

        private static void Emit(int[] state, string text, int[] startsMs, int[] endsMs, string[] texts)
        {
            int from = state[S_FROM];
            if (from < 0) return;
            string raw = text.Substring(from, state[S_TO] - from);
            if (raw.IndexOf('\r') >= 0) raw = raw.Replace("\r", "");
            // WebVTT escapes '&', '<' and '>'. Decoded before the tag rules, so an escaped tag cannot bypass them.
            if (state[S_VTT] != 0) raw = AsoTitleParse.Decode(raw);
            string clean = AsoText.SanitizeCue(raw);
            if (clean == "") return;

            int count = state[S_COUNT];
            int capacity = startsMs.Length;
            if (endsMs.Length < capacity) capacity = endsMs.Length;
            if (texts.Length < capacity) capacity = texts.Length;
            if (capacity > MAX_CUES) capacity = MAX_CUES;
            if (count >= capacity)
            {
                state[S_CUT] = 1;
                state[S_DONE] = 1;
                return;
            }

            int start = state[S_START];
            int at = count;
            if (count > 0 && startsMs[count - 1] > start)
            {
                int lo = 0;
                at = count - 1;
                while (lo < at)
                {
                    int mid = lo + (at - lo) / 2;
                    if (startsMs[mid] <= start) lo = mid + 1;
                    else at = mid;
                }
                System.Array.Copy(startsMs, at, startsMs, at + 1, count - at);
                System.Array.Copy(endsMs, at, endsMs, at + 1, count - at);
                System.Array.Copy(texts, at, texts, at + 1, count - at);
            }
            startsMs[at] = start;
            endsMs[at] = state[S_END];
            texts[at] = clean;
            state[S_COUNT] = count + 1;
        }

        // T_BAD is a line with two timestamps whose end is not after its start; T_NONE may be cue text that holds an arrow.
        private static int Timing(int[] state, string line)
        {
            char[] c = line.ToCharArray();
            int n = c.Length;
            int arrow = -1;
            for (int i = 0; i + 2 < n; i++)
            {
                if (c[i] == '-' && c[i + 1] == '-' && c[i + 2] == '>')
                {
                    arrow = i;
                    break;
                }
            }
            if (arrow < 0) return T_NONE;

            int from = 0;
            while (from < arrow && IsSpace(c[from])) from++;
            int to = arrow;
            while (to > from && IsSpace(c[to - 1])) to--;
            int start = Stamp(c, from, to);

            from = arrow + 3;
            while (from < n && IsSpace(c[from])) from++;
            to = from;
            while (to < n && !IsSpace(c[to])) to++;
            int end = Stamp(c, from, to);

            if (start < 0 || end < 0) return T_NONE;
            if (end <= start) return T_BAD;
            state[S_T0] = start;
            state[S_T1] = end;
            return T_OK;
        }

        private static bool IsSpace(char ch)
        {
            return ch == ' ' || ch == '\t';
        }

        // [hours:]minutes:seconds[(.|,)fraction], the two forms of SubRip and WebVTT; -1 when invalid.
        private static int Stamp(char[] c, int from, int to)
        {
            int hours = 0;
            int minutes = 0;
            int value = 0;
            int digits = 0;
            int colons = 0;
            int i = from;
            while (i < to)
            {
                int ch = c[i];
                if (ch >= '0' && ch <= '9')
                {
                    if (digits == 3) return -1;
                    value = value * 10 + (ch - '0');
                    digits++;
                }
                else if (ch == ':')
                {
                    if (digits == 0 || colons == 2) return -1;
                    hours = minutes;
                    minutes = value;
                    value = 0;
                    digits = 0;
                    colons++;
                }
                else break;
                i++;
            }
            if (colons == 0 || digits == 0 || digits > 2 || value > 59 || minutes > 59 || hours > MAX_HOURS) return -1;

            int ms = 0;
            if (i < to)
            {
                if (c[i] != '.' && c[i] != ',') return -1;
                i++;
                if (i == to) return -1;
                int scale = 100;
                while (i < to)
                {
                    int ch = c[i];
                    if (ch < '0' || ch > '9') return -1;
                    ms += (ch - '0') * scale;
                    scale /= 10;
                    i++;
                }
            }
            return ((hours * 60 + minutes) * 60 + value) * 1000 + ms;
        }
    }
}
