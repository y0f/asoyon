// asoyon by y0f (jonathan)
// Shows _Udon_VideoTex as an avatar does: the shape of the video comes from the size of the texture.
Shader "asoyon/Dev/Global Video"
{
    Properties
    {
        _Aspect ("Width divided by height of this screen", Float) = 1.7778
        _Empty ("Colour without a video", Color) = (0.09, 0.06, 0.1, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            sampler2D _Udon_VideoTex;
            float4 _Udon_VideoTex_ST, _Udon_VideoTex_TexelSize;
            float _Aspect;
            fixed4 _Empty;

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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                float video = _Udon_VideoTex_TexelSize.z / max(_Udon_VideoTex_TexelSize.w, 1);
                float2 grow = video > _Aspect ? float2(1, video / _Aspect) : float2(_Aspect / max(video, 0.01), 1);
                o.uv = (v.uv - 0.5) * grow + 0.5;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // Without a video Unity gives a texture of a few pixels.
                if (_Udon_VideoTex_TexelSize.z <= 16) return _Empty;
                fixed4 colour = tex2D(_Udon_VideoTex, i.uv * _Udon_VideoTex_ST.xy + _Udon_VideoTex_ST.zw);
                float2 inside = step(0, i.uv) * step(i.uv, 1);
                return fixed4(colour.rgb * inside.x * inside.y, 1);
            }
            ENDCG
        }
    }
}
