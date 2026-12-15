// Letters on road signs: the font picture drawn in the world (hidden behind things, fades with the fog).
Shader "ApexCoast/Sign"
{
    Properties { _MainTex ("Font", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex); float _ApexNight;
            struct V { float4 pos : SV_POSITION; float3 uv : TEXCOORD0; };
            V vert(float4 v : POSITION, float2 uv : TEXCOORD0) { V o; o.pos = TransformObjectToHClip(v.xyz); o.uv = float3(uv, ComputeFogFactor(o.pos.z)); return o; }
            half4 frag(V i) : SV_Target { return half4(MixFog(lerp(0.95, 0.35, _ApexNight).xxx, i.uv.z), SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy).a); }
            ENDHLSL
        }
    }
}
