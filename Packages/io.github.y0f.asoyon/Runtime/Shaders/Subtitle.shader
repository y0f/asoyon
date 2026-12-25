// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// The outline has its own pass: in a single pass the outline of a letter covers the edge of the letter before it.
// TextMeshPro reads these property names and copies them to fallback fonts.
Shader "asoyon/Subtitle"
{
    Properties
    {
        _MainTex ("Font Atlas", 2D) = "white" {}
        _OutlineColor ("Outline Color", Color) = (0.0706, 0.0431, 0.0902, 1)
        // 1 is the whole distance field, outside the letter.
        _OutlineWidth ("Outline Thickness", Range(0, 0.9)) = 0.64
        [ToggleUI] _AsoMirrorFlip ("Readable In Mirrors", Float) = 1

        [HideInInspector] _FaceDilate ("Face Dilate", Float) = 0
        [HideInInspector] _OutlineSoftness ("Outline Softness", Float) = 0
        [HideInInspector] _WeightNormal ("Weight Normal", Float) = 0
        [HideInInspector] _WeightBold ("Weight Bold", Float) = 0.75
        [HideInInspector] _ScaleRatioA ("Scale Ratio A", Float) = 0.9
        [HideInInspector] _TextureWidth ("Texture Width", Float) = 512
        [HideInInspector] _TextureHeight ("Texture Height", Float) = 512
        [HideInInspector] _GradientScale ("Gradient Scale", Float) = 10
        [HideInInspector] _ScaleX ("Scale X", Float) = 1
        [HideInInspector] _ScaleY ("Scale Y", Float) = 1
        [HideInInspector] _PerspectiveFilter ("Perspective Correction", Float) = 0
        [HideInInspector] _Sharpness ("Sharpness", Float) = 0
        [HideInInspector] _CullMode ("Cull Mode", Float) = 0

        [HideInInspector] _StencilComp ("Stencil Comparison", Float) = 8
        [HideInInspector] _Stencil ("Stencil ID", Float) = 0
        [HideInInspector] _StencilOp ("Stencil Operation", Float) = 0
        [HideInInspector] _StencilWriteMask ("Stencil Write Mask", Float) = 255
        [HideInInspector] _StencilReadMask ("Stencil Read Mask", Float) = 255
        [HideInInspector] _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue" = "Transparent+10" "IgnoreProjector" = "True" "RenderType" = "Transparent" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull [_CullMode]
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        CGINCLUDE
        #include "UnityCG.cginc"

        sampler2D _MainTex;
        float4 _MainTex_TexelSize;
        float _GradientScale;
        half _OutlineWidth;
        half _FaceDilate;
        half _WeightNormal;
        half _WeightBold;
        fixed4 _OutlineColor;
        float _AsoMirrorFlip;
        float _VRChatMirrorMode;

        struct Vertex
        {
            float4 position : POSITION;
            fixed4 color : COLOR;
            float2 uv : TEXCOORD0;
            float2 style : TEXCOORD1;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 position : SV_POSITION;
            fixed4 color : COLOR;
            float3 uv : TEXCOORD0;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings vert(Vertex v)
        {
            Varyings o;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_OUTPUT(Varyings, o);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            // Around the middle of the canvas, like the picture. A mirror behind the text already shows it the right way round.
            bool front = ObjSpaceViewDir(v.position).z < 0;
            if (_AsoMirrorFlip > 0.5 && _VRChatMirrorMode > 0.5 && front) v.position.x = -v.position.x;
            o.position = UnityObjectToClipPos(v.position);
            o.color = v.color;
            // TextMeshPro marks bold text with a negative scale in the second channel.
            half weight = v.style.y < 0 ? _WeightBold : _WeightNormal;
            o.uv = float3(v.uv, 0.5 - weight * 0.125 - _FaceDilate * 0.5);
            return o;
        }

        half coverage(float2 uv, half edge)
        {
            float2 texels = uv * _MainTex_TexelSize.zw;
            float2 dx = ddx(texels);
            float2 dy = ddy(texels);
            float texelsPerPixel = sqrt(max(0.5 * (dot(dx, dx) + dot(dy, dy)), 1e-8));
            return saturate((tex2D(_MainTex, uv).a - edge) * 2 * _GradientScale / texelsPerPixel + 0.5);
        }
        ENDCG

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing

            fixed4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return fixed4(_OutlineColor.rgb, _OutlineColor.a * i.color.a * coverage(i.uv.xy, i.uv.z - _OutlineWidth * 0.5));
            }
            ENDCG
        }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing

            fixed4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                return fixed4(i.color.rgb, i.color.a * coverage(i.uv.xy, i.uv.z));
            }
            ENDCG
        }
    }
}
