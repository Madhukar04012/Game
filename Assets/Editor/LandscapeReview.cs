using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.IO;

// Batch-only, offscreen image review. Invoke with -executeMethod LandscapeReview.Run.
public static class LandscapeReview
{
    const string Active = "ApexCoast.LandscapeReview";
    static int frame, shot;
    static RenderTexture target;
    static Camera cam;
    static readonly (string name, Vector3 eye, Vector3 aim, float hour, Weather.Kind weather)[] Views = {
        ("Launch", new(516,6,-292), new(542,3,-210), 0.65f, Weather.Kind.Clear),
        ("Downtown", new(482,13,96), new(515,35,435), 0.46f, Weather.Kind.Clear),
        ("HQ", new(480,3,-86), new(503,6,-120), 0.70f, Weather.Kind.Clear),
        ("Harbour", new(420,36,-330), new(545,32,265), 0.44f, Weather.Kind.Clear),
        ("Aoraki", new(-230,150,6150), new(260,190,5500), 0.4f, Weather.Kind.Clear),
        ("Milford", new(1330,60,6480), new(1120,90,6700), 0.68f, Weather.Kind.Clear),
        ("CityRain", new(505,2.4f,330), new(500,9,500), 0.71f, Weather.Kind.Rain),
        ("Pukaki", new(-420,110,6750), new(150,190,5550), 0.44f, Weather.Kind.Clear),
        ("Alpine Pacific Highway", default, default, 0.42f, Weather.Kind.Clear),
        ("Glacier Highway", default, default, 0.724f, Weather.Kind.Clear),
        ("Milford Road", default, default, 0.43f, Weather.Kind.Rain),
    };

    public static void Run()
    {
        if (!Application.isBatchMode) throw new System.Exception("Use command line batch mode");
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-refreshPines") >= 0)
            FoliageMaker.RefreshPines();
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-refreshShops") >= 0)
            CityMaker.RefreshShops();
        WorldShaderAudit.Check();
        Directory.CreateDirectory("Logs/Landscape");
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        SessionState.SetBool(Active, true);
        Resume();
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Resume()
    {
        if (Application.isBatchMode && SessionState.GetBool(Active, false))
            EditorApplication.update += Tick;
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying || !World.I || Time.frameCount < 4) return;
        try
        {
            if (!cam)
            {
                RaceManager.SaveRecords = false;
                TierManager.Pinned = true;
                Object.FindAnyObjectByType<TierManager>().Apply(Tier.Ultra);
                cam = Camera.main;
                cam.GetComponent<ChaseCamera>().enabled = false;
                Object.FindAnyObjectByType<GameUI>().enabled = false;
                foreach (var canvas in Object.FindObjectsByType<Canvas>()) canvas.enabled = false;
                target = new RenderTexture(1440, 810, 24, RenderTextureFormat.ARGB32);
                cam.targetTexture = target;
                cam.fieldOfView = 53;
                World.I.DayNight.dayLengthSec = 1e9f;
                World.I.Streamer.target = cam.transform;
            }
            var v = Views[shot];
            if (frame == 0)
            {
                Vector3 eye = v.eye, aim = v.aim;
                if (eye == default)
                {
                    var road = Level.Named(v.name);
                    int k = (int)(road.path.Count * (v.name == "Alpine Pacific Highway" ? 0.8f : v.name == "Glacier Highway" ? 0.35f : 0.85f));
                    eye = road.path[k] + Vector3.up * 1.9f;
                    aim = road.path[k+3] + Vector3.up * 2.2f;
                }
                eye.y = Mathf.Max(eye.y, Island.GroundY(eye) + 2f);
                cam.transform.position = eye;
                cam.transform.LookAt(aim);
                World.I.DayNight.time = v.hour;
                World.I.Weather.Force(v.weather, true);
                World.I.Streamer.LoadAllNow();
            }
            if (++frame < 12) return;
            frame = 0;
            cam.Render();
            var image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            var old = RenderTexture.active;
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0,0,target.width,target.height),0,0);
            RenderTexture.active = old;
            File.WriteAllBytes("Logs/Landscape/" + v.name + ".png", image.EncodeToPNG());
            Object.Destroy(image);
            Debug.Log("Landscape captured " + v.name);
            if (++shot == Views.Length) Finish(0);
        }
        catch (System.Exception e) { Debug.LogException(e); Finish(1); }
    }
    static void Finish(int code)
    {
        SessionState.EraseBool(Active);
        EditorApplication.update -= Tick;
        EditorApplication.Exit(code);
    }
}
