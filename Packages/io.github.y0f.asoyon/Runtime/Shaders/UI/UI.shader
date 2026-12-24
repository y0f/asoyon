// asoyon by y0f (jonathan)
// Shapes and icons of the panels: texture times vertex colour, no lighting, no depth write.
Shader "asoyon/UI"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _AsoGroundDark ("Lightness behind light shapes", Range(0, 1)) = 0.14
        _AsoGroundLight ("Lightness behind dark shapes", Range(0, 1)) = 0.72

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

            // White for a texture that has only alpha: the letters of a legacy input field.
            fixed4 _TextureSampleAdd;

            fixed4 frag(AsoUIVaryings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                fixed4 c = (tex2Dbias(_MainTex, float4(i.uv, 0, -0.5)) + _TextureSampleAdd) * i.color;
                c.a = AsoCoverage(c.a, i.ground) * AsoClip(i.local);
                return c;
            }
            ENDCG
        }
    }
}
