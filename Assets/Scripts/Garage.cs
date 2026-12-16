using UnityEngine;

// Credits and per-car upgrades, saved in PlayerPrefs. Catalogue specs stay untouched: the player drives a tuned copy.
public static class Garage
{
    public static readonly string[] Parts = { "Engine", "Tyres", "Nitro" };
    public const int MaxLevel = 3;

    public static event System.Action CreditsChanged;

    public static int Credits { get => PlayerPrefs.GetInt("credits", 0); private set => PlayerPrefs.SetInt("credits", value); }

    static string Key(CarSpec s, int part) => $"up_{s.name}_{Parts[part]}";
    public static int Level(CarSpec s, int part) => Mathf.Clamp(PlayerPrefs.GetInt(Key(s, part), 0), 0, MaxLevel);
    public static int Cost(int level) => 1500 * (level + 1); // 1500, 3000, 4500

    public static void Earn(int amount)
    {
        if (!RaceManager.SaveRecords || amount <= 0) return; // autotest earns nothing
        Credits += amount;
        PlayerPrefs.Save(); // phones often kill the app without a clean quit
        CreditsChanged?.Invoke();
    }

    public static bool Buy(CarSpec s, int part)
    {
        int lvl = Level(s, part);
        if (lvl >= MaxLevel || Credits < Cost(lvl)) return false;
        Credits -= Cost(lvl);
        PlayerPrefs.SetInt(Key(s, part), lvl + 1);
        PlayerPrefs.Save();
        CreditsChanged?.Invoke();
        return true;
    }

    // Paint: 0 = the car's factory colour. Free to change.
    static readonly Color[] Paints =
    {
        default, new(0.8f, 0.08f, 0.08f), new(0.95f, 0.45f, 0.05f), new(0.95f, 0.8f, 0.1f), new(0.1f, 0.55f, 0.2f),
        new(0.05f, 0.55f, 0.6f), new(0.08f, 0.2f, 0.7f), new(0.4f, 0.12f, 0.6f), new(0.92f, 0.92f, 0.92f), new(0.05f, 0.05f, 0.06f),
        // saved by position: only ever add at the end. Glacier White, Graphite, Liquid Silver, Midnight Blue, Deep Burgundy, Electric Cyan, Champagne Gold, Satin Titanium, Pearl White, Racing Green
        new(0.83f, 0.90f, 0.95f), new(0.20f, 0.21f, 0.23f), new(0.68f, 0.70f, 0.73f), new(0.04f, 0.07f, 0.22f), new(0.30f, 0.03f, 0.07f),
        new(0.00f, 0.75f, 0.90f), new(0.78f, 0.65f, 0.42f), new(0.46f, 0.44f, 0.42f), new(0.95f, 0.93f, 0.88f), new(0.02f, 0.20f, 0.10f),
    };
    public static int PaintCount => Paints.Length;
    public static Color PaintColor(int idx, CarSpec fallback) => idx <= 0 || idx >= Paints.Length ? fallback.paint : Paints[idx];
    public static int PaintOf(CarSpec s) => Mathf.Clamp(PlayerPrefs.GetInt("paint_" + s.name, 0), 0, Paints.Length - 1);
    public static string PaintLabel(CarSpec s) => PaintOf(s) == 0 ? "Factory" : $"Colour {PaintOf(s)}/{Paints.Length - 1}";
    public static void SetPaint(CarSpec s, int idx) => PlayerPrefs.SetInt("paint_" + s.name, Mathf.Clamp(idx, 0, Paints.Length - 1));
    public static void NextPaint(CarSpec s, int d) =>
        PlayerPrefs.SetInt("paint_" + s.name, (PaintOf(s) + d + Paints.Length) % Paints.Length);

    public static void ApplyPaint(GameObject car, CarSpec s) { if (PaintOf(s) > 0) Repaint(car, Paints[PaintOf(s)]); }

    // Returns how many paint slots changed. Instances the material, so AI cars of the same model keep theirs.
    public static int Repaint(GameObject car, Color c)
    {
        int n = 0;
        foreach (var r in car.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (!mats[i] || !mats[i].name.EndsWith("_Paint")) continue;
                mats[i] = new Material(mats[i]) { name = mats[i].name };
                mats[i].SetColor("_BaseColor", c);
                n++;
            }
            r.sharedMaterials = mats;
        }
        return n;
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
