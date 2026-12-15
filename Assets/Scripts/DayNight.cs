using UnityEngine;

// 20-minute day: moves the sun, blends sky / fog / ambient colours, and turns on the city's
// window and street-lamp glow at night (one shared emissive material, so it costs nothing per building).
public class DayNight : MonoBehaviour
{
    public Light sun;
    public Camera cam;
    public Material[] facades;         // buildings: windows lit through their emission map
    public Light headlight;            // player car (a new one per car)
    public bool headlights = true;     // off on Lite
    public Material glow;              // emissive material used for windows, lamp heads, headlights
    public float dayLengthSec = 1200f;
    [Range(0, 1)] public float time = 0.62f; // 0 midnight, 0.25 sunrise, 0.5 noon, 0.75 sunset

    public float Darkness { get; private set; } // 0 day .. 1 night
    public float WeatherDim = 1f;              // set by Weather: clouds darken the day

    static readonly Color NightSky = new(0.04f, 0.06f, 0.14f), DawnSky = new(0.95f, 0.62f, 0.45f), DaySky = new(0.62f, 0.80f, 0.95f);
    static readonly Color GlowColor = new(1f, 0.78f, 0.45f);

    void Update()
    {
        time = (time + Time.deltaTime / dayLengthSec) % 1f;
        float elev = Mathf.Sin((time - 0.25f) * Mathf.PI * 2f);        // -1..1, sun height
        float day = Mathf.Clamp01(elev * 3f + 0.3f);                    // 0 night .. 1 day, quick twilight
        float golden = Mathf.Clamp01(1f - Mathf.Abs(elev) * 3.5f) * (elev > -0.15f ? 1f : 0f);
        Darkness = 1f - day;

        // Sun (or moon when the sun is down: same light, dim and blue, from above)
        float angle = Mathf.Lerp(8f, 60f, Mathf.Abs(elev));
        sun.transform.rotation = Quaternion.Euler(angle, time * 360f - 90f, 0f);
        sun.intensity = Mathf.Lerp(0.3f, 1.25f, day) * WeatherDim;
        sun.color = Color.Lerp(new Color(0.55f, 0.65f, 1f), Color.Lerp(new Color(1f, 0.96f, 0.88f), new Color(1f, 0.65f, 0.4f), golden), day);

        Color sky = Color.Lerp(Color.Lerp(NightSky, DaySky, day), DawnSky, golden * 0.6f) * Mathf.Lerp(1f, WeatherDim, 0.6f);
        cam.backgroundColor = sky;
        RenderSettings.fogColor = sky;
        RenderSettings.ambientSkyColor = sky;
        RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.16f, 0.18f, 0.28f), new Color(0.55f, 0.6f, 0.6f), day) * WeatherDim;
        RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.1f, 0.1f, 0.14f), new Color(0.3f, 0.3f, 0.25f), day);

        float night = Mathf.Clamp01(Darkness * 1.4f - 0.2f);
        foreach (var f in facades) f.SetColor("_EmissionColor", Color.white * night);
        if (headlight) { headlight.enabled = headlights && night > 0.05f; headlight.intensity = 60f * night; }
        if (glow) glow.SetColor("_EmissionColor", GlowColor * Mathf.Lerp(0f, 1.5f, Mathf.Clamp01(Darkness * 1.4f - 0.2f)));
    }
}
