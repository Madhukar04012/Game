using UnityEngine;

// Credits and per-car upgrades, saved in PlayerPrefs. Catalogue specs stay untouched: the player drives a tuned copy.
public static class Garage
{
    public static readonly string[] Parts = { "Engine", "Tyres", "Nitro" };
    public const int MaxLevel = 3;

    public static int Credits { get => PlayerPrefs.GetInt("credits", 0); private set => PlayerPrefs.SetInt("credits", value); }

    static string Key(CarSpec s, int part) => $"up_{s.name}_{Parts[part]}";
    public static int Level(CarSpec s, int part) => Mathf.Clamp(PlayerPrefs.GetInt(Key(s, part), 0), 0, MaxLevel);
    public static int Cost(int level) => 1500 * (level + 1); // 1500, 3000, 4500

    public static void Earn(int amount)
    {
        if (!RaceManager.SaveRecords || amount <= 0) return; // autotest earns nothing
        Credits += amount;
        PlayerPrefs.Save(); // phones often kill the app without a clean quit
    }

    public static bool Buy(CarSpec s, int part)
    {
        int lvl = Level(s, part);
        if (lvl >= MaxLevel || Credits < Cost(lvl)) return false;
        Credits -= Cost(lvl);
        PlayerPrefs.SetInt(Key(s, part), lvl + 1);
        PlayerPrefs.Save();
        return true;
    }

    public static CarSpec Tuned(CarSpec s) =>
        RaceManager.SaveRecords ? Tune(s, Level(s, 0), Level(s, 1), Level(s, 2)) : s; // autotest measures stock cars

    public static CarSpec Tune(CarSpec s, int engine, int tyres, int nitro)
    {
        var t = Object.Instantiate(s);
        t.name = s.name;
        t.driveForce *= 1f + 0.08f * engine;
        t.topSpeed *= 1f + 0.04f * engine;
        t.frontGrip *= 1f + 0.04f * tyres;
        t.rearGrip *= 1f + 0.04f * tyres;
        t.nitroBoost += 0.15f * nitro;
        return t;
    }
}
