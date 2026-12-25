// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
#ifndef ASOYON_DEMO_DARK
#define ASOYON_DEMO_DARK

// Set by AsoDemoLights. The room starts under black light, so both are 0 there: it is what a room shows before any script has run.
// 1 is lit by its lamps.
float _Udon_AsoDemoLit;
// 1 is without black light: lit, or dark for a film.
float _Udon_AsoDemoPlain;
// 0 is lit, 1 is dark.
#define _Udon_AsoDemoDark (1 - _Udon_AsoDemoLit)
// 1 is black light: the room is dark, and what fluoresces shows its colours.
#define _Udon_AsoDemoTrip (1 - _Udon_AsoDemoPlain)

static const float3 Phosphor = float3(0.80, 0.24, 0.50);
// The neon sign over the counter.
static const float3 NeonPink = float3(1.0, 0.16, 0.45);
static const float3 NeonSpot = float3(4.0, 1.84, 0.7);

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

// The colours of the black light: pink, cyan and violet, one after the other and never all at once.
float3 Palette(float t)
{
    float3 share = 0.5 + 0.5 * cos(6.2832 * (t + float3(0, 0.3333, 0.6667)));
    share *= share * share;
    return (float3(1.0, 0.10, 0.52) * share.x + float3(0.05, 0.78, 0.95) * share.y + float3(0.42, 0.16, 1.0) * share.z) / (share.x + share.y + share.z);
}

// The colour drifts through the room as one slow wave, from the window to the bar.
float Drift(float3 world)
{
    return world.x * 0.07 + world.z * 0.03 - _Time.y * 0.022;
}

// Under black light the sign runs through the colours, a little ahead of the room.
float3 NeonColour(float along)
{
    return lerp(NeonPink, Palette(along * 0.25 + 0.05 - _Time.y * 0.022) * 1.15, 0.8 * _Udon_AsoDemoTrip);
}
#endif
