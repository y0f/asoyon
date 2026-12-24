// asoyon by y0f (jonathan)
// The city outside: painted house fronts whose windows are lit at random, roads with moving lights, signs, and haze that grows with distance and depth.
// uv1.x says what a face is: the number of a house front, -1 a part of the atlas, -2 a road, -3 a sign.
Shader "asoyon Demo/City"
{
    Properties
    {
        [NoScaleOffset] _Atlas ("Atlas", 2D) = "white" {}
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry+10" }

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "City.cginc"

            sampler2D _Atlas;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                // Alpha is how bright the edges are.
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                // Kind, seed, share of lit windows, strength of the light.
                float4 kind : TEXCOORD1;
                // Place on the face and size of the face, in metres.
                float4 face : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                nointerpolation float4 kind : TEXCOORD1;
                float4 face : TEXCOORD2;
                half3 light : TEXCOORD3;
                half4 haze : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                float3 n = UnityObjectToWorldNormal(v.normal);
                o.color = half4(GammaToLinearSpace(v.color.rgb), v.color.a);
                o.uv = v.uv;
                o.kind = v.kind;
                o.face = v.face;

                // Pink from the moon, cyan from the other side, and the glow of the streets from below.
                float moon = saturate(dot(n, float3(-0.80, 0.42, 0.42)) * 0.75 + 0.25);
                float other = saturate(dot(n, float3(0.35, 0.1, -0.93)));
                float street = exp(-(world.y + 75) / 26);
                o.light = Srgb(74, 54, 112) + Srgb(255, 128, 184) * moon * moon * 1.1 + Srgb(70, 170, 205) * other * 0.55 + Srgb(255, 92, 160) * street * 0.7;

                float3 to = world - _WorldSpaceCameraPos;
                float far = length(to);
                float drift = 1 + 0.22 * sin(world.x * 0.021 + _Time.y * 0.06) * sin(world.z * 0.017 - _Time.y * 0.045);
                float low = exp(-max(world.y + 62, 0) / 21) * (1 - exp(-far / 70)) * drift;
                float veil = 1 - exp(-max(far - 40, 0) / 460);
                o.haze.a = saturate(1 - (1 - veil) * (1 - saturate(low)));
                o.haze.rgb = HazeColour(to) * lerp(0.5, 1, saturate(far / 420));
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            // Red lights go, white lights come. Long soft strokes, each with a bright head.
            float3 Road(float2 at)
            {
                float side = step(0.5, at.y);
                float lane = frac(at.y * 2);
                float speed = side > 0.5 ? 15 : -13;
                float run = at.x - _Time.y * speed;
                float two = floor(lane * 2);
                float slot = run / 34 + two * 0.37;
                float cell = floor(slot), t = frac(slot);
                if (side < 0.5) t = 1 - t;
                float there = step(0.28, Hash(float2(cell, two + side * 7)));
                float stroke = smoothstep(0.25, 0.86, t) * smoothstep(0.93, 0.88, t) * there;
                float line_ = 1 - smoothstep(0.10, 0.34, abs(frac(lane * 2) - 0.5));
                float3 paint = side > 0.5 ? Srgb(255, 214, 226) : Srgb(255, 58, 128);
                float edge = smoothstep(0.44, 0.47, abs(at.y - 0.5));
                return Srgb(52, 33, 74) + paint * (stroke * 1.5 + 0.16) * line_ + Srgb(255, 150, 200) * edge * 0.8;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float3 color;
                float2 wide = fwidth(i.uv);
                if (i.kind.x > -0.5)
                {
                    float2 origin = float2(fmod(i.kind.x, 4), 3 - floor(i.kind.x / 4)) * 0.25;
                    float2 at = clamp(frac(i.uv / 4), 0.004, 0.996) * 0.25;
                    float4 wall = tex2Dgrad(_Atlas, origin + at, ddx(i.uv) / 16, ddy(i.uv) / 16);
                    float2 cell = floor(i.uv) + i.kind.y * 17;
                    float dice = Hash(cell), tone = Hash(cell + 91.7);
                    // Offices light a whole floor.
                    if (i.kind.x == 1) dice = lerp(dice, Hash(cell.yy + i.kind.y), 0.7);
                    // Where a window is hardly a pixel, all have the mean light.
                    float blur = saturate(max(wide.x, wide.y) * 2.5 - 0.6);
                    float lit = lerp(smoothstep(i.kind.z, i.kind.z - 0.06, dice) * (0.45 + 0.75 * tone), i.kind.z * 0.8, blur);
                    float pick = frac(tone * 7.3 + i.kind.y * 0.61);
                    float3 lamp = pick < 0.42 ? Srgb(255, 200, 150) : pick < 0.68 ? Srgb(255, 128, 186) : pick < 0.92 ? Srgb(255, 224, 232) : Srgb(120, 222, 240);
                    color = wall.rgb * i.color.rgb * i.light + wall.a * lit * lamp * i.kind.w;
                }
                else if (i.kind.x > -1.5) color = tex2D(_Atlas, i.uv).rgb * i.color.rgb * lerp(i.light, 1, i.kind.w);
                else if (i.kind.x > -2.5) color = Road(i.uv);
                else
                {
                    float4 tube = tex2D(_Atlas, i.uv);
                    color = Srgb(34, 20, 50) + i.color.rgb * tube.a * i.kind.w + tube.rgb * 0.45;
                }

                // A painted light on the edges, never thinner than what a pixel can hold.
                float2 border = min(i.face.xy, i.face.zw - i.face.xy);
                float2 pixel = max(fwidth(i.face.xy), 1e-4);
                float2 line_ = saturate((0.16 - border) / pixel + 0.5) * saturate(0.32 / pixel);
                color += max(line_.x, line_.y) * i.color.a * i.light * 0.9;
                return fixed4(lerp(color, i.haze.rgb, i.haze.a), 1);
            }
            ENDCG
        }
    }
}
