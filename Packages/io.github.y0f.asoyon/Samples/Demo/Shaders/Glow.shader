// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// Light tubes, lamps and signs: unlit, and light sources in the bake.
// uv3.x is 1 for a shape that stays on as a night light, and with uv3.y the neon sign.
// uv3.x is 2 for the glass of the lamp with the moving wax: y is the height of its bottom, zw the place of its axis.
Shader "asoyon Demo/Glow"
{
    Properties
    {
        [NoScaleOffset] _Atlas ("Atlas", 2D) = "white" {}
        _Baked ("Strength In The Bake", Range(0, 20)) = 9
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Dark.cginc"

            sampler2D _Atlas;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                // Alpha: strength in the bake.
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 kind : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half3 color : COLOR;
                float2 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
                float3 view : TEXCOORD2;
                nointerpolation float4 kind : TEXCOORD3;
                float3 world : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = GammaToLinearSpace(v.color.rgb);
                o.uv = v.uv;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.vertex);
                o.kind = v.kind;
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            // Wax that rises and sinks in the glass. Each lump is a ball; where the view passes close to several, they melt into one.
            // at is the place on the glass and view the way the eye looks, both from the bottom of the glass.
            float3 Lava(float3 at, float3 view, float facing, float window)
            {
                const float Tall = 0.3;
                #ifdef SHADER_API_MOBILE
                const int Lumps = 4;
                #else
                const int Lumps = 6;
                #endif
                float t = _Time.y, thick = 0, height = 0;
                for (int k = 0; k < Lumps; k++)
                {
                    float seed = k * 1.7 + 0.4;
                    // The first two stay near the bottom and the top, where the wax collects.
                    float rise = k == 0 ? 0.04 + 0.03 * sin(t * 0.19) : k == 1 ? 0.93 + 0.04 * sin(t * 0.13 + 2) : 0.5 + 0.44 * sin(t * (0.09 + 0.025 * k) + seed * 2.3);
                    float size = k == 0 ? 0.05 : 0.021 + 0.006 * sin(seed * 5 + t * 0.21);
                    float3 middle = float3(0.014 * sin(t * 0.11 + seed * 3), rise * Tall, 0.014 * cos(t * 0.09 + seed * 4)) * float3(1 - 0.6 * rise, 1, 1 - 0.6 * rise);
                    size *= 1 - 0.35 * rise;
                    float3 to = middle - at;
                    float along = max(dot(to, view), 0);
                    float near = dot(to, to) - along * along;
                    float share = size * size / (near + size * size * 0.12);
                    thick += share;
                    height += share * rise;
                }
                float up = saturate(at.y / Tall), wax = smoothstep(0.92, 1.12, thick);
                height = saturate(height / max(thick, 0.001));
                float trip = _Udon_AsoDemoTrip;
                float3 warm = lerp(float3(1.0, 0.20, 0.42), Palette(Drift(float3(0, 0, 0)) + 0.1 + height * 0.3), 0.85 * trip);
                float3 water = lerp(float3(0.42, 0.05, 0.36), Palette(Drift(float3(0, 0, 0)) + 0.6) * float3(0.4, 0.3, 0.45), 0.85 * trip);
                // The bulb is below: the liquid and the wax are brightest there, and the middle of a lump lets more light through.
                float3 color = water * (0.22 + 0.9 * (1 - up) * (1 - up)) * (0.55 + 0.45 * facing);
                float3 lump = lerp(warm * 0.8, warm * 0.75 + float3(0.4, 0.3, 0.22), saturate((thick - 1.1) * 0.45)) * (0.45 + 0.85 * (1 - height) * (1 - height));
                color = lerp(color, lump, wax);
                // The glass itself: a bright edge where it is seen along its wall, and a window in it.
                float edge = 1 - facing;
                color *= 1 - 0.55 * edge * edge;
                color += float3(0.30, 0.22, 0.42) * edge * edge * edge * edge + float3(0.5, 0.42, 0.6) * window;
                return color * (1 - 0.3 * _Udon_AsoDemoDark * (1 - trip));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Brighter in the middle of the tube than at the outline.
                float facing = saturate(dot(normalize(i.normal), normalize(i.view)));
                float4 atlas = tex2D(_Atlas, i.uv);
                [branch] if (i.kind.x > 1.5)
                {
                    float3 bottom = float3(i.kind.z, i.kind.y, i.kind.w);
                    float window = pow(saturate(dot(normalize(i.normal), float3(-0.76, 0.32, 0.56))), 40);
                    return fixed4(Lava(i.world - bottom, -normalize(i.view), facing, window), 1);
                }
                float3 color = i.color * atlas.rgb * (0.82 + 0.3 * facing + 0.18 * facing * facing);
                // The neon tube is white hot in its middle. Under black light it runs through the colours along its length.
                float neon = i.kind.x * i.kind.y;
                [branch] if (neon > 0) color = NeonColour(i.world.y - i.world.z) * (0.75 + 0.5 * facing) + facing * facing * facing * 0.5;
                // Unlit glass is a dark violet. In the dark the parts with a low atlas alpha glow: the switch and the letters of the sign at the door.
                float night = saturate(i.kind.x);
                float3 off = lerp(dot(color, 0.33) * float3(0.03, 0.022, 0.05), color * float3(0.30, 0.13, 0.20), night);
                // The sign stays on, a little dimmer, so that it does not pull the eye from the film.
                off = lerp(off, color * lerp(0.62, 1, _Udon_AsoDemoTrip), saturate(neon));
                color = lerp(color, off, _Udon_AsoDemoDark) + Phosphor * Glows(atlas.a) * (0.2 + 0.16 * facing) * _Udon_AsoDemoDark;
                return fixed4(color, 1);
            }
            ENDCG
        }

        Pass
        {
            Name "META"
            Tags { "LightMode" = "Meta" }
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature EDITOR_VISUALIZATION
            #include "UnityCG.cginc"
            #include "UnityMetaPass.cginc"

            sampler2D _Atlas;
            float _Baked;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityMetaVertexPosition(v.vertex, v.texcoord1.xy, v.texcoord2.xy, unity_LightmapST, unity_DynamicLightmapST);
                o.color = float4(GammaToLinearSpace(v.color.rgb), v.color.a);
                o.uv = v.texcoord.xy;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                UnityMetaInput meta;
                UNITY_INITIALIZE_OUTPUT(UnityMetaInput, meta);
                meta.Emission = i.color.rgb * tex2D(_Atlas, i.uv).rgb * _Baked * i.color.a;
                return UnityMetaFragment(meta);
            }
            ENDCG
        }
    }
}
