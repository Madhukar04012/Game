using System.Collections.Generic;
using UnityEngine;

// Ground types: World tags colliders with one of these physics materials; wheels look up grip and drag.
public static class Surfaces
{
    public static readonly PhysicsMaterial Asphalt = Make("Asphalt"), Grass = Make("Grass"), Sand = Make("Sand"), Dirt = Make("Dirt");

    static readonly Dictionary<PhysicsMaterial, (float grip, float roll)> table = new()
    {
        // roll = rolling resistance as a share of wheel load
        { Asphalt, (1f, 0.015f) },
        { Dirt, (0.8f, 0.04f) },
        { Grass, (0.72f, 0.06f) },
        { Sand, (0.6f, 0.12f) },
    };

    static PhysicsMaterial Make(string n) => new(n) { dynamicFriction = 0.6f, staticFriction = 0.6f };

    public static (float grip, float roll) Get(PhysicsMaterial m) =>
        m != null && table.TryGetValue(m, out var v) ? v : (1f, 0.015f);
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
}
