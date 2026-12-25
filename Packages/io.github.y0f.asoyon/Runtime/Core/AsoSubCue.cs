// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static class AsoSubCue
    {
        // Limits the cost of a lookup: an active cue is found behind at most this many later starts.
        public const int LOOKBACK = 8;

        // aso-lint: hot
        public static int Find(int[] startsMs, int[] endsMs, int count, int tMs, int lastIndex)
        {
            if (count <= 0) return -1;
            int last = -1;
            if (IsLastStarted(startsMs, count, lastIndex, tMs)) last = lastIndex;
            else if (IsLastStarted(startsMs, count, lastIndex + 1, tMs)) last = lastIndex + 1;
            else if (IsLastStarted(startsMs, count, lastIndex - 1, tMs)) last = lastIndex - 1;
            else
            {
                int lo = 0;
                int hi = count;
                while (lo < hi)
                {
                    int mid = lo + (hi - lo) / 2;
                    if (startsMs[mid] <= tMs) lo = mid + 1;
                    else hi = mid;
                }
                last = lo - 1;
            }
            int first = -1;
            for (int i = last; i >= 0 && i >= last - LOOKBACK; i--)
            {
                if (endsMs[i] > tMs) first = i;
            }
            return first;
        }

        // The next active cue after the first one, or -1.
        public static int FindSecond(int[] startsMs, int[] endsMs, int count, int tMs, int first)
        {
            if (first < 0) return -1;
            for (int i = first + 1; i < count && startsMs[i] <= tMs; i++)
            {
                if (endsMs[i] > tMs) return i;
            }
            return -1;
        }

        private static bool IsLastStarted(int[] startsMs, int count, int index, int tMs)
        {
            if (index < 0 || index >= count || startsMs[index] > tMs) return false;
            return index + 1 == count || startsMs[index + 1] > tMs;
        }
    }
}
