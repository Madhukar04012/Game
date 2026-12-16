using UnityEngine;

public enum Ground : byte { Asphalt, Dirt, Grass, Sand, Snow, Soil, Rock }

// What a tyre feels on each kind of ground. Roads and city parts carry a physics material; on the land itself
// the kind comes from the map baked by IslandBaker (Island.KindAt), so grip always matches what you see.
public static class Surfaces
{
    public static readonly PhysicsMaterial Asphalt = Make("Asphalt"), Grass = Make("Grass"), Sand = Make("Sand"), Dirt = Make("Dirt");

    public struct Feel
    {
        public float grip, wetGrip; // dry and soaked
        public float roll;          // rolling resistance as a share of wheel load
        public float loose;         // 0 = grips then lets go (tarmac), 1 = slides early and smoothly (sand, snow)
        public float rough;         // bumps, metres
    }

    static readonly Feel[] feel = // same order as Ground
    {
        new() { grip = 1f, wetGrip = 0.8f, roll = 0.015f, loose = 0f, rough = 0.003f },
        new() { grip = 0.8f, wetGrip = 0.66f, roll = 0.04f, loose = 0.7f, rough = 0.025f },
        new() { grip = 0.7f, wetGrip = 0.52f, roll = 0.06f, loose = 0.5f, rough = 0.035f },
        new() { grip = 0.6f, wetGrip = 0.66f, roll = 0.12f, loose = 1f, rough = 0.03f },  // wet sand packs firm
        new() { grip = 0.46f, wetGrip = 0.42f, roll = 0.07f, loose = 1f, rough = 0.025f },
        new() { grip = 0.68f, wetGrip = 0.5f, roll = 0.08f, loose = 0.7f, rough = 0.045f },
        new() { grip = 0.82f, wetGrip = 0.66f, roll = 0.04f, loose = 0.2f, rough = 0.05f },
    };

    static PhysicsMaterial Make(string n) => new(n) { dynamicFriction = 0.6f, staticFriction = 0.6f };

    public static Ground Kind(RaycastHit hit)
    {
        if (hit.collider is TerrainCollider) return Island.KindAt(hit.point);
        var m = hit.collider.sharedMaterial;
        return m == Grass ? Ground.Grass : m == Dirt ? Ground.Dirt : m == Sand ? Ground.Sand : Ground.Asphalt;
    }

    public static Feel Get(Ground g) => feel[(int)g];
}

// Short phone buzzes for crashes, nitro and big drifts (Android only; turned off in settings).
public static class Haptics
{
#if UNITY_ANDROID && !UNITY_EDITOR
    static AndroidJavaObject vibrator;
#endif

    public static void Buzz(long ms)
    {
        if (!GameSettings.Haptics) return;
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            if (vibrator == null)
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
            }
            vibrator.Call("vibrate", ms);
        }
        catch { Handheld.Vibrate(); } // also makes Unity add the VIBRATE permission
#endif
    }
}

public enum ControlScheme { Buttons, Tilt, Pro }

public static class GameSettings
{
    public static ControlScheme Scheme { get => (ControlScheme)PlayerPrefs.GetInt("scheme", 0); set => PlayerPrefs.SetInt("scheme", (int)value); }
    public static bool Assists { get => PlayerPrefs.GetInt("assists", 1) == 1; set => PlayerPrefs.SetInt("assists", value ? 1 : 0); }
    public static bool Haptics { get => PlayerPrefs.GetInt("haptics", 1) == 1; set => PlayerPrefs.SetInt("haptics", value ? 1 : 0); }
    public static int Car { get => PlayerPrefs.GetInt("car", 1); set => PlayerPrefs.SetInt("car", value); }
    public static bool FirstRunDone { get => PlayerPrefs.GetInt("firstRunDone", 0) == 1; set { PlayerPrefs.SetInt("firstRunDone", value ? 1 : 0); PlayerPrefs.Save(); } }
    public static float TiltSensitivity { get => Mathf.Clamp(PlayerPrefs.GetFloat("tiltSens", 1f), 0.5f, 2f); set => PlayerPrefs.SetFloat("tiltSens", Mathf.Clamp(value, 0.5f, 2f)); }
}
