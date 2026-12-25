// asoyon by y0f (jonathan), https://github.com/y0f/asoyon
// Copyright (c) 2026 y0f (jonathan). This Source Code Form is subject to the terms of the Mozilla Public
// License, v. 2.0. If a copy of the MPL was not distributed with this file, You can obtain one at https://mozilla.org/MPL/2.0/.
// Window panes with a reflection of the room and rain drops.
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

            // Returns x light, y shade, zw position in the drop.
            float4 Drop(float2 at, float r, float pixel)
            {
                float away = length(at);
                float body = smoothstep(r + pixel, r - pixel, away);
                float rim = smoothstep(r * 0.7, r, away) * saturate(-at.y / r * 0.9 + 0.25);
                float spot = smoothstep(r * 0.42 + pixel, r * 0.42 - pixel, length(at - float2(-0.3, 0.38) * r));
                return float4(rim * 0.2 + spot * 0.16, 0.16, at / r) * body * saturate(r / pixel);
            }

            // Drops up to 5 mm, most of them far smaller, in patches with clear glass between. size is that of a cell, largest the radius.
            float4 Standing(float2 at, float size, float share, float largest, float pixel)
            {
                float2 cell = floor(at / size);
                float3 dice = Hash(cell + size * 1000), form = Hash(cell.yx + size * 3000);
                float2 area = (cell + 0.5) * size;
                share *= saturate(0.5 + 0.8 * sin(area.x * 4.1 + 2 * sin(area.y * 2.3)) * sin(area.y * 3.7 + 1.6 * sin(area.x * 2.9 + 1)));
                [branch] if (dice.z > share) return 0;
                float r = largest * lerp(0.3, 1, form.x * form.x * form.x);
                float2 off = at - (cell + 0.3 + 0.4 * dice.xy) * size;
                // Gravity pulls each drop into a form of its own.
                off.x += off.y * (form.y - 0.5) * 0.7 + r * 0.22 * sin(off.y / r * 2.4 + form.z * 6.28);
                off.y *= 0.95 - 0.35 * form.z;
                return Drop(off, r, pixel);
            }

            // The drop sticks and slips, and leaves a wet path with beads behind. Returns the same as Drop.
            float4 Running(float2 at, float wide, float pixel)
            {
                const float Tall = 2.2;
                float column = floor(at.x / wide);
                float3 dice = Hash(float2(column, wide * 100));
                float fallen = _Time.y * (0.06 + 0.10 * dice.x) + dice.y * 9;
                float y = at.y + fallen + 0.16 * sin(fallen * 5.5);
                float turn = floor(y / Tall);
                float3 now = Hash(float2(column, turn));
                float4 drop = 0;
                [branch] if (now.z < 0.6)
                {
                    float r = 0.0035 + 0.002 * now.y;
                    float aside = at.x - (column + 0.3 + 0.4 * now.x) * wide - 0.012 * sin(at.y * 7 + now.y * 9) - 0.005 * sin(at.y * 19);
                    float above = y - (turn + 0.12) * Tall;
                    drop = Drop(float2(aside * (1 + 0.5 * saturate(above / r)), above * 0.7), r, pixel);

                    float trail = smoothstep(0, 0.02, above) * smoothstep(1.3, 0.1, above);
                    float path = max(r * 0.55 * trail, 0.0001);
                    drop += float4(0.03, 0.045, aside / path * 0.6, 0) * smoothstep(path + pixel, path - pixel, abs(aside)) * trail * saturate(path / pixel);

                    float row = floor(at.y / 0.045);
                    float3 bead = Hash(float2(row, column + turn * 7));
                    if (bead.z > 0.5) drop += Drop(float2(aside + (bead.x - 0.5) * r, at.y - (row + 0.5) * 0.045), max(r * (0.2 + 0.45 * bead.y) * trail, 0.0001), pixel) * trail;
                }
                return drop;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float2 at = i.world.zy;
                float pixel = max(length(fwidth(at)) * 0.6, 0.0004);
                float4 wet = Standing(at, 0.03, 0.3, 0.0042, pixel) + Running(at, 0.19, pixel);
                #ifndef SHADER_API_MOBILE
                wet += Standing(at + 0.037, 0.012, 0.5, 0.0018, pixel);
                #endif

                float3 view = normalize(i.world - _WorldSpaceCameraPos);
                // Almost clear before the moon, where a drop looks like dirt.
                wet.xy *= 1 - 0.85 * smoothstep(0.9970, 0.9988, dot(view, float3(-0.9567, 0.1668, 0.2385)));
                float3 hit = RoomHit(i.world, float3(-view.x, view.y, view.z));
                float grazing = 1 - saturate(abs(view.x));
                float3 room = 0;
                [branch] if (_Udon_AsoDemoDark < 1) room = texCUBElod(_Room, float4(hit, 0.5)).rgb * (1 - _Udon_AsoDemoDark);
                [branch] if (_Udon_AsoDemoDark > 0) room += texCUBElod(_RoomDark, float4(hit, 0.5)).rgb * _Udon_AsoDemoDark;
                room *= 0.015 + 0.3 * grazing * grazing * grazing;

                float3 color = room + wet.x * float3(1, 0.62, 0.80) * 0.75;
                float cover = saturate(wet.y);
                // Each drop is a lens that shows the far view upside down.
                [branch] if (cover > 0.01)
                {
                    float3 through = normalize(float3(view.x, view.y - wet.w * 0.55, view.z - wet.z * 0.7));
                    float2 far = float2(atan2(through.z, -through.x), asin(through.y)) * 57.29578;
                    float lens = saturate(wet.y / 0.16) * 0.5;
                    float3 seen = tex2Dlod(_View, float4(far.x / 200 + 0.5, saturate((far.y + 5) / 50), 0, 3)).rgb;
                    // Under black light a drop splits what it shows into colours, like a prism.
                    [branch] if (_Udon_AsoDemoTrip > 0)
                    {
                        float3 split = Palette(wet.z * 0.35 + wet.w * 0.2 + at.x * 0.3 - _Time.y * 0.02);
                        seen = lerp(seen, (seen + dot(seen, 0.6)) * split * 1.6, 0.8 * _Udon_AsoDemoTrip);
                    }
                    color += seen * lens * 1.25;
                    cover = max(cover, lens);
                }
                return fixed4(color, cover);
            }
            ENDCG
        }
    }
}
