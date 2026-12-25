// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
#if COMPILER_UDONSHARP
using VRC.SDKBase;
#endif

namespace Asoyon.Core
{
    public static class AsoTime
    {
        private const double HALF_WRAP = 2147483.648;
        private const double WRAP = 4294967.296;

        public static double Delta(double now, double then)
        {
#if COMPILER_UDONSHARP
            return Networking.CalculateServerDeltaTime(now, then);
#else
            return ModelDelta(now, then);
#endif
        }

        public static double ModelDelta(double now, double then)
        {
            double d = now - then;
            if (d > HALF_WRAP) d -= WRAP;
            else if (d < -HALF_WRAP) d += WRAP;
            return d;
        }
    }
}
