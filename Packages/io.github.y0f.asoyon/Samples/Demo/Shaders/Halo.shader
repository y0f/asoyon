// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// uv1.x is the kind of a card: 0 a disc that faces the viewer, 1 a flat glow, 2 a drop of rain, 3 a sign from the atlas,
// 4 paint that glows in the dark, 5 a hologram, 6 a disc that travels. A card without light collapses to a point, so it costs no fill rate.
Shader "asoyon Demo/Halo"
{
    Properties
    {
        [NoScaleOffset] _Atlas ("Atlas", 2D) = "white" {}
        [NoScaleOffset] _Parts ("Parts", 2D) = "black" {}
    }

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
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Dark.cginc"
            #include "Glitch.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                fixed4 color : COLOR;
                // The corner of the card from -1 to 1, or atlas uv.
                float2 uv : TEXCOORD0;
                // Kind, half the size in metres, speed, phase. For signs and holograms: kind, width of the picture in the atlas,
                // scan lines across the height, clock.
                float4 kind : TEXCOORD1;
                // Position on the card and size of the card, in metres. For a disc that travels: its way.
                float4 face : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half3 color : COLOR;
                float3 uv : TEXCOORD0;
                float4 face : TEXCOORD1;
                nointerpolation float4 glitch : TEXCOORD2;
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
                bool pictured = v.kind.x > 2.5 && v.kind.x < 3.5 || v.kind.x > 4.5 && v.kind.x < 5.5;
                if (v.kind.x > 5.5)
                {
                    float gone = frac(v.kind.w + _Time.y * v.kind.z);
                    world += v.face.xyz * gone;
                    light *= smoothstep(0, 0.06, gone) * smoothstep(1, 0.94, gone);
                }
                if (v.kind.x < 0.5 || v.kind.x > 5.5)
                {
                    float3 ahead = normalize(world - eye);
                    float3 right = normalize(cross(float3(0, 1, 0), ahead));
                    // Moved towards the viewer by its radius and scaled to look the same size, so furniture does not cut through it.
                    float nearer = max(1 - v.kind.y / distance(world, eye), 0.2);
                    world = eye + (world - eye) * nearer;
                    v.kind.y *= nearer;
                    world += (right * corner.x + cross(ahead, right) * corner.y) * v.kind.y;
                    // Warning lights on the towers blink.
                    if (v.kind.x < 0.5 && v.kind.z > 0) light *= smoothstep(-0.2, 0.7, sin(_Time.y * v.kind.z + v.kind.w * 6.28));
                }
                else if (v.kind.x > 1.5 && v.kind.x < 2.5)
                {
                    float fall = frac(v.kind.w + _Time.y * v.kind.z);
                    world.y += 7 - 15 * fall;
                    world.z -= 1.2 * fall;
                    float3 ahead = world - eye;
                    float3 right = normalize(float3(ahead.z, 0, -ahead.x));
                    world += right * corner.x * 0.006 + float3(0, 1, -0.08) * corner.y * v.kind.y;
                    light *= smoothstep(0, 0.1, fall) * smoothstep(1, 0.9, fall);
                }
                else if (v.kind.x > 4.5) world.y += v.face.w * 0.012 * sin(_Time.y * 0.6 + v.kind.w * 40);
                // The switch dims only the room, and leaves a rest of the holograms and of the smallest discs, the status lights. The city begins behind the glass, at x = -4.25.
                if (v.kind.x > 3.5 && v.kind.x < 4.5) light *= _Udon_AsoDemoDark;
                else if (world.x > -4.25) light *= lerp(1, v.kind.x > 4.5 ? 0.22 : v.kind.x < 0.5 && v.kind.y < 0.02 ? 0.5 : 0, _Udon_AsoDemoDark);
                o.pos = light > 0.002 ? mul(UNITY_MATRIX_VP, float4(world, 1)) : 0;
                o.color = GammaToLinearSpace(v.color.rgb) * light;
                o.uv = float3(corner, pictured ? light / max(v.color.a, 0.001) : 0);
                o.face = v.face;
                if (pictured) o.glitch = float4(v.kind.y, v.kind.x > 4.5 ? v.kind.z : 0, Burst(v.kind.w));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float disc = saturate(1 - length(i.uv.xy));
                float4 slope = float4(ddx(i.uv.xy), ddy(i.uv.xy));
                float2 cell = i.face.xy / max(i.face.w, 0.001) * i.glitch.y;
                float wide = max(fwidth(cell.x), fwidth(cell.y));
                float3 color = i.color * disc * disc * 1.5;
                float figure = 0;
                [branch] if (i.uv.z > 0)
                {
                    float4 tube = Torn(i.uv.xy, slope, i.face, i.glitch.x, i.glitch.zw);
                    figure = tube.a;
                    color = i.color * tube.a * tube.a + tube.rgb * tube.rgb * 0.55 * i.uv.z;
                }
                [branch] if (i.glitch.y > 0)
                {
                    // The film of a hologram: air that glows around the figure, and a brighter band that climbs through its lines.
                    float2 size = i.face.zw / i.face.w * i.glitch.y, block = floor(cell) + 0.5;
                    float2 rim = min(block, size - block) / i.glitch.y;
                    float air = smoothstep(1, 0.25, length(block / size * 2 - 1));
                    float up = frac(cell.y / i.glitch.y - _Time.y * 0.11);
                    color += i.color * (0.010 * air + 0.22 * (figure + 0.06 * air) * smoothstep(0.8, 1, up) * smoothstep(1, 0.985, up));
                    color *= (0.45 + 0.8 * Scan(cell.y, wide)) * Dither(saturate(min(rim.x, rim.y) * 7), cell, wide) * (1 - 0.3 * i.glitch.z);
                }
                return fixed4(color, 1);
            }
            ENDCG
        }
    }
}
