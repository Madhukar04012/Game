using System.Collections.Generic;
using UnityEngine;

// Streams scenery in 250 m tiles around the car: only nearby tiles exist, one tile is built per frame
// (no hitches), far tiles are destroyed with their meshes (memory stays flat). Every tile is generated
// from a fixed seed, so the same place always looks the same. Radius and density follow the quality tier.
public class TileStreamer : MonoBehaviour
{
    public const float Size = 250f;
    public Transform target;
    public int radius = 1;
    public float density = 1f;
    public System.Func<Color, Material> mat;
    public Material glow; // windows + lamp heads, lit up at night by DayNight

    readonly Dictionary<Vector2Int, GameObject> loaded = new();
    readonly List<Vector2Int> wanted = new();
    Material[] buildingMats;
    Material roofMat, trunkMat, leafMat, lampMat, houseMat, roofRed, pavement, paint;
    public Material[] Facades => buildingMats; // lit windows at night (DayNight)

    public int LoadedCount => loaded.Count;

    public static Vector2Int TileOf(Vector3 p) => new(Mathf.FloorToInt(p.x / Size), Mathf.FloorToInt(p.z / Size));

    public void Init()
    {
        buildingMats = new[]
        {
            Facade(new Color(0.93f, 0.88f, 0.8f), 1), Facade(new Color(0.75f, 0.85f, 0.9f), 2), Facade(new Color(0.95f, 0.75f, 0.65f), 3),
            Facade(new Color(0.8f, 0.8f, 0.82f), 4), Facade(new Color(0.7f, 0.82f, 0.72f), 5),
        };
        pavement = mat(new Color(0.58f, 0.57f, 0.55f));
        paint = mat(new Color(0.95f, 0.95f, 0.9f));
        roofMat = mat(new Color(0.35f, 0.36f, 0.4f));
        trunkMat = mat(new Color(0.45f, 0.33f, 0.22f));
        leafMat = mat(new Color(0.22f, 0.52f, 0.25f));
        lampMat = mat(new Color(0.25f, 0.25f, 0.27f));
        houseMat = mat(new Color(0.97f, 0.95f, 0.9f));
        roofRed = mat(new Color(0.7f, 0.3f, 0.22f));
    }

    // Wall with an 8 x 8 grid of windows; a random half of them light up at night through the emission map.
    Material Facade(Color wall, int seed)
    {
        const int cells = 8, px = 16, n = cells * px;
        var rng = new System.Random(seed);
        Color32[] day = new Color32[n * n], night = new Color32[n * n];
        for (int cy = 0; cy < cells; cy++)
            for (int cx = 0; cx < cells; cx++)
            {
                byte shade = (byte)rng.Next(45, 85);
                bool lit = rng.NextDouble() < 0.45;
                Color32 light = rng.NextDouble() < 0.75 ? new Color32(255, 200, 120, 255) : new Color32(170, 210, 255, 255);
                for (int y = 0; y < px; y++)
                    for (int x = 0; x < px; x++)
                    {
                        bool window = x >= 3 && x <= 12 && y >= 4 && y <= 12;
                        int i = (cy * px + y) * n + cx * px + x;
                        day[i] = window ? new Color32(shade, (byte)(shade + 25), (byte)(shade + 50), 255) : new Color32(255, 255, 255, 255);
                        night[i] = window && lit ? light : new Color32(0, 0, 0, 255);
                    }
            }
        var m = new Material(glow);
        m.SetColor("_BaseColor", wall);
        m.SetTexture("_BaseMap", Tex(day, n));
        m.SetTexture("_EmissionMap", Tex(night, n));
        return m;
    }

    static Texture2D Tex(Color32[] data, int n)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { anisoLevel = 4 };
        t.SetPixels32(data);
        t.Apply(true, true);
        return t;
    }

    // Called on tier change: new settings, rebuild everything around the car right away.
    public void Configure(int newRadius, float newDensity)
    {
        radius = newRadius;
        density = newDensity;
        foreach (var go in loaded.Values) Unload(go);
        loaded.Clear();
        if (target) LoadAllNow();
    }

    public void LoadAllNow()
    {
        CollectWanted();
        foreach (var t in wanted) if (!loaded.ContainsKey(t)) loaded[t] = BuildTile(t);
    }

    void Update()
    {
        if (!target) return;
        CollectWanted();
        // Drop tiles well outside the radius (+1 tile of slack so driving along a border doesn't thrash)
        Vector2Int c = TileOf(target.position);
        var drop = new List<Vector2Int>();
        foreach (var t in loaded.Keys)
            if (Mathf.Abs(t.x - c.x) > radius + 1 || Mathf.Abs(t.y - c.y) > radius + 1) drop.Add(t);
        foreach (var t in drop) { Unload(loaded[t]); loaded.Remove(t); }
        // Build at most one missing tile per frame, nearest first
        foreach (var t in wanted)
            if (!loaded.ContainsKey(t))
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                loaded[t] = BuildTile(t);
                if (sw.ElapsedMilliseconds > 30) Debug.Log($"[tile] {t} took {sw.ElapsedMilliseconds} ms");
                break;
            }
    }

    void CollectWanted()
    {
        wanted.Clear();
        Vector2Int c = TileOf(target.position);
        for (int dx = -radius; dx <= radius; dx++)
            for (int dz = -radius; dz <= radius; dz++)
                wanted.Add(new Vector2Int(c.x + dx, c.y + dz));
        wanted.Sort((a, b) => (a - c).sqrMagnitude.CompareTo((b - c).sqrMagnitude));
    }

    static void Unload(GameObject go) => MeshBuilder.Release(go);

    GameObject BuildTile(Vector2Int tile)
    {
        var rng = new System.Random(tile.x * 73856093 ^ tile.y * 19349663);
        var mb = new MeshBuilder();
        Vector3 min = new(tile.x * Size, 0f, tile.y * Size);

        // City blocks whose centre falls in this tile
        for (int bx = 0; bx < 10; bx++)
            for (int bz = 0; bz < 10; bz++)
            {
                var bc = new Vector3((bx + 0.5f) * Level.Block, 0f, (bz + 0.5f) * Level.Block);
                if (TileOf(bc) == tile) CityBlock(mb, rng, bc);
            }

        // Countryside: palm trees and beach houses, off the roads and out of the city/harbour
        int trees = Mathf.RoundToInt(22 * density), houses = Mathf.RoundToInt(3 * density);
        for (int n = 0; n < trees + houses; n++)
        {
            var p = min + new Vector3(Rand(rng, 0, Size), 0f, Rand(rng, 0, Size));
            bool house = n >= trees;
            if (!Level.OnLand(p, 8f) || Level.Inside(Level.City, p, -20f) || Level.Inside(Level.Harbour, p, -40f)
                || Level.NearRoad(p, house ? 22f : 14f)) continue;
            if (house) House(mb, rng, p); else Palm(mb, rng, p);
        }

        return mb.Build($"Tile {tile.x},{tile.y}", transform);
    }

    void CityBlock(MeshBuilder mb, System.Random rng, Vector3 c)
    {
        float inner = Level.Block - Level.Street - 4f; // sidewalk gap
        float distToCentre = Vector2.Distance(new Vector2(c.x, c.z), new Vector2(500f, 550f));
        float tall = Mathf.Clamp01(1f - distToCentre / 650f); // taller towards downtown

        float side = Level.Block - Level.Street;
        mb.Box(c + Vector3.down * 0.04f, new Vector3(side, 0.2f, side), Quaternion.identity, pavement, true, Surfaces.Asphalt);
        for (float s = -side * 0.5f + 8f; s < side * 0.5f; s += 12f) // centre dashes on the two streets this block owns
        {
            mb.Box(c + new Vector3(-Level.Block * 0.5f, 0.025f, s), new Vector3(0.25f, 0.02f, 4f), Quaternion.identity, paint);
            mb.Box(c + new Vector3(s, 0.025f, -Level.Block * 0.5f), new Vector3(4f, 0.02f, 0.25f), Quaternion.identity, paint);
        }

        // 2x2 lots per block
        float lot = inner / 2f;
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < 2; j++)
            {
                if (rng.NextDouble() < 0.08) continue; // the odd empty lot / car park
                Vector3 lc = c + new Vector3((i - 0.5f) * lot, 0f, (j - 0.5f) * lot);
                float w = Rand(rng, lot * 0.7f, lot * 0.92f), d = Rand(rng, lot * 0.7f, lot * 0.92f);
                float h = Rand(rng, 10f, 22f) + tall * Rand(rng, 20f, 80f);
                Material m = buildingMats[rng.Next(buildingMats.Length)];
                mb.Box(lc + Vector3.up * h * 0.5f, new Vector3(w, h, d), Quaternion.identity, m, true, null, true);
                if (density > 0.8f) // rooftop units
                    mb.Box(lc + new Vector3(Rand(rng, -w * 0.25f, w * 0.25f), h + 1.2f, Rand(rng, -d * 0.25f, d * 0.25f)), new Vector3(5f, 2.4f, 4f), Quaternion.identity, roofMat);
            }

        // Street lamps on the block corners
        if (density > 0.3f)
        {
            float o = Level.Block * 0.5f - Level.Street * 0.5f - 1f;
            for (int k = 0; k < 4; k++)
            {
                Vector3 p = c + new Vector3(k < 2 ? -o : o, 0f, k % 2 == 0 ? -o : o);
                mb.Box(p + Vector3.up * 3f, new Vector3(0.25f, 6f, 0.25f), Quaternion.identity, lampMat, true);
                mb.Box(p + Vector3.up * 6.1f, new Vector3(0.7f, 0.25f, 0.7f), Quaternion.identity, glow);
            }
        }
    }

    void Palm(MeshBuilder mb, System.Random rng, Vector3 p)
    {
        float h = Rand(rng, 5f, 9f);
        Quaternion lean = Quaternion.Euler(Rand(rng, -6f, 6f), Rand(rng, 0f, 90f), Rand(rng, -6f, 6f));
        mb.Box(p + Vector3.up * h * 0.5f, new Vector3(0.45f, h, 0.45f), lean, trunkMat, true);
        Vector3 top = p + lean * Vector3.up * h;
        mb.Box(top, new Vector3(4.5f, 0.6f, 1.2f), lean, leafMat);
        mb.Box(top, new Vector3(1.2f, 0.6f, 4.5f), lean, leafMat);
    }

    void House(MeshBuilder mb, System.Random rng, Vector3 p)
    {
        Quaternion r = Quaternion.Euler(0f, rng.Next(4) * 90f + Rand(rng, -10f, 10f), 0f);
        var size = new Vector3(Rand(rng, 8f, 14f), Rand(rng, 4f, 7f), Rand(rng, 8f, 12f));
        mb.Box(p + Vector3.up * size.y * 0.5f, size, r, houseMat, true);
        mb.Box(p + Vector3.up * (size.y + 0.3f), new Vector3(size.x + 1f, 0.6f, size.z + 1f), r, roofRed);
    }

    static float Rand(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
}
