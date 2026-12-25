// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// Light tubes, lamps and small displays: unlit, and light sources in the bake.
// uv3.x is the kind of a shape: 0 steady, 1 a display, 2 a tube with failing segments.
Shader "asoyon Demo/Glow"
{
    Properties
    {
        [NoScaleOffset] _Atlas ("Atlas", 2D) = "white" {}
        [NoScaleOffset] _Parts ("Parts", 2D) = "black" {}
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
            #include "Glitch.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                // Alpha: strength in the bake.
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                // Position on the face and size of the face, in metres.
                float4 face : TEXCOORD2;
                // Kind, width of the picture in the atlas, scan lines of a display, clock.
                float4 kind : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half3 color : COLOR;
                float2 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 view : TEXCOORD2;
                float4 face : TEXCOORD3;
                nointerpolation float3 kind : TEXCOORD4;
                nointerpolation float2 burst : TEXCOORD5;
                // Brightness in the dark, position along the tube.
                float2 rest : TEXCOORD6;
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
                o.face = v.face;
                o.kind = v.kind.xyz;
                o.burst = Burst(v.kind.w);
                o.rest = float2(v.kind.x > 0.5 && v.kind.x < 1.5 ? 0.14 : 0.025, dot(mul(unity_ObjectToWorld, v.vertex).xyz, 1));
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Brighter in the middle of the tube than at the outline.
                float facing = saturate(dot(normalize(i.normal), normalize(i.view)));
                bool display = i.kind.x > 0.5 && i.kind.x < 1.5, tube = i.kind.x > 1.5;
                float4 atlas = Torn(i.uv, float4(ddx(i.uv), ddy(i.uv)), i.face, i.kind.y, display ? i.burst : 0);
                float3 color = i.color * atlas.rgb;
                float row = i.face.y / max(i.face.w, 0.001) * i.kind.z;
                if (display) color *= 0.86 + 0.14 * Scan(row, fwidth(row));
                else color = color * (0.82 + 0.3 * facing) + facing * facing * color * 0.18;
                if (tube) color *= 1 - 0.85 * i.burst.x * step(0.75, Hash(float2(floor(i.rest.y / 0.4), i.burst.y)));
                // In the dark only the parts with a low atlas alpha glow: the lamp on the table and the eyes of the logo.
                color = color * lerp(1, i.rest.x, _Udon_AsoDemoDark) + Phosphor * (FromParts(i.uv) ? 0 : Glows(atlas.a)) * (0.35 + 0.3 * facing) * _Udon_AsoDemoDark;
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
            #include "Atlas.cginc"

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
                meta.Emission = i.color.rgb * Picture(i.uv).rgb * _Baked * i.color.a;
                return UnityMetaFragment(meta);
            }
            ENDCG
        }
    }
}
