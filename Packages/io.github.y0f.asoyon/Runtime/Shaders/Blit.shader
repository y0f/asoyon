// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
Shader "asoyon/Blit"
{
    Properties
    {
        _MainTex ("Video", 2D) = "black" {}
        _AsoStateTex ("State Texture", 2D) = "black" {}
        _AsoST ("Eye Rect", Vector) = (1, 1, 0, 0)
        _AsoVideoAspect ("Video Aspect", Float) = 1.7777778
        [ToggleUI] _AsoFlipY ("Flip Y", Float) = 0
        [ToggleUI] _AsoGamma ("Source Is Gamma Encoded", Float) = 0
        [Enum(Video, 0, State Texture, 1, Black, 2)] _AsoState ("Show", Float) = 1
        _AsoBrightness ("Brightness", Range(0, 1)) = 1
        [Toggle(_ASO_RAW)] _AsoRaw ("Raw Output", Float) = 0
        [Toggle(_ASO_NATIVE)] _AsoNative ("Native Output", Float) = 0
    }

    SubShader
    {
        Lighting Off
        Blend One Zero

        Pass
        {
            Name "Update"

            CGPROGRAM
            #pragma vertex CustomRenderTextureVertexShader
            #pragma fragment frag
            #pragma target 3.0
            #pragma shader_feature_local _ _ASO_RAW _ASO_NATIVE

            #include "UnityCustomRenderTexture.cginc"
            #include "AsoVideo.cginc"

            float4 frag(v2f_customrendertexture i) : SV_Target
            {
                float2 uv = i.localTexcoord.xy;
            #if defined(_ASO_RAW)
                // The raw texture is not sRGB, so a source that was decoded on sampling must be encoded again.
                float2 st = _AsoFlipY > 0.5 ? float2(uv.x, 1 - uv.y) : uv;
                float3 c = tex2D(_MainTex, st).rgb;
                if (_AsoGamma < 0.5) c = AsoLinearToSRGB(c);
                return float4(_AsoState < 0.5 ? c : 0, 1);
            #elif defined(_ASO_NATIVE)
                float3 c = AsoVideo(uv, float4(1, 1, 0, 0));
                return float4(_AsoState < 0.5 ? c : 0, 1);
            #else
                float surface = _CustomRenderTextureWidth / _CustomRenderTextureHeight;
                return float4(AsoPicture(uv, surface, ASO_FIT_CONTAIN, _AsoST), 1);
            #endif
            }
            ENDCG
        }
    }
}
