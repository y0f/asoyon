// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// uv1.x is the kind of a face: 0 and up the number of a house front, -1 a part of the atlas, -2 a road, -3 a sign,
// -4 a wall of lights that shows slow waves in blocks.
Shader "asoyon Demo/City"
{
    Properties
    {
        [NoScaleOffset] _Atlas ("Atlas", 2D) = "white" {}
        [NoScaleOffset] _Parts ("Parts", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "City.cginc"
            #include "Glitch.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                // Alpha: brightness of the edges.
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                // Kind, seed, share of lit windows, strength of the light. For a sign the seed is its clock and the share the width
                // of its picture in the atlas. For a wall of lights the share is the number of blocks per metre.
                float4 kind : TEXCOORD1;
                // Position on the face and size of the face, in metres.
                float4 face : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                nointerpolation float4 kind : TEXCOORD1;
                float4 face : TEXCOORD2;
                half3 light : TEXCOORD3;
                half4 haze : TEXCOORD4;
                nointerpolation float2 burst : TEXCOORD5;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 n = UnityObjectToWorldNormal(v.normal);
                o.color = half4(GammaToLinearSpace(v.color.rgb), v.color.a);
                o.uv = v.uv;
                o.kind = v.kind;
                o.face = v.face;
                o.burst = v.kind.x < -2.5 ? Burst(v.kind.y) : 0;

                // Pink moonlight, cyan from the other side, street light from below.
                float moon = saturate(dot(n, float3(-0.80, 0.42, 0.42)) * 0.75 + 0.25);
                float other = saturate(dot(n, float3(0.35, 0.1, -0.93)));
                float street = exp(-(world.y + 75) / 26);
                o.light = Srgb(74, 54, 112) + Srgb(255, 128, 184) * moon * moon * 1.1 + Srgb(70, 170, 205) * other * 0.55 + Srgb(255, 92, 160) * street * 0.7;

                float3 to = world - _WorldSpaceCameraPos;
                float far = length(to);
                float drift = 1 + 0.22 * sin(world.x * 0.021 + _Time.y * 0.06) * sin(world.z * 0.017 - _Time.y * 0.045);
                float low = exp(-max(world.y + 62, 0) / 21) * (1 - exp(-far / 70)) * drift;
                float veil = 1 - exp(-max(far - 40, 0) / 460);
                o.haze.a = saturate(1 - (1 - veil) * (1 - saturate(low)));
                o.haze.rgb = HazeColour(to) * lerp(0.5, 1, saturate(far / 420));
                return o;
            }

            // Red tail lights on one side, white headlights on the other.
            float3 Road(float2 at)
            {
                float side = step(0.5, at.y);
                float lane = frac(at.y * 2);
                float speed = side > 0.5 ? 15 : -13;
                float run = at.x - _Time.y * speed;
                float two = floor(lane * 2);
                float slot = run / 34 + two * 0.37;
                float cell = floor(slot), t = frac(slot);
                if (side < 0.5) t = 1 - t;
                float there = step(0.28, Hash(float2(cell, two + side * 7)));
                float stroke = smoothstep(0.25, 0.86, t) * smoothstep(0.93, 0.88, t) * there;
                float line_ = 1 - smoothstep(0.10, 0.34, abs(frac(lane * 2) - 0.5));
                float3 paint = side > 0.5 ? Srgb(255, 214, 226) : Srgb(255, 58, 128);
                float edge = smoothstep(0.44, 0.47, abs(at.y - 0.5));
                // The wet road spreads the light around each car.
                float wet = smoothstep(0, 0.8, t) * smoothstep(1, 0.9, t) * there * (0.6 + 0.4 * sin(at.x * 0.7 + at.y * 9));
                return Srgb(38, 25, 58) + paint * ((stroke * 1.7 + 0.12) * line_ + wet * 0.16) + Srgb(255, 150, 200) * edge * 0.8;
            }

            float3 Lights(float4 face, float2 pixel, float4 kind, float2 burst, float3 color)
            {
                float2 cell = face.xy * kind.z;
                cell.x += Tear(floor(cell.y / 3), burst) * face.z * kind.z;
                float2 wide = pixel * kind.z, at = (floor(cell) + 0.5) / (face.w * kind.z) * 5;
                float slow = _Time.y * 0.35 + kind.y * 40;
                float wave = 0.5 + 0.27 * sin(at.x * 1.3 + 1.7 * sin(at.y * 0.9 + slow * 0.6) + slow) + 0.23 * sin(at.y * 2.1 - slow * 0.8 + at.x * 0.6);
                float share = saturate(wave * wave * 1.35 - 0.2), lit = Dither(share, cell, max(wide.x, wide.y));
                return Srgb(16, 10, 28) + lerp(color, 1, 0.15 * share) * lit * kind.w;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 color;
                float2 wide = fwidth(i.uv), pixel = max(fwidth(i.face.xy), 1e-4);
                float4 slope = float4(ddx(i.uv), ddy(i.uv));
                [branch] if (i.kind.x > -0.5)
                {
                    float2 origin = float2(fmod(i.kind.x, 4), 3 - floor(i.kind.x / 4)) * 0.25;
                    float2 at = clamp(frac(i.uv / 4), 0.004, 0.996) * 0.25;
                    float4 wall = tex2Dgrad(_Atlas, origin + at, slope.xy / 16, slope.zw / 16);
                    float2 cell = floor(i.uv) + i.kind.y * 17;
                    float dice = Hash(cell), tone = Hash(cell + 91.7);
                    // Offices are mostly lit by the floor.
                    if (i.kind.x == 1) dice = lerp(dice, Hash(cell.yy + i.kind.y), 0.7);
                    // Windows near the size of a pixel get the average light.
                    float blur = saturate(max(wide.x, wide.y) * 2.5 - 0.6);
                    float lit = lerp(smoothstep(i.kind.z, i.kind.z - 0.06, dice) * (0.45 + 0.75 * tone), i.kind.z * 0.8, blur);
                    // Somebody watches a film behind some of them.
                    lit *= 1 - 0.4 * step(0.93, tone) * (0.5 + 0.5 * sin(_Time.y * 1.9 + dice * 50) * sin(_Time.y * 0.7 + dice * 90));
                    float pick = frac(tone * 7.3 + i.kind.y * 0.61);
                    float3 lamp = pick < 0.42 ? Srgb(255, 200, 150) : pick < 0.68 ? Srgb(255, 128, 186) : pick < 0.92 ? Srgb(255, 224, 232) : Srgb(120, 222, 240);
                    color = wall.rgb * i.color.rgb * i.light + wall.a * lit * lamp * i.kind.w;
                }
                else [branch] if (i.kind.x > -1.5) color = tex2Dgrad(_Atlas, i.uv, slope.xy, slope.zw).rgb * i.color.rgb * lerp(i.light, 1, i.kind.w);
                else [branch] if (i.kind.x > -2.5) color = Road(i.uv);
                else [branch] if (i.kind.x < -3.5) color = Lights(i.face, pixel, i.kind, i.burst, i.color.rgb);
                else
                {
                    float4 tube = Torn(i.uv, slope, i.face, i.kind.z, i.burst);
                    color = Srgb(34, 20, 50) + i.color.rgb * tube.a * i.kind.w + tube.rgb * 0.45;
                }

                // Highlight on the edges, at least a pixel wide and dimmed instead of thinner.
                float2 border = min(i.face.xy, i.face.zw - i.face.xy);
                float2 line_ = saturate((0.16 - border) / pixel + 0.5) * saturate(0.32 / pixel);
                color += max(line_.x, line_.y) * i.color.a * i.light * 0.65;
                return fixed4(lerp(color, i.haze.rgb, i.haze.a), 1);
            }
            ENDCG
        }
    }
}
