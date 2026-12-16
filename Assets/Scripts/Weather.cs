using UnityEngine;

// Clear -> rain -> clear -> fog, a few minutes each. Drives one shared state that everything reads:
// wind (plants, rain, steam), wetness and puddles (ground, road, tyres) and the light. The shaders get it through
// ApexWeather.hlsl, the tyres through Wet and PuddleAt.
public class Weather : MonoBehaviour
{
    public enum Kind { Clear, Rain, Fog }

    public Camera cam;
    public DayNight dayNight;
    public Material rainMat;
    public static float Wet { get; private set; }     // film of water on the ground, 0..1
    public static float Puddles { get; private set; } // how full the hollows are, 0..1
    public static Vector3 Wind { get; private set; }  // direction * strength
    public Kind Current { get; private set; }

    ParticleSystem rain, splash;
    AudioSource sound;
    float timer = 240f, blend;         // blend 0 clear .. 1 full weather
    float baseFogStart, baseFogEnd, travelled;
    int maxDrops = 600, maxSplash;

    static readonly Kind[] Cycle = { Kind.Clear, Kind.Rain, Kind.Clear, Kind.Fog };
    static readonly float[] Duration = { 240f, 120f, 240f, 90f };
    int step;
    Kind active = Kind.Rain; // the weather fading in/out (stays set while it clears up)

    // ---- the shared noise picture: puddles, gusts, road wear ----
    const int N = 128;
    static float[] noise;

    static void MakeNoise()
    {
        noise = new float[N * N]; var rng = new System.Random(4);
        for (int cells = 8, amp = 8; cells <= 64; cells *= 2, amp /= 2) // smooth value noise that tiles
        {
            var g = new float[cells * cells]; for (int i = 0; i < g.Length; i++) g[i] = (float)rng.NextDouble();
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x * cells / (float)N, v = y * cells / (float)N; int a = (int)u, b = (int)v; u -= a; v -= b; u = u * u * (3f - 2f * u); v = v * v * (3f - 2f * v);
                    int a1 = (a + 1) % cells, b1 = (b + 1) % cells;
                    noise[y * N + x] += amp * Mathf.Lerp(Mathf.Lerp(g[b * cells + a], g[b * cells + a1], u), Mathf.Lerp(g[b1 * cells + a], g[b1 * cells + a1], u), v);
                }
        }
        float lo = Mathf.Min(noise), hi = Mathf.Max(noise); var px = new Color32[N * N];
        for (int i = 0; i < noise.Length; i++) { noise[i] = (noise[i] - lo) / (hi - lo); byte k = (byte)(noise[i] * 255f); px[i] = new Color32(k, k, k, 255); }
        var t = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontUnloadUnusedAsset }; // only shaders point at it, so the cleanup after a car change would delete it
        t.SetPixels32(px); t.Apply(true, true); Shader.SetGlobalTexture("_ApexNoise", t);
    }

    static float Noise(float u, float v)
    {
        u = Mathf.Repeat(u, 1f) * N - 0.5f; v = Mathf.Repeat(v, 1f) * N - 0.5f; int x = Mathf.FloorToInt(u), y = Mathf.FloorToInt(v); u -= x; v -= y;
        float P(int a, int b) => noise[((b + N) % N) * N + (a + N) % N];
        return Mathf.Lerp(Mathf.Lerp(P(x, y), P(x + 1, y), u), Mathf.Lerp(P(x, y + 1), P(x + 1, y + 1), u), v);
    }

    // Standing water here, 0..1 (same formula as ApexPuddle in the shaders, so the car feels the puddles you see)
    public static float PuddleAt(Vector3 p)
    {
        if (Puddles < 0.02f || noise == null) return 0f;
        float n = Noise(p.x / 48f, p.z / 48f) * 0.7f + Noise(p.x / 11f, p.z / 11f) * 0.3f, e = 0.27f * Puddles;
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.80f - e, 0.88f - e, n)) * Mathf.Clamp01(Puddles * 3f) * Wet;
    }

    void Awake() { Wet = Puddles = 0f; MakeNoise(); }

    void Start()
    {
        rain = Particles("Rain", rainMat, 3000);
        var main = rain.main;
        main.startLifetime = 0.9f; main.startSpeed = 26f;
        main.startSize3D = true; main.startSizeX = 0.013f; main.startSizeY = 0.8f; main.startSizeZ = 0.013f;
        main.startColor = new Color(0.8f, 0.85f, 0.95f, 0.42f);
        var shape = rain.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(44f, 44f, 4f); shape.rotation = new Vector3(90f, 0f, 0f); // emit downward
        var v = rain.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World;
        var r = rain.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.035f; r.lengthScale = 1f;
        var em = rain.emission; em.enabled = true; em.rateOverTime = 0f; rain.Play();

        // Little crowns where drops hit the ground around the car
        splash = Particles("Splashes", new Material(Resources.Load<Material>("SteamMat")) { mainTexture = Ring() }, 400);
        main = splash.main; main.startLifetime = 0.28f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.3f); main.startColor = new Color(0.85f, 0.9f, 1f, 0.5f);
        r = splash.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
        var grow = splash.sizeOverLifetime; grow.enabled = true; grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.2f, 1f, 1f));
        Fade(splash); splash.Play();

        // Rain and wind sound: filtered noise
        var rng = new System.Random(1); var d = new float[44100 * 3]; float low = 0f;
        for (int i = 0; i < d.Length; i++) { float w = (float)rng.NextDouble() * 2f - 1f; low += (w - low) * 0.25f; d[i] = low * 0.5f + w * 0.08f; }
        for (int i = 0; i < 4410; i++) d[i] = Mathf.Lerp(d[d.Length - 4410 + i], d[i], i / 4410f); // hide the loop point
        int loopSamples = d.Length - 4410;
        var loop = new float[loopSamples];
        System.Array.Copy(d, loop, loopSamples);
        var clip = AudioClip.Create("RainNoise", loopSamples, 1, 44100, false); clip.SetData(loop, 0);
        sound = gameObject.AddComponent<AudioSource>(); sound.clip = clip; sound.loop = true; sound.volume = 0f; sound.spatialBlend = 0f; sound.Play();
    }

    static Texture2D Ring()
    {
        const int s = 32; var t = new Texture2D(s, s, TextureFormat.RGBA32, true); var px = new Color[s * s];
        for (int i = 0; i < px.Length; i++) { float x = i % s / 15.5f - 1f, y = i / s / 15.5f - 1f, d = Mathf.Sqrt(x * x + y * y); px[i] = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - Mathf.Abs(d - 0.75f) * 6f)); }
        t.SetPixels(px); t.Apply(true, true); return t;
    }

    public static ParticleSystem Particles(string name, Material m, int max)
    {
        var ps = new GameObject(name).AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = max; main.playOnAwake = false;
        var em = ps.emission; em.enabled = false; var sh = ps.shape; sh.enabled = false;
        var r = ps.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.maxParticleSize = 2f;
        return ps;
    }

    public static void Fade(ParticleSystem ps)
    {
        var fade = ps.colorOverLifetime; fade.enabled = true; var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.6f, 0.3f), new GradientAlphaKey(0f, 1f) }); fade.color = g;
    }

    // Called by TierManager: drop count per tier.
    public void SetBudget(Tier t) { maxDrops = t switch { Tier.Lite => 150, Tier.Low => 400, Tier.Mid => 1100, _ => 2200 }; maxSplash = t switch { Tier.Lite => 0, Tier.Low => 0, Tier.Mid => 3, _ => 6 }; }

    // Remember the tier's fog distances (TierManager sets them) so weather can scale them.
    public void SetFogBase(float start, float end) { baseFogStart = start; baseFogEnd = end; }
    public float Blend => blend;

    public void Force(Kind k, bool instant = false)
    {
        step = System.Array.IndexOf(Cycle, k); Current = k; timer = Duration[step];
        if (k != Kind.Clear) active = k;
        if (instant) { blend = k == Kind.Clear ? 0f : 1f; Wet = Puddles = k == Kind.Rain ? 1f : 0f; }
    }

    void Update()
    {
        float dt = Time.deltaTime; timer -= dt;
        if (timer <= 0f) { step = (step + 1) % Cycle.Length; Current = Cycle[step]; timer = Duration[step]; }

        if (Current != Kind.Clear) active = Current;
        float target = Current == Kind.Clear ? 0f : 1f;
        blend = Mathf.MoveTowards(blend, target, dt / 12f); // weather rolls in over ~12 s
        float pour = active == Kind.Rain ? blend : 0f;

        // Ground gets wet in seconds, puddles take longer; both dry slowly after the rain, puddles last
        Wet = Mathf.MoveTowards(Wet, pour > 0.15f ? 1f : 0f, dt / (pour > 0.15f ? 14f : 70f));
        Puddles = Mathf.MoveTowards(Puddles, pour > 0.3f ? 1f : 0f, dt / (pour > 0.3f ? 45f : 60f));

        // Wind: slowly turning, gusty; strong in rain, nearly still in fog
        float turn = (Mathf.PerlinNoise(Time.time * 0.008f, 3f) - 0.5f) * 3f + 0.6f, power = Mathf.Lerp(0.38f, active == Kind.Rain ? 1.1f : 0.1f, blend) * (0.65f + 0.7f * Mathf.PerlinNoise(Time.time * 0.11f, 8f));
        var dir = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)); Wind = dir * power; travelled = (travelled + dt * (4f + 14f * power)) % 8500f; // 100 noise tiles, so the wrap is seamless along x
        Shader.SetGlobalVector("_ApexWind", new Vector4(dir.x, dir.z, power, travelled));
        Shader.SetGlobalFloat("_ApexWet", Wet); Shader.SetGlobalFloat("_ApexPuddle", Puddles); Shader.SetGlobalFloat("_ApexRain", pour);

        Vector3 look = cam.transform.forward; look.y = 0f; Vector3 move = Vector3.zero, ground = cam.transform.position + Vector3.down * 2f;
        var car = World.I ? World.I.Car : null;
        if (car) { move = car.Velocity; ground = car.transform.position; Shader.SetGlobalVector("_ApexCar", new Vector4(ground.x, ground.y, ground.z, Mathf.Clamp01(car.SpeedKmh / 100f))); }

        var emission = rain.emission; emission.rateOverTime = maxDrops / 0.9f * pour;
        if (pour > 0f)
        {
            rain.transform.position = cam.transform.position + look.normalized * 25f + Vector3.up * 11f + move * 0.45f - Wind * 4f; // meet the car where it will be
            var v = rain.velocityOverLifetime; v.x = Wind.x * 9f; v.y = 0f; v.z = Wind.z * 9f;
            var p = new ParticleSystem.EmitParams();
            for (int i = 0; i < maxSplash * pour; i++)
            {
                Vector3 at = ground + look.normalized * 7f + move * 0.15f + new Vector3(Random.Range(-11f, 11f), 3f, Random.Range(-11f, 11f));
                if (Physics.Raycast(at, Vector3.down, out var hit, 7f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) { p.position = hit.point + Vector3.up * 0.03f; splash.Emit(p, 1); }
            }
        }
        sound.volume = pour * 0.35f + power * 0.03f; sound.pitch = 0.8f + 0.25f * pour;

        dayNight.WeatherDim = Mathf.Lerp(1f, active == Kind.Fog ? 0.85f : 0.62f, blend);
        // Fog pulls the fog wall in to ~1/3 and starts it near the car; rain to ~1/2
        RenderSettings.fogStartDistance = baseFogStart * Mathf.Lerp(1f, active == Kind.Fog ? 0.1f : 0.3f, blend);
        RenderSettings.fogEndDistance = baseFogEnd * Mathf.Lerp(1f, active == Kind.Fog ? 0.2f : 0.5f, blend);
    }
}
