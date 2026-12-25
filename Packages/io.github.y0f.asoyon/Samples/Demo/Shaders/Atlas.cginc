// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
#ifndef ASOYON_DEMO_ATLAS
#define ASOYON_DEMO_ATLAS

sampler2D _Atlas, _Parts;

// One mesh reads both pictures, so that it stays one draw call. AsoDemoAtlas places those of _Parts from u = 2 on.
bool FromParts(float2 uv)
{
    return uv.x > 1.5;
}

// across and down hold ddx and ddy of uv, so that the call may stand in a branch.
float4 Picture(float2 uv, float2 across, float2 down)
{
    [branch] if (FromParts(uv)) return tex2Dgrad(_Parts, uv - float2(2, 0), across, down);
    return tex2Dgrad(_Atlas, uv, across, down);
}

float4 Picture(float2 uv)
{
    return Picture(uv, ddx(uv), ddy(uv));
}
#endif
