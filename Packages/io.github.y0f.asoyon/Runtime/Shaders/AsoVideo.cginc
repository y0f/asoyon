// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
#ifndef ASO_VIDEO_INCLUDED
#define ASO_VIDEO_INCLUDED

sampler2D _MainTex;
float4 _MainTex_TexelSize;
sampler2D _AsoStateTex;
float4 _AsoStateTex_TexelSize;
float4 _AsoST;
float4 _AsoStereo;
float _AsoVideoAspect;
float _AsoFlipY;
float _AsoGamma;
float _AsoState;
float _AsoBrightness;

#define ASO_FIT_CONTAIN 0
#define ASO_FIT_COVER 1
#define ASO_FIT_STRETCH 2

// Texels per pixel above which one sample is not enough. On Quest it is two, the most a bilinear sample covers,
// so that only a screen that is small or slanted in view, and not one that fills it, pays for four samples.
#if defined(SHADER_API_MOBILE)
#define ASO_ONE_SAMPLE 2
#else
#define ASO_ONE_SAMPLE 1
#endif

float3 AsoSRGBToLinear(float3 c)
{
    return c <= 0.04045 ? c / 12.92 : pow((abs(c) + 0.055) / 1.055, 2.4);
}

float3 AsoLinearToSRGB(float3 c)
{
    return c <= 0.0031308 ? c * 12.92 : 1.055 * pow(abs(c), 1.0 / 2.4) - 0.055;
}

// Maps surface uv to picture uv. A result outside 0..1 lies on a bar.
float2 AsoFit(float2 uv, float picture, float surface, float fit)
{
    float r = surface / max(picture, 0.0001);
    float2 contain = r > 1 ? float2(r, 1) : float2(1, 1 / r);
    float2 cover = r > 1 ? float2(1, 1 / r) : float2(r, 1);
    float2 scale = fit < 0.5 ? contain : (fit < 1.5 ? cover : float2(1, 1));
    return (uv - 0.5) * scale + 0.5;
}

float AsoInside(float2 uv)
{
    float2 s = step(0, uv) * step(uv, 1);
    return s.x * s.y;
}

// AsoInside with an edge of one pixel. corner is the picture uv of the surface uv 0.
float AsoInsideSoft(float2 uv, float2 corner)
{
    // Without a bar the edge of the mesh ends the picture, and MSAA draws up to half a pixel past it, so the edge
    // moves out by a pixel. The margin absorbs the rounding of a measured aspect.
    float2 shift = corner < -0.001 ? 0.5 : 1.5;
    float2 s = saturate(min(uv, 1 - uv) / max(fwidth(uv), 1e-6) + shift);
    return s.x * s.y;
}

float3 AsoVideoSample(float2 uv, float4 rect, float2 dx, float2 dy)
{
    float2 st = uv * rect.xy + rect.zw;
    // Half a texel inside the rect, so bilinear taps never reach the other eye or the wrapped edge.
    float2 inset = 0.5 * _MainTex_TexelSize.xy;
    st = clamp(st, rect.zw + inset, rect.zw + rect.xy - inset);
    if (_AsoFlipY > 0.5) st.y = 1 - st.y;
    float3 c = tex2Dgrad(_MainTex, st, dx * rect.xy, dy * rect.xy).rgb;
    if (_AsoGamma > 0.5) c = AsoSRGBToLinear(c);
    return c;
}

// uv is upright; rect selects the eye (scale xy, offset zw) inside the frame.
float3 AsoVideoGrad(float2 uv, float4 rect, float2 dx, float2 dy)
{
    float2 size = rect.xy * _MainTex_TexelSize.zw;
    float texels = sqrt(max(dot(dx * size, dx * size), dot(dy * size, dy * size)));
    // The samples move apart gradually, so a slanted screen shows no line where they start.
    float spread = saturate(texels - ASO_ONE_SAMPLE);
    float3 c;
    UNITY_BRANCH
    if (spread > 0)
    {
        float2 x = dx * spread * 0.125;
        float2 y = dy * spread * 0.125;
        // Each sample covers half the pixel, which matters for a source with mipmaps.
        dx *= 1 - 0.5 * spread;
        dy *= 1 - 0.5 * spread;
        c = AsoVideoSample(uv + x + 3 * y, rect, dx, dy);
        c += AsoVideoSample(uv + 3 * x - y, rect, dx, dy);
        c += AsoVideoSample(uv - x - 3 * y, rect, dx, dy);
        c += AsoVideoSample(uv - 3 * x + y, rect, dx, dy);
        c *= 0.25;
    }
    else
    {
        c = AsoVideoSample(uv, rect, dx, dy);
    }
    return c;
}

float3 AsoVideo(float2 uv, float4 rect)
{
    return AsoVideoGrad(uv, rect, ddx(uv), ddy(uv));
}

float3 AsoPicture(float2 uv, float surface, float fit, float4 rect)
{
    float2 p = AsoFit(uv, _AsoVideoAspect, surface, fit);
    float3 video = AsoVideo(p, rect) * AsoInsideSoft(p, AsoFit(0, _AsoVideoAspect, surface, fit));

    float stateAspect = _AsoStateTex_TexelSize.z * _AsoStateTex_TexelSize.y;
    float2 s = AsoFit(uv, stateAspect, surface, ASO_FIT_CONTAIN);
    float3 state = tex2D(_AsoStateTex, s).rgb * AsoInsideSoft(s, AsoFit(0, stateAspect, surface, ASO_FIT_CONTAIN));

    float3 c = _AsoState < 0.5 ? video : (_AsoState < 1.5 ? state : 0);
    return c * _AsoBrightness;
}

#endif
