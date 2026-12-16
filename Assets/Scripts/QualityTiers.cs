using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public enum Tier { Lite, Low, Mid, High, Ultra } // Ultra = PC-style: reflections, corner shading, long soft shadows

// Picks a quality tier from the phone's RAM / CPU / GPU, applies it, and drops a tier
// (and remembers that) if the game can't hold its frame-rate target.
public class TierManager : MonoBehaviour
{
    public Camera cam;
    public Light sun;
    public System.Action<Tier> Changed;      // scenery streamer listens: draw radius + density per tier

    public Tier Current { get; private set; }
    public static bool Pinned; // autotest: keep the tier fixed and don't save a cap
    public float FogStart { get; private set; }
    public float FogEnd { get; private set; }
    public bool Auto { get; private set; } = true;
    public float Fps { get; private set; }

    const string CapKey = "tierCap";
    UniversalRenderPipelineAsset urp, mobile, pc, source;
    float windowTime, warmup;
    int windowFrames, slowWindows, fastWindows;
    float baseScale;
    readonly float[] frameTimes = new float[512];
    public float P95Milliseconds { get; private set; }

    static readonly float[] RenderScale = { 0.6f, 0.75f, 0.9f, 1f, 1f };
    static readonly float[] ShadowDist  = { 0f, 0f, 60f, 130f, 260f };
    static readonly float[] FarClip     = { 900f, 1400f, 2600f, 4500f, 6500f };
    public static readonly float[] DecorShare = { 0.35f, 0.6f, 0.85f, 1f, 1f };
    static readonly int[]   TargetFps   = { 30, 30, 60, 60, 60 };

    public static Tier Detect()
    {
        int ram = SystemInfo.systemMemorySize;   // MB; a "3 GB" phone reports ~2700-2900
        Tier t = ram < 2600 ? Tier.Lite : ram < 3800 ? Tier.Low : ram < 6000 ? Tier.Mid : ram < 10500 || !SystemInfo.supportsComputeShaders ? Tier.High : Tier.Ultra; // 12 GB flagships and PCs
        // Few CPU cores or an old GPU: cap at Low no matter how much RAM.
        if (SystemInfo.processorCount <= 4 || SystemInfo.graphicsShaderLevel < 45) t = (Tier)Mathf.Min((int)t, (int)Tier.Low);
        return t;
    }

    public void Init()
    {
        // Work on a copy so play-testing in the Editor never rewrites the project's URP asset.
        // The level picks the pipeline, not the platform: a phone and a laptop on High look the same.
        mobile = (UniversalRenderPipelineAsset)QualitySettings.GetRenderPipelineAssetAt(0); pc = (UniversalRenderPipelineAsset)QualitySettings.GetRenderPipelineAssetAt(1);
        QualitySettings.vSyncCount = 0;

        Tier detected = Detect();
        int cap = PlayerPrefs.GetInt(CapKey, (int)Tier.Ultra);
        Apply((Tier)Mathf.Min((int)detected, cap));
        Debug.Log($"[Tiers] RAM {SystemInfo.systemMemorySize}MB, cores {SystemInfo.processorCount}, GPU {SystemInfo.graphicsDeviceName} -> {Current}");
    }

    public void Apply(Tier t)
    {
        Current = t;
        int i = (int)t;
        var want = t == Tier.Ultra ? pc : mobile;
        if (want != source) { var old = urp; source = want; urp = Instantiate(want); QualitySettings.renderPipeline = urp; if (old) Destroy(old); }
        urp.shadowCascadeCount = t == Tier.Ultra ? 4 : t == Tier.High ? 2 : 1;
        urp.mainLightShadowmapResolution = t == Tier.Ultra ? 4096 : t == Tier.High ? 2048 : 1024;
        QualitySettings.anisotropicFiltering = t >= Tier.High ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable;
        baseScale = RenderScale[i];
        urp.renderScale = baseScale;
        slowWindows = fastWindows = 0;
        urp.shadowDistance = Mathf.Max(ShadowDist[i], 1f);
        urp.msaaSampleCount = t == Tier.Ultra ? 4 : t == Tier.High ? 2 : 1;
        urp.supportsHDR = t >= Tier.Mid;
        sun.shadows = t switch { Tier.High or Tier.Ultra => LightShadows.Soft, Tier.Mid => LightShadows.Hard, _ => LightShadows.None };
        cam.farClipPlane = FarClip[i];
        var cull = new float[32]; cull[Landmarks.PropsLayer] = new[] { 110f, 180f, 350f, 700f, 1100f }[i]; // rails, signs, umbrellas
        cam.layerCullDistances = cull;
        BlobShadow.On = t <= Tier.Low;
        var cameraData = cam.GetUniversalAdditionalCameraData();
        cameraData.renderPostProcessing = t >= Tier.Mid;
        cameraData.antialiasing = t == Tier.Ultra ? AntialiasingMode.SubpixelMorphologicalAntiAliasing :
            t == Tier.Mid ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None;
        cameraData.antialiasingQuality = AntialiasingQuality.High;
        QualitySettings.lodBias = new[] { 0.6f, 0.8f, 1.2f, 2f, 3f }[i];
        TreeField.Distance = new[] { 180f, 350f, 800f, 1800f, 3000f }[i];
        foreach (var land in Island.Parts)
        {
            land.heightmapPixelError = new[] { 18f, 11f, 6f, 4f, 2.5f }[i];
            land.treeDistance = 0f; // TreeField draws them
            land.detailObjectDistance = new[] { 0f, 25f, 60f, 110f, 170f }[i];     // grass
            land.detailObjectDensity = new[] { 0f, 0.4f, 0.7f, 1f, 1f }[i];
            land.shadowCastingMode = t >= Tier.High ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }
        if (t <= Tier.Low) Shader.EnableKeyword("APEX_PLAIN"); else Shader.DisableKeyword("APEX_PLAIN");
        if (t >= Tier.High) Shader.EnableKeyword("APEX_FINE"); else Shader.DisableKeyword("APEX_FINE"); // bumps on every ground type, rain rings
        if (t == Tier.Ultra) Shader.EnableKeyword("APEX_ULTRA"); else Shader.DisableKeyword("APEX_ULTRA"); // mirror reflections in the water
        QualitySettings.globalTextureMipmapLimit = t == Tier.Lite ? 2 : t <= Tier.Mid ? 1 : 0; // each step halves the textures: a quarter of the memory
        // ground: fewer texture reads on cheap phones
        RenderSettings.fogStartDistance = FarClip[i] * 0.08f; // Weather scales these when it is foggy/rainy
        RenderSettings.fogEndDistance = FarClip[i] * 0.95f;
        FogStart = RenderSettings.fogStartDistance;
        FogEnd = RenderSettings.fogEndDistance;
        Application.targetFrameRate = TargetFps[i];

        Changed?.Invoke(t);

        windowTime = 0f; windowFrames = 0; warmup = 3f;
    }

    // From the menu: a fixed tier, or null for automatic (also forgets any earlier auto-downgrade).
    public void SetManual(Tier? t)
    {
        Auto = t == null;
        if (Auto) PlayerPrefs.DeleteKey(CapKey);
        Apply(t ?? Detect());
    }

    void Update()
    {
        if (Time.timeScale == 0f || !Application.isFocused) return;
        float dt = Time.unscaledDeltaTime;
        if (warmup > 0f) { warmup -= dt; return; }
        if (dt > 0.25f) return; // one-off hitches (loading, other apps) aren't a reason to lower quality
        windowTime += dt;
        frameTimes[windowFrames % frameTimes.Length] = dt;
        windowFrames++;
        if (windowTime < 3f) return;

        Fps = windowFrames / windowTime;
        int samples = Mathf.Min(windowFrames, frameTimes.Length);
        System.Array.Sort(frameTimes, 0, samples);
        P95Milliseconds = 1000f * frameTimes[Mathf.CeilToInt(samples * 0.95f) - 1];
        windowTime = 0f; windowFrames = 0;
        if (!Auto || Pinned) return;
        float target = TargetFps[(int)Current];
        bool slow = Fps < target * 0.85f || P95Milliseconds > 1600f / target;
        slowWindows = slow ? slowWindows + 1 : 0;
        fastWindows = Fps >= target * 0.96f && P95Milliseconds < 1200f / target ? fastWindows + 1 : 0;
        // Try a reversible resolution reduction before rebuilding scenery.
        if (fastWindows >= 5 && urp.renderScale < baseScale)
        {
            urp.renderScale = baseScale;
            fastWindows = 0;
        }
        if (slowWindows < 2) return;
        slowWindows = 0;
        if (urp.renderScale >= baseScale && Current > Tier.Lite)
        {
            urp.renderScale = baseScale - 0.08f;
            return;
        }
        if (Current > Tier.Lite && Fps < target * 0.85f)
        {
            Tier lower = Current - 1;
            PlayerPrefs.SetInt(CapKey, (int)lower); // start there next launch too
            Apply(lower);
            Debug.Log($"[Tiers] Low FPS ({Fps:0}), dropped to {lower}");
        }
    }
}
