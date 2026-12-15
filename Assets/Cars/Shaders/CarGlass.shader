// Tinted glass, lamp covers and the heated rear window in one transparent draw. Distant cars use the opaque detail material instead.
Shader "ApexCoast/CarGlass"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.012,0.018,0.022,0.30)
        _Pattern ("Car patterns", 2D) = "grey" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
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
            #include "CarCommon.hlsl"
            #include "CarFinish.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float4 w : TEXCOORD0; float4 n : TEXCOORD1; float3 uv : TEXCOORD2; half4 tint : TEXCOORD3; };
            V vert(CarIn i)
            {
                V o; float3 w = TransformObjectToWorld(i.v.xyz); o.pos = TransformWorldToHClip(w); o.w = float4(w, ComputeFogFactor(o.pos.z)); o.n = float4(TransformObjectToWorldNormal(i.n.xyz), saturate(i.n.w)); int id = (int)(i.c.r * 255 + 0.5);
                o.uv = float3(i.uv, id == FIN_RGLASS); o.tint = id == FIN_COVER ? half4(0.02, 0.02, 0.022, 0.05) : id == FIN_SMOKE ? half4(0.02, 0.003, 0.004, 0.5) : _Tint; return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 w = i.w.xyz, n = normalize(i.n.xyz), view = GetCameraPositionWS() - w; float far = length(view); view /= far; n = CarBeads(n, i.uv.xy, w, far);
                half nv = saturate(dot(n, view)), f = 0.045 + 0.955 * CarFresnel(nv); half4 t = i.tint; t.a = saturate(t.a + 0.25 * (1 - nv) * t.a * 2);                                   // longer path through the glass near the edges
                half wire = i.uv.z * smoothstep(0.06, 0.03, abs(frac(i.uv.y * 0 + w.y * 0 + i.uv.x * 28) - 0.5)) * saturate(1.3 - far / 9); t = lerp(t, half4(0.05, 0.03, 0.02, 0.8), wire * 0.6);
                CarLit l = CarLights(w, n, n, view, 0.3, 0.1, 1); half3 refl = CarEnv(reflect(-view, n), w, 0.02, 1, GetNormalizedScreenSpaceUV(i.pos)) * f + l.sharp * f * 1.6;
                half a = saturate(t.a + f); half3 c = t.rgb * t.a * l.diffuse + refl; return half4(ApexHaze(c, i.w.w, w) * 1, a);
            }
            ENDHLSL
        }
    }
}
