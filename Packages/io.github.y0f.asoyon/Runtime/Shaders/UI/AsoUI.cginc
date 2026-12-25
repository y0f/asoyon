// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
#ifndef ASO_UI_INCLUDED
#define ASO_UI_INCLUDED

#include "UnityCG.cginc"
#include "UnityUI.cginc"

struct AsoUIInput
{
    float4 vertex : POSITION;
    fixed4 color : COLOR;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct AsoUIVaryings
{
    float4 pos : SV_POSITION;
    half4 color : COLOR;
    float2 uv : TEXCOORD0;
    float2 local : TEXCOORD1;
    float ground : TEXCOORD2;
    UNITY_VERTEX_OUTPUT_STEREO
};

sampler2D _MainTex;
float4 _MainTex_TexelSize;
float4 _ClipRect;
// Set by the canvas, whose own conversion to linear keeps only 8 bits and would shift dark tones.
int _UIVertexColorAlwaysGammaSpace;
half _AsoGroundDark;
half _AsoGroundLight;

half3 AsoToDisplay(half3 c)
{
#ifdef UNITY_COLORSPACE_GAMMA
    return c;
#else
    return LinearToGammaSpace(c);
#endif
}

half3 AsoFromDisplay(half3 c)
{
#ifdef UNITY_COLORSPACE_GAMMA
    return c;
#else
    return GammaToLinearSpace(c);
#endif
}

half AsoLightness(half3 c)
{
    return dot(AsoToDisplay(c), half3(0.2126, 0.7152, 0.0722));
}

AsoUIVaryings AsoUIVert(AsoUIInput v)
{
    AsoUIVaryings o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_INITIALIZE_OUTPUT(AsoUIVaryings, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.pos = UnityObjectToClipPos(v.vertex);
    o.color = v.color;
#ifndef UNITY_COLORSPACE_GAMMA
    if (_UIVertexColorAlwaysGammaSpace) o.color.rgb = half3(GammaToLinearSpaceExact(o.color.r), GammaToLinearSpaceExact(o.color.g), GammaToLinearSpaceExact(o.color.b));
#endif
    o.uv = v.uv;
    o.local = v.vertex.xy;
    o.ground = AsoLightness(o.color.rgb);
    return o;
}

half AsoGround(half foreground)
{
    return foreground < 0.42 ? _AsoGroundLight : _AsoGroundDark;
}

// The target blends in linear light, which makes light text look bold and dark text look thin. This coverage gives the result
// of blending in display space, with display = sqrt(linear): a (2g + a (f - g)) / (f + g), f the foreground, g the ground.
half AsoCoverage(half a, half foreground)
{
#ifdef UNITY_COLORSPACE_GAMMA
    return a;
#else
    half ground = AsoGround(foreground);
    return saturate(a * (2 * ground + a * (foreground - ground)) / (foreground + ground));
#endif
}

half AsoClip(float2 local)
{
#ifdef UNITY_UI_CLIP_RECT
    return UnityGet2DClipping(local, _ClipRect);
#else
    return 1;
#endif
}

#endif
