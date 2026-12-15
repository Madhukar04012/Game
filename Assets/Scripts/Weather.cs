using UnityEngine;

// Clear -> rain -> clear -> fog, a few minutes each. Rain = particles that follow the camera (count per tier),
// darker sky and wet roads (less grip). Fog pulls the fog in. Weather.Grip is read by the tyres.
public class Weather : MonoBehaviour
{
    public enum Kind { Clear, Rain, Fog }

    public Camera cam;
    public DayNight dayNight;
    public Material rainMat;
    public static float Grip = 1f;     // wet-road grip multiplier for asphalt
    public Kind Current { get; private set; }

    ParticleSystem rain;
    float timer = 240f, blend;         // blend 0 clear .. 1 full weather
    float baseFogStart, baseFogEnd;
    int maxDrops = 600;

    static readonly Kind[] Cycle = { Kind.Clear, Kind.Rain, Kind.Clear, Kind.Fog };
    static readonly float[] Duration = { 240f, 120f, 240f, 90f };
    int step;
    Kind active = Kind.Rain; // the weather fading in/out (stays set while it clears up)

    void Start()
    {
        var go = new GameObject("Rain");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 8f, 10f);
        rain = go.AddComponent<ParticleSystem>();
        rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = rain.main;
        main.startLifetime = 1.1f;
        main.startSpeed = 22f;
        main.startSize3D = true;
        main.startSizeX = 0.03f; main.startSizeY = 0.7f; main.startSizeZ = 0.03f;
        main.startColor = new Color(0.8f, 0.85f, 0.95f, 0.5f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 3000;
        var shape = rain.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(40f, 1f, 40f);
        shape.rotation = new Vector3(90f, 0f, 0f); // emit downward
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.04f;
        r.lengthScale = 1f;
        r.sharedMaterial = rainMat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        var emission = rain.emission;
        emission.rateOverTime = 0f;
        rain.Play();
    }

    // Called by TierManager: drop count per tier.
    public void SetBudget(Tier t) => maxDrops = t switch { Tier.Lite => 150, Tier.Low => 300, Tier.Mid => 800, _ => 1500 };

    // Remember the tier's fog distances (TierManager sets them) so weather can scale them.
    public void SetFogBase(float start, float end) { baseFogStart = start; baseFogEnd = end; }
    public float Blend => blend;

    public void Force(Kind k, bool instant = false)
    {
        step = System.Array.IndexOf(Cycle, k); Current = k; timer = Duration[step];
        if (k != Kind.Clear) active = k;
        if (instant) blend = k == Kind.Clear ? 0f : 1f;
    }

    void Update()
    {
        timer -= Time.deltaTime;
        if (timer <= 0f) { step = (step + 1) % Cycle.Length; Current = Cycle[step]; timer = Duration[step]; }

        if (Current != Kind.Clear) active = Current;
        float target = Current == Kind.Clear ? 0f : 1f;
        blend = Mathf.MoveTowards(blend, target, Time.deltaTime / 12f); // weather rolls in over ~12 s

        var emission = rain.emission;
        emission.rateOverTime = active == Kind.Rain ? maxDrops / 1.1f * blend : 0f;
        Grip = Mathf.Lerp(1f, 0.82f, active == Kind.Rain ? blend : 0f);
        dayNight.WeatherDim = Mathf.Lerp(1f, active == Kind.Fog ? 0.85f : 0.62f, blend);

        // Fog pulls the fog wall in to ~1/3 and starts it near the car; rain to ~3/4
        float endScale = Mathf.Lerp(1f, active == Kind.Fog ? 0.2f : 0.75f, blend);
        float startScale = Mathf.Lerp(1f, active == Kind.Fog ? 0.1f : 0.6f, blend);
        RenderSettings.fogStartDistance = baseFogStart * startScale;
        RenderSettings.fogEndDistance = baseFogEnd * endScale;
    }
}
