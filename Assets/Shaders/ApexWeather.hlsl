// Shared by ground, road and plants. All values are set by Weather.cs.
#ifndef APEX_WEATHER
#define APEX_WEATHER
float4 _ApexWind;   // xy = direction (x, z), z = strength 0..1.5, w = distance the gusts have travelled
float4 _ApexCar;    // player position, w = speed 0..1
float _ApexWet;     // 0 dry .. 1 soaked
float _ApexPuddle;  // 0 none .. 1 full puddles (fill and dry slower than the film)
float _ApexRain;    // falling now
TEXTURE2D(_ApexNoise); SAMPLER(sampler_ApexNoise); // tiling, smooth; Weather.PuddleAt reads the same picture for the tyres

float4 _ApexAir; // advected cloud offset (xz), mist density, daylight
half ApexCloudLight(float3 w, float3 sunDir)
{
    #ifdef APEX_PLAIN
    return 1;
    #else
    float2 cloud = w.xz + sunDir.xz * max(0, 520 - w.y) / max(0.22, sunDir.y);
    half density = SAMPLE_TEXTURE2D_LOD(_ApexNoise, sampler_ApexNoise, (cloud - _ApexAir.xy) / 2350, 0).r;
    return 1 - 0.36 * _ApexAir.w * smoothstep(0.48, 0.72, density);
    #endif
}

half3 ApexHaze(half3 c, float fog, float3 w) // MixFog with the sun's glow in it
{
    float3 d = normalize(w - GetCameraPositionWS()); Light s = GetMainLight(); float a = saturate(dot(d, s.direction));
    half3 haze = unity_FogColor.rgb + s.color * (pow(a, 8) * 0.22 + pow(a, 60) * 0.25) * (1 - 0.8 * _ApexWet);
    float visibility = ComputeFogIntensity(fog);
    #ifndef APEX_PLAIN
    float3 eye = GetCameraPositionWS();
    float valley = exp2(-max(0, w.y * 0.7 + eye.y * 0.3) / 82);
    float path = max(0, length(w - eye) - 45);
    float air = exp2(-path * (0.00022 + 0.0017 * _ApexAir.z * valley));
    visibility *= air;
    #endif
    return lerp(haze, c, visibility);
}

float ApexPuddle(float2 p) // same formula as Weather.PuddleAt
{
    float n = SAMPLE_TEXTURE2D_LOD(_ApexNoise, sampler_ApexNoise, p / 48, 0).r * 0.7 + SAMPLE_TEXTURE2D_LOD(_ApexNoise, sampler_ApexNoise, p / 11, 0).r * 0.3;
    return smoothstep(0.80 - 0.27 * _ApexPuddle, 0.88 - 0.27 * _ApexPuddle, n) * saturate(_ApexPuddle * 3);
}

float2 ApexRings(float2 p) // slopes of rain-drop rings on water
{
    float2 sum = 0;
    for (int k = 0; k < 2; k++)
    {
        float2 q = p * (2.1 + k * 0.9) + k * 17.3, id = floor(q), f = frac(q) - 0.5;
        float h = frac(sin(dot(id, float2(12.9898, 78.233))) * 43758.5453), t = frac(_Time.y * 1.3 + h);
        f += (frac(h * float2(17.1, 31.7)) - 0.5) * 0.45; float d = length(f), off = d - t * 0.42;
        sum += f / max(d, 0.02) * sin(off * 60) * smoothstep(0.09, 0, abs(off)) * (1 - t);
    }
    return sum * _ApexRain;
}

// One wind for everything: gusts are patches of noise that travel over the land, so a field moves in waves
float3 ApexSway(float3 w, float amount)
{
    float gust = SAMPLE_TEXTURE2D_LOD(_ApexNoise, sampler_ApexNoise, (w.xz - _ApexWind.xy * _ApexWind.w) / 85, 0).r, t = _Time.y, s = _ApexWind.z;
    float lean = s * (0.25 + gust * gust * 1.9) + sin(t * (1.1 + s) + w.x * 0.09 + w.z * 0.07) * (0.08 + 0.16 * s);
    lean /= 1 + max(lean, 0) * 0.35; // storms bend plants, they do not fold them flat
    float flutter = sin(t * (5 + 4 * s) + w.x * 2.3 + w.z * 1.9 + w.y * 1.7) * (0.03 + 0.09 * s * gust);
    w.xz += (_ApexWind.xy * lean * 0.5 + float2(-_ApexWind.y, _ApexWind.x) * flutter) * amount;
    w.y -= lean * lean * 0.08 * amount; w.y += flutter * 0.35 * amount;
    float2 away = w.xz - _ApexCar.xz; float d = length(away), push = saturate(1.25 - d / 2.4) * step(abs(w.y - _ApexCar.y), 1.6); // the car parts the grass
    w.xz += away / max(d, 0.1) * push * amount * 0.7; w.y -= push * amount * 0.45;
    return w;
}
#endif
