// Car paint: pigment, metal flakes, optional pearl, and a clear coat that carries the reflections.
// Finishes are only numbers (metal, smoothness, coat, flakes, pearl), so all colours share one shader and one variant set.
Shader "ApexCoast/CarPaint"
{
    Properties
    {
        _BaseColor ("Colour", Color) = (0.4,0.02,0.02,1)
        _Metal ("Metallic pigment", Range(0,1)) = 0.6
        _Smooth ("Base smoothness", Range(0,1)) = 0.6
        _Coat ("Clear coat", Range(0,1)) = 1
        _CoatSmooth ("Coat smoothness", Range(0,1)) = 0.97
        _Flake ("Flakes", Range(0,1)) = 0.5
        _Pearl ("Pearl colour (alpha = amount)", Color) = (1,1,1,0)
        _Weave ("0 paint, 1 carbon, 2 forged carbon, 3 brushed", Float) = 0
        _Dirt ("Dirt", Range(0,1)) = 0
        _Pattern ("Car patterns", 2D) = "grey" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        HLSLINCLUDE
        #include "CarCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseColor, _Pearl; float _Metal, _Smooth, _Coat, _CoatSmooth, _Flake, _Weave, _Dirt;
        CBUFFER_END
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
            struct V { float4 pos : SV_POSITION; float4 w : TEXCOORD0; float4 n : TEXCOORD1; float3 uv : TEXCOORD2; };
            V vert(CarIn i) { V o; float3 w = TransformObjectToWorld(i.v.xyz); o.pos = TransformWorldToHClip(w); o.w = float4(w, ComputeFogFactor(o.pos.z)); o.n = float4(TransformObjectToWorldNormal(i.n.xyz), saturate(i.n.w)); o.uv = float3(i.uv, i.v.y); return o; }
            half4 frag(V i) : SV_Target
            {
                float3 w = i.w.xyz, n = normalize(i.n.xyz), view = GetCameraPositionWS() - w; float far = length(view); view /= far; half open = i.n.w, rough = 1 - _Smooth;
                half3 col = _BaseColor.rgb; float3 nb = n;
                half nv = saturate(dot(n, view)); col = lerp(col, _Pearl.rgb, _Pearl.a * (1 - nv) * (1 - nv));
                #ifndef APEX_PLAIN
                half near = saturate(1.25 - far / 12);                                               // flakes live in the paint's own space, so they do not swim; they fade before they can shimmer
                half3 f = half3(SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, i.uv.xy * 9).a, SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, i.uv.yx * 9 + 0.37).a, SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, i.uv.xy * 9 + 0.71).a) - 0.5;
                nb = normalize(n + f * 0.55 * _Flake * near); col *= 1 + f.x * 0.9 * _Flake * near * _Metal;
                #endif
                if (_Weave > 0.5)
                {
                    half4 p = SAMPLE_TEXTURE2D(_Pattern, sampler_Pattern, i.uv.xy * (_Weave > 2.5 ? float2(2, 90) : _Weave > 1.5 ? float2(3, 3) : float2(22, 22)));
                    col *= _Weave > 2.5 ? 0.8 + 0.4 * p.b : _Weave > 1.5 ? 0.4 + 1.6 * smoothstep(0.35, 0.65, p.b) : 0.35 + 1.5 * p.r;
                }
                half dirt = _Dirt * saturate(1.15 - i.uv.z * 1.1); col = lerp(col, half3(0.17, 0.13, 0.09), dirt); half metal = _Metal * (1 - dirt), coat = _Coat * (1 - 0.9 * dirt);
                coat = max(coat, _ApexWet * 0.6); n = CarBeads(n, i.uv.xy, w, far);
                float2 screen = GetNormalizedScreenSpaceUV(i.pos); half coatRough = 1 - _CoatSmooth, fres = (0.04 + 0.96 * CarFresnel(saturate(dot(n, view)))) * coat;
                CarLit l = CarLights(w, n, nb, view, max(rough, 0.12), max(coatRough, 0.10), open); float3 r = reflect(-view, n);
                half3 c = col * (1 - metal * 0.8) * l.diffuse + col * metal * (l.broad * 1.6 + CarEnv(r, w, max(rough, 0.35), open, screen) * 1.15);    // pigment, and the metal in it seen through the lacquer
                c = c * (1 - fres) + CarEnv(r, w, coatRough, open, screen) * fres + l.sharp * fres * 1.6;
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
            CarDN dnv(CarIn i) { CarDN o; o.pos = TransformObjectToHClip(i.v.xyz); o.n = TransformObjectToWorldNormal(i.n.xyz); o.s = _Coat > 0.5 ? 0.92 : _Smooth * 0.8; return o; }
            half4 dnf(CarDN i) : SV_Target { return half4(PackNormalWSToTexture(normalize(i.n)), i.s); }
            ENDHLSL }
    }
}
