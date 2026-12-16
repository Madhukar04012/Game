// Leaves, bark and grass: alpha cut-out, two-sided, wind (vertex colour r = how much it sways),
// soft wrapped light plus light shining through leaves. Instanced, so thousands of trees stay cheap.
Shader "ApexCoast/Foliage"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Tint", Color) = (1,1,1,1)
        _Cutoff ("Cutoff", Range(0,1)) = 0.4
        _Through ("Light through leaves", Range(0,1)) = 0.6
        _Vary ("Colour variety", Range(0,1)) = 0.25
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
        Cull Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/PackNormalsTexture.hlsl"
        #include "ApexWeather.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        CBUFFER_START(UnityPerMaterial)
        float4 _BaseMap_ST, _BaseColor; float _Cutoff, _Through, _Vary;
        CBUFFER_END
        struct A { float4 v : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; float4 c : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
        #define Sway ApexSway
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            struct V { float4 pos : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float3 uvf : TEXCOORD2; float3 tint : TEXCOORD3; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i);
                o.w = Sway(TransformObjectToWorld(i.v.xyz), i.c.r);
                o.pos = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(i.n);
                o.uvf = float3(i.uv, ComputeFogFactor(o.pos.z));
                float2 root = float2(UNITY_MATRIX_M._m03, UNITY_MATRIX_M._m23);
                float h = frac(sin(dot(root, float2(12.9898, 78.233))) * 43758.5453);
                o.tint = _BaseColor.rgb * lerp(1, lerp(float3(0.75, 0.85, 0.7), float3(1.25, 1.12, 0.75), h), _Vary) * i.c.g; // g = baked shade
                // Match neighbouring trees to the same warm or cool patch.
                float grove = SAMPLE_TEXTURE2D_LOD(_ApexNoise, sampler_ApexNoise, root / 117, 0).r;
                float leafy = saturate(_Through * 2);
                o.tint *= lerp(float3(1,1,1), lerp(float3(0.79,0.92,1.04),
                    float3(1.16,1.05,0.83), grove), leafy);
                // Keep leaf tips bright while shading foliage near the trunk.
                o.tint *= 1 - leafy * 0.14 * (1 - saturate(i.c.r));
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uvf.xy);
                clip(t.a - _Cutoff);
                float3 n = normalize(i.n), view = normalize(GetCameraPositionWS() - i.w);
                Light sun = GetMainLight(TransformWorldToShadowCoord(i.w)); sun.color *= ApexCloudLight(i.w, sun.direction);
                sun.shadowAttenuation = lerp(sun.shadowAttenuation, 1, 0.38 * saturate(_Through * 2));
                float d = dot(n, sun.direction);
                float diff = saturate(d * 0.7 + 0.3);
                float back = pow(saturate(dot(-view, sun.direction)), 3) * _Through;
                float3 light = sun.color * sun.shadowAttenuation * (diff + back * 0.9) + SampleSH(n);
                half gloss = pow(saturate(dot(n, normalize(view + sun.direction))), 24) * _ApexWet * 0.5; // wet leaves: darker, with a shine
                return half4(ApexHaze(t.rgb * i.tint * light * (1 - 0.28 * _ApexWet) + sun.color * sun.shadowAttenuation * gloss * 0.35, i.uvf.z, i.w), 1);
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i)
            {
                V o; UNITY_SETUP_INSTANCE_ID(i);
                float3 w = Sway(TransformObjectToWorld(i.v.xyz), i.c.r);
                o.pos = TransformWorldToHClip(ApplyShadowBias(w, TransformObjectToWorldNormal(i.n), _LightDirection));
                #if UNITY_REVERSED_Z
                o.pos.z = min(o.pos.z, UNITY_NEAR_CLIP_VALUE);
                #else
                o.pos.z = max(o.pos.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.uv = i.uv; return o;
            }
            half4 frag(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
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
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); o.pos = TransformWorldToHClip(Sway(TransformObjectToWorld(i.v.xyz), i.c.r)); o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return 0; }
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
            struct V { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float2 uv : TEXCOORD1; };
            V vert(A i) { V o; UNITY_SETUP_INSTANCE_ID(i); o.pos = TransformWorldToHClip(Sway(TransformObjectToWorld(i.v.xyz), i.c.r)); o.n = TransformObjectToWorldNormal(i.n); o.uv = i.uv; return o; }
            half4 frag(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff); return half4(PackNormalWSToTexture(normalize(i.n)), 0); }
            ENDHLSL
        }
    }
}
