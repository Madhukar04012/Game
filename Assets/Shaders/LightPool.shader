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
            float _ApexNight, _ApexWet;
            struct V { float4 pos : SV_POSITION; float3 uvd : TEXCOORD0; float2 along : TEXCOORD1; };
            V vert(float4 v : POSITION, float2 uv : TEXCOORD0)
            {
                V o; float3 w = TransformObjectToWorld(v.xyz); o.pos = TransformWorldToHClip(w);
                if (_ApexNight < 0.02) o.pos = float4(0, 0, -10, 1); // by day: thrown away before it costs any pixels
                float2 toCam = GetCameraPositionWS().xz - w.xz;
                o.along = toCam * rsqrt(max(0.01, dot(toCam, toCam)));
                o.uvd = float3(uv * 2 - 1, distance(w, GetCameraPositionWS())); return o;
            }
            half4 frag(V i) : SV_Target
            {
                float f = saturate(1 - dot(i.uvd.xy, i.uvd.xy)); f *= f;
                // Wet-road highlight stretches toward the viewer inside the lamp footprint.
                float across = dot(i.uvd.xy, float2(-i.along.y, i.along.x));
                float streak = saturate(1 - abs(across) * 5);
                float gain = lerp(10, 8 + 12 * streak * streak, _ApexWet);
                return half4(_Color.rgb * f * _ApexNight * gain * saturate(1.6 - i.uvd.z / 400), 1);
            }
            ENDHLSL
        }
    }
}
