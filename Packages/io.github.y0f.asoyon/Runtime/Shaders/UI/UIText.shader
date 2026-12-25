// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// Text of the panels. TextMeshPro reads these property names and copies them to fallback fonts.
Shader "asoyon/UI Text"
{
    Properties
    {
        _MainTex ("Font Atlas", 2D) = "white" {}
        _AsoGroundDark ("Lightness behind light text", Range(0, 1)) = 0.10
        _AsoGroundLight ("Lightness behind dark text", Range(0, 1)) = 0.93
        // Browsers thicken small text slightly. The default adds about 0.5% of the font size to every edge.
        _AsoWeight ("Added weight", Range(0, 0.1)) = 0.018

        [HideInInspector] _FaceDilate ("Face Dilate", Float) = 0
        [HideInInspector] _OutlineWidth ("Outline Thickness", Float) = 0
        [HideInInspector] _OutlineSoftness ("Outline Softness", Float) = 0
        [HideInInspector] _WeightNormal ("Weight Normal", Float) = 0
        [HideInInspector] _WeightBold ("Weight Bold", Float) = 0
        [HideInInspector] _ScaleRatioA ("Scale Ratio A", Float) = 1
        [HideInInspector] _ScaleRatioB ("Scale Ratio B", Float) = 1
        [HideInInspector] _ScaleRatioC ("Scale Ratio C", Float) = 1
        [HideInInspector] _TextureWidth ("Texture Width", Float) = 512
        [HideInInspector] _TextureHeight ("Texture Height", Float) = 512
        [HideInInspector] _GradientScale ("Gradient Scale", Float) = 10
        [HideInInspector] _ScaleX ("Scale X", Float) = 1
        [HideInInspector] _ScaleY ("Scale Y", Float) = 1
        [HideInInspector] _PerspectiveFilter ("Perspective Correction", Float) = 0
        [HideInInspector] _Sharpness ("Sharpness", Float) = 0
        [HideInInspector] _VertexOffsetX ("Vertex Offset X", Float) = 0
        [HideInInspector] _VertexOffsetY ("Vertex Offset Y", Float) = 0
        [HideInInspector] _ClipRect ("Clip Rect", Vector) = (-32767, -32767, 32767, 32767)
        [HideInInspector] _MaskSoftnessX ("Mask Softness X", Float) = 0
        [HideInInspector] _MaskSoftnessY ("Mask Softness Y", Float) = 0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _CullMode ("Cull Mode", Float) = 0
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" }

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

        Pass
        {
            CGPROGRAM
            #pragma vertex AsoUIVert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "AsoUI.cginc"

            float _GradientScale;
            float _AsoWeight;

            fixed4 frag(AsoUIVaryings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half field = tex2D(_MainTex, i.uv).a;
                float2 texels = i.uv * _MainTex_TexelSize.zw;
                float2 dx = ddx(texels);
                float2 dy = ddy(texels);
                float texelsPerPixel = sqrt(max(0.5 * (dot(dx, dx) + dot(dy, dy)), 1e-8));
                half a = saturate((field - 0.5 + _AsoWeight) * 2 * _GradientScale / texelsPerPixel + 0.5);
                fixed4 c = i.color;
                c.a = AsoCoverage(a * c.a, i.ground) * AsoClip(i.local);
                return c;
            }
            ENDCG
        }
    }
}
