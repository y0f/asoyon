// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static class AsoNum
    {
        public const int FNV_OFFSET = unchecked((int)2166136261);
        public const int FNV_PRIME = 16777619;
        public const int GOLDEN = unchecked((int)2654435761);

        public static int ToIntSat(double v)
        {
            if (double.IsNaN(v)) return 0;
            if (v >= 2147483647.0) return int.MaxValue;
            if (v <= -2147483648.0) return int.MinValue;
            return (int)v;
        }

        public static float ToFloatSat(double v)
        {
            if (double.IsNaN(v)) return 0f;
            if (v >= float.MaxValue) return float.MaxValue;
            if (v <= -float.MaxValue) return -float.MaxValue;
            return (float)v;
        }

        public static byte MaskByte(int v)
        {
            return (byte)(v & 0xFF);
        }

        public static bool IsFinite(double v)
        {
            return !double.IsNaN(v) && !double.IsInfinity(v);
        }

        public static int Fnv1a(char[] chars, int count)
        {
            int h = FNV_OFFSET;
            for (int i = 0; i < count; i++)
            {
                h = (h ^ chars[i]) * FNV_PRIME;
            }
            return h;
        }

        public static int Mix(int v)
        {
            v ^= v << 13;
            v ^= (v >> 17) & 0x7FFF;
            v ^= v << 5;
            if (v == 0) return GOLDEN;
            return v;
        }

        public static int NextRandom(int[] bagI)
        {
            int v = Mix(bagI[AsoK.I_RNG]);
            bagI[AsoK.I_RNG] = v;
            return v & 0x7FFFFFFF;
        }

        public static double Random01(int[] bagI)
        {
            return NextRandom(bagI) / 2147483648.0;
        }

        public static int Seed(int playerId, double nowLocal)
        {
            return (playerId * GOLDEN) ^ ToIntSat(nowLocal % 1000000.0 * 1000.0);
        }
    }
}
