using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Menu: Apex Coast > Setup Project / Build Android APK.
// Command line: Unity.exe -batchmode -quit -projectPath . -buildTarget Android -executeMethod ApexBuild.BuildAndroid
public static class ApexBuild
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string MatPath = "Assets/Resources/BaseMat.mat";
    const string ApkPath = "Builds/ApexCoast.apk";

    [MenuItem("Apex Coast/Setup Project")]
    public static void Setup()
    {
        // One shared material in Resources, so its shader (URP Simple Lit: cheap on weak GPUs) ships in the build.
        Directory.CreateDirectory("Assets/Resources");
        if (!File.Exists(MatPath))
            AssetDatabase.CreateAsset(new Material(Shader.Find("Universal Render Pipeline/Simple Lit")), MatPath);

        MakeRenderAssets();
        if (!File.Exists("Assets/Resources/Island0.prefab") || !File.Exists("Assets/Resources/Island1.prefab")) IslandBaker.Bake();

        // Cars: one spec per car in the car-design catalogue (Assets/Cars/Models/cars.json);
        // without it, three primitive-bodied starter cars.
        Directory.CreateDirectory("Assets/Resources/Cars");
        if (!LinkCarModels())
        {
            MakeCar("1_KairoHatch", "Kairo Hatch", "D Street", CarSpec.Body.Hatch, new Color(0.95f, 0.75f, 0.1f),
                mass: 1000f, track: 0.75f, front: 1.15f, rear: -1.15f, drive: 6200f, top: 43f, rearShare: 0f, fGrip: 1.2f, rGrip: 1.2f, spring: 32000f, damp: 3600f);
            MakeCar("2_VexaCoupe", "Vexa Coupe", "C Sport", CarSpec.Body.Coupe, new Color(0.85f, 0.12f, 0.1f),
                mass: 1200f, track: 0.8f, front: 1.35f, rear: -1.3f, drive: 8500f, top: 52f, rearShare: 1f, fGrip: 1.15f, rGrip: 1.0f, spring: 38000f, damp: 4200f);
            MakeCar("3_Bronte69", "Bronte 69", "B Muscle", CarSpec.Body.Muscle, new Color(0.1f, 0.35f, 0.8f),
                mass: 1450f, track: 0.82f, front: 1.5f, rear: -1.4f, drive: 12500f, top: 58f, rearShare: 1f, fGrip: 1.1f, rGrip: 0.88f, spring: 44000f, damp: 5000f);
        }
        AssetDatabase.SaveAssets();

        // Empty scene; World.cs builds the level at startup. Fog is saved on so URP keeps its fog shader variants.
        if (!File.Exists(ScenePath))
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.skybox = null;
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

        PlayerSettings.companyName = "ApexCoastDev";
        PlayerSettings.productName = "Apex Coast";
        PlayerSettings.bundleVersion = "0.2.4";
        PlayerSettings.Android.bundleVersionCode = Mathf.Max(6, PlayerSettings.Android.bundleVersionCode);
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.apexcoastdev.apexcoast");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        // ARMv7 too: many Android 8 / 3 GB phones still run a 32-bit OS.
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        // Vulkan first, OpenGL ES 3 fallback for older GPUs / buggy Vulkan drivers.
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;

        AssetDatabase.SaveAssets();
        Debug.Log("[ApexBuild] Setup done");
    }

    // Uses the car-design models when they exist: copies their measured game numbers into each spec and links the prefab.
    [System.Serializable] class G { public float mass, halfTrack, frontAxle, rearAxle, driveForce, topSpeed, rearDriveShare, frontGrip, rearGrip, wheelRadius, springK, damper; }
    [System.Serializable] class C { public string id, name, paint, body; public string @class; public G game; }
    [System.Serializable] class D { public C[] cars; }

    // Creates/updates Assets/Resources/Cars/NN_<id>.asset for every catalogue car that has a prefab.
    // The catalogue's measured "game" numbers are the source of truth, so they overwrite Inspector edits.
    static bool LinkCarModels()
    {
        const string json = "Assets/Cars/Models/cars.json";
        if (!File.Exists(json)) return false;
        foreach (var old in new[] { "1_KairoHatch", "2_VexaCoupe", "3_Bronte69" }) // pre-catalogue starter specs
            AssetDatabase.DeleteAsset($"Assets/Resources/Cars/{old}.asset");
        var cars = JsonUtility.FromJson<D>(File.ReadAllText(json)).cars;
        int linked = 0;
        for (int i = 0; i < cars.Length; i++)
        {
            var c = cars[i];
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Cars/Resources/CarModels/{c.id}.prefab");
            if (!prefab) continue;
            string path = $"Assets/Resources/Cars/{i:00}_{c.id}.asset";
            var spec = AssetDatabase.LoadAssetAtPath<CarSpec>(path);
            if (!spec) { spec = ScriptableObject.CreateInstance<CarSpec>(); AssetDatabase.CreateAsset(spec, path); }
            if (c.game != null) JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(c.game), spec);
            spec.displayName = c.name;
            spec.carClass = c.@class;
            spec.body = System.Enum.TryParse(c.body, out CarSpec.Body b) ? b : CarSpec.Body.Coupe;
            if (ColorUtility.TryParseHtmlString(c.paint, out var paint)) spec.paint = paint;
            EditorUtility.SetDirty(spec);
            linked++;
        }
        Debug.Log($"[ApexBuild] Linked {linked} car models");
        return linked > 0;
    }

    // Night glow (emissive windows/lamps), rain drops, and the post-processing look. Created once.
    static void MakeRenderAssets()
    {
        if (!File.Exists("Assets/Resources/GlowMat.mat"))
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Simple Lit"));
            m.SetColor("_BaseColor", new Color(0.2f, 0.3f, 0.42f));
            AssetDatabase.CreateAsset(m, "Assets/Resources/GlowMat.mat");
            // Non-black emission + keyword set after saving, so Unity keeps the emission shader variant in the build.
            m.SetColor("_EmissionColor", new Color(0.02f, 0.015f, 0.01f));
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
        }
        if (!File.Exists("Assets/Resources/RainMat.mat"))
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetColor("_BaseColor", new Color(0.8f, 0.85f, 0.95f, 0.5f));
            AssetDatabase.CreateAsset(m, "Assets/Resources/RainMat.mat");
        }
        if (!File.Exists("Assets/Resources/PostProfile.asset"))
        {
            var vp = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(vp, "Assets/Resources/PostProfile.asset");
            var bloom = vp.Add<Bloom>(true); bloom.intensity.Override(0.7f); bloom.threshold.Override(1f);
            var tm = vp.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
            var ca = vp.Add<ColorAdjustments>(true); ca.saturation.Override(12f); ca.contrast.Override(4f); ca.postExposure.Override(0.45f);
            var vg = vp.Add<Vignette>(true); vg.intensity.Override(0.22f);
            foreach (var c in vp.components) AssetDatabase.AddObjectToAsset(c, vp);
            EditorUtility.SetDirty(vp);
        }
        // Screen reflections on wet roads, only in the PC pipeline (Ultra)
        var pcRenderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
        if (!pcRenderer.rendererFeatures.Exists(f => f is ScreenSpaceReflectionRendererFeature))
        {
            var f = ScriptableObject.CreateInstance<ScreenSpaceReflectionRendererFeature>(); f.name = "Reflections"; f.Create();
            AssetDatabase.AddObjectToAsset(f, pcRenderer); pcRenderer.rendererFeatures.Add(f); EditorUtility.SetDirty(f); EditorUtility.SetDirty(pcRenderer);
            AssetDatabase.SaveAssets();
        }
        var post = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Resources/PostProfile.asset");
        if (!post.Has<ScreenSpaceReflectionVolumeSettings>())
        {
            var v = post.Add<ScreenSpaceReflectionVolumeSettings>(true); AssetDatabase.AddObjectToAsset(v, post);
            v.maxRayLength.Override(140f); v.maxRaySteps.Override(72); v.minimumSmoothness.Override(0.35f); v.smoothnessFadeStart.Override(0.5f); v.screenEdgeFadeDistance.Override(0.25f);
            EditorUtility.SetDirty(v); EditorUtility.SetDirty(post); AssetDatabase.SaveAssets();
        }
    }

    [MenuItem("Apex Coast/Rebuild Island")]
    public static void BakeIsland()
    {
        IslandBaker.Bake();
        Debug.Log("[ApexBuild] Result Succeeded, island baked");
    }

    // Overhead picture of the New Zealand map (Logs/map.png), without baking anything.
    public static void PreviewMap()
    {
        NzMap.Build(); Level.Roads = RoadFinder.Find();
        NzMap.Preview("Logs/map.png");
        Debug.Log("[ApexBuild] Result Succeeded, map drawn");
    }

    static void MakeCar(string file, string name, string cls, CarSpec.Body body, Color paint, float mass, float track, float front, float rear,
        float drive, float top, float rearShare, float fGrip, float rGrip, float spring, float damp)
    {
        string path = $"Assets/Resources/Cars/{file}.asset";
        if (File.Exists(path)) return;
        var c = ScriptableObject.CreateInstance<CarSpec>();
        c.displayName = name; c.carClass = cls; c.body = body; c.paint = paint;
        c.mass = mass; c.halfTrack = track; c.frontAxle = front; c.rearAxle = rear;
        c.driveForce = drive; c.topSpeed = top; c.rearDriveShare = rearShare;
        c.frontGrip = fGrip; c.rearGrip = rGrip; c.springK = spring; c.damper = damp;
        AssetDatabase.CreateAsset(c, path);
    }

    // Windows build for quick laptop testing (run it in a phone-shaped window; mouse works on the touch buttons).
    [MenuItem("Apex Coast/Build Windows Test")]
    public static void BuildWindows()
    {
        Setup();
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        BuildReport report = BuildPipeline.BuildPlayer(new[] { ScenePath }, "Builds/World/ApexCoast.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
        Debug.Log($"[ApexBuild] Result {report.summary.result}, errors {report.summary.totalErrors}");
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    // Use the imported terrain, materials and cars without regenerating assets.
    [MenuItem("Apex Coast/Build MuMu Android Test")]
    public static void BuildEmulator()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            throw new BuildFailedException("Switch to the Android build target first.");
        foreach (var file in new[] { ScenePath, "Assets/Resources/Island0.prefab", "Assets/Resources/Island1.prefab", "Assets/Resources/World.bytes" })
            if (!File.Exists(file)) throw new BuildFailedException("Missing " + file);
        Directory.CreateDirectory("Builds");
        EditorUserBuildSettings.buildAppBundle = false;
        PlayerSettings.bundleVersion = "0.2.4";
        PlayerSettings.Android.bundleVersionCode = Mathf.Max(6, PlayerSettings.Android.bundleVersionCode);
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.apexcoastdev.apexcoast");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        var arch = PlayerSettings.Android.targetArchitectures;
        var apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
        bool automatic = PlayerSettings.GetUseDefaultGraphicsAPIs(BuildTarget.Android);
        try
        {
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.OpenGLES3 });
            var result = BuildPipeline.BuildPlayer(new[] { ScenePath }, "Builds/ApexCoast-0.2.4-MuMu.apk",
                BuildTarget.Android, BuildOptions.StrictMode);
            Debug.Log($"[ApexBuild] Result {result.summary.result}, errors {result.summary.totalErrors}");
            if (result.summary.result != BuildResult.Succeeded || result.summary.totalErrors > 0)
                throw new BuildFailedException("MuMu APK failed validation");
        }
        finally
        {
            PlayerSettings.Android.targetArchitectures = arch;
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, apis);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, automatic);
        }
    }

    [MenuItem("Apex Coast/Build Android APK")]
    public static void BuildAndroid()
    {
        Setup();
        EditorUserBuildSettings.buildAppBundle = false;
        Directory.CreateDirectory("Builds");
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = ApkPath,
            target = BuildTarget.Android,
            options = BuildOptions.None,
        });
        Debug.Log($"[ApexBuild] Result {report.summary.result}, size {report.summary.totalSize / (1024 * 1024)} MB, errors {report.summary.totalErrors}");
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }
}
