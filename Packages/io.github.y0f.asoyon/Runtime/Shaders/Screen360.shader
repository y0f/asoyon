// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
Shader "asoyon/Screen360"
{
    Properties
    {
        _MainTex ("Video", 2D) = "black" {}
        _AsoStateTex ("State Texture", 2D) = "black" {}
        _AsoST ("Left Eye Rect", Vector) = (1, 1, 0, 0)
        _AsoStereo ("Right Eye Rect", Vector) = (1, 1, 0, 0)
        [Enum(Flat, 0, Full 360, 1, Front 180, 2)] _AsoProjection ("Projection", Float) = 1
        _AsoYaw ("Yaw", Range(-180, 180)) = 0
        [ToggleUI] _AsoFlipY ("Flip Y", Float) = 0
        [ToggleUI] _AsoGamma ("Source Is Gamma Encoded", Float) = 0
        [Enum(Video, 0, State Texture, 1, Black, 2)] _AsoState ("Show", Float) = 1
        _AsoBrightness ("Brightness", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _AsoCull ("Cull", Float) = 1
        [Enum(Off, 0, On, 1)] _AsoZWrite ("Depth Write", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "PreviewType" = "Skybox" "DisableBatching" = "True" }

        Pass
        {
            Cull [_AsoCull]
            ZWrite [_AsoZWrite]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing

            #include "UnityCG.cginc"
            #include "AsoVideo.cginc"

            float _AsoProjection;
            float _AsoYaw;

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

            // The object-space position is the direction, for a sphere around its pivot and the skybox mesh. Batching would put it in world space.
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                float yaw = radians(_AsoYaw);
                float s = sin(yaw);
                float c = cos(yaw);
                o.dir = float3(v.vertex.x * c - v.vertex.z * s, v.vertex.y, v.vertex.x * s + v.vertex.z * c);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float4 rect = unity_StereoEyeIndex == 0 ? _AsoST : _AsoStereo;
                float3 d = normalize(i.dir);

                float half180 = _AsoProjection > 1.5 ? 1 : 0;
                float lon = atan2(d.x, d.z) / UNITY_PI;
                float lat = asin(clamp(d.y, -1, 1)) / UNITY_PI;
                float2 uv = float2(half180 > 0.5 ? lon + 0.5 : lon * 0.5 + 0.5, lat + 0.5);

                // atan2 jumps behind the viewer; the derivatives of the shifted coordinate are continuous there.
                float shifted = frac(uv.x + 0.5);
                float2 dx = float2(abs(ddx(uv.x)) < abs(ddx(shifted)) ? ddx(uv.x) : ddx(shifted), ddx(uv.y));
                float2 dy = float2(abs(ddy(uv.x)) < abs(ddy(shifted)) ? ddy(uv.x) : ddy(shifted), ddy(uv.y));
                float3 video = AsoVideoGrad(uv, rect, dx, dy) * AsoInside(uv);

                // The state texture is a flat panel, 70 degrees wide.
                float stateAspect = _AsoStateTex_TexelSize.z * _AsoStateTex_TexelSize.y;
                float2 p = d.xy / max(d.z, 0.0001) / 1.4;
                float2 s = float2(p.x + 0.5, p.y * stateAspect + 0.5);
                float3 state = tex2D(_AsoStateTex, s).rgb * AsoInside(s) * step(0, d.z);

                float3 c = _AsoState < 0.5 ? video : (_AsoState < 1.5 ? state : 0);
                return float4(c * _AsoBrightness, 1);
            }
            ENDCG
        }
    }
}
