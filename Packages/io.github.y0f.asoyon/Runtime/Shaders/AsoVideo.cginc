// asoyon by y0f (jonathan)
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

float3 AsoSRGBToLinear(float3 c)
{
    return c <= 0.04045 ? c / 12.92 : pow((abs(c) + 0.055) / 1.055, 2.4);
}

float3 AsoLinearToSRGB(float3 c)
{
    return c <= 0.0031308 ? c * 12.92 : 1.055 * pow(abs(c), 1.0 / 2.4) - 0.055;
}

// Maps a point of a surface with aspect `surface` to a point of a picture with aspect `picture`.
// A result outside 0..1 lies on a bar.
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

// uv is upright picture space; rect selects the eye (scale xy, offset zw) inside the frame.
float3 AsoVideoGrad(float2 uv, float4 rect, float2 dx, float2 dy)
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

float3 AsoVideo(float2 uv, float4 rect)
{
    return AsoVideoGrad(uv, rect, ddx(uv), ddy(uv));
}

// The whole picture for a flat surface: video with bars, a state texture, or black.
float3 AsoPicture(float2 uv, float surface, float fit, float4 rect)
{
    float2 p = AsoFit(uv, _AsoVideoAspect, surface, fit);
    float3 video = AsoVideo(p, rect) * AsoInside(p);

    float stateAspect = _AsoStateTex_TexelSize.z * _AsoStateTex_TexelSize.y;
    float2 s = AsoFit(uv, stateAspect, surface, ASO_FIT_CONTAIN);
    float3 state = tex2D(_AsoStateTex, s).rgb * AsoInside(s);

    float3 c = _AsoState < 0.5 ? video : (_AsoState < 1.5 ? state : 0);
    return c * _AsoBrightness;
}

#endif
