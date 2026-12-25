// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// Holds the texture that VRCAVProVideoScreen writes to the material. The renderer is disabled; the pass exists because a shader needs one.
Shader "asoyon/Capture"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Frame", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            ColorMask 0
            ZWrite Off
            ZTest Never
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0

            float4 vert(float4 vertex : POSITION) : SV_POSITION
            {
                return float4(0, 0, 0, 1);
            }

            fixed4 frag() : SV_Target
            {
                return 0;
            }
            ENDCG
        }
    }
    Fallback Off
}
