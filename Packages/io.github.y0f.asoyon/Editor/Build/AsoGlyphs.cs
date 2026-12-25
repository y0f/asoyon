// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
using System.Collections.Generic;
using System.Linq;
using TMPro;

namespace Asoyon.Editor
{
    public static class AsoGlyphs
    {
        // First and last code point of each range that all given fonts can draw, ascending.
        public static int[] Ranges(IEnumerable<TMP_FontAsset> fonts)
        {
            HashSet<int> common = null;
            foreach (TMP_FontAsset font in fonts.Where(font => font != null).Distinct())
            {
                HashSet<int> covered = new HashSet<int>();
                Collect(font, covered, new HashSet<TMP_FontAsset>());
                if (common == null) common = covered;
                else common.IntersectWith(covered);
            }
            return common == null ? new int[0] : Pack(common);
        }

        public static int[] Pack(IEnumerable<int> codePoints)
        {
            List<int> ranges = new List<int>();
            foreach (int code in codePoints.OrderBy(code => code))
            {
                int last = ranges.Count - 1;
                if (last > 0 && code <= ranges[last] + 1) ranges[last] = code;
                else ranges.AddRange(new[] { code, code });
            }
            return ranges.ToArray();
        }

        private static void Collect(TMP_FontAsset font, HashSet<int> covered, HashSet<TMP_FontAsset> seen)
        {
            if (font == null || !seen.Add(font)) return;
            foreach (TMP_Character character in font.characterTable) covered.Add((int)character.unicode);
            if (font.fallbackFontAssetTable == null) return;
            foreach (TMP_FontAsset fallback in font.fallbackFontAssetTable) Collect(fallback, covered, seen);
        }
    }
}
