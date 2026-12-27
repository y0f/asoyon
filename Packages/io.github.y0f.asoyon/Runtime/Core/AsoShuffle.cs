// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
namespace Asoyon.Core
{
    public static class AsoShuffle
    {
        public static int Next(int n, int current, bool shuffle, int seed, bool repeatAll)
        {
            if (n <= 0) return AsoK.SHUFFLE_END;
            if (!shuffle)
            {
                if (current < 0) return 0;
                if (current < n - 1) return current + 1;
                return repeatAll ? 0 : AsoK.SHUFFLE_END;
            }
            if (n > AsoK.SHUFFLE_N_MAX) n = AsoK.SHUFFLE_N_MAX;
            if (current < 0 || current >= n) return First(n, seed);
            int x = Walk(n, Step(current, seed, Mask(n)), seed);
            if (x == First(n, seed)) return repeatAll ? AsoK.SHUFFLE_RESEED : AsoK.SHUFFLE_END;
            return x;
        }

        public static int First(int n, int seed)
        {
            if (n <= 0) return -1;
            if (n > AsoK.SHUFFLE_N_MAX) n = AsoK.SHUFFLE_N_MAX;
            return Walk(n, seed & Mask(n), seed);
        }

        // The seed with the low bits that make First return this track.
        public static int SeedAt(int n, int track, int seed)
        {
            return track < 0 || track >= n || n > AsoK.SHUFFLE_N_MAX ? seed : (seed & ~Mask(n)) | track;
        }

        private static int Mask(int n)
        {
            int m = 1;
            while (m < n) m <<= 1;
            return m - 1;
        }

        // Full period over the power of two (Hull-Dobell): the increment is odd and the multiplier is 1 modulo 4.
        private static int Step(int x, int seed, int mask)
        {
            int a = ((((seed >> 8) & 0xFFFF) * 4 + 1) & mask) | 1;
            int c = (((seed >> 16) & 0x7FFF) * 2 + 1) & mask;
            return (a * x + c) & mask;
        }

        private static int Walk(int n, int x, int seed)
        {
            int mask = Mask(n);
            while (x >= n) x = Step(x, seed, mask);
            return x;
        }
    }
}
