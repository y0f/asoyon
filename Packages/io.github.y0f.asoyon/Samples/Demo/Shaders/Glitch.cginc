// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// The faults that signs, tubes and holograms share: short bursts, torn slices, ordered dither and scan lines.
#ifndef ASOYON_DEMO_GLITCH
#define ASOYON_DEMO_GLITCH
#include "Atlas.cginc"

float Hash(float2 p)
{
    float3 q = frac(float3(p.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

// x is the strength of the burst, y a number that is new for each of its pulses. Belongs in the vertex shader.
// clock is from 0 to 1 and different for each object; 0 never fails. Three soft pulses within 1.2 seconds, then 9 to 17 seconds of rest.
float2 Burst(float clock)
{
    float every = 9 + 8 * frac(clock * 7.13);
    float run = _Time.y / every + clock * 31;
    float turn = floor(run);
    float pulse = ((run - turn) * every - 5 * Hash(float2(turn, clock * 97))) * 2.5;
    float strength = saturate(1.6 * sin(UNITY_PI * frac(pulse))) * step(0, pulse) * step(pulse, 3) * step(0.001, clock);
    return float2(strength, fmod(turn, 64) * 3 + floor(pulse) + clock * 97);
}

float Bayer2(float2 cell)
{
    cell = fmod(floor(cell), 2);
    return frac(cell.x * 0.5 + cell.y * 0.75);
}

float Bayer(float2 cell)
{
    return Bayer2(cell) + Bayer2(cell * 0.5) * 0.25 + 0.03;
}

// Fills a share of the blocks. wide is the size of a pixel in blocks: far away the pattern turns into its average.
float Dither(float share, float2 cell, float wide)
{
    return lerp(step(Bayer(cell), share), share, saturate(wide * 2 - 0.4));
}

float Scan(float row, float wide)
{
    return 0.5 + 0.5 * cos(row * 2 * UNITY_PI) * saturate(1.4 - 2.8 * wide);
}

// How far a slice is shifted, as a share of the width. Most slices stay in place.
float Tear(float slice, float2 burst)
{
    return burst.x * step(0.68, Hash(float2(slice, burst.y))) * (Hash(float2(slice, burst.y + 37)) - 0.5) * 0.36;
}

// Reads a picture of the atlas. face is the position on the card and its size, width that of the picture in the atlas.
// slope holds ddx and ddy of uv, so that the call may stand in a branch.
float4 Torn(float2 uv, float4 slope, float4 face, float width, float2 burst)
{
    float4 seen = Picture(uv, slope.xy, slope.zw);
    [branch] if (burst.x > 0)
    {
        float2 cell = face.xy / face.w * 24;
        float at = face.x / face.z, shift = Tear(floor(cell.y / 2), burst), split = 0.007 * burst.x;
        float2 red = float2(uv.x + (saturate(at + shift + split) - at) * width, uv.y);
        float2 rest = float2(uv.x + (saturate(at + shift - split) - at) * width, uv.y);
        seen = float4(Picture(red, slope.xy, slope.zw).r, Picture(rest, slope.xy, slope.zw).gba);
        seen.rgb *= 1 - saturate(abs(shift) * 12) * step(Bayer(cell), 0.4) * 0.7;
    }
    return seen;
}
#endif
