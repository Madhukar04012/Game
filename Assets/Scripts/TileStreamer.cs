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
    Material roofMat, lampMat, roofRed, pavement, paint, poolMat, pool;
    readonly Dictionary<Vector2Int, GameObject> farCity = new(); // plain buildings shown where the detailed tile is not loaded
    public Material[] Facades => buildingMats; // lit windows at night (DayNight)

    public int LoadedCount => loaded.Count;

    public static Vector2Int TileOf(Vector3 p) => new(Mathf.FloorToInt(p.x / Size), Mathf.FloorToInt(p.z / Size));

    public void Init()
    {
        var walls = new[] { new Color(0.93f, 0.88f, 0.8f), new Color(0.75f, 0.85f, 0.9f), new Color(0.95f, 0.75f, 0.65f), new Color(0.85f, 0.85f, 0.87f), new Color(0.78f, 0.87f, 0.8f) };
        Material Front(int style, Color tint) { var m = new Material(Resources.Load<Material>("Facade" + style)); m.SetColor("_BaseColor", tint); return m; }
        // 0-1 glass, 2-4 concrete, 5-8 coastal flats, 9-10 brick, 11 shops
        buildingMats = new[]
        {
            Front(0, Color.white), Front(0, new Color(1f, 0.88f, 0.72f)), Front(1, walls[0]), Front(1, walls[3]), Front(1, walls[1]),
            Front(2, walls[0]), Front(2, walls[2]), Front(2, walls[4]), Front(2, Color.white), Front(3, Color.white), Front(3, new Color(0.95f, 0.85f, 0.75f)), Front(4, Color.white),
        };
        pavement = Resources.Load<Material>("ConcreteMat");
        paint = mat(new Color(0.95f, 0.95f, 0.9f));
        roofMat = mat(new Color(0.35f, 0.36f, 0.4f));
        lampMat = mat(new Color(0.25f, 0.25f, 0.27f));
        poolMat = mat(new Color(0.1f, 0.62f, 0.72f));
        pool = Resources.Load<Material>("PoolMat");
        BuildFarCity();
        roofRed = mat(new Color(0.7f, 0.3f, 0.22f));
    }

    void BuildFarCity()
    {
        for (int tx = 0; tx < 4; tx++)
            for (int tz = 0; tz < 4; tz++)
            {
                var mb = new MeshBuilder(); var tile = new Vector2Int(tx, tz);
                foreach (var (bx, bz) in Blocks(tile)) CityBlock(mb, bx, bz, true);
                farCity[tile] = mb.Build($"Far city {tx},{tz}", transform, false);
            }
    }

    static IEnumerable<(int, int)> Blocks(Vector2Int tile)
    {
        for (int bx = 0; bx < 10; bx++)
            for (int bz = 0; bz < 10; bz++)
                if (TileOf(new Vector3((bx + 0.5f) * Level.Block, 0f, (bz + 0.5f) * Level.Block)) == tile) yield return (bx, bz);
    }

    void LateUpdate() { foreach (var kv in farCity) if (kv.Value.activeSelf == loaded.ContainsKey(kv.Key)) kv.Value.SetActive(!kv.Value.activeSelf); }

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

        foreach (var (bx, bz) in Blocks(tile)) CityBlock(mb, bx, bz, false);

        // Countryside: villas on gentle ground near the coast (trees and grass are part of the terrain)
        int houses = Mathf.RoundToInt(4 * density);
        for (int n = 0; n < houses; n++)
        {
            var p = min + new Vector3(Rand(rng, 0, Size), 0f, Rand(rng, 0, Size));
            p.y = Island.GroundY(p);
            if (p.y < 3f || p.y > 70f || Level.Inside(Level.City, p, -30f) || Level.Inside(Level.Harbour, p, -40f) || Level.NearRoad(p, 24f)) continue;
            if (Mathf.Abs(Island.GroundY(p + Vector3.right * 8f) - Island.GroundY(p - Vector3.right * 8f)) + Mathf.Abs(Island.GroundY(p + Vector3.forward * 8f) - Island.GroundY(p - Vector3.forward * 8f)) > 5f) continue;
            House(mb, rng, p);
        }

        return mb.Build($"Tile {tile.x},{tile.y}", transform);
    }

    // far = only the building volumes (same shapes, so nothing pops when the detailed tile replaces it)
    void CityBlock(MeshBuilder mb, int bx, int bz, bool far)
    {
        var rng = new System.Random(bx * 7919 + bz * 104729 + 17);
        var deco = new System.Random(bx * 31 + bz); // own dice, so far and near buildings roll the same shapes
        Vector3 c = new((bx + 0.5f) * Level.Block, 0f, (bz + 0.5f) * Level.Block);
        float side = Level.Block - Level.Street, half = side * 0.5f;
        float tall = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(c.x, c.z), new Vector2(500f, 550f)) / 600f); // taller towards downtown
        bool park = (bx == 4 && bz == 3) || (bx == 7 && bz == 7) || (bx == 2 && bz == 6);
        if (!far)
        {
            mb.Box(c + Vector3.up * 0.02f, new Vector3(side, 0.2f, side), Quaternion.identity, pavement, true, Surfaces.Asphalt);
            for (float s = -half + 8f; s < half - 4f; s += 10f) // centre dashes on the two streets this block owns
            {
                mb.Box(c + new Vector3(-Level.Block * 0.5f, 0.025f, s), new Vector3(0.2f, 0.02f, 4f), Quaternion.identity, paint);
                mb.Box(c + new Vector3(s, 0.025f, -Level.Block * 0.5f), new Vector3(4f, 0.02f, 0.2f), Quaternion.identity, paint);
            }
            for (float s = -6.4f; s < 7f; s += 1.6f) // zebra crossings at this block's corner junction
            {
                mb.Box(c + new Vector3(-Level.Block * 0.5f + s, 0.026f, -half + 2.5f), new Vector3(0.8f, 0.02f, 3f), Quaternion.identity, paint);
                mb.Box(c + new Vector3(-half + 2.5f, 0.026f, -Level.Block * 0.5f + s), new Vector3(3f, 0.02f, 0.8f), Quaternion.identity, paint);
            }
        }
        if (park)
        {
            if (!far) mb.Box(c + Vector3.up * 0.05f, new Vector3(side - 10f, 0.2f, side - 10f), Quaternion.identity, mat(new Color(0.3f, 0.46f, 0.18f)), true, Surfaces.Grass);
        }
        else
        {
            float lot = (side - 10f) / 2f; // 2x2 lots per block, 5 m pavement all round
            for (int i = 0; i < 2; i++)
                for (int j = 0; j < 2; j++)
                {
                    Vector3 lc = c + new Vector3((i - 0.5f) * lot, 0f, (j - 0.5f) * lot);
                    float w = Rand(rng, lot * 0.78f, lot * 0.97f), d = Rand(rng, lot * 0.78f, lot * 0.97f);
                    float h = 4f * Mathf.Round((Rand(rng, 12f, 26f) + tall * tall * Rand(rng, 30f, 130f)) / 4f);
                    int style = h > 60f ? (rng.Next(3) > 0 ? rng.Next(2) : 2 + rng.Next(3)) : h > 34f ? 2 + rng.Next(7) : 5 + rng.Next(6);
                    float step = Rand(rng, 0.45f, 0.75f); var m = buildingMats[style];
                    // keep the street line: push the building against the pavement
                    lc += new Vector3((i - 0.5f) * (lot - w), 0f, (j - 0.5f) * (lot - d));
                    mb.Box(lc + Vector3.up * 2.1f, new Vector3(w, 4.2f, d), Quaternion.identity, buildingMats[11], !far, null, true);
                    float h1 = h > 44f ? 4f * Mathf.Round(h * step / 4f) : h;
                    Tower(mb, lc, 4.2f, h1, w - 0.6f, d - 0.6f, m, far);
                    if (h1 < h) { Tower(mb, lc, h1, h - h1, w * 0.72f, d * 0.72f, m, far); if (h > 90f) Tower(mb, lc, h, 16f, w * 0.42f, d * 0.42f, m, far); }
                    if (far || density <= 0.5f) continue;
                    float top = h + (h1 < h && h > 90f ? 20.2f : 4.2f) - (h1 < h ? 4.2f : 0f);
                    for (int k = 0; k < 3; k++)
                        mb.Box(new Vector3(lc.x + Rand(deco, -w, w) * 0.14f, top + 1f, lc.z + Rand(deco, -d, d) * 0.14f), new Vector3(Rand(deco, 1.5f, 4f), 2f, Rand(deco, 1.5f, 4f)), Quaternion.identity, roofMat);
                    if (h > 90f) { mb.Box(new Vector3(lc.x, top + 9f, lc.z), new Vector3(0.5f, 18f, 0.5f), Quaternion.identity, roofMat); mb.Box(new Vector3(lc.x, top + 18f, lc.z), Vector3.one * 0.9f, Quaternion.identity, glow); }
                }
        }

        // Street lamps on the block corners
        if (far || density <= 0.3f) return;
        float o = half - 1f;
        for (int k = 0; k < 4; k++)
        {
            float sx = k < 2 ? -1f : 1f, sz = k % 2 == 0 ? -1f : 1f;
            Vector3 p = c + new Vector3(sx * o, 0f, sz * o);
            mb.Box(p + Vector3.up * 3.5f, new Vector3(0.18f, 7f, 0.18f), Quaternion.identity, lampMat, true);
            mb.Box(p + new Vector3(sx * 1.2f, 7f, 0f), new Vector3(2.6f, 0.12f, 0.14f), Quaternion.identity, lampMat);
            mb.Box(p + new Vector3(sx * 2.2f, 6.9f, 0f), new Vector3(0.9f, 0.1f, 0.32f), Quaternion.identity, glow);
            mb.Patch(p + new Vector3(sx * 3f, 0.16f, 0f), 18f, Quaternion.identity, pool);
        }
    }

    void Tower(MeshBuilder mb, Vector3 at, float y, float h, float w, float d, Material m, bool far)
    {
        mb.Box(at + Vector3.up * (y + h * 0.5f), new Vector3(w, h, d), Quaternion.identity, m, !far, null, true);
        mb.Box(at + Vector3.up * (y + h + 0.25f), new Vector3(w + 0.5f, 0.5f, d + 0.5f), Quaternion.identity, pavement); // roof edge
    }

    // Modern villa: two white volumes with big windows, overhanging roofs, terrace and pool
    void House(MeshBuilder mb, System.Random rng, Vector3 p)
    {
        Quaternion r = Quaternion.Euler(0f, Rand(rng, 0f, 360f), 0f);
        float w = Rand(rng, 12f, 16f), d = Rand(rng, 8f, 10f); Material m = buildingMats[5 + rng.Next(4)];
        bool red = rng.Next(3) == 0; Material roof = red ? roofRed : roofMat;
        mb.Box(p + Vector3.down * 1.3f, new Vector3(w + 12f, 3.2f, d + 12f), r, pavement, true, Surfaces.Asphalt); // terrace, buried on slopes
        mb.Box(p + r * new Vector3(0f, 2.3f, 0f), new Vector3(w, 4f, d), r, m, true, null, true);
        mb.Box(p + r * new Vector3(0f, 4.45f, 0f), new Vector3(w + 1.6f, 0.35f, d + 1.6f), r, roof);
        mb.Box(p + r * new Vector3(-w * 0.2f, 6.6f, -d * 0.1f), new Vector3(w * 0.55f, 4f, d * 0.75f), r, m, true, null, true);
        mb.Box(p + r * new Vector3(-w * 0.2f, 8.75f, -d * 0.1f), new Vector3(w * 0.55f + 1.6f, 0.35f, d * 0.75f + 1.6f), r, roof);
        mb.Box(p + r * new Vector3(w * 0.15f, 0.32f, d * 0.5f + 3.2f), new Vector3(8f, 0.06f, 3.6f), r, poolMat);
    }
    static float Rand(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
}
