using UnityEngine;

// 20-minute day: moves the sun, blends sky / fog / ambient colours, and turns on the city's
// window and street-lamp glow at night (one shared emissive material, so it costs nothing per building).
public class DayNight : MonoBehaviour
{
    public Light sun;
    public Material water;
    public Camera cam;
    public Material[] facades;         // buildings: windows lit through their emission map
    public Light headlight;            // player car (a new one per car)
    public bool headlights = true;     // off on Lite
    public Material glow;              // emissive material used for windows, lamp heads, headlights
    public float dayLengthSec = 1200f;
    [Range(0, 1)] public float time = 0.62f; // 0 midnight, 0.25 sunrise, 0.5 noon, 0.75 sunset

    public float Darkness { get; private set; } // 0 day .. 1 night
    public float WeatherDim = 1f;              // set by Weather: clouds darken the day

    static readonly Color NightLow = new(0.07f, 0.1f, 0.2f), DayLow = new(0.62f, 0.77f, 0.9f), DawnLow = new(1f, 0.56f, 0.32f);
    static readonly Color NightTop = new(0.02f, 0.035f, 0.1f), DayTop = new(0.1f, 0.3f, 0.68f), DawnTop = new(0.2f, 0.24f, 0.48f);
    static readonly Color GlowColor = new(1f, 0.78f, 0.45f);

    void Update()
    {
        time = (time + Time.deltaTime / dayLengthSec) % 1f;
        float elev = Mathf.Sin((time - 0.25f) * Mathf.PI * 2f);        // -1..1, sun height
        float day = Mathf.Clamp01(elev * 4f + 0.5f);                    // 0 night .. 1 day, quick twilight
        float golden = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.18f, 0f, elev))
                     * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.48f, elev)));
        Darkness = 1f - day;

        // Sun (or moon when the sun is down: same light, dim and blue, from above)
        float angle = Mathf.Lerp(8f, 60f, Mathf.Abs(elev));
        sun.transform.rotation = Quaternion.Euler(angle, time * 360f - 90f, 0f);
        sun.intensity = Mathf.Lerp(0.6f, 1.35f, day) * WeatherDim;
        sun.color = Color.Lerp(new Color(0.55f, 0.65f, 1f), Color.Lerp(new Color(1f, 0.96f, 0.88f), new Color(1f, 0.65f, 0.4f), golden), day);

        // Horizon and zenith colours feed the sky, the fog (so far hills melt into the sky), the water and the ambient light
        float grey = Mathf.Clamp01((1f - WeatherDim) * 2.2f);
        Color low = Color.Lerp(Color.Lerp(NightLow, DayLow, day), DawnLow, golden * 0.75f), top = Color.Lerp(Color.Lerp(NightTop, DayTop, day), DawnTop, golden * 0.7f);
        Color cloudy = new Color(0.5f, 0.55f, 0.6f) * Mathf.Lerp(0.12f, 1f, day);
        low = Color.Lerp(low, cloudy, grey * 0.85f); top = Color.Lerp(top, cloudy * 0.8f, grey * 0.85f);
        cam.backgroundColor = low;
        RenderSettings.fogColor = low;
        var sky = RenderSettings.skybox;
        sky.SetColor("_Low", low); sky.SetColor("_Top", top);
        sky.SetColor("_SunCol", sun.color * (day * (1f - grey))); sky.SetVector("_SunDir", -sun.transform.forward);
        sky.SetColor("_CloudCol", Color.Lerp(new Color(0.1f, 0.12f, 0.2f), Color.Lerp(Color.white, new Color(1f, 0.7f, 0.5f), golden), day) * Mathf.Lerp(1f, 0.6f, grey));
        sky.SetFloat("_Cover", Mathf.Lerp(0.46f, 0.85f, grey)); sky.SetFloat("_Night", Mathf.Clamp01(Darkness * 1.6f - 0.6f) * (1f - grey));
        water.SetColor("_SkyLow", low); water.SetColor("_SkyTop", top);
        foreach (var l in Level.LakeMats) { l.SetColor("_SkyLow", low); l.SetColor("_SkyTop", top); }
        RenderSettings.reflectionIntensity = Mathf.Lerp(0.06f, 1f, day) * WeatherDim;
        RenderSettings.ambientSkyColor = Color.Lerp(top, low, 0.6f) * Mathf.Lerp(1.9f, 1.15f, day);
        RenderSettings.ambientEquatorColor = Color.Lerp(low, new Color(0.5f, 0.5f, 0.45f) * Mathf.Lerp(0.2f, 1f, day), 0.5f) * Mathf.Lerp(1.4f, 0.95f, day);
        RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.05f, 0.05f, 0.08f), new Color(0.24f, 0.23f, 0.18f), day);

        Shader.SetGlobalFloat("_ApexNight", Mathf.Clamp01(Darkness * 1.4f - 0.2f));
        float night = Mathf.Clamp01(Darkness * 1.4f - 0.2f);
        foreach (var f in facades) f.SetColor("_EmissionColor", Color.white * (night * 1.3f));
        float beam = Mathf.Max(night, grey * 0.7f);
        if (headlight) { headlight.enabled = headlights && beam > 0.05f; headlight.intensity = 60f * beam; }
        if (glow) glow.SetColor("_EmissionColor", GlowColor * Mathf.Lerp(0f, 1.5f, Mathf.Clamp01(Darkness * 1.4f - 0.2f)));
    }
}
