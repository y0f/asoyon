// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
Shader "asoyon/Dev/Sky"
{
    Properties
    {
        _Top ("Above", Color) = (0.05, 0.035, 0.09, 1)
        _Horizon ("Horizon", Color) = (0.36, 0.2, 0.36, 1)
        _Bottom ("Below", Color) = (0.16, 0.1, 0.2, 1)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Top, _Horizon, _Bottom;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 way : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.way = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float height = normalize(i.way).y;
                fixed4 colour = height > 0 ? lerp(_Horizon, _Top, sqrt(height)) : lerp(_Horizon, _Bottom, saturate(-height * 6));
                // Noise hides the banding of the dark gradient.
                colour.rgb *= 0.98 + 0.04 * frac(sin(dot(i.pos.xy, float2(12.9898, 78.233))) * 43758.5453);
                return colour;
            }
            ENDCG
        }
    }
}
