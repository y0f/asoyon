// asoyon by y0f (jonathan)
// The painted sky and the skyline across the bay (Tools/demo/paint_view.py), looked up by direction. Nothing in it is nearer than a kilometre.
Shader "asoyon Demo/Night"
{
    Properties
    {
        [NoScaleOffset] _View ("Far View", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Dark.cginc"

            sampler2D _View;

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

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 dir = normalize(i.dir);
                // The picture is 200 degrees wide around -x, and goes from 5 degrees below the horizon to 45 above it.
                float2 at = float2(atan2(dir.z, -dir.x), asin(dir.y)) * 57.29578;
                return fixed4(Dithered(tex2D(_View, float2(at.x / 200 + 0.5, (at.y + 5) / 50)).rgb, i.pos.xy), 1);
            }
            ENDCG
        }
    }
}
