// Shared by CarPaint, CarDetail and CarGlass. Vertex data from CarTools: normal.w = baked openness to the sky,
// colour.r = finish number, colour.g = lamp number, uv = metres along the surface (so weave and flakes keep their real size).
#ifndef CAR_COMMON
#define CAR_COMMON
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
#include "../../Shaders/ApexWeather.hlsl"
TEXTURE2D(_Pattern); SAMPLER(sampler_Pattern);
struct CarIn { float4 v : POSITION; float4 n : NORMAL; half4 c : COLOR; float2 uv : TEXCOORD0; };

half CarGGX(float nh, half rough) { float a = rough * rough, a2 = a * a, d = nh * nh * (a2 - 1) + 1; return min(a2 / (d * d * 4 * max(rough, 0.2)), 60); }
half CarFresnel(half nv) { half f = 1 - nv; half f2 = f * f; return f2 * f2 * f; }

// The sky reflection, with the ground standing in for everything below the horizon: gives body sides their dark lower half.
half3 CarEnv(float3 dir, float3 w, half rough, half open, float2 screen)
{
    half3 sky = GlossyEnvironmentReflection(dir, w, rough, 1, screen, true), ground = SampleSH(float3(0, -1, 0)) * 0.55;
    half blur = 0.07 + rough * 0.6; return lerp(ground, sky, smoothstep(-blur, blur * 0.7, dir.y)) * lerp(saturate(open * 1.6 - 0.15), 1, open);
}
struct CarLit { half3 diffuse, broad, sharp; }; // light on the base coat, its wide metal glow, and the small hard highlight of the lacquer
CarLit CarLights(float3 w, float3 n, float3 nBase, float3 view, half roughBase, half roughCoat, half open)
{
    CarLit o; Light s = GetMainLight(TransformWorldToShadowCoord(w)); half3 c = s.color * s.shadowAttenuation; float3 h = normalize(view + s.direction); half nl = saturate(dot(n, s.direction));
    o.diffuse = c * nl + SampleSH(n) * open; o.broad = c * nl * CarGGX(saturate(dot(nBase, h)), roughBase); o.sharp = c * nl * CarGGX(saturate(dot(n, h)), roughCoat);
    #if defined(_ADDITIONAL_LIGHTS)
    uint count = GetAdditionalLightsCount();
    for (uint a = 0u; a < count; a++) { Light l = GetAdditionalLight(a, w); half3 lc = l.color * l.distanceAttenuation * saturate(dot(n, l.direction)); h = normalize(view + l.direction); o.diffuse += lc; o.broad += lc * CarGGX(saturate(dot(nBase, h)), roughBase); o.sharp += lc * CarGGX(saturate(dot(n, h)), roughCoat); }
    #endif
    return o;
}
float3 CarBeads(float3 n, float2 uv, float3 w, float far) // rain drops sitting on the panels
{
    #ifdef APEX_FINE
    if (_ApexWet > 0.02 && far < 14)
    {
        float2 e = float2(0.0006, 0), p = uv * 5.5; half h = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, p).b, x = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, p + e.xy * 5.5).b, y = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, p + e.yx * 5.5).b;
        half drop = smoothstep(0.62, 0.72, h) * _ApexWet * saturate(1.5 - far / 9); float3 t = normalize(cross(n, float3(0.01, 0.3, 1))), b = cross(n, t); n = normalize(n + (t * (h - x) + b * (h - y)) * drop * 5);
    }
    #endif
    return n;
}
#define CAR_PRAGMAS_NOTE // each shader lists its own multi_compile lines: Unity does not read them from includes

// ---- depth, normals and shadows: same for every opaque car shader ----
float3 _LightDirection, _LightPosition;
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
float4 CarShadowVert(CarIn i) : SV_POSITION
{
    float3 w = TransformObjectToWorld(i.v.xyz), n = TransformObjectToWorldNormal(i.n.xyz);
    float4 p = TransformWorldToHClip(ApplyShadowBias(w, n, _LightDirection));
    #if UNITY_REVERSED_Z
    p.z = min(p.z, UNITY_NEAR_CLIP_VALUE);
    #else
    p.z = max(p.z, UNITY_NEAR_CLIP_VALUE);
    #endif
    return p;
}
half4 CarZeroFrag() : SV_Target { return 0; }
float4 CarDepthVert(CarIn i) : SV_POSITION { return TransformObjectToHClip(i.v.xyz); }
struct CarDN { float4 pos : SV_POSITION; float3 n : TEXCOORD0; half s : TEXCOORD1; };
#endif
