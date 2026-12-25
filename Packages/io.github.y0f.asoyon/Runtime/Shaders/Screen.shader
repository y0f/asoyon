// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
Shader "asoyon/Screen"
{
    Properties
    {
        _MainTex ("Video", 2D) = "black" {}
        _AsoStateTex ("State Texture", 2D) = "black" {}
        _AsoST ("Left Eye Rect", Vector) = (1, 1, 0, 0)
        _AsoStereo ("Right Eye Rect", Vector) = (1, 1, 0, 0)
        _AsoVideoAspect ("Video Aspect", Float) = 1.7777778
        _AsoScreenAspect ("Screen Aspect", Float) = 1.7777778
        [Enum(Contain, 0, Cover, 1, Stretch, 2)] _AsoFit ("Fit", Float) = 0
        [ToggleUI] _AsoFlipY ("Flip Y", Float) = 0
        [ToggleUI] _AsoGamma ("Source Is Gamma Encoded", Float) = 0
        [Enum(Video, 0, State Texture, 1, Black, 2)] _AsoState ("Show", Float) = 1
        _AsoBrightness ("Brightness", Range(0, 1)) = 1
        _AsoEmission ("Emission", Range(0, 8)) = 1
        [ToggleUI] _AsoMirrorFlip ("Readable In Mirrors", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _AsoCull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        CGINCLUDE
        #include "UnityCG.cginc"
        #include "AsoVideo.cginc"

        float _AsoScreenAspect;
        float _AsoFit;
        float _AsoEmission;
        float _AsoMirrorFlip;
        float _VRChatMirrorMode;

        float3 AsoScreenColor(float2 uv, float4 rect)
        {
            return AsoPicture(uv, _AsoScreenAspect, _AsoFit, rect) * _AsoEmission;
        }
        ENDCG

        Pass
        {
            Cull [_AsoCull]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_FOG_COORDS(1)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float4 rect = unity_StereoEyeIndex == 0 ? _AsoST : _AsoStereo;
                float2 uv = i.uv;
                if (_AsoMirrorFlip > 0.5 && _VRChatMirrorMode > 0.5) uv.x = 1 - uv.x;
                float4 c = float4(AsoScreenColor(uv, rect), 1);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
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
            #pragma target 3.0
            #pragma shader_feature EDITOR_VISUALIZATION

            #include "UnityMetaPass.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityMetaVertexPosition(v.vertex, v.uv1, v.uv2, unity_LightmapST, unity_DynamicLightmapST);
                o.uv = v.uv;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                UnityMetaInput m;
                UNITY_INITIALIZE_OUTPUT(UnityMetaInput, m);
                m.Albedo = 0;
                m.SpecularColor = 0;
                // Lightmap texels are far larger than video texels, so read a coarse mip.
                float2 p = AsoFit(i.uv, _AsoVideoAspect, _AsoScreenAspect, _AsoFit);
                float3 video = AsoVideoGrad(p, _AsoST, float2(0.05, 0), float2(0, 0.05)) * AsoInside(p);
                float stateAspect = _AsoStateTex_TexelSize.z * _AsoStateTex_TexelSize.y;
                float2 s = AsoFit(i.uv, stateAspect, _AsoScreenAspect, ASO_FIT_CONTAIN);
                float3 state = tex2Dlod(_AsoStateTex, float4(s, 0, 4)).rgb * AsoInside(s);
                float3 c = _AsoState < 0.5 ? video : (_AsoState < 1.5 ? state : 0);
                m.Emission = c * _AsoBrightness * _AsoEmission;
                return UnityMetaFragment(m);
            }
            ENDCG
        }
    }
}
