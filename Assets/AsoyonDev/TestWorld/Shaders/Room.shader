// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// Unlit: a colour that fades with the distance from the origin, and a grid for the floor.
Shader "asoyon/Dev/Room"
{
    Properties
    {
        _Near ("Colour in the middle", Color) = (0.22, 0.15, 0.27, 1)
        _Far ("Colour at the edge", Color) = (0.07, 0.05, 0.09, 1)
        _Reach ("Distance to the edge", Float) = 14
        _Line ("Colour of the grid", Color) = (1, 0.56, 0.75, 0)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            fixed4 _Near, _Far, _Line;
            float _Reach;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 colour = lerp(_Near, _Far, smoothstep(0, 1, length(i.world) / _Reach));
                // At least a pixel wide, so distant lines fade instead of flicker.
                float2 width = max(fwidth(i.world.xz), 0.012);
                float2 away = abs(frac(i.world.xz + 0.5) - 0.5);
                float2 on = saturate(1 - away / width) * saturate(0.03 / width);
                colour.rgb = lerp(colour.rgb, _Line.rgb, max(on.x, on.y) * _Line.a);
                return fixed4(colour.rgb, 1);
            }
            ENDCG
        }
    }
}
