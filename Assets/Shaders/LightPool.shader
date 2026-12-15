// Soft pool of lamp light on the ground at night: one additive quad per lamp instead of a real light.
// _ApexNight (0 day .. 1 night) is set globally by DayNight.
Shader "ApexCoast/LightPool"
{
    Properties { _Color ("Colour", Color) = (1,0.72,0.4,1) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            Blend DstColor One
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Color;
            CBUFFER_END
            float _ApexNight;
            struct V { float4 pos : SV_POSITION; float3 uvd : TEXCOORD0; };
            V vert(float4 v : POSITION, float2 uv : TEXCOORD0)
            {
                V o; float3 w = TransformObjectToWorld(v.xyz); o.pos = TransformWorldToHClip(w);
                if (_ApexNight < 0.02) o.pos = float4(0, 0, -10, 1); // by day: thrown away before it costs any pixels
                o.uvd = float3(uv * 2 - 1, distance(w, GetCameraPositionWS())); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float f = saturate(1 - dot(i.uvd.xy, i.uvd.xy)); f *= f;
                return half4(_Color.rgb * f * _ApexNight * 14 * saturate(1.6 - i.uvd.z / 400), 1);
            }
            ENDHLSL
        }
    }
}
