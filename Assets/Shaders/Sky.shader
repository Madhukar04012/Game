// Sky: gradient, sun disc with glow, two layers of drifting clouds, stars at night. Colours come from DayNight.
Shader "ApexCoast/Sky"
{
    Properties
    {
        _SkyPhoto ("Daylight panorama", Cube) = "black" {}
        _Day ("Day", Range(0,1)) = 1
        _Top ("Top", Color) = (0.12,0.33,0.72,1)
        _Low ("Horizon", Color) = (0.7,0.82,0.92,1)
        _SunCol ("Sun", Color) = (1,0.9,0.7,1)
        _CloudCol ("Cloud light", Color) = (1,1,1,1)
        _Cover ("Cloud cover", Range(0,1)) = 0.45
        _Night ("Night", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ APEX_PLAIN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURECUBE(_SkyPhoto); SAMPLER(sampler_SkyPhoto);
            TEXTURE2D(_ApexNoise); SAMPLER(sampler_ApexNoise);
            float4 _ApexAir;
            CBUFFER_START(UnityPerMaterial)
            float4 _Top, _Low, _SunCol, _CloudCol, _SunDir; float _Cover, _Night, _Day;
            CBUFFER_END
            struct V { float4 pos : SV_POSITION; float3 d : TEXCOORD0; };
            V vert(float4 v : POSITION) { V o; o.pos = TransformObjectToHClip(v.xyz); o.d = v.xyz; return o; }
            float hash(float2 p) { p = frac(p * float2(0.1031, 0.1030)); p += dot(p, p.yx + 33.33); return frac((p.x + p.y) * p.x); }
            float noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(hash(i), hash(i + float2(1,0)), f.x), lerp(hash(i + float2(0,1)), hash(i + 1), f.x), f.y);
            }
            float fbm(float2 p) { float v = 0, a = 0.5; for (int k = 0; k < 5; k++) { v += a * noise(p); p = p * 2.03 + 17.1; a *= 0.5; } return v; }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.d);
                float y = max(d.y, 0);
                float3 col = lerp(_Low.rgb, _Top.rgb, pow(saturate(y * 1.25), 0.55));
                #ifndef APEX_PLAIN
                // Only the upper hemisphere, excluding the photographed horizon.
                float3 photo = SAMPLE_TEXTURECUBE_LOD(_SkyPhoto, sampler_SkyPhoto, d, 0).rgb;
                photo = min(photo, 1.6);
                col = lerp(col, photo, smoothstep(0.10, 0.38, y) * _ApexAir.w * 0.46);
                #endif
                float s = saturate(dot(d, _SunDir.xyz));
                col += _SunCol.rgb * (smoothstep(0.99989, 0.99998, s) * 11 + pow(s, 720) * 1.1 + pow(s, 60) * 0.25 + pow(s, 6) * 0.12);
                if (_Night > 0.01)
                {
                    float2 g = d.xz / (1 + y) * 190;
                    col += step(0.993, hash(floor(g))) * saturate(1 - length(frac(g) - 0.5) * 3) * _Night * y;
                }
                if (d.y > 0.02)
                {
                    float3 eye = GetCameraPositionWS();
                    float2 plane = eye.xz + d.xz * max(70, 520 - eye.y) / max(d.y, 0.035) - _ApexAir.xy;
                    float2 p = plane / 235;
                    float sheet = SAMPLE_TEXTURE2D_LOD(_ApexNoise, sampler_ApexNoise, plane / 2350, 0).r;
                    float c = fbm(p);
                    #ifdef APEX_PLAIN
                    float c2 = c;
                    #else
                    float c2 = fbm(p + _SunDir.xz * 0.16);
                    #endif
                    float cover = smoothstep(1 - _Cover - 0.12, 1 - _Cover + 0.22, lerp(c, sheet, 0.52));
                    float2 highUV = d.xz / (0.17 + y) * float2(0.26, 0.075) - _ApexAir.yx / 7400;
                    float cirrus = smoothstep(0.53, 0.77, SAMPLE_TEXTURE2D_LOD(_ApexNoise, sampler_ApexNoise, highUV, 0).r);
                    col = lerp(col, _CloudCol.rgb, cirrus * 0.26 * _Day * smoothstep(0.04, 0.34, y));
                    float shade = saturate(0.62 + (c - c2) * 2.6);          // lit edge toward the sun
                    float3 cloud = lerp(lerp(_Low.rgb, _Top.rgb, 0.45) * 0.75, _CloudCol.rgb, shade);
                    // Forward scattering through thin cloud near the sun.
                    float rim = (1 - cover) * s * s * s * s;
                    cloud += _SunCol.rgb * rim * (0.35 + 0.85 * shade);
                    col = lerp(col, cloud, cover * 0.92 * smoothstep(0.02, 0.2, d.y));
                }
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
