// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// The haze colours match horizon() in Tools/demo/paint_view.py.
#include "UnityCG.cginc"

float3 Srgb(float r, float g, float b)
{
    return GammaToLinearSpace(float3(r, g, b) / 255);
}

// 1 towards the moon, 0 away from it.
float Moonward(float3 dir)
{
    float turn = (atan2(dir.z, -dir.x) * 57.29578 - 14) / 40;
    return exp(-turn * turn);
}

float3 HazeColour(float3 dir)
{
    return lerp(Srgb(53, 49, 106), Srgb(140, 58, 120), Moonward(dir));
}
