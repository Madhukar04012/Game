using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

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
        PlayerSettings.bundleVersion = "0.1.0";
        PlayerSettings.Android.bundleVersionCode = 1;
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

    // Windows build for quick laptop testing (run it in a phone-shaped window; mouse works on the touch buttons).
    [MenuItem("Apex Coast/Build Windows Test")]
    public static void BuildWindows()
    {
        Setup();
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        BuildReport report = BuildPipeline.BuildPlayer(new[] { ScenePath }, "Builds/Win/ApexCoast.exe", BuildTarget.StandaloneWindows64, BuildOptions.None);
        Debug.Log($"[ApexBuild] Result {report.summary.result}, errors {report.summary.totalErrors}");
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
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
