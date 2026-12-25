// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static class AsoRemap
    {
        // Layout of a variantRule element. A zero field sets no condition.
        public const int VR_PLATFORM_MASK = 0x7;        // bit n: PLATFORM_* n
        public const int VR_BACKEND_SHIFT = 3;
        public const int VR_BACKEND_MASK = 0x18;        // BACKEND_UNITY or BACKEND_AVPRO
        public const int VR_RES_SHIFT = 5;
        public const int VR_RES_MASK = 0x1E0;           // tier 1 to 9: 144, 240, 360, 480, 720, 1080, 1440, 2160, 4320
        public const int VR_LOW_LATENCY = 0x200;

        public static int PickUrl(int urlChoice, int platform, bool hasAlt)
        {
            if (urlChoice == AsoK.URL_MAIN || !hasAlt) return 0;
            if (urlChoice == AsoK.URL_ALT) return 1;
            return platform == AsoK.PLATFORM_ANDROID || platform == AsoK.PLATFORM_IOS ? 1 : 0;
        }

        // The matching variant with the most conditions; among equals the higher resolution, then the first.
        public static int PickVariant(int[] variantRule, int from, int to, int platform, int backend, int maxResolution, bool lowLatency)
        {
            if (variantRule == null) return -1;
            if (from < 0) from = 0;
            if (to > variantRule.Length) to = variantRule.Length;
            int platformBit = platform >= 0 && platform <= 2 ? 1 << platform : 0;
            int best = -1;
            int bestScore = -1;
            for (int i = from; i < to; i++)
            {
                int rule = variantRule[i];
                int platforms = rule & VR_PLATFORM_MASK;
                int ruleBackend = (rule & VR_BACKEND_MASK) >> VR_BACKEND_SHIFT;
                int tier = (rule & VR_RES_MASK) >> VR_RES_SHIFT;
                bool low = (rule & VR_LOW_LATENCY) != 0;
                if (platforms != 0 && (platforms & platformBit) == 0) continue;
                if (ruleBackend != 0 && ruleBackend != backend) continue;
                if (tier != 0 && maxResolution > 0 && TierHeight(tier) > maxResolution) continue;
                if (low && !lowLatency) continue;
                int score = ((platforms != 0 ? 1 : 0) + (ruleBackend != 0 ? 1 : 0) + (tier != 0 ? 1 : 0) + (low ? 1 : 0)) * 16 + tier;
                if (score > bestScore)
                {
                    best = i;
                    bestScore = score;
                }
            }
            return best;
        }

        static int TierHeight(int tier)
        {
            if (tier == 1) return 144;
            if (tier == 2) return 240;
            if (tier == 3) return 360;
            if (tier == 4) return 480;
            if (tier == 5) return 720;
            if (tier == 6) return 1080;
            if (tier == 7) return 1440;
            if (tier == 8) return 2160;
            if (tier == 9) return 4320;
            return int.MaxValue;
        }
    }
}
