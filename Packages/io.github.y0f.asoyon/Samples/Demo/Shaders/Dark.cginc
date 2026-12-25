// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
#ifndef ASOYON_DEMO_DARK
#define ASOYON_DEMO_DARK

// 0 is lit, 1 is dark. Set by AsoDemoLights.
float _Udon_AsoDemoDark;

static const float3 Phosphor = float3(0.20, 0.80, 0.52);

// Low alpha glows. The margin keeps texture compression errors in the alpha from lighting up a wall.
float Glows(float alpha)
{
    return saturate(1.05 - 1.1 * alpha);
}

// Noise smaller than one 8-bit step hides the banding of dark gradients.
float3 Dithered(float3 color, float2 pixel)
{
    float noise = frac(52.9829189 * frac(dot(floor(pixel), float2(0.06711056, 0.00583715)))) - 0.5;
    color = sqrt(max(color, 0)) + noise / 255;
    return color * abs(color);
}

// Box projection: where a mirrored view meets the walls of the room, seen from where the reflection was captured.
float3 RoomHit(float3 world, float3 mirror)
{
    float3 wall = (float3(mirror.x > 0 ? 4.2 : -4.2, mirror.y > 0 ? 3.7 : 0, mirror.z > 0 ? 3.6 : -3.6) - world) / mirror;
    return world + mirror * max(min(wall.x, min(wall.y, wall.z)), 0) - float3(0, 1.5, 0);
}
#endif
