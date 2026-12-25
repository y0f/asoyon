// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// uv1.x is the kind of a card: 0 a disc that faces the viewer, 1 a drop of rain, 2 a disc that stays on in the dark, 3 the one of the neon sign, which stays on dimmed.
// A card without light collapses to a point, so it costs no fill rate.
Shader "asoyon Demo/Halo"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Dark.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                // The corner of the card from -1 to 1.
                float2 uv : TEXCOORD0;
                // Kind, half the size in metres, speed, phase.
                float4 kind : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half3 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                #if defined(USING_STEREO_MATRICES)
                float3 eye = (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]) * 0.5;
                #else
                float3 eye = _WorldSpaceCameraPos;
                #endif
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float light = v.color.a;
                float2 corner = v.uv;
                float3 tint = GammaToLinearSpace(v.color.rgb);
                if (v.kind.x < 0.5 || v.kind.x > 1.5)
                {
                    float3 ahead = normalize(world - eye);
                    float3 right = normalize(cross(float3(0, 1, 0), ahead));
                    // Moved towards the viewer by its radius and scaled to look the same size, so furniture does not cut through it.
                    float nearer = max(1 - v.kind.y / distance(world, eye), 0.2);
                    world = eye + (world - eye) * nearer;
                    v.kind.y *= nearer;
                    world += (right * corner.x + cross(ahead, right) * corner.y) * v.kind.y;
                    // Warning lights on the towers blink.
                    if (v.kind.z > 0) light *= smoothstep(-0.2, 0.7, sin(_Time.y * v.kind.z + v.kind.w * 6.28));
                }
                else
                {
                    float fall = frac(v.kind.w + _Time.y * v.kind.z);
                    world.y += 7 - 15 * fall;
                    world.z -= 1.2 * fall;
                    float3 ahead = world - eye;
                    float3 right = normalize(float3(ahead.z, 0, -ahead.x));
                    world += right * corner.x * 0.006 + float3(0, 1, -0.08) * corner.y * v.kind.y;
                    light *= smoothstep(0, 0.1, fall) * smoothstep(1, 0.9, fall);
                    // Under black light each drop takes a colour of its own from the signs behind it.
                    tint = lerp(tint, Palette(v.kind.w * 3 + _Time.y * 0.02) * 1.6, 0.8 * _Udon_AsoDemoTrip);
                }
                // The switch dims only the room. The city begins behind the glass, at x = -4.25.
                if (world.x > -4.25 && v.kind.x < 1.5) light *= 1 - _Udon_AsoDemoDark;
                if (v.kind.x > 2.5)
                {
                    light *= 1 - 0.4 * _Udon_AsoDemoDark;
                    tint = lerp(tint, NeonColour(0), _Udon_AsoDemoTrip);
                }
                o.pos = light > 0.002 ? mul(UNITY_MATRIX_VP, float4(world, 1)) : 0;
                o.color = tint * light * 1.5;
                o.uv = corner;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float disc = saturate(1 - length(i.uv));
                return fixed4(i.color * disc * disc, 1);
            }
            ENDCG
        }
    }
}
