// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// The sky and skyline painted by Tools/demo/paint_view.py, looked up by direction.
// A trace of an aurora lies above the city. Black light brings it out, and rings around the moon.
Shader "asoyon Demo/Night"
{
    Properties
    {
        [NoScaleOffset] _View ("Far View", 2D) = "black" {}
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
            #include "Dark.cginc"

            sampler2D _View;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 dir : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                // The picture is 200 degrees wide around -x, from 5 degrees below the horizon to 45 above.
                float2 at = float2(atan2(dir.z, -dir.x), asin(dir.y)) * 57.29578;
                float3 color = tex2D(_View, float2(at.x / 200 + 0.5, (at.y + 5) / 50)).rgb;
                float t = _Time.y, strong = _Udon_AsoDemoTrip;
                // Ice in the air: rings at 8 and 22 degrees, red inside and blue outside.
                float off = acos(clamp(dot(dir, float3(-0.9567, 0.1668, 0.2385)), -1, 1)) * 57.29578;
                float3 inner = (off - float3(7.8, 8, 8.2)) / 0.45, outer = (off - float3(21.7, 22, 22.35)) / 0.7;
                color += (exp(-inner * inner) * 0.5 + exp(-outer * outer)) * float3(1, 0.72, 0.9) * 0.14 * strong * smoothstep(5, 13, at.y);
                // Curtains that sway, with rays that drift along them.
                float curtain = sin(at.x * 0.075 + 1.4 * sin(at.x * 0.031 + t * 0.045) + t * 0.017);
                float fold = pow(0.5 + 0.5 * curtain, 3) * (0.6 + 0.4 * sin(at.x * 0.9 + 2.5 * sin(at.y * 0.11 + t * 0.07)));
                color += Palette(at.x * 0.004 + at.y * 0.012 - t * 0.011) * fold * smoothstep(7, 24, at.y + 6 * curtain) * smoothstep(52, 30, at.y) * (0.02 + 0.24 * strong);
                return fixed4(Dithered(color, i.pos.xy), 1);
            }
            ENDCG
        }
    }
}
