using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Neutral studio for reviewing cars: soft boxes in the reflections, grey floor, fixed exposure, the same cameras every time.
// Writes real Unity renders to CarDesign/renders_v2/<Id>/<tag>_<view>.png. Batch: CarStudio.Before, CarStudio.BuildAndRender.
public static class CarStudio
{
    static readonly (string name, Vector3 pos, Vector3 at, float fov)[] Views = // positions for a 4.6 m car; scaled with length
    {
        ("front34", new(-4.1f, 1.35f, 5.2f), new(0, .5f, 0), 30), ("rear34", new(-4.0f, 1.5f, -5.4f), new(0, .55f, -.1f), 30), ("left", new(-9f, .75f, 0), new(0, .6f, 0), 31), ("right", new(9f, .75f, 0), new(0, .6f, 0), 31),
        ("front", new(0, .8f, 8f), new(0, .58f, 0), 17), ("rear", new(0, 1f, -8f), new(0, .6f, 0), 17), ("top", new(0, 9.5f, -.01f), Vector3.zero, 32), ("low", new(-2.3f, .32f, 4.3f), new(0, .6f, .3f), 34),
        ("wheel", new(-2.4f, .55f, 2.0f), new(-.85f, .35f, 1.35f), 26), ("headlight", new(-1.35f, .85f, 3.5f), new(-.62f, .6f, 1.95f), 24), ("taillight", new(-1.25f, 1.0f, -3.9f), new(-.45f, .68f, -2.3f), 30), ("interior", new(-1.5f, 1.65f, 1.9f), new(.0f, .85f, -.1f), 26), ("chase", new(0, 2.4f, -6.5f), new(0, 1f, 0), 60),
    };
    static string Out => Path.GetFullPath(Path.Combine(Application.dataPath, "../../CarDesign/renders_v2"));
    static Cubemap Env(bool night) // sky for the reflections: dim room, three long soft boxes and two end panels
    {
        const int n = 256; var c = new Cubemap(n, TextureFormat.RGBAHalf, true); var dirs = new System.Func<float, float, Vector3>[] { (u, v) => new(1, -v, -u), (u, v) => new(-1, -v, u), (u, v) => new(u, 1, v), (u, v) => new(u, -1, -v), (u, v) => new(u, -v, 1), (u, v) => new(-u, -v, -1) };
        float Soft(float x, float half, float e) => Mathf.SmoothStep(1, 0, Mathf.InverseLerp(half - e, half + e, Mathf.Abs(x)));
        for (int f = 0; f < 6; f++)
        {
            var px = new Color[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                Vector3 d = dirs[f]((x + .5f) / n * 2 - 1, (y + .5f) / n * 2 - 1).normalized; float up = Mathf.Clamp01(d.y); float k = Mathf.Lerp(.16f, .34f, up); if (d.y < 0) k = .12f;
                if (d.y > .02f) { Vector3 p = d / Mathf.Max(d.y, .02f); float box = Soft(p.x, .55f, .08f) * Soft(p.z, 2.2f, .25f) * 2.4f; box += Soft(Mathf.Abs(p.x) - 2.6f, .45f, .12f) * Soft(p.z, 4.5f, .5f) * 1.5f; box += Soft(Mathf.Abs(p.z) - 5.5f, 1.1f, .3f) * Soft(p.x, 3f, .4f) * .9f; k += box; }
                k *= night ? .4f : 1f; px[y * n + x] = new Color(k * .98f, k, k * 1.03f, 1);
            }
            c.SetPixels(px, (CubemapFace)f);
        }
        c.Apply(true); return c;
    }

    public static void Before() => Shoot("before"); // run before the first build of a car
    public static void After() => Shoot("after");
    public static void BuildGame() // the game as it stands, next to the normal build, for carshow.ps1
    {
        var r = BuildPipeline.BuildPlayer(new[] { "Assets/Scenes/Main.unity" }, "Builds/Cars/ApexCoast.exe", BuildTarget.StandaloneWindows64, BuildOptions.None); Debug.Log($"[Cars] test build {r.summary.result}, {r.summary.totalErrors} errors, {r.summary.totalSize / 1048576} MB"); if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(1);
    }
    public static void BuildAndRender() { CarV2Builder.Build(); Shoot("after"); CarValidator.Run(); }

    static void Shoot(string tag)
    {
        foreach (var id in CarV2Builder.Ids())
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single); Directory.CreateDirectory($"{Out}/{id}"); QualitySettings.lodBias = 4; QualitySettings.globalTextureMipmapLimit = 0; QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            Shader.EnableKeyword("APEX_FINE"); Shader.DisableKeyword("APEX_PLAIN"); Shader.SetGlobalTexture("_ApexNoise", Texture2D.grayTexture); Shader.SetGlobalFloat("_ApexWet", 0); Shader.SetGlobalFloat("_ApexNight", 0); Shader.SetGlobalVector("_ApexAir", new Vector4(0, 0, 0, 1)); RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.026f; // melts the floor into the backdrop
            var sun = new GameObject("Key").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.rotation = Quaternion.Euler(52, 140, 0); sun.shadows = LightShadows.Soft; RenderSettings.sun = sun; RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); floor.transform.localScale = Vector3.one * 8; var fm = new Material(Shader.Find("Universal Render Pipeline/Lit")); fm.SetColor("_BaseColor", new Color(.36f, .365f, .37f)); fm.SetFloat("_Smoothness", .35f); floor.GetComponent<Renderer>().sharedMaterial = fm;
            var cam = new GameObject("Cam").AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.allowHDR = true; cam.nearClipPlane = .1f; cam.farClipPlane = 120; var cd = cam.GetUniversalAdditionalCameraData(); cd.renderPostProcessing = true; cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; cd.antialiasingQuality = AntialiasingQuality.High;
            var vol = new GameObject("Post").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = Resources.Load<VolumeProfile>("PostProfile");
            var car = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"{CarV2Builder.Prefabs}/{id}.prefab")); var cv = car.GetComponent<CarVisuals>(); var b = car.GetComponentInChildren<Renderer>().bounds; foreach (var r in car.GetComponentsInChildren<Renderer>()) b.Encapsulate(r.bounds); float k = Mathf.Max(b.size.z / 4.65f, b.size.y / 1.3f * .82f);
            var lamp = new GameObject("Beam").AddComponent<Light>(); lamp.transform.position = new Vector3(0, .65f, b.max.z + .1f); lamp.transform.rotation = Quaternion.Euler(7, 0, 0); lamp.type = LightType.Spot; lamp.range = 40; lamp.spotAngle = 80; lamp.intensity = 40; lamp.enabled = false;
            var rt = new RenderTexture(1920, 1080, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 8 }; var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false); cam.targetTexture = rt; Cubemap day = Env(false), dark = Env(true);
            void Mood(bool night, float wet)
            {
                RenderSettings.customReflectionTexture = night ? dark : day; sun.intensity = night ? .5f : 1.5f; sun.color = night ? new Color(.6f, .7f, 1f) : Color.white; float a = night ? .3f : 1; RenderSettings.ambientSkyColor = new Color(.62f, .64f, .67f) * a; RenderSettings.ambientEquatorColor = new Color(.40f, .41f, .42f) * a; RenderSettings.ambientGroundColor = new Color(.20f, .20f, .20f) * a; cam.backgroundColor = RenderSettings.fogColor = night ? new Color(.05f, .058f, .075f) : new Color(.60f, .62f, .65f);
                Shader.SetGlobalFloat("_ApexWet", wet); fm.SetFloat("_Smoothness", Mathf.Lerp(.35f, .9f, wet)); fm.SetColor("_BaseColor", new Color(.36f, .365f, .37f) * Mathf.Lerp(1, .4f, wet)); lamp.enabled = night; if (cv) { cv.night = night ? 1 : 0; cv.brake = 0; cv.Apply(0); }
            }
            void Snap(string name, Vector3 pos, Vector3 at, float fov, bool scale)
            {
                cam.fieldOfView = fov; cam.transform.position = scale ? Vector3.Scale(pos, new Vector3(k, Mathf.Min(k, 1.3f), k)) : pos; cam.transform.LookAt(at * (scale ? Mathf.Min(k, 1.35f) : 1)); cam.Render(); cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0); File.WriteAllBytes($"{Out}/{id}/{tag}_{name}.png", tex.EncodeToPNG()); RenderTexture.active = null;
            }
            Mood(false, 0); cam.Render(); foreach (var v in Views) Snap(v.name, v.pos, v.at, v.fov, v.name != "chase");
            if (cv) { cv.brake = 1; cv.Apply(0); Snap("braking", Views[12].pos, Views[12].at, 34, false); }
            Mood(true, 0); Snap("night_front", Views[0].pos, Views[0].at, 30, true); if (cv) { cv.brake = 1; cv.Apply(0); } Snap("night_rear", Views[1].pos, Views[1].at, 30, true);
            Mood(false, 1); Snap("wet", Views[1].pos, Views[1].at, 30, true); Mood(false, 0);
            var lg = car.GetComponent<LODGroup>(); for (int l = 0; lg && l < lg.lodCount; l++) { lg.ForceLOD(l); Snap($"lod{l}", Views[1].pos, Views[1].at, 30, true); } if (lg) lg.ForceLOD(-1);
            cam.targetTexture = null; Object.DestroyImmediate(rt); Shader.SetGlobalFloat("_ApexWet", 0); Debug.Log($"[Cars] {tag} renders of {id} in {Out}");
        }
    }
}
