// Tarmac, dirt track and concrete: photo texture plus close-up grain, worn patches and cracks, and rain:
// the surface darkens, puddles fill in the hollows, reflect the sky and lights, and ring with drops.
Shader "ApexCoast/Road"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _GrainMap ("Close-up grain", 2D) = "grey" {}
        _GrainMean ("Grain mean", Color) = (0.5,0.5,0.5,1)
        [Normal] _BumpMap ("Grain bumps", 2D) = "bump" {}
        _Slabs ("Paving slabs", Range(0,1)) = 0
        _SideMap ("Gravel shoulder", 2D) = "grey" {}
        _SideMean ("Gravel mean", Color) = (0.5,0.5,0.5,1)
        _Grain ("Grain size (m)", Float) = 2.2
        _Cracks ("Cracks and patches", Range(0,1)) = 1
        _Verge ("Dusty edges (ribbon roads)", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
        #include "ApexWeather.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST, _BaseColor, _GrainMean, _SideMean; float _Grain, _Cracks, _Verge, _Slabs;
        CBUFFER_END
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ APEX_PLAIN APEX_FINE
            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap); TEXTURE2D(_GrainMap); SAMPLER(sampler_GrainMap); TEXTURE2D(_BumpMap); TEXTURE2D(_SideMap); SAMPLER(sampler_SideMap);
            struct A { float4 v : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float3 uvf : TEXCOORD2; };
            V vert(A i) { V o; o.w = TransformObjectToWorld(i.v.xyz); o.pos = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(i.n); o.uvf = float3(TRANSFORM_TEX(i.uv, _BaseMap), ComputeFogFactor(o.pos.z)); return o; }

            float Gloss(float3 n, float3 v, float3 l, float power) { return pow(saturate(dot(n, normalize(v + l))), power) * (power + 8) * 0.04; }

            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.n), up = n, toCam = GetCameraPositionWS() - i.w; float far = length(toCam); float3 view = toCam / far; float2 p = i.w.xz;
                half3 col = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uvf.xy).rgb * _BaseColor.rgb; col = lerp(col, Luminance(col).xxx, _Cracks * 0.7 * step(abs(col.r - col.b), 0.12)); float flatness = smoothstep(0.93, 0.985, n.y);
                half out1 = abs(i.uvf.x - 0.5) * 2, shoulder = smoothstep(1.0, 1.02, out1) * _Verge;
                if (shoulder > 0) col = lerp(col, half3(0.215, 0.19, 0.145) * SAMPLE_TEXTURE2D(_SideMap, sampler_SideMap, p / 3.1).rgb / _SideMean.rgb, shoulder);
                half wide = SAMPLE_TEXTURE2D(_ApexNoise, sampler_ApexNoise, p / 37).r;
                col *= 0.84 + 0.32 * wide;
                #ifndef APEX_PLAIN
                float near = saturate(1.2 - far / 40);
                half3 grain = SAMPLE_TEXTURE2D(_GrainMap, sampler_GrainMap, p / _Grain).rgb / _GrainMean.rgb; col *= lerp(1, grain.ggg, near * 0.75 * flatness * (1 - shoulder));
                float3 b = UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap, sampler_GrainMap, p / _Grain)); n = normalize(n + float3(b.x, 0, b.y) * near * 0.8 * flatness);
                if (_Slabs > 0 && far < 90) // 1.2 x 0.8 m paving slabs, every second row shifted, each a little different
                {
                    float2 q = p / float2(1.2, 0.8); q.x += 0.5 * fmod(abs(floor(q.y)), 2); float2 id = floor(q), e = min(frac(q), 1 - frac(q)) * float2(1.2, 0.8), soft = max(fwidth(p), 0.002);
                    half joint = 1 - min(smoothstep(0.008, 0.008 + soft.x * 1.5, e.x), smoothstep(0.008, 0.008 + soft.y * 1.5, e.y)), show = _Slabs * flatness * saturate(1.5 - far / 60);
                    col *= lerp(1, (0.88 + 0.2 * frac(sin(dot(id, float2(12.9898, 78.233))) * 43758.5453)) * (1 - 0.45 * joint), show);
                }
                half line1 = SAMPLE_TEXTURE2D(_ApexNoise, sampler_ApexNoise, p / 6.3 + wide * 0.4).r, line2 = SAMPLE_TEXTURE2D(_ApexNoise, sampler_ApexNoise, p / 2.1 + 0.3).r;
                half crack = smoothstep(0.016, 0.004, abs(line1 - 0.5 + (line2 - 0.5) * 0.12)) * smoothstep(0.58, 0.72, wide) * _Cracks * (1 - shoulder) * saturate(1.4 - far / 60) * flatness; // thin broken lines in the older parts
                col *= 1 - crack * 0.32;
                half edge = smoothstep(0.91, 1, out1 + (line1 - 0.5) * 0.14) * (1 - shoulder) * _Verge; col = lerp(col, half3(0.30, 0.25, 0.18) * (0.7 + 0.6 * line2), edge * 0.6); // dust and grit blown onto the sides
                #endif

                // Paired wheel paths in each lane. Only ribbon asphalt uses
                // transverse UVs from 0 to 1. Fade before they alias at distance.
                half polish = 0;
                #ifndef APEX_PLAIN
                float track = abs(abs(out1 - 0.5 + (wide - 0.5) * 0.06) - 0.21);
                polish = (1 - smoothstep(0.025, 0.115, track)) * _Verge * flatness
                       * (1 - smoothstep(22, 95, far)) * (0.5 + 0.5 * line1);
                col *= 1 - polish * 0.13;
                #endif

                // Rain
                float wet = _ApexWet, pool = 0;
                #ifndef APEX_PLAIN
                pool = ApexPuddle(p) * flatness * wet;
                #endif
                col *= lerp(1, 0.5, wet * (1 - 0.35 * pool)); n = normalize(lerp(n, up, pool));
                #ifdef APEX_FINE
                float2 r = ApexRings(p) * saturate(1.3 - far / 22) * wet * flatness; n = normalize(n + float3(r.x, 0, r.y) * lerp(0.1, 0.35, pool));
                #endif
                float shine = saturate(0.06 + polish * 0.14 + 0.5 * wet + 0.5 * pool), power = exp2(3 + 7 * shine);

                Light sun = GetMainLight(TransformWorldToShadowCoord(i.w)); sun.color *= ApexCloudLight(i.w, sun.direction); half3 sunLight = sun.color * sun.shadowAttenuation;
                half3 c = col * (sunLight * saturate(dot(n, sun.direction)) + SampleSH(n)), gloss = sunLight * Gloss(n, view, sun.direction, power);
                #if defined(_ADDITIONAL_LIGHTS)
                uint count = GetAdditionalLightsCount();
                for (uint a = 0u; a < count; a++) { Light l = GetAdditionalLight(a, i.w); half3 lc = l.color * l.distanceAttenuation * l.shadowAttenuation; c += col * lc * saturate(dot(n, l.direction)); gloss += lc * Gloss(n, view, l.direction, power) * saturate(dot(up, l.direction) * 4); }
                #endif
                float fresnel = 0.03 + 0.97 * pow(1 - saturate(dot(n, view)), 5);
                c += gloss * (0.03 + 0.25 * shine) * lerp(0.35, 1, saturate(fresnel * 4));
                #ifndef APEX_PLAIN
                c += GlossyEnvironmentReflection(reflect(-view, n), i.w, 1 - shine * 0.95, 1, GetNormalizedScreenSpaceUV(i.pos), true) * fresnel * shine * lerp(0.5, 1.3, pool);
                #endif
                return half4(ApexHaze(c, i.uvf.z, i.w), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Tags { "LightMode"="DepthOnly" }
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 v : POSITION) : SV_POSITION { return TransformObjectToHClip(v.xyz); }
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
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; };
            V vert(float4 v : POSITION, float3 n : NORMAL) { V o; o.w = TransformObjectToWorld(v.xyz); o.pos = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(n); return o; }
            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.n); float flatness = smoothstep(0.93, 0.985, n.y), pool = ApexPuddle(i.w.xz) * flatness * _ApexWet;
                return half4(PackNormalWSToTexture(n), saturate(0.06 + 0.5 * _ApexWet * flatness + 0.5 * pool) * 0.95);
            }
            ENDHLSL
        }
    }
}
