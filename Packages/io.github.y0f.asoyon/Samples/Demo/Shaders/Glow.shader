// asoyon by y0f (jonathan)
// Light tubes, lamps and small displays: they bring their own colour and light the room when it is baked.
Shader "asoyon Demo/Glow"
{
    Properties
    {
        [NoScaleOffset] _Atlas ("Atlas", 2D) = "white" {}
        _Baked ("Strength In The Bake", Range(0, 20)) = 9
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Dark.cginc"

            sampler2D _Atlas;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                // Alpha is how much light it gives when it is baked.
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half3 color : COLOR;
                float2 uv : TEXCOORD0;
                half3 normal : TEXCOORD1;
                half3 view : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = GammaToLinearSpace(v.color.rgb);
                o.uv = v.uv;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = WorldSpaceViewDir(v.vertex);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // A tube is nearly white in the middle and has its full colour at the outline.
                float facing = saturate(dot(normalize(i.normal), normalize(i.view)));
                float4 atlas = tex2D(_Atlas, i.uv);
                float3 color = i.color * atlas.rgb;
                color = color * (0.82 + 0.3 * facing) + facing * facing * color * 0.18;
                // Switched off, a tube is pale glass. The lamp on the table and the eyes of the logo glow on.
                color = color * lerp(1, 0.025, _Udon_AsoDemoDark) + Phosphor * Glows(atlas.a) * (0.35 + 0.3 * facing) * _Udon_AsoDemoDark;
                return fixed4(color, 1);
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
            #pragma shader_feature EDITOR_VISUALIZATION
            #include "UnityCG.cginc"
            #include "UnityMetaPass.cginc"

            sampler2D _Atlas;
            float _Baked;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityMetaVertexPosition(v.vertex, v.texcoord1.xy, v.texcoord2.xy, unity_LightmapST, unity_DynamicLightmapST);
                o.color = float4(GammaToLinearSpace(v.color.rgb), v.color.a);
                o.uv = v.texcoord.xy;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                UnityMetaInput meta;
                UNITY_INITIALIZE_OUTPUT(UnityMetaInput, meta);
                meta.Emission = i.color.rgb * tex2D(_Atlas, i.uv).rgb * _Baked * i.color.a;
                return UnityMetaFragment(meta);
            }
            ENDCG
        }
    }
}
