// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// Vertex and atlas colours with a lightmap and a baked reflection. The video lights the room and is mirrored in the floor.
// uv2 says what a surface does under black light: x is the kind (1 its paint glows, 2 a line of colour, 3 the rug, 4 the ceiling, 5 a glaze), y the strength.
Shader "asoyon Demo/Room"
{
    Properties
    {
        [NoScaleOffset] _Atlas ("Atlas", 2D) = "white" {}
        [NoScaleOffset] _Room ("Baked Reflection", Cube) = "black" {}
        [NoScaleOffset] _RoomDark ("Baked Reflection In The Dark", Cube) = "black" {}
        [Toggle(_FLOOR)] _Floor ("Floor With Tiles", Float) = 0
        [NoScaleOffset] _Screen ("Video Texture", 2D) = "black" {}
        _ScreenCenter ("Screen Center", Vector) = (0, 1.9, 3.5, 0)
        _ScreenRight ("Screen Half Width", Vector) = (1.6, 0, 0, 0)
        _ScreenUp ("Screen Half Height", Vector) = (0, 0.9, 0, 0)
        _ScreenLight ("Light Of The Screen", Range(0, 8)) = 1.6
        _ScreenMirror ("Reflection Of The Screen", Range(0, 2)) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma shader_feature_local _FLOOR
            #include "UnityCG.cginc"
            #include "Dark.cginc"

            sampler2D _Atlas, _Screen;
            samplerCUBE _Room, _RoomDark;
            float4 _ScreenCenter, _ScreenRight, _ScreenUp;
            float _ScreenLight, _ScreenMirror;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                // Alpha: polish.
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 kind : TEXCOORD2;
                // Baked light of small objects that are not in the lightmap.
                float3 light : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half3 light : TEXCOORD3;
                nointerpolation half3 video : TEXCOORD4;
                // The kind is the same at the three corners of a triangle; the strength falls in a shadow.
                half2 kind : TEXCOORD5;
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
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.color = half4(GammaToLinearSpace(v.color.rgb), v.color.a);
                o.uv.xy = v.uv;
                #ifdef LIGHTMAP_ON
                o.uv.zw = v.uv1 * unity_LightmapST.xy + unity_LightmapST.zw;
                #endif
                o.light = v.light;
                o.kind = v.kind;
                o.video = tex2Dlod(_Screen, float4(0.5, 0.5, 0, 10)).rgb * _ScreenLight;
                return o;
            }

            float3 Mirrored(float3 world, float3 mirror, float blur)
            {
                float3 hit = RoomHit(world, mirror);
                float3 seen = 0;
                [branch] if (_Udon_AsoDemoDark < 1) seen = texCUBElod(_Room, float4(hit, blur)).rgb * (1 - _Udon_AsoDemoDark);
                [branch] if (_Udon_AsoDemoDark > 0) seen += texCUBElod(_RoomDark, float4(hit, blur)).rgb * _Udon_AsoDemoDark;
                return seen;
            }

            // How much of a view from the floor the sofa hides, soft at its outline.
            float Sofa(float3 world, float3 mirror)
            {
                float3 a = (float3(-1.71, 0.08, -1.5) - world) / mirror, b = (float3(1.71, 0.74, -0.42) - world) / mirror;
                float3 enter = min(a, b), leave = max(a, b);
                return saturate((min(leave.x, min(leave.y, leave.z)) - max(max(enter.x, max(enter.y, enter.z)), 0)) * 4);
            }

            // What lights the room when the lamps are off: the neon sign, dimmed and close around it, and under black light the rug.
            float3 Night(float3 world, float3 n)
            {
                float3 to = NeonSpot - world;
                float away = dot(to, to);
                // The counter keeps the light of the sign from the floor before it.
                float below = 0.99 - world.y;
                float open = below > 0 ? max(smoothstep(0.45 * below, 1.4 * below + 0.02, 3.52 - world.x), smoothstep(1.3, 1.7, abs(world.z - 0.7))) : 1;
                float wide = (0.07 * _Udon_AsoDemoDark + 0.45 * _Udon_AsoDemoTrip) / (1 + away * 0.9), close = 0.8 * _Udon_AsoDemoDark * (1 - 0.6 * _Udon_AsoDemoTrip) / (1 + away * 3.5);
                float3 light = NeonColour(0) * (wide + close) * saturate(dot(n, to) * rsqrt(away) * 0.85 + 0.15) * open;
                [branch] if (_Udon_AsoDemoTrip > 0)
                {
                    to = float3(clamp(world.x, -1.4, 1.4), 0.02, clamp(world.z, -0.5, 1.5)) - world;
                    away = dot(to, to) + 0.0001;
                    float3 rug = Palette(Drift(float3(0, 0, 0.5)) + 0.08) * saturate(dot(n, to) * rsqrt(away)) * saturate(-to.y * rsqrt(away)) / (1 + away * 0.5);
                    light += (rug * 0.22 + float3(0.012, 0.005, 0.034)) * _Udon_AsoDemoTrip;
                }
                return light;
            }

            // The colours that black light draws out of a surface. Everything moves slowly, and nothing flashes.
            float3 Fluorescent(half2 kind, float3 world, float3 n, float3 paint, float woven, float fresnel)
            {
                float t = _Time.y, drift = Drift(world);
                float3 glow;
                if (kind.x < 1.5) glow = paint * float3(1.25, 1.2, 1.7);
                else if (kind.x < 2.5) glow = Palette(drift) * 0.85;
                else if (kind.x < 3.5)
                {
                    // Rings around the table, folded into eight mirrored parts. A second set of rings beats against the first.
                    float2 p = world.xz - float2(0, 0.5);
                    float r = length(p);
                    float petal = cos(abs(frac(atan2(p.y, p.x) * 1.27324) - 0.5) * 6.2832);
                    float rings = smoothstep(0.35, 0.95, 0.5 + 0.5 * sin(r * 19 - t * 0.3 + 1.6 * petal * (0.6 + 0.4 * sin(r * 3 - t * 0.13))));
                    float beat = smoothstep(0.4, 1, 0.5 + 0.5 * sin(r * 22 + t * 0.21 - 2.6 * petal));
                    glow = Palette(drift + r * 0.16 + 0.1 * petal) * (0.05 + rings * (0.3 + 0.7 * beat)) + Palette(drift + 0.36 + r * 0.16) * beat * (1 - rings) * 0.3;
                    // Only a trace of the weave, or the rings look like grit.
                    glow *= 0.36 + 0.3 * woven;
                }
                else if (kind.x < 4.5)
                {
                    // Oil in water on a projector: two warps of the plane, and colour where the films meet.
                    float2 p = world.xz * 0.8;
                    p += 0.55 * sin(p.yx * 1.9 + t * float2(0.08, 0.06));
                    #ifndef SHADER_API_MOBILE
                    p += 0.3 * sin(p.yx * 3.1 - t * float2(0.05, 0.09) + 1.3);
                    #endif
                    float film = sin(p.x * 2.3 + p.y * 1.1) * sin(p.y * 2.6 - p.x * 0.6);
                    glow = Palette(drift + film * 0.22) * (0.03 + 0.26 * smoothstep(-0.15, 0.55, film)) + Palette(drift + 0.3 + film * 0.3) * exp(-abs(film - 0.2) * 7) * 0.3;
                    // Nothing moves over the screen.
                    glow *= saturate((1.9 - world.z) * 0.7);
                }
                else glow = Palette(drift + 0.33 + fresnel * 0.5 + n.y * 0.2) * (0.2 + 0.8 * fresnel);
                return glow * kind.y * (0.85 + 0.15 * sin(t * 0.35 + world.x * 0.4));
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normal);
                float3 view = normalize(i.world - _WorldSpaceCameraPos);
                float3 atlas = tex2D(_Atlas, i.uv.xy).rgb;
                float3 paint = atlas * i.color.rgb;

                #ifdef LIGHTMAP_ON
                float3 light = DecodeLightmap(UNITY_SAMPLE_TEX2D(unity_Lightmap, i.uv.zw));
                #else
                float3 light = i.light;
                #endif
                // In the dark only the window lights the room. The bake mixes both; window light is violet and comes from -x, lamp light is warm.
                float window = smoothstep(0.1, 0.9, light.b * 1.5 / (light.r + 0.09) - 0.2) * saturate(0.62 - i.world.x / 9);
                light = lerp(light, light * window * float3(0.34, 0.33, 0.52), _Udon_AsoDemoDark);
                // Shadows from violet at the window to blue at the bar, and a soft limit that keeps the hue of strong light.
                float strong = dot(light, float3(0.35, 0.45, 0.2));
                light = light * smoothstep(-0.25, 0.28, strong) + lerp(float3(0.026, 0.023, 0.050), float3(0.008, 0.028, 0.054), saturate(i.world.x * 0.2 + 0.4)) * (1 - 0.6 * _Udon_AsoDemoDark);
                light = light / (1 + 0.30 * max(light.r, max(light.g, light.b)));
                [branch] if (_Udon_AsoDemoDark > 0) light += Night(i.world, n);

                // The video as one area light.
                float3 front = normalize(cross(_ScreenUp.xyz, _ScreenRight.xyz));
                float3 to = _ScreenCenter.xyz - i.world;
                float away = dot(to, to);
                to /= sqrt(away);
                float area = 4 * length(_ScreenRight.xyz) * length(_ScreenUp.xyz);
                light += i.video * saturate(dot(n, to) * 0.8 + 0.2) * saturate(-dot(front, to)) * area / (UNITY_PI * away + area);

                float grazing = 1 - saturate(-dot(view, n));
                float fresnel = grazing * grazing * grazing;
                float polish = i.color.a;
                float3 mirror = reflect(view, n);

                #ifdef _FLOOR
                float2 tile = i.world.xz / 1.2 + float2(0.5, 0);
                float2 number = floor(tile);
                float tone = frac(sin(dot(number, float2(12.9, 78.2))) * 437.5);
                float2 pixel = max(fwidth(tile), 1e-4);
                float2 gap = abs(frac(tile + 0.5) - 0.5);
                float2 groove = saturate((0.0035 - gap) / pixel + 0.5) * saturate(0.007 / pixel);
                float joint = max(groove.x, groove.y);
                float2 lip = saturate((0.011 - gap) / pixel + 0.5) * saturate(0.015 / pixel);
                // Damp where people walk less: darker, and a sharper mirror than the scuffed parts.
                float damp = 0.5 + 0.5 * sin(i.world.x * 1.9 + 1.6 * sin(i.world.z * 1.3)) * sin(i.world.z * 2.3 + 1.1 * sin(i.world.x * 0.8 + 2));
                paint *= (0.88 + 0.24 * tone) * (1.01 - 0.03 * damp);
                polish *= (1 - 0.75 * joint) * (0.94 + 0.08 * damp);
                mirror.xz += (tone - 0.5) * 0.012;
                float3 color = paint * light * (1 - 0.6 * joint);
                color += light * 0.05 * max(lip.x, lip.y) * (1 - joint);
                // Under black light every joint glows evenly, and a slow wave of light runs out from the rug.
                [branch] if (_Udon_AsoDemoTrip > 0)
                {
                    // Wider than the groove and as bright as the share of a pixel it covers, so that no joint drops out with distance.
                    float2 seam = saturate((0.0055 - gap) / pixel + 0.5) * saturate(0.011 / pixel);
                    float ring = length(i.world.xz - float2(0, 0.5));
                    float wave = 0.5 + 0.5 * sin(ring * 1.5 - _Time.y * 0.45);
                    color += Palette(Drift(i.world) + ring * 0.1) * max(seam.x, seam.y) * (0.15 + 0.2 * wave * wave) * saturate((2.6 - i.world.z) * 0.8) * _Udon_AsoDemoTrip;
                }
                float open = 1 - Sofa(i.world, mirror);
                float shine = open * polish * (0.34 + 0.66 * fresnel);
                [branch] if (shine > 0) color += Mirrored(i.world, mirror, 1.6 + tone * 0.3) * shine;

                // Where the mirrored view meets the plane of the screen; blur grows with the distance, until only the colour of the picture is left.
                float toward = -dot(mirror, front);
                float reach = dot(i.world - _ScreenCenter.xyz, front) / max(toward, 0.001);
                float3 hit = i.world + mirror * reach - _ScreenCenter.xyz;
                float2 at = float2(dot(hit, _ScreenRight.xyz) / dot(_ScreenRight.xyz, _ScreenRight.xyz), dot(hit, _ScreenUp.xyz) / dot(_ScreenUp.xyz, _ScreenUp.xyz));
                float blur = saturate(reach * 0.16) + 0.02;
                float2 edge = 1 - smoothstep(1 - blur, 1 + blur, abs(at));
                // The rug would cut the picture off in a straight line, so it fades out before the rug begins.
                float2 rug = abs(i.world.xz - float2(0, 0.5)) - float2(1.75, 1.25);
                shine *= edge.x * edge.y * step(0.001, toward) * step(0, reach) * _ScreenMirror / (1 + 0.2 * reach) * smoothstep(0.03, 0.6, max(rug.x, rug.y));
                [branch] if (shine > 0)
                {
                    float level = 1.2 + 1.5 * reach;
                    float3 film = tex2Dlod(_Screen, float4(at * 0.5 + 0.5, 0, level)).rgb;
                    #ifndef SHADER_API_MOBILE
                    // Under black light the mirror pulls the colours of the film apart, slowly.
                    [branch] if (_Udon_AsoDemoTrip > 0)
                    {
                        float2 apart = float2(0.05 * sin(_Time.y * 0.3 + i.world.x), 0.03) * _Udon_AsoDemoTrip;
                        film.r = tex2Dlod(_Screen, float4((at + apart) * 0.5 + 0.5, 0, level)).r;
                        film.b = tex2Dlod(_Screen, float4((at - apart) * 0.5 + 0.5, 0, level)).b;
                    }
                    #endif
                    color += film * shine;
                }
                #else
                float3 color = paint * light;
                // Cloth is too dull to mirror anything.
                [branch] if (polish > 0.045) color += Mirrored(i.world, mirror, 4 - 3.5 * polish) * polish * (0.10 + 0.9 * fresnel);

                // Rim light: pink from the window, cyan from the bar. Joints have no polish and stay dark.
                float rim = fresnel * saturate(polish * 40) * saturate(strong * 1.6 + 0.12);
                color += rim * (float3(0.36, 0.15, 0.30) * saturate(0.35 - n.x) + float3(0.06, 0.22, 0.30) * saturate(n.x - 0.1)) * (0.3 + paint);
                [branch] if (_Udon_AsoDemoTrip > 0 && i.kind.x > 0.5) color += Fluorescent(i.kind, i.world, n, paint, atlas.g, fresnel) * _Udon_AsoDemoTrip;
                #endif
                return fixed4(Dithered(color, i.pos.xy), 1);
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

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityMetaVertexPosition(v.vertex, v.texcoord1.xy, v.texcoord2.xy, unity_LightmapST, unity_DynamicLightmapST);
                o.color = GammaToLinearSpace(v.color.rgb);
                o.uv = v.texcoord.xy;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                UnityMetaInput meta;
                UNITY_INITIALIZE_OUTPUT(UnityMetaInput, meta);
                meta.Albedo = saturate(i.color * tex2D(_Atlas, i.uv).rgb * 1.8 + 0.04);
                return UnityMetaFragment(meta);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"

            struct v2f
            {
                V2F_SHADOW_CASTER;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
}
