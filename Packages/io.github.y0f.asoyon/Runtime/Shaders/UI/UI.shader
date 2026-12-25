// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// Shapes and icons of the panels.
Shader "asoyon/UI"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _AsoGroundDark ("Lightness behind light shapes", Range(0, 1)) = 0.10
        _AsoGroundLight ("Lightness behind dark shapes", Range(0, 1)) = 0.93

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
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

            // Set by Unity: white for an alpha-only texture, such as the font of a legacy input field.
            fixed4 _TextureSampleAdd;
            // Set by the controls, as it is on the display.
            float4 _Udon_AsoPanelTone;

            fixed4 frag(AsoUIVaryings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                fixed4 shape = tex2Dbias(_MainTex, float4(i.uv, 0, -0.5)) + _TextureSampleAdd;
                fixed4 c = shape * i.color;
                // Blue in a sprite is a hole, in which the panel behind the controls shows.
                c.rgb = lerp(c.rgb, AsoFromDisplay(_Udon_AsoPanelTone.rgb), saturate(shape.b - shape.r));
                c.a = AsoCoverage(c.a, i.ground) * AsoClip(i.local);
                return c;
            }
            ENDCG
        }
    }
}
