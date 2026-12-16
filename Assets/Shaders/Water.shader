// Sea: moving normals, sky reflection by viewing angle, sun glitter, and shallow-water colour + foam
// from a baked depth map (no depth texture needed, so it also runs on cheap phones).
Shader "ApexCoast/Water"
{
    Properties
    {
        _DepthMap ("Sea depth (baked)", 2D) = "black" {}
        _Area ("Depth map origin xz, size xz", Vector) = (0,0,1,1)
        _Lake ("Lake (reads the lake depths)", Float) = 0
        _Deep ("Deep", Color) = (0.01,0.11,0.2,1)
        _Shallow ("Shallow", Color) = (0.06,0.5,0.52,1)
        _SkyTop ("Sky top", Color) = (0.2,0.45,0.8,1)
        _SkyLow ("Sky horizon", Color) = (0.7,0.82,0.92,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ APEX_ULTRA
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #ifdef APEX_ULTRA
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            float3 Mirror(float3 w, float3 r, float3 sky, float jitter) // walks along the reflected ray until it goes behind something on screen
            {
                float t = 1.2 + jitter, prev = 0;
                for (int k = 0; k < 26; k++)
                {
                    float3 q = w + r * t; float4 c = TransformWorldToHClip(q); if (c.w < 0.1) break;
                    float2 uv = ComputeNormalizedDeviceCoordinates(q, UNITY_MATRIX_VP); if (any(uv < 0) || any(uv > 1)) break;
                    float gap = c.w - LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                    if (gap > 0 && gap < (t - prev) * 1.5 + 1)
                    {
                        float a = prev, b = t;
                        for (int j = 0; j < 5; j++) { float m = (a + b) * 0.5; q = w + r * m; uv = ComputeNormalizedDeviceCoordinates(q, UNITY_MATRIX_VP); if (TransformWorldToHClip(q).w > LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams)) b = m; else a = m; }
                        float2 edge = smoothstep(0, 0.12, uv) * smoothstep(0, 0.12, 1 - uv);
                        return lerp(sky, SampleSceneColor(uv), edge.x * edge.y);
                    }
                    prev = t; t *= 1.3;
                }
                return sky;
            }
            #endif
            TEXTURE2D(_DepthMap); SAMPLER(sampler_DepthMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _DepthMap_ST, _Deep, _Shallow, _SkyTop, _SkyLow, _Area; float _Lake;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float fog : TEXCOORD1; };
            V vert(float4 v : POSITION)
            {
                V o; o.w = TransformObjectToWorld(v.xyz); o.pos = TransformWorldToHClip(o.w);
                o.fog = ComputeFogFactor(o.pos.z); return o;
            }
            float hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1,0)), f.x), lerp(hash(i + float2(0,1)), hash(i + 1), f.x), f.y);
            }
            float4 _ApexWind;
            float _ApexRain;
            float waves(float2 p)
            {
                float t = _Time.y;
                return noise(p * 0.09 + t * float2(0.16, 0.1)) * 1.3 + noise(p * 0.23 - t * float2(0.2, 0.28)) * 0.55 + noise(p * 0.7 + t * float2(0.5, -0.35)) * 0.16;
            }
            half4 frag(V i) : SV_Target
            {
                float2 p = i.w.xz;
                float3 view = GetCameraPositionWS() - i.w; float dist = length(view); view /= dist;
                float fade = saturate(1 - dist / 1400) * 0.85 + 0.15;
                float chop = saturate(_ApexWind.z * 0.65 + _ApexRain * 0.35);
                float calm = lerp(0.74, 1.36, chop) * lerp(1, 0.45, _Lake);
                float h = waves(p), e = 0.6;
                float3 n = normalize(float3((h - waves(p + float2(e, 0))) * fade * calm, e * 1.6, (h - waves(p + float2(0, e))) * fade * calm));

                float2 uv = (p - _Area.xy) / _Area.zw;
                float inside = step(0, uv.x) * step(uv.x, 1) * step(0, uv.y) * step(uv.y, 1);
                float depth = lerp(1, lerp(SAMPLE_TEXTURE2D(_DepthMap, sampler_DepthMap, uv).r, SAMPLE_TEXTURE2D(_DepthMap, sampler_DepthMap, uv).g, _Lake), inside) * 20; // metres, 20 = deep

                Light sun = GetMainLight();
                float3 lit = sun.color * saturate(sun.direction.y * 1.5 + 0.1);
                float3 body = lerp(_Shallow.rgb, _Deep.rgb, 1 - exp(-depth * 0.28)) * (lit * 0.75 + _SkyLow.rgb * 0.3);
                float fresnel = 0.03 + 0.97 * pow(1 - saturate(dot(n, view)), 5);
                float3 r = reflect(-view, n);
                float3 sky = lerp(_SkyLow.rgb, _SkyTop.rgb, saturate(r.y * 2));
                #ifdef APEX_ULTRA
                float3 m = normalize(lerp(n, float3(0, 1, 0), 0.72)), mr = reflect(-view, m); mr.y = abs(mr.y);
                float visibility = smoothstep(0.04, 0.19, fresnel) * (1 - smoothstep(110, 320, dist))
                                 * (1 - 0.55 * chop);
                if (visibility > 0.01)
                    sky = lerp(sky, Mirror(i.w, mr, sky, hash(i.pos.xy) * 0.5), visibility);
                #endif
                float3 col = lerp(body, sky, fresnel * 0.85);
                float s = saturate(dot(r, sun.direction));
                col += sun.color * (pow(s, lerp(420, 135, chop)) * lerp(2.8, 0.85, chop) + pow(s, 40) * 0.12);

                float band = sin(depth * 4.2 + _Time.y * 1.1 + noise(p * 0.12) * 5) * 0.5 + 0.5;
                float foam = saturate(1 - depth / 1.6) * smoothstep(0.35, 0.8, band * 0.6 + noise(p * 1.4 + _Time.y * 0.3) * 0.6);
                col = lerp(col, (lit + _SkyLow.rgb * 0.4) * 0.85, saturate(foam * 0.85 * calm));
                #ifdef APEX_ULTRA
                // Broken, shore-parallel surf. Depth contours wrap the real inlets.
                float swell = depth * 3.1 + _Time.y * 1.45 + noise(p * 0.034) * 3;
                float breaker = smoothstep(0.63, 0.98, sin(swell)) * (1 - smoothstep(0.4, 4.3, depth));
                float lace = noise(p * 1.8 - _Time.y * 0.27);
                float wash = breaker * smoothstep(0.16, 0.73, lace) * (1 - _Lake);
                col = lerp(col, lit * 0.74 + _SkyLow.rgb * 0.38, wash * 0.82);
                foam = max(foam, wash);
                #endif
                float alpha = saturate(max(saturate(depth * 0.45 + 0.25), max(fresnel, foam))) * lerp(1, saturate(depth * 4), _Lake);
                return half4(MixFog(col, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
