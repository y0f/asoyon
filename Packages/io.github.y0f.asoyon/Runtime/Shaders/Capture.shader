// asoyon by y0f (jonathan)
// Holds the frame texture that VRCAVProVideoScreen writes to the capture material. The capture renderer
// is disabled, so the pass exists only because a shader needs one.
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
