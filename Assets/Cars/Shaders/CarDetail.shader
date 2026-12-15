// Every opaque car part that is not paint: trim, carbon, metal, rubber, cabin, wheels and lamps in one material, so a whole body costs two or three draw calls.
// The vertex colour picks the finish from CarFinish.hlsl and the lamp that lights it.
Shader "ApexCoast/CarDetail"
{
    Properties
    {
        _Pattern ("Car patterns", 2D) = "grey" {}
        _Tyre ("Tyre", 2D) = "grey" {}
        _CaliperColor ("Caliper colour (alpha 1 = use it)", Color) = (0.45,0.01,0.01,0)
        _LampA ("Day strip, low, high, tail", Vector) = (1,0,0,0.25)
        _LampB ("Brake, reverse, left, right", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "CarCommon.hlsl"
        #include "CarFinish.hlsl"
        TEXTURE2D(_Tyre); SAMPLER(sampler_Tyre);
        CBUFFER_START(UnityPerMaterial)
        float4 _CaliperColor, _LampA, _LampB;
        CBUFFER_END
        half3 LampLight(int k)
        {
            switch (k)
            {
                case 1: return half3(0.85, 0.93, 1) * 5 * _LampA.x;
                case 2: return half3(1, 0.96, 0.88) * 7 * _LampA.y;
                case 3: return half3(1, 0.96, 0.88) * 9 * _LampA.z;
                case 4: return half3(1, 0.004, 0.006) * 1.9 * max(_LampA.w, _LampB.x);
                case 5: return half3(1, 0.006, 0.008) * (0.4 * _LampA.w + 3.2 * _LampB.x);
                case 6: return half3(0.95, 0.97, 1) * 4 * _LampB.y;
                case 7: return half3(1, 0.32, 0.01) * 5 * _LampB.z;
                case 8: return half3(1, 0.32, 0.01) * 5 * _LampB.w;
                case 9: return half3(0.12, 0.34, 0.5) * 0.35;
            }
            return 0;
        }
        ENDHLSL
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SCREEN_SPACE_REFLECTION
            #pragma multi_compile_fragment _ APEX_PLAIN APEX_FINE
            struct V { float4 pos : SV_POSITION; float4 w : TEXCOORD0; float4 n : TEXCOORD1; float2 uv : TEXCOORD2; half4 col : TEXCOORD3; half4 glow : TEXCOORD4; half2 surf : TEXCOORD5; };
            V vert(CarIn i)
            {
                V o; float3 w = TransformObjectToWorld(i.v.xyz); o.pos = TransformWorldToHClip(w); o.w = float4(w, ComputeFogFactor(o.pos.z)); o.n = float4(TransformObjectToWorldNormal(i.n.xyz), saturate(i.n.w)); o.uv = i.uv;
                int id = clamp((int)(i.c.r * 255 + 0.5), 0, FIN_COUNT - 1), lamp = (int)(i.c.g * 255 + 0.5); o.col = FinColor[id]; o.surf = FinSurf[id]; o.glow = half4(LampLight(lamp), lamp > 0 && lamp < 9 ? 1 : 0);
                if (id == FIN_CALIPER && _CaliperColor.a > 0.5) o.col.rgb = _CaliperColor.rgb;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 w = i.w.xyz, n = normalize(i.n.xyz), view = GetCameraPositionWS() - w; float far = length(view); view /= far; half open = i.n.w, metal = i.col.a, smooth = i.surf.x; half3 col = i.col.rgb; int pat = (int)(i.surf.y + 0.5); half3 inner = 0; half core = 1;
                #ifndef APEX_PLAIN
                if (pat == 1) { half t = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, i.uv * 22).r; col *= 0.25 + 2.3 * t; }
                else if (pat == 2) { half hole = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, i.uv * 11).g; col = lerp(col * 5, 0, hole); open *= 1 - hole * 0.95; smooth *= 1 - hole; metal *= 1 - hole; }
                else if (pat == 3) { half t = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, i.uv * 10).b; col *= 0.8 + 0.4 * t; smooth *= 0.75 + 0.5 * t; }
                else if (pat == 4) // brake disc: drilled holes and turning marks, drawn from the position on the disc
                {
                    float r = length(i.uv), a = atan2(i.uv.y, i.uv.x) / 6.2831853; float2 q = float2(frac(a * 24 + floor((r - 0.1) / 0.026) * 0.33) - 0.5, frac((r - 0.1) / 0.026) - 0.5); q.x *= r * 6.2831853 / 24 / 0.026;
                    half hole = smoothstep(0.17, 0.12, length(q)) * step(0.1, r); col *= 1 - hole * 0.97; open *= 1 - hole * 0.9; smooth = lerp(smooth * (0.9 + 0.1 * sin(r * 5200)), 0, hole); metal *= 1 - hole;
                }
                else if (pat == 5) // tyre: uv.y below 1.5 is the sidewall, above is the tread
                {
                    bool tread = abs(i.uv.y) > 1.5; float2 q = tread ? float2(i.uv.x * 3, (i.uv.y - 2) * 0.5) : float2(i.uv.x * 2, 0.5 + saturate(abs(i.uv.y)) * 0.5); half4 t = SAMPLE_TEXTURE2D(_Tyre, sampler_Tyre, q);
                    half v = tread ? t.r : t.g; col *= tread ? lerp(0.25, 1.15, v) : 0.55 + 0.9 * v; smooth = tread ? 0.12 * v : 0.22 + 0.25 * v; open *= tread ? 0.4 + 0.6 * v : 1;
                }
                float3 px = ddx(w), py = ddy(w); float2 ux = ddx(i.uv), uy = ddy(i.uv);
                if (pat == 6) // lamp lens: prisms 2 cm behind clear plastic, shifted by the view so they sit inside the lamp
                {
                    float det = ux.x * uy.y - ux.y * uy.x; det = abs(det) < 1e-12 ? 1e-12 : det; float3 t = normalize((px * uy.y - py * ux.y) / det + 1e-5), b = normalize((py * ux.x - px * uy.x) / det + 1e-5), r = refract(-view, n, 0.67); r *= 0.02 / max(-dot(r, n), 0.2);
                    float2 q = frac((i.uv + float2(dot(r, t), dot(r, b))) / 0.026) - 0.5; half fine = saturate(1.5 - 1.5 * length(abs(ux) + abs(uy)) / 0.026); float3 m = normalize(n - (t * q.x + b * q.y) * 1.8 * fine);
                    inner = col * 1.5 * CarEnv(reflect(-view, m), w, 0.3, open, GetNormalizedScreenSpaceUV(i.pos)); core = lerp(1, 0.5 + 1.3 * saturate(1 - 5 * dot(q, q)), fine); col *= 0.45;
                }
                #endif
                smooth = max(smooth, _ApexWet * 0.75 * open); half rough = 1 - smooth, nv = saturate(dot(n, view)); half3 f0 = lerp(0.04, col, metal), fres = f0 + (max(smooth, f0) - f0) * CarFresnel(nv);
                CarLit l = CarLights(w, n, n, view, max(rough, 0.12), max(rough, 0.12), open); half3 c = col * (1 - metal) * l.diffuse + fres * (l.sharp + CarEnv(reflect(-view, n), w, rough, open, GetNormalizedScreenSpaceUV(i.pos)));
                half facing = 0.35 + 0.65 * nv;                                                    // lamps: brighter head-on and in the middle of each prism
                c += inner + i.glow.rgb * lerp(1, facing * core, i.glow.a);
                return half4(ApexHaze(c, i.w.w, w), 1);
            }
            ENDHLSL
        }
        Pass { Tags { "LightMode"="ShadowCaster" } ColorMask 0
            HLSLPROGRAM
            #pragma vertex CarShadowVert
            #pragma fragment CarZeroFrag
            ENDHLSL }
        Pass { Tags { "LightMode"="DepthOnly" } ColorMask R
            HLSLPROGRAM
            #pragma vertex CarDepthVert
            #pragma fragment CarZeroFrag
            ENDHLSL }
        Pass { Tags { "LightMode"="DepthNormals" } // alpha = smoothness, for screen-space reflections
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex dnv
            #pragma fragment dnf
            CarDN dnv(CarIn i) { CarDN o; o.pos = TransformObjectToHClip(i.v.xyz); o.n = TransformObjectToWorldNormal(i.n.xyz); o.s = FinSurf[clamp((int)(i.c.r * 255 + 0.5), 0, FIN_COUNT - 1)].x; return o; }
            half4 dnf(CarDN i) : SV_Target { return half4(PackNormalWSToTexture(normalize(i.n)), i.s); }
            ENDHLSL }
    }
}
