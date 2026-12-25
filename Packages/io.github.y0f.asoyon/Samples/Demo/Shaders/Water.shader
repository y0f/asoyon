// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// The bay: the far view mirrored and distorted by ripples, with the reflection of the moon.
Shader "asoyon Demo/Water"
{
    Properties
    {
        [NoScaleOffset] _View ("Far View", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+20" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "City.cginc"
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
                float3 to : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.to = mul(unity_ObjectToWorld, v.vertex).xyz - _WorldSpaceCameraPos;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.to);
                float turn = atan2(dir.z, -dir.x) * 57.29578, down = -asin(dir.y) * 57.29578;
                float near = max(down - 4.3, 0);
                // The logarithm makes the ripples wider towards the viewer.
                float row = log2(down) * 26;
                // Black light stirs the water: the mirrored lights turn in slow eddies.
                float stir = _Udon_AsoDemoTrip;
                float sway = sin(turn * 0.9 + _Time.y * 0.23 + row * 0.31) * 1.7 + stir * 3 * sin(turn * 0.21 + row * 0.17 - _Time.y * 0.08) * sin(row * 0.23 + _Time.y * 0.06);
                float ripple = sin(row * 2.1 + sway + _Time.y * 0.9);
                float small = sin(row * 5.3 - sway * 1.6 + turn * 1.9 - _Time.y * 1.3);
                float calm = saturate(near * 0.8);
                float2 at = float2(turn + (ripple * 0.30 + small * 0.14 + stir * 1.6 * sin(sway * 0.7 + row * 0.4)) * calm, -4.2 + near * 0.95 + (ripple + small * 0.6) * (0.55 + 0.5 * stir) * calm);
                float3 seen = tex2Dbias(_View, float4(at.x / 200 + 0.5, (at.y + 5) / 50, 0, 1.4)).rgb;
                float3 deep = lerp(Srgb(17, 16, 36), Srgb(36, 22, 48), Moonward(dir));
                float3 color = lerp(deep, seen, 0.55 - 0.25 * saturate(near / 14)) + seen * seen * 0.3;
                color += Palette(turn * 0.006 + row * 0.01 - _Time.y * 0.011) * dot(seen, 0.5) * (0.5 + 0.5 * ripple) * (0.03 + 0.45 * stir);

                float aside = abs(turn - 14 + (ripple * 0.7 + small * 0.5) * calm);
                float road = smoothstep(1.4 + near * 0.24, 0.3, aside);
                float dash = smoothstep(0.05, 0.75, ripple * 0.65 + small * 0.55 + 0.25);
                color += Srgb(214, 178, 190) * road * (0.08 + 0.4 * dash);
                color = lerp(color, HazeColour(dir), 0.5 * exp(-near * 0.9));
                return fixed4(color, 1);
            }
            ENDCG
        }
    }
}
