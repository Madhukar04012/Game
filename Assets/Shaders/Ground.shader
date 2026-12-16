// The land. One painted colour map per terrain sets the colour of every spot (snow, tussock, farmland, black sand...) with
// baked valley shadow; four photo textures only add close-up detail. Far away just the colour map and normals are used,
// so there is no tiling pattern and it costs less than the standard terrain shader.
Shader "ApexCoast/Ground"
{
    Properties
    {
        [HideInInspector] _Control ("Control", 2D) = "red" {}
        [HideInInspector] _Splat0 ("Grass", 2D) = "grey" {}
        [HideInInspector] _Splat1 ("Forest floor", 2D) = "grey" {}
        [HideInInspector] _Splat2 ("Sand", 2D) = "grey" {}
        [HideInInspector] _Splat3 ("Rock", 2D) = "grey" {}
        [HideInInspector] _Normal0 ("Grass bumps", 2D) = "bump" {}
        [HideInInspector] _Normal1 ("Forest floor bumps", 2D) = "bump" {}
        [HideInInspector] _Normal2 ("Sand bumps", 2D) = "bump" {}
        [HideInInspector] _Normal3 ("Rock bumps", 2D) = "bump" {}
        _ColorMap ("Painted colours", 2D) = "white" {}
        _SnowMap ("Snow", 2D) = "white" {}
        _SnowMean ("Snow mean", Color) = (0.5,0.5,0.5,1)
        _Mean0 ("Mean 0", Color) = (0.5,0.5,0.5,1)
        _Mean1 ("Mean 1", Color) = (0.5,0.5,0.5,1)
        _Mean2 ("Mean 2", Color) = (0.5,0.5,0.5,1)
        _Mean3 ("Mean 3", Color) = (0.5,0.5,0.5,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry-100" "TerrainCompatible"="True" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
        #include "ApexWeather.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _Mean0, _Mean1, _Mean2, _Mean3, _SnowMean;
        CBUFFER_END
        #ifdef UNITY_INSTANCING_ENABLED
        float4 _TerrainHeightmapRecipSize, _TerrainHeightmapScale;
        TYPED_TEXTURE2D(float4, _TerrainHeightmapTexture); TEXTURE2D(_TerrainNormalmapTexture); SAMPLER(sampler_TerrainNormalmapTexture);
        #endif
        UNITY_INSTANCING_BUFFER_START(Terrain)
        UNITY_DEFINE_INSTANCED_PROP(float4, _TerrainPatchInstanceData)
        UNITY_INSTANCING_BUFFER_END(Terrain)
        struct A { float4 v : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        void Place(inout A i)
        {
            #ifdef UNITY_INSTANCING_ENABLED
            float4 d = UNITY_ACCESS_INSTANCED_PROP(Terrain, _TerrainPatchInstanceData);
            float2 s = (i.v.xy + d.xy) * d.z;
            i.v.xz = s * _TerrainHeightmapScale.xz; i.v.y = UnpackHeightmap(_TerrainHeightmapTexture.Load(int3(s, 0))) * _TerrainHeightmapScale.y;
            i.n = _TerrainNormalmapTexture.Load(int3(s, 0)).rgb * 2 - 1; i.uv = s * _TerrainHeightmapRecipSize.zw;
            #endif
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ APEX_PLAIN APEX_FINE
            TEXTURE2D(_Control); SAMPLER(sampler_Control); TEXTURE2D(_ColorMap); SAMPLER(sampler_ColorMap);
            TEXTURE2D(_Splat0); SAMPLER(sampler_Splat0); TEXTURE2D(_Splat1); TEXTURE2D(_Splat2); TEXTURE2D(_Splat3); TEXTURE2D(_SnowMap); TEXTURE2D(_Normal0); TEXTURE2D(_Normal1); TEXTURE2D(_Normal2); TEXTURE2D(_Normal3);
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float3 uvf : TEXCOORD2; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i); Place(i);
                o.w = TransformObjectToWorld(i.v.xyz); o.pos = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); o.uvf = float3(i.uv, ComputeFogFactor(o.pos.z)); return o;
            }
            #define TEX(t, uv) SAMPLE_TEXTURE2D(t, sampler_Splat0, uv).rgb
            half4 frag(V i) : SV_Target
            {
                float3 n = i.n; float2 p = i.w.xz;
                #ifdef UNITY_INSTANCING_ENABLED
                n = SAMPLE_TEXTURE2D(_TerrainNormalmapTexture, sampler_TerrainNormalmapTexture, (i.uvf.xy / _TerrainHeightmapRecipSize.zw + 0.5) * _TerrainHeightmapRecipSize.xy).rgb * 2 - 1;
                #endif
                n = normalize(n);
                float3 toCam = GetCameraPositionWS() - i.w; float far = length(toCam); float3 up = n, view = toCam / far;
                // The painted maps have one dot per 4.5 m: shifting them by fine noise gives ragged, natural borders instead of soft blurs
                half2 wob = half2(SAMPLE_TEXTURE2D(_ApexNoise, sampler_ApexNoise, p / 23).r, SAMPLE_TEXTURE2D(_ApexNoise, sampler_ApexNoise, p / 19 + 0.37).r); float2 uv = i.uvf.xy + (wob - 0.5) * (5.0 / 4608);
                half4 paint = SAMPLE_TEXTURE2D(_ColorMap, sampler_ColorMap, uv); half4 w = SAMPLE_TEXTURE2D(_Control, sampler_Control, uv);
                half3 col = paint.rgb; half snow = w.b * smoothstep(0.5, 0.7, paint.r) * smoothstep(-0.02, 0.05, paint.b - paint.r); float pool = 0, shine = 0;

                // Cliffs: rock texture projected from the side that faces us, at two sizes so big walls keep their structure
                float2 side = abs(n.x) > abs(n.z) ? i.w.zy : i.w.xy; float steep = smoothstep(0.85, 0.65, n.y);
                float2 ruv = lerp(p, side, step(0.5, steep));
                // Warped sediment bands follow elevation across projection seams.
                float strata = i.w.y * 0.24 + wob.x * 1.4 + wob.y * 0.7;
                float seam = abs(frac(strata) - 0.5);
                col *= 1 - (1 - smoothstep(0.015, 0.115, seam)) * steep * w.a
                    * 0.22 * (1 - smoothstep(80, 240, far));
                // Cooler crevices and warmer exposed stone, using existing samples.
                col *= lerp(half3(1,1,1), lerp(half3(0.88,0.94,1.03),
                    half3(1.09,1.02,0.93), wob.y), w.a * steep);
                half3 rBig = TEX(_Splat3, ruv / 92) / _Mean3.rgb;
                #ifndef APEX_PLAIN
                half3 g = TEX(_Splat0, p / 5) / _Mean0.rgb, f = TEX(_Splat1, p / 6) / _Mean1.rgb, s = TEX(_Splat2, p / 6) / _Mean2.rgb, r = TEX(_Splat3, ruv / 15) / _Mean3.rgb;
                f.b = min(f.b, f.g); f.r = min(f.r, f.g * 1.25);
                // Sharper borders: the brighter (higher) texture wins where two meet
                half4 high = half4(g.g, f.g, s.g, r.g) * 0.45 + w * 2; half top = max(max(high.x, high.y), max(high.z, high.w)) - 0.35;
                half4 k = max(high - top, 0) * step(0.01, w); k /= max(k.x + k.y + k.z + k.w, 0.001); half loose = k.z * (1 - snow);
                float close = saturate(1.25 - far / 34); // second, finer layer right around the car
                #ifdef APEX_FINE
                if (close > 0) g *= lerp(1, (TEX(_Splat0, p / 1.7 + 0.31) / _Mean0.rgb).g, close * 0.6), f *= lerp(1, (TEX(_Splat1, p / 1.9 + 0.17) / _Mean1.rgb).g, close * 0.6), s *= lerp(1, (TEX(_Splat2, p / 1.6 + 0.53) / _Mean2.rgb).g, close * 0.6), r *= lerp(1, (TEX(_Splat3, ruv / 3.1) / _Mean3.rgb).g, close * 0.7);
                #endif
                half3 detail = g * k.x + f * k.y + lerp(s, TEX(_SnowMap, p / 5.5) / _SnowMean.rgb, snow) * k.z + r * k.w; detail = lerp(detail.ggg, detail, 0.6);
                col *= lerp(1, detail, 0.9 * saturate(1.15 - far / 260));
                float3 tx = steep > 0.5 ? (abs(n.x) > abs(n.z) ? float3(0, 0, 1) : float3(1, 0, 0)) : float3(1, 0, 0), ty = steep > 0.5 ? float3(0, 1, 0) : float3(0, 0, 1);
                float2 bump = UnpackNormal(SAMPLE_TEXTURE2D(_Normal3, sampler_Splat0, ruv / 15)).xy * (w.a * saturate(1.3 - far / 300) * 1.1);
                #ifdef APEX_FINE
                float nearby = saturate(1.2 - far / 70);
                if (nearby > 0) bump += (UnpackNormal(SAMPLE_TEXTURE2D(_Normal0, sampler_Splat0, p / 5)).xy * k.x + UnpackNormal(SAMPLE_TEXTURE2D(_Normal1, sampler_Splat0, p / 6)).xy * k.y + UnpackNormal(SAMPLE_TEXTURE2D(_Normal2, sampler_Splat0, p / 6)).xy * k.z) * nearby * 0.8;
                #endif
                // Wind ripples in sand and on snow
                float phase = dot(p, float2(5.2, 3.1)) + wob.x * 26 + wob.y * 14; bump += float2(0.86, 0.51) * cos(phase) * (loose * 0.2 + snow * 0.08) * smoothstep(0.35, 0.6, wob.y) * saturate(1.2 - far / 45) * (1 - steep);
                n = normalize(n + tx * bump.x + ty * bump.y);

                // Rain soaks the ground; hollows fill up. Sand by the sea is always wet.
                float tide = loose * smoothstep(1.1, 0.3, i.w.y + 1.5 + wob.x * 0.6) * step(-2.5, i.w.y), wet = max(_ApexWet * (1 - snow), tide);
                pool = ApexPuddle(p) * smoothstep(0.965, 0.992, up.y) * (k.x * 0.8 + k.y + loose * 0.5) * _ApexWet * (1 - snow);
                col *= lerp(1, 0.58, wet * (1 - 0.5 * k.x)); col = lerp(col, col * 0.55, pool); n = normalize(lerp(n, up, pool));
                #ifdef APEX_FINE
                if (pool > 0.01) { float2 q = ApexRings(p) * saturate(1.3 - far / 22) * pool; n = normalize(n + float3(q.x, 0, q.y) * 0.35); }
                #endif
                shine = saturate(wet * (0.18 + 0.3 * k.w + 0.35 * tide) + pool);
                #else
                col *= lerp(1, (TEX(_Splat0, p / 5) / _Mean0.rgb).ggg, 0.7 * (1 - w.a) * saturate(1.1 - far / 120)) * (1 - 0.3 * _ApexWet * (1 - snow));
                #endif
                #ifdef APEX_FINE
                // Keep ridges and snowfields textured beyond the near splat fade.
                half stone = saturate(w.a + snow);
                half relief = saturate((rBig.g - 0.45) * 0.93);
                half snowBreak = smoothstep(0.28, 0.74, steep + (0.5 - relief) * 0.48);
                col *= 1 - snow * snowBreak * (1 - relief) * 0.42;
                col *= lerp(1, clamp(rBig.g, 0.55, 1.45), 0.22 * stone);
                #endif
                col *= lerp(1, rBig.ggg, 0.8 * w.a);                                     // rock walls, near and far
                col *= lerp(1, 0.86 + 0.28 * TEX(_Splat1, p / 210).g / _Mean1.g * 0.5, 0.9); // slow patches, so fields are never one flat colour

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.w)); sun.color *= ApexCloudLight(i.w, sun.direction);
                float3 light = sun.color * (sun.shadowAttenuation * saturate(dot(n, sun.direction))) * (0.35 + 0.65 * paint.a) + SampleSH(n) * paint.a;
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint a = 0u; a < count; a++) { Light l = GetAdditionalLight(a, i.w); light += l.color * l.distanceAttenuation * l.shadowAttenuation * saturate(dot(n, l.direction)); }
                #endif
                half3 c = col * light;
                #ifndef APEX_PLAIN
                if (shine > 0.01)
                {
                    float power = exp2(3 + 7 * shine), fresnel = 0.03 + 0.97 * pow(1 - saturate(dot(n, view)), 5);
                    c += sun.color * sun.shadowAttenuation * pow(saturate(dot(n, normalize(view + sun.direction))), power) * (power + 8) * 0.008 * shine;
                    c += GlossyEnvironmentReflection(reflect(-view, n), i.w, 1 - shine * 0.95, 1, GetNormalizedScreenSpaceUV(i.pos), true) * fresnel * shine * paint.a;
                }
                #endif
                return half4(ApexHaze(c, i.uvf.z, i.w), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert(A i) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(i); Place(i);
                float4 p = TransformWorldToHClip(ApplyShadowBias(TransformObjectToWorld(i.v.xyz), TransformObjectToWorldNormal(i.n), _LightDirection));
                #if UNITY_REVERSED_Z
                p.z = min(p.z, UNITY_NEAR_CLIP_VALUE);
                #else
                p.z = max(p.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return p;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            float4 vert(A i) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(i); Place(i); return TransformObjectToHClip(i.v.xyz); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthNormals" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma instancing_options assumeuniformscaling nomatrices nolightprobe nolightmap
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); Place(i); o.w = TransformObjectToWorld(i.v.xyz); o.pos = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); return o; }
            half4 frag(V i) : SV_Target { float3 n = normalize(i.n); return half4(PackNormalWSToTexture(n), ApexPuddle(i.w.xz) * smoothstep(0.965, 0.992, n.y) * _ApexWet * 0.95); }
            ENDHLSL
        }
    }
}
