using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public enum Tier { Lite, Low, Mid, High }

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
    UniversalRenderPipelineAsset urp;
    float windowTime, warmup;
    int windowFrames;

    static readonly float[] RenderScale = { 0.6f, 0.75f, 0.9f, 1f };
    static readonly float[] ShadowDist  = { 0f, 0f, 40f, 80f };
    static readonly float[] FarClip     = { 220f, 320f, 500f, 800f };
    public static readonly float[] DecorShare = { 0.35f, 0.6f, 0.85f, 1f };
    static readonly int[]   TargetFps   = { 30, 30, 60, 60 };

    public static Tier Detect()
    {
        int ram = SystemInfo.systemMemorySize;   // MB; a "3 GB" phone reports ~2700-2900
        Tier t = ram < 2600 ? Tier.Lite : ram < 3800 ? Tier.Low : ram < 6000 ? Tier.Mid : Tier.High;
        // Few CPU cores or an old GPU: cap at Low no matter how much RAM.
        if (SystemInfo.processorCount <= 4 || SystemInfo.graphicsShaderLevel < 45) t = (Tier)Mathf.Min((int)t, (int)Tier.Low);
        return t;
    }

    public void Init()
    {
        // Work on a copy so play-testing in the Editor never rewrites the project's URP asset.
        urp = Instantiate((UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline);
        QualitySettings.renderPipeline = urp;
        QualitySettings.vSyncCount = 0;

        Tier detected = Detect();
        int cap = PlayerPrefs.GetInt(CapKey, (int)Tier.High);
        Apply((Tier)Mathf.Min((int)detected, cap));
        Debug.Log($"[Tiers] RAM {SystemInfo.systemMemorySize}MB, cores {SystemInfo.processorCount}, GPU {SystemInfo.graphicsDeviceName} -> {Current}");
    }

    public void Apply(Tier t)
    {
        Current = t;
        int i = (int)t;
        urp.renderScale = RenderScale[i];
        urp.shadowDistance = Mathf.Max(ShadowDist[i], 1f);
        urp.msaaSampleCount = t == Tier.High ? 2 : 1;
        urp.supportsHDR = t >= Tier.Mid;
        sun.shadows = t switch { Tier.High => LightShadows.Soft, Tier.Mid => LightShadows.Hard, _ => LightShadows.None };
        cam.farClipPlane = FarClip[i];
        BlobShadow.On = t <= Tier.Low;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = t >= Tier.Mid;
        RenderSettings.fogStartDistance = FarClip[i] * 0.45f; // Weather scales these when it is foggy/rainy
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
        float dt = Time.unscaledDeltaTime;
        if (warmup > 0f) { warmup -= dt; return; }
        if (dt > 0.25f) return; // one-off hitches (loading, other apps) aren't a reason to lower quality
        windowTime += dt;
        windowFrames++;
        if (windowTime < 3f) return;

        Fps = windowFrames / windowTime;
        windowTime = 0f; windowFrames = 0;
        if (Auto && !Pinned && Current > Tier.Lite && Fps < TargetFps[(int)Current] * 0.8f)
        {
            Tier lower = Current - 1;
            PlayerPrefs.SetInt(CapKey, (int)lower); // start there next launch too
            Apply(lower);
            Debug.Log($"[Tiers] Low FPS ({Fps:0}), dropped to {lower}");
        }
    }
}
