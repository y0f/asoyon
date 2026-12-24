// asoyon by y0f (jonathan)
// The panes: a faint picture of the room, two painted bands of light, drops that stand and drops that run.
Shader "asoyon Demo/Glass"
{
    Properties
    {
        [NoScaleOffset] _Room ("Baked Reflection", Cube) = "black" {}
        [NoScaleOffset] _RoomDark ("Baked Reflection In The Dark", Cube) = "black" {}
        [NoScaleOffset] _View ("Far View", 2D) = "black" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "IgnoreProjector" = "True" }
        Blend One OneMinusSrcAlpha
        ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "Dark.cginc"

            samplerCUBE _Room, _RoomDark;
            sampler2D _View;

            struct appdata
            {
                float4 vertex : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float3 Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yxz + 33.33);
                return frac((q.xxy + q.yzz) * q.zyx);
            }

            // Light at the lower rim and a white point above, as one paints a drop. x is the light, y the shade, zw where in the drop one looks.
            float4 Drop(float2 at, float r, float pixel)
            {
                float away = length(at);
                float body = smoothstep(r + pixel, r - pixel, away);
                float rim = smoothstep(r * 0.35, r, away) * saturate(-at.y / r * 0.9 + 0.25);
                float spot = smoothstep(r * 0.42 + pixel, r * 0.42 - pixel, length(at - float2(-0.3, 0.38) * r));
                return float4(rim * 0.55 + spot * 0.5, 0.16, at / r) * body * saturate(r / pixel);
            }

            float4 Standing(float2 at, float size, float share, float pixel)
            {
                float2 cell = floor(at / size);
                float3 dice = Hash(cell + size * 1000);
                float2 middle = (cell + 0.3 + 0.4 * dice.xy) * size;
                return dice.z > share ? 0 : Drop(at - middle, size * (0.05 + 0.09 * frac(dice.z * 57)), pixel);
            }

            float4 Running(float2 at, float pixel)
            {
                const float Wide = 0.27, Tall = 2.6;
                float column = floor(at.x / Wide);
                float3 dice = Hash(float2(column, 7));
                float y = at.y + _Time.y * (0.10 + 0.12 * dice.x) + dice.y * 9;
                float turn = floor(y / Tall);
                float3 now = Hash(float2(column, turn));
                if (now.z > 0.55) return 0;
                float path = (column + 0.3 + 0.4 * now.x) * Wide + 0.016 * sin(at.y * 5 + now.y * 9) + 0.007 * sin(at.y * 13);
                float above = y - (turn + 0.12) * Tall;
                float4 drop = Drop(float2(at.x - path, above * 0.75), 0.0095, pixel);
                float trail = smoothstep(0, 0.02, above) * smoothstep(1.1, 0, above);
                float wide = 0.0032 * trail;
                float line_ = smoothstep(wide + pixel, wide - pixel, abs(at.x - path)) * trail * saturate(0.0032 / pixel);
                return drop + float4(0.05, 0.03, 0, 0) * line_;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 at = i.world.zy;
                float pixel = max(length(fwidth(at)) * 0.6, 0.0004);
                float4 wet = Standing(at, 0.11, 0.26, pixel) + Standing(at + 0.037, 0.043, 0.16, pixel) + Running(at, pixel);

                float3 view = normalize(i.world - _WorldSpaceCameraPos);
                // Where the mirrored view meets the walls of the room.
                float3 mirror = float3(-view.x, view.y, view.z);
                float3 wall = (float3(mirror.x > 0 ? 4.2 : -4.2, mirror.y > 0 ? 3.7 : 0, mirror.z > 0 ? 3.6 : -3.6) - i.world) / mirror;
                float3 hit = i.world + mirror * min(wall.x, min(wall.y, wall.z)) - float3(0, 1.5, 0);
                float grazing = 1 - saturate(abs(view.x));
                float3 room = lerp(texCUBElod(_Room, float4(hit, 1.5)).rgb, texCUBElod(_RoomDark, float4(hit, 1.5)).rgb, _Udon_AsoDemoDark) * (0.05 + 0.35 * grazing * grazing * grazing);

                float slant = at.x * 0.8 + at.y * 0.62;
                float band = smoothstep(0, 0.03, frac(slant * 0.23) - 0.55) * smoothstep(0, 0.03, 0.72 - frac(slant * 0.23)) + 0.6 * smoothstep(0, 0.02, frac(slant * 0.23) - 0.76) * smoothstep(0, 0.02, 0.80 - frac(slant * 0.23));
                float3 color = room + wet.x * float3(1, 0.62, 0.80) * 0.75 + band * float3(1, 0.55, 0.78) * 0.022 * saturate(at.y / 2.5);
                float cover = saturate(wet.y);
                #ifndef SHADER_API_MOBILE
                // On a PC each drop is a lens that shows the far shore upside down.
                float3 through = normalize(float3(view.x, view.y - wet.w * 0.55, view.z - wet.z * 0.7));
                float2 far = float2(atan2(through.z, -through.x), asin(through.y)) * 57.29578;
                float lens = saturate(wet.y / 0.16) * 0.8;
                color += tex2Dlod(_View, float4(far.x / 200 + 0.5, saturate((far.y + 5) / 50), 0, 3)).rgb * lens * 0.85;
                cover = max(cover, lens);
                #endif
                return fixed4(color, cover);
            }
            ENDCG
        }
    }
}
