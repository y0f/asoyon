// asoyon by y0f (jonathan)
// The room as a painted background: colours from the vertices and the atlas, one light map, light on every edge, a tinted shadow and a baked reflection.
// The video lights the room and is mirrored in the floor.
Shader "asoyon Demo/Room"
{
    Properties
    {
        [NoScaleOffset] _Atlas ("Atlas", 2D) = "white" {}
        [NoScaleOffset] _Room ("Baked Reflection", Cube) = "black" {}
        [NoScaleOffset] _RoomDark ("Baked Reflection In The Dark", Cube) = "black" {}
        [Toggle(_FLOOR)] _Floor ("Floor With Tiles", Float) = 0
        [NoScaleOffset] _Screen ("Video Texture", 2D) = "black" {}
        _ScreenCenter ("Screen Center", Vector) = (0, 1.9, 3.5, 0)
        _ScreenRight ("Screen Half Width", Vector) = (1.6, 0, 0, 0)
        _ScreenUp ("Screen Half Height", Vector) = (0, 0.9, 0, 0)
        _ScreenLight ("Light Of The Screen", Range(0, 8)) = 1.6
        _ScreenMirror ("Reflection Of The Screen", Range(0, 2)) = 0.8
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Tags { "LightMode" = "ForwardBase" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma shader_feature_local _FLOOR
            #include "UnityCG.cginc"
            #include "Dark.cginc"

            sampler2D _Atlas, _Screen;
            samplerCUBE _Room, _RoomDark;
            float4 _ScreenCenter, _ScreenRight, _ScreenUp;
            float _ScreenLight, _ScreenMirror;

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                // Alpha is how polished the surface is.
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                // Place on the face and size of the face, in metres. No size, no light on the edges.
                float4 face : TEXCOORD2;
                // The baked light of small things that have no place in the light map.
                float3 light : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                half4 color : COLOR;
                float4 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
                float4 face : TEXCOORD3;
                half3 light : TEXCOORD4;
                nointerpolation half3 video : TEXCOORD5;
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
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.color = half4(GammaToLinearSpace(v.color.rgb), v.color.a);
                o.uv.xy = v.uv;
                #ifdef LIGHTMAP_ON
                o.uv.zw = v.uv1 * unity_LightmapST.xy + unity_LightmapST.zw;
                #endif
                o.face = v.face;
                o.light = v.light;
                o.video = tex2Dlod(_Screen, float4(0.5, 0.5, 0, 10)).rgb * _ScreenLight;
                return o;
            }

            float3 Mirrored(float3 world, float3 mirror, float blur)
            {
                float3 wall = (float3(mirror.x > 0 ? 4.2 : -4.2, mirror.y > 0 ? 3.7 : 0, mirror.z > 0 ? 3.6 : -3.6) - world) / mirror;
                float3 hit = world + mirror * max(min(wall.x, min(wall.y, wall.z)), 0) - float3(0, 1.5, 0);
                float3 seen = 0;
                [branch] if (_Udon_AsoDemoDark < 1) seen = texCUBElod(_Room, float4(hit, blur)).rgb * (1 - _Udon_AsoDemoDark);
                [branch] if (_Udon_AsoDemoDark > 0) seen += texCUBElod(_RoomDark, float4(hit, blur)).rgb * _Udon_AsoDemoDark;
                return seen;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float3 n = normalize(i.normal);
                float3 view = normalize(i.world - _WorldSpaceCameraPos);
                float4 atlas = tex2D(_Atlas, i.uv.xy);
                float3 paint = atlas.rgb * i.color.rgb;

                #ifdef LIGHTMAP_ON
                float3 light = DecodeLightmap(UNITY_SAMPLE_TEX2D(unity_Lightmap, i.uv.zw));
                #else
                float3 light = i.light;
                #endif
                // In the dark only the window lights the room. Its light is pink and violet and comes from -x; that of the lamps is warm.
                float window = smoothstep(0.1, 0.9, light.b * 1.5 / (light.r + 0.09) - 0.2) * saturate(0.62 - i.world.x / 9);
                light = lerp(light, light * window * float3(0.34, 0.33, 0.52), _Udon_AsoDemoDark);
                // Shadows go to violet, never to grey, and light keeps its colour where it is strong.
                float strong = dot(light, float3(0.35, 0.45, 0.2));
                light = light * smoothstep(-0.25, 0.28, strong) + float3(0.036, 0.016, 0.066) * (1 - 0.6 * _Udon_AsoDemoDark);
                light = light / (1 + 0.30 * max(light.r, max(light.g, light.b)));

                // The picture as one lamp.
                float3 front = normalize(cross(_ScreenUp.xyz, _ScreenRight.xyz));
                float3 to = _ScreenCenter.xyz - i.world;
                float away = dot(to, to);
                to /= sqrt(away);
                float area = 4 * length(_ScreenRight.xyz) * length(_ScreenUp.xyz);
                light += i.video * saturate(dot(n, to) * 0.8 + 0.2) * saturate(-dot(front, to)) * area / (UNITY_PI * away + area);

                float grazing = 1 - saturate(-dot(view, n));
                float fresnel = grazing * grazing * grazing;
                float polish = i.color.a;
                float3 mirror = reflect(view, n);

                #ifdef _FLOOR
                float2 tile = i.world.xz / 1.2 + float2(0.5, 0);
                float2 number = floor(tile);
                float tone = frac(sin(dot(number, float2(12.9, 78.2))) * 437.5);
                float2 pixel = max(fwidth(tile), 1e-4);
                float2 gap = abs(frac(tile + 0.5) - 0.5);
                float2 groove = saturate((0.0035 - gap) / pixel + 0.5) * saturate(0.007 / pixel);
                float joint = max(groove.x, groove.y);
                float2 lip = saturate((0.011 - gap) / pixel + 0.5) * saturate(0.015 / pixel);
                paint *= 0.88 + 0.24 * tone;
                polish *= 1 - 0.75 * joint;
                mirror.xz += (tone - 0.5) * 0.012;
                float3 color = paint * light * (1 - 0.6 * joint);
                color += light * 0.05 * max(lip.x, lip.y) * (1 - joint);
                color += Mirrored(i.world, mirror, 0.6 + tone * 0.4) * polish * (0.34 + 0.66 * fresnel);

                // Where the mirrored view meets the plane of the screen, blurred with the distance.
                float toward = -dot(mirror, front);
                float reach = dot(i.world - _ScreenCenter.xyz, front) / max(toward, 0.001);
                float3 hit = i.world + mirror * reach - _ScreenCenter.xyz;
                float2 at = float2(dot(hit, _ScreenRight.xyz) / dot(_ScreenRight.xyz, _ScreenRight.xyz), dot(hit, _ScreenUp.xyz) / dot(_ScreenUp.xyz, _ScreenUp.xyz));
                float blur = saturate(reach * 0.05) + 0.02;
                float2 edge = 1 - smoothstep(1 - blur, 1 + blur, abs(at));
                float3 image = tex2Dlod(_Screen, float4(at * 0.5 + 0.5, 0, log2(1 + blur * 160))).rgb;
                color += image * edge.x * edge.y * step(0.001, toward) * step(0, reach) * polish * (0.34 + 0.66 * fresnel) * _ScreenMirror;
                #else
                float3 color = paint * light;
                color += Mirrored(i.world, mirror, 5 - 3.5 * polish) * polish * (0.10 + 0.9 * fresnel);

                // Light from the window and from the bar runs along the outline of round things.
                float rim = fresnel * saturate(strong * 1.6 + 0.12);
                color += rim * (float3(0.60, 0.13, 0.33) * saturate(0.35 - n.x) + float3(0.06, 0.22, 0.30) * saturate(n.x - 0.1)) * (0.3 + paint);

                // A line of light on every edge, half a centimetre wide and never thinner than what a pixel can hold.
                float2 border = min(i.face.xy, i.face.zw - i.face.xy);
                float2 fine = max(fwidth(i.face.xy), 1e-5);
                float2 line_ = saturate((0.005 - border) / fine + 0.5) * saturate(0.008 / fine) * step(0.001, i.face.zw);
                color += max(line_.x, line_.y) * (paint * 0.8 + 0.10) * light * 1.1;
                #endif
                // Thread and paint that glow in the dark, and are hardly there in the light.
                // Only the rug and the cushion with the face have it, side by side in the atlas: the edges of the other pictures must not pick it up.
                float glows = Glows(atlas.a) * step(i.uv.x, 0.43) * step(0.25, i.uv.y) * step(i.uv.y, 0.5);
                color += Phosphor * glows * (0.015 + 0.6 * _Udon_AsoDemoDark);
                return fixed4(Dithered(color, i.pos.xy), 1);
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

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            v2f vert(appdata_full v)
            {
                v2f o;
                o.pos = UnityMetaVertexPosition(v.vertex, v.texcoord1.xy, v.texcoord2.xy, unity_LightmapST, unity_DynamicLightmapST);
                o.color = GammaToLinearSpace(v.color.rgb);
                o.uv = v.texcoord.xy;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                UnityMetaInput meta;
                UNITY_INITIALIZE_OUTPUT(UnityMetaInput, meta);
                meta.Albedo = saturate(i.color * tex2D(_Atlas, i.uv).rgb * 1.8 + 0.04);
                return UnityMetaFragment(meta);
            }
            ENDCG
        }

        Pass
        {
            Tags { "LightMode" = "ShadowCaster" }

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"

            struct v2f
            {
                V2F_SHADOW_CASTER;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
}
