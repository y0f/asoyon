// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// Fullscreen video for desktop players.
Shader "asoyon/Overlay"
{
    Properties
    {
        _MainTex ("Output", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "Queue" = "Overlay" "RenderType" = "Overlay" "IgnoreProjector" = "True" "ForceNoShadowCasting" = "True" }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_TexelSize;
            float _VRChatCameraMode;
            float _VRChatMirrorMode;

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                // Drawn in clip space over the whole view, except in mirrors and photo cameras. The quad's position matters only for culling.
                bool own = _VRChatCameraMode == 0 && _VRChatMirrorMode == 0;
                float2 corner = (v.uv * 2 - 1) * float2(1, _ProjectionParams.x);
                o.pos = own ? float4(corner, UNITY_NEAR_CLIP_VALUE, 1) : float4(2, 2, 2, 1);
                o.uv = v.uv;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float ratio = (_ScreenParams.x / _ScreenParams.y) / (_MainTex_TexelSize.z * _MainTex_TexelSize.y);
                float2 uv = (i.uv - 0.5) * (ratio > 1 ? float2(ratio, 1) : float2(1, 1 / ratio)) + 0.5;
                float2 inside = step(0, uv) * step(uv, 1);
                return float4(tex2D(_MainTex, uv).rgb * inside.x * inside.y, 1);
            }
            ENDCG
        }
    }
}
