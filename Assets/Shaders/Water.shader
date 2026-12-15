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
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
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
                float calm = lerp(1, 0.45, _Lake), h = waves(p), e = 0.6;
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
                float3 col = lerp(body, sky, fresnel * 0.85);
                float s = saturate(dot(r, sun.direction));
                col += sun.color * (pow(s, 350) * 2.5 + pow(s, 40) * 0.12);

                float band = sin(depth * 4.2 + _Time.y * 1.1 + noise(p * 0.12) * 5) * 0.5 + 0.5;
                float foam = saturate(1 - depth / 1.6) * smoothstep(0.35, 0.8, band * 0.6 + noise(p * 1.4 + _Time.y * 0.3) * 0.6);
                col = lerp(col, (lit + _SkyLow.rgb * 0.4) * 0.85, foam * 0.85 * calm);
                float alpha = saturate(max(saturate(depth * 0.45 + 0.25), max(fresnel, foam))) * lerp(1, saturate(depth * 4), _Lake);
                return half4(MixFog(col, i.fog), alpha);
            }
            ENDHLSL
        }
    }
}
