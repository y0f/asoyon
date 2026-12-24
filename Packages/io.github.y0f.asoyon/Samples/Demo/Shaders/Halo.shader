// asoyon by y0f (jonathan)
// Light in the air, added to what is behind it: soft discs that face the viewer, flat glows, signs of light tubes, and rain.
// uv1.x says what a card is: 0 a disc that faces the viewer, 1 a flat glow, 2 a drop of rain, 3 a sign from the atlas,
// 4 paint that glows in the dark. What gives no light at the moment has no size, and costs nothing.
Shader "asoyon Demo/Halo"
{
    Properties
    {
        [NoScaleOffset] _Atlas ("Atlas", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }
        Blend One One
        ZWrite Off
        Cull Off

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
                fixed4 color : COLOR;
                // The corner of a card, from -1 to 1, or the place in the atlas.
                float2 uv : TEXCOORD0;
                // Kind, half the size in metres, speed, phase.
                float4 kind : TEXCOORD1;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half3 color : COLOR;
                float3 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                #if defined(USING_STEREO_MATRICES)
                float3 eye = (unity_StereoWorldSpaceCameraPos[0] + unity_StereoWorldSpaceCameraPos[1]) * 0.5;
                #else
                float3 eye = _WorldSpaceCameraPos;
                #endif
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float light = v.color.a;
                float2 corner = v.uv;
                if (v.kind.x < 0.5)
                {
                    float3 ahead = normalize(world - eye);
                    float3 right = normalize(cross(float3(0, 1, 0), ahead));
                    // As near to the viewer as it is wide, and as much smaller, so that no table cuts it in two.
                    float nearer = max(1 - v.kind.y / distance(world, eye), 0.2);
                    world = eye + (world - eye) * nearer;
                    v.kind.y *= nearer;
                    world += (right * corner.x + cross(ahead, right) * corner.y) * v.kind.y;
                    // Warning lights on the towers go slowly on and off.
                    if (v.kind.z > 0) light *= smoothstep(-0.2, 0.7, sin(_Time.y * v.kind.z + v.kind.w * 6.28));
                }
                else if (v.kind.x > 1.5 && v.kind.x < 2.5)
                {
                    float fall = frac(v.kind.w + _Time.y * v.kind.z);
                    world.y += 7 - 15 * fall;
                    world.z -= 1.2 * fall;
                    float3 ahead = world - eye;
                    float3 right = normalize(float3(ahead.z, 0, -ahead.x));
                    world += right * corner.x * 0.006 + float3(0, 1, -0.08) * corner.y * v.kind.y;
                    light *= smoothstep(0, 0.1, fall) * smoothstep(1, 0.9, fall);
                }
                // The lamps of the room go out. The city, which begins behind the glass, does not.
                if (v.kind.x > 3.5) light *= lerp(0.012, 1, _Udon_AsoDemoDark);
                else if (world.x > -4.25) light *= 1 - _Udon_AsoDemoDark;
                o.pos = light > 0.002 ? mul(UNITY_MATRIX_VP, float4(world, 1)) : 0;
                o.color = GammaToLinearSpace(v.color.rgb) * light;
                o.uv = float3(corner, v.kind.x > 2.5 && v.kind.x < 3.5 ? light / max(v.color.a, 0.001) : 0);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float disc = saturate(1 - length(i.uv.xy));
                float4 tube = tex2D(_Atlas, i.uv.xy);
                float3 color = i.uv.z > 0 ? i.color * tube.a * tube.a + tube.rgb * tube.rgb * 0.55 * i.uv.z : i.color * disc * disc * 1.5;
                return fixed4(color, 1);
            }
            ENDCG
        }
    }
}
