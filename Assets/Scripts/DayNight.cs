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
    public Light farBeam;              // long narrow beam, High and Ultra only
    public bool farBeams;
    public bool headlights = true;     // off on Lite
    public Material glow;              // emissive material used for windows, lamp heads, headlights
    public float dayLengthSec = 1200f;
    [Range(0, 1)] public float time = 0.62f; // 0 midnight, 0.25 sunrise, 0.5 noon, 0.75 sunset

    public float Darkness { get; private set; } // 0 day .. 1 night
    public float WeatherDim = 1f;              // set by Weather: clouds darken the day

    static readonly Color NightLow = new(0.07f, 0.1f, 0.2f), DayLow = new(0.62f, 0.77f, 0.9f), DawnLow = new(1f, 0.56f, 0.32f);
    static readonly Color NightTop = new(0.02f, 0.035f, 0.1f), DayTop = new(0.1f, 0.3f, 0.68f), DawnTop = new(0.2f, 0.24f, 0.48f);
    static readonly Color GlowColor = new(1f, 0.78f, 0.45f);

    Vector2 drift;
    UnityEngine.Rendering.Universal.ColorAdjustments grade;
    UnityEngine.Rendering.Universal.Bloom bloom;
    UnityEngine.Rendering.Universal.Vignette vignette;
    public void BindProfile(UnityEngine.Rendering.VolumeProfile profile)
    {
        profile.TryGet(out grade);
        profile.TryGet(out bloom);
        profile.TryGet(out vignette);
    }

    void Update()
    {
        time = (time + Time.deltaTime / dayLengthSec) % 1f;
        float elev = Mathf.Sin((time - 0.25f) * Mathf.PI * 2f);        // -1..1, sun height
        float day = Mathf.Clamp01(elev * 4f + 0.5f);                    // 0 night .. 1 day, quick twilight
        float golden = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.18f, 0f, elev))
                     * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.48f, elev)));
        Darkness = 1f - day;

        // Sun (or moon when the sun is down: same light, dim and blue, from above)
        float angle = Mathf.Lerp(3.5f, 66f, Mathf.Abs(elev));
        sun.transform.rotation = Quaternion.Euler(angle, time * 360f - 90f, 0f);
        sun.intensity = Mathf.Lerp(0.6f, 1.35f, day) * WeatherDim;
        sun.color = Color.Lerp(new Color(0.55f, 0.65f, 1f), Color.Lerp(new Color(1f, 0.96f, 0.88f), new Color(1f, 0.65f, 0.4f), golden), day);

        // Horizon and zenith colours feed the sky, the fog (so far hills melt into the sky), the water and the ambient light
        float grey = Mathf.Clamp01((1f - WeatherDim) * 2.2f);
        Color low = Color.Lerp(Color.Lerp(NightLow, DayLow, day), DawnLow, golden * 0.75f), top = Color.Lerp(Color.Lerp(NightTop, DayTop, day), DawnTop, golden * 0.7f);
        Color cloudy = new Color(0.5f, 0.55f, 0.6f) * Mathf.Lerp(0.12f, 1f, day);
        low = Color.Lerp(low, cloudy, grey * 0.85f); top = Color.Lerp(top, cloudy * 0.8f, grey * 0.85f);
        // The compressed map runs north to south along +Z. Moisture builds
        // on the western side of the Southern Alps and settles in low valleys.
        Vector3 eye = cam.transform.position;
        float south = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3700f, 5350f, eye.z));
        float west = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-180f, 950f, eye.x)) * south;
        float alpine = south * Mathf.InverseLerp(45f, 210f, eye.y);
        float morning = golden * (time < 0.5f ? 1f : 0.38f);
        float mist = Mathf.Clamp01(0.09f + 0.30f * west + 0.4f * morning + 0.42f * grey);
        low = Color.Lerp(low, new Color(0.64f, 0.78f, 0.85f), day * west * 0.22f);
        top = Color.Lerp(top, new Color(0.07f, 0.19f, 0.42f), alpine * day * (1f - grey) * 0.45f);
        drift += new Vector2(Weather.Wind.x, Weather.Wind.z) * (Time.deltaTime * 14f);
        Shader.SetGlobalVector("_ApexAir", new Vector4(drift.x, drift.y, mist, day * (1f - grey)));
        if (grade)
        {
            grade.postExposure.Override(0.18f + grey * 0.2f - 0.18f * alpine + Darkness * 0.55f);
            grade.saturation.Override(3f - grey * 10f - Darkness * 6f);
            grade.contrast.Override(7f - grey * 4f);
        }
        if (bloom)
        {
            bloom.intensity.Override(0.23f + 0.18f * Darkness + 0.10f * golden);
            bloom.threshold.Override(Mathf.Lerp(0.85f, 1.18f, day));
        }
        if (vignette) vignette.intensity.Override(0.13f + 0.04f * Darkness);
        cam.backgroundColor = low;
        RenderSettings.fogColor = low;
        var sky = RenderSettings.skybox;
        sky.SetFloat("_Day", day);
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

        float twilight = golden * 0.38f + grey * 0.34f;
        float night = Mathf.Max(Mathf.Clamp01(Darkness * 1.4f - 0.2f), twilight);
        Shader.SetGlobalFloat("_ApexNight", night);
        for (int i = 0; i < facades.Length; i++)
        {
            float occupied = i == 11 ? 0.09f + night * 1.15f : night * (0.74f + (i % 4) * 0.16f);
            facades[i].SetColor("_EmissionColor", Color.white * occupied);
        }
        float beam = Mathf.Max(night, grey * 0.7f);
        if (headlight) { headlight.enabled = headlights && beam > 0.05f; headlight.intensity = 260f * beam; }
        if (farBeam) { farBeam.enabled = headlights && farBeams && beam > 0.05f; farBeam.intensity = 9000f * beam; }
        if (glow) glow.SetColor("_EmissionColor", GlowColor * (1.5f * night));
    }
}
