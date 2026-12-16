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
    readonly List<Vector2Int> drop = new();
    Vector2Int lastCentre;
    int lastRadius = -1;
    Material[] buildingMats, awnings;
    Material roofMat, lampMat, pavement, paint, pool, slabs, lawn, kerb, gutter, yellow, red, green;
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
        pool = Resources.Load<Material>("PoolMat");
        awnings = new[] { mat(new Color(0.08f, 0.38f, 0.41f)), mat(new Color(0.70f, 0.28f, 0.13f)),
                          mat(new Color(0.14f, 0.22f, 0.34f)), mat(new Color(0.82f, 0.61f, 0.26f)) };
        slabs = new Material(pavement); slabs.SetFloat("_Slabs", 1f);
        kerb = mat(new Color(0.6f, 0.6f, 0.58f)); gutter = mat(new Color(0.27f, 0.27f, 0.265f)); yellow = mat(new Color(0.9f, 0.68f, 0.12f));
        Material Lamp(Color c) { var m = new Material(glow); m.SetColor("_BaseColor", c); m.SetColor("_EmissionColor", c * 1.6f); return m; } // traffic lights shine by day too
        red = Lamp(new Color(1f, 0.1f, 0.06f)); green = Lamp(new Color(0.1f, 0.95f, 0.45f));
        // Park lawn: the same grass photo as the land, drawn by the road shader
        var grass = Island.Parts[0].terrainData.terrainLayers[0]; lawn = new Material(pavement);
        lawn.SetTexture("_BaseMap", grass.diffuseTexture); lawn.SetTextureScale("_BaseMap", Vector2.one / 4f); lawn.SetColor("_BaseColor", new Color(0.8f, 0.95f, 0.62f));
        lawn.SetTexture("_GrainMap", grass.diffuseTexture); lawn.SetColor("_GrainMean", Island.Parts[0].materialTemplate.GetColor("_Mean0")); lawn.SetTexture("_BumpMap", grass.normalMapTexture); lawn.SetFloat("_Grain", 1.7f);
        BuildFarCity();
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
        if (radius == newRadius && density == newDensity && loaded.Count > 0) return;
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
        drop.Clear();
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
        Vector2Int c = TileOf(target.position);
        if (lastCentre == c && lastRadius == radius) return;
        lastCentre = c;
        lastRadius = radius;
        wanted.Clear();
        for (int dx = -radius; dx <= radius; dx++)
            for (int dz = -radius; dz <= radius; dz++)
            {
                var tile = new Vector2Int(c.x + dx, c.y + dz);
                // Only city blocks are generated here. Terrain is managed by Unity.
                if (farCity.ContainsKey(tile)) wanted.Add(tile);
            }
        wanted.Sort((a, b) => (a - c).sqrMagnitude.CompareTo((b - c).sqrMagnitude));
    }

    static void Unload(GameObject go) => MeshBuilder.Release(go);

    GameObject BuildTile(Vector2Int tile)
    {
        var mb = new MeshBuilder();
        foreach (var (bx, bz) in Blocks(tile)) CityBlock(mb, bx, bz, false);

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
            mb.Box(c + Vector3.up * 0.02f, new Vector3(side, 0.2f, side), Quaternion.identity, slabs, true, Surfaces.Asphalt);
            Street(mb, c, half, bx, bz);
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
            if (!far) mb.Box(c + Vector3.up * 0.05f, new Vector3(side - 10f, 0.2f, side - 10f), Quaternion.identity, lawn, true, Surfaces.Grass);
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
                    // District silhouettes are seeded independently of detail density.
                    int form = (bx * 13 + bz * 7 + i * 3 + j + style) % 5;
                    float crown = h1 == h ? h + 4.2f : h > 90f ? h + 16f : h;
                    float cap = h1 == h ? 0.93f : h > 90f ? 0.39f : 0.68f;
                    if (form == 0 && h < 46f)
                        mb.Gable(lc + Vector3.up * (crown + 0.46f), new Vector3(w * cap, 3.8f, d * cap),
                            Quaternion.identity, roofMat, pavement);
                    else if (form == 1 || form == 4)
                    {
                        float bw = w * cap * 0.55f, bd = d * cap * 0.67f;
                        Vector3 pent = lc + new Vector3(w * cap * 0.14f, crown + 0.48f, 0);
                        Tower(mb, pent, 0, form == 1 ? 4f : 8f, bw, bd, buildingMats[style % 2], far);
                    }
                    if (!far && density > 0.5f)
                    {
                        float sign = j * 2 - 1, wall = sign * (d - 0.6f) * 0.5f;
                        if (form == 2 || form == 3)
                        {
                            int floors = Mathf.Min(8, Mathf.FloorToInt(h1 / 4f));
                            for (int f = 1; f < floors; f++)
                            {
                                float x = ((f + i) % 2 == 0 ? 1 : -1) * w * 0.205f;
                                Vector3 deck = lc + new Vector3(x, 4.2f + f * h1 / floors, wall + sign * 0.68f);
                                mb.Box(deck, new Vector3(w * 0.38f, 0.21f, 1.58f), Quaternion.identity, pavement);
                                mb.Box(deck + new Vector3(0, 0.53f, sign * 0.71f),
                                    new Vector3(w * 0.38f, 0.91f, 0.11f), Quaternion.identity, lampMat);
                            }
                        }
                        else if (h > 30f)
                            for (int fin = -2; fin <= 2; fin++)
                                mb.Box(lc + new Vector3(w * fin * 0.18f, 4.2f + h1 * 0.5f, wall),
                                    new Vector3(0.28f, h1, 1.05f), Quaternion.identity, pavement);
                    }
                    // A stepped observation tower anchors the harbour skyline.
                    // Keep its silhouette in both tile representations.
                    if (bx == 5 && bz == 5 && i == 0 && j == 0)
                    {
                        float roof = h + (h1 < h ? (h > 90f ? 16f : 0f) : 4.2f);
                        void Ring(float y, float bottom, float upper, float height, Material material)
                            => mb.Cylinder(lc + Vector3.up * (roof + y), bottom, upper, height, far ? 12 : 32, material);
                        Ring(0, 5.8f, 3.4f, 71f, pavement);
                        Ring(62, 4.1f, 11.2f, 6f, roofMat);
                        Ring(68, 11.2f, 11.7f, 0.8f, glow);
                        Ring(68.8f, 11.7f, 13f, 4.2f, lampMat);
                        Ring(73, 13.5f, 10f, 1.2f, pavement);
                        Ring(74.2f, 10f, 7f, 3.8f, roofMat);
                        Ring(78, 3.4f, 2f, 22f, pavement);
                        Ring(100, 1.4f, 0.38f, 34f, roofMat);
                        Ring(134, 0.62f, 0.62f, 1.3f, glow);
                        if (!far)
                            for (int rib = 0; rib < 24; rib++)
                            {
                                Quaternion turn = Quaternion.Euler(0f, 15f * rib, 0f);
                                mb.Box(lc + turn * new Vector3(0, roof + 70.9f, 12.36f),
                                    new Vector3(0.15f, 4.4f, 0.22f), turn * Quaternion.Euler(17f, 0, 0), pavement);
                            }
                    }
                    if (far || density <= 0.5f) continue;
                    int district = (bx / 3 + 2 * (bz / 3) + i + j) % awnings.Length;
                    Vector3 outward = (i == j) ? Vector3.forward * (2 * j - 1) : Vector3.right * (2 * i - 1);
                    Vector3 door = lc + outward * ((i == j ? d : w) * 0.5f);
                    Shop(mb, door, outward, awnings[district], style);
                    if (bx == 5 && bz == 5 && i == 0 && j == 0) continue;
                    float top = h + (h1 < h && h > 90f ? 20.2f : 4.2f) - (h1 < h ? 4.2f : 0f);
                    if (form == 0 && h < 46f) continue;
                    if (form == 1 || form == 4) top += form == 1 ? 4.5f : 8.5f;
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

    // Kerbs, gutters, markings and street furniture along the four sides of a block. Pictures only: nothing here stops a car.
    void Street(MeshBuilder mb, Vector3 c, float half, int bx, int bz)
    {
        if (density <= 0.3f) return; // Lite keeps bare streets
        bool full = density > 0.8f;
        for (int s = 0; s < 4; s++)
        {
            Quaternion turn = Quaternion.Euler(0f, s * 90f, 0f);
            // x runs along the kerb, z out to the road, 0 = the kerb line
            void Part(float x, float y, float z, float w, float h, float d, Material m) => mb.Box(c + turn * new Vector3(x, y, half + z), new Vector3(w, h, d), turn, m);
            Part(0f, 0.04f, -0.13f, half * 2f, 0.21f, 0.26f, kerb);
            Part(0f, 0.022f, 0.22f, half * 2f - 0.6f, 0.012f, 0.42f, gutter);
            for (float x = -26f; x <= 26.1f; x += 6.5f) // parking bays
            {
                Part(x, 0.028f, 1.5f, 0.12f, 0.012f, 2.1f, paint);
                Part(x, 0.028f, 2.55f, 1.1f, 0.012f, 0.12f, paint);
            }
            for (int e = -1; e <= 1; e += 2)
            {
                for (float x = 29f; x < half - 6f; x += 2f) Part(e * x, 0.028f, 0.6f, 1.1f, 0.012f, 0.12f, yellow); // no stopping near the corner
                if (!full) continue;
                for (float x = half - 9f; x < half - 3f; x += 1.6f) { Vector3 b = c + turn * new Vector3(e * x, 0.12f, half - 0.75f); mb.Cylinder(b, 0.09f, 0.08f, 0.85f, 8, lampMat); mb.Cylinder(b + Vector3.up * 0.62f, 0.095f, 0.095f, 0.1f, 8, paint); } // bollards
                Part(e * 19f, 0.032f, 0.24f, 1f, 0.012f, 0.36f, lampMat); // drain
                for (int k = -2; k <= 2; k++) Part(e * 19f + k * 0.17f, 0.036f, 0.24f, 0.05f, 0.012f, 0.3f, kerb);
            }
            // Stop line for the traffic that drives on the left, and its signal
            Part(half - 5f, 0.028f, 4f, 0.4f, 0.012f, 7f, paint);
            float px = half - 5f;
            Part(px, 2.7f, -0.9f, 0.16f, 5.2f, 0.16f, lampMat); Part(px, 5.2f, 0.7f, 0.12f, 0.12f, 3.2f, lampMat);
            foreach (float z in new[] { -0.9f, 2.1f })
            {
                float y = z < 0f ? 3.3f : 5f; bool go = s % 2 == 0;
                Part(px - 0.16f, y, z, 0.26f, 1.05f, 0.4f, gutter);
                Part(px - 0.3f, y + (go ? -0.32f : 0.32f), z, 0.06f, 0.24f, 0.24f, go ? green : red);
            }
            if (!full) continue;
            Vector3 bin = c + turn * new Vector3(-8f, 0.12f, half - 1.1f);
            mb.Cylinder(bin, 0.26f, 0.3f, 0.95f, 10, awnings[(bx + s) % awnings.Length]); mb.Cylinder(bin + Vector3.up * 0.95f, 0.33f, 0.2f, 0.12f, 10, lampMat);
            if ((bx + bz * 2 + s) % 4 == 0) // bus shelter
            {
                Part(4f, 2.55f, -1.5f, 4.6f, 0.1f, 1.7f, lampMat);
                for (int e = -1; e <= 1; e += 2) { Part(4f + e * 2.2f, 1.35f, -2.2f, 0.09f, 2.4f, 0.09f, lampMat); Part(4f + e * 2.2f, 1.35f, -0.8f, 0.09f, 2.4f, 0.09f, lampMat); }
                Part(4f, 1.5f, -2.22f, 4.3f, 1.7f, 0.04f, buildingMats[0]);
                Part(6.2f, 1.45f, -1.5f, 0.12f, 1.9f, 1.15f, awnings[(bz + s) % awnings.Length]);
                Part(3.6f, 0.58f, -1.9f, 2.8f, 0.09f, 0.45f, roofMat); Part(2.6f, 0.34f, -1.9f, 0.09f, 0.44f, 0.4f, lampMat); Part(4.6f, 0.34f, -1.9f, 0.09f, 0.44f, 0.4f, lampMat);
                Part(4f, 0.028f, 1.5f, 12f, 0.014f, 0.14f, yellow);
            }
        }
    }

    void Shop(MeshBuilder mb, Vector3 door, Vector3 outward, Material accent, int style)
    {
        Quaternion facing = Quaternion.LookRotation(outward);
        void Part(float x, float y, float z, float width, float height, float depth, Material material)
            => mb.Box(door + facing * new Vector3(x, y, z), new Vector3(width, height, depth), facing, material);
        float span = 5f + style % 4;
        Part(0, 3.3f, 0.9f, span, 0.18f, 1.9f, accent);
        Part(0, 3.1f, 1.76f, span, 0.28f, 0.12f, accent);
        Part(0, 1.52f, 0.05f, 2.9f, 2.8f, 0.17f, lampMat);
        if (density < 0.8f) return;
        Part(0, 3.18f, 0.62f, 2.8f, 0.08f, 0.14f, glow);
        for (int side = -1; side <= 1; side += 2)
        {
            Part(side * 1.58f, 1.65f, 0.23f, 0.27f, 3.06f, 0.5f, pavement);
            Part(side * 0.16f, 1.34f, 0.17f, 0.055f, 0.74f, 0.09f, paint);
        }
        // Bench on the building side of the footpath, clear of the tree line.
        Part(7, 0.58f, 1.2f, 2.4f, 0.12f, 0.56f, roofMat);
        Part(7, 0.91f, 0.95f, 2.4f, 0.62f, 0.09f, accent);
        for (int side = -1; side <= 1; side += 2)
            Part(7 + side * 0.9f, 0.32f, 1.2f, 0.14f, 0.4f, 0.46f, lampMat);
    }

    void Tower(MeshBuilder mb, Vector3 at, float y, float h, float w, float d, Material m, bool far)
    {
        mb.Box(at + Vector3.up * (y + h * 0.5f), new Vector3(w, h, d), Quaternion.identity, m, !far, null, true);
        mb.Box(at + Vector3.up * (y + h + 0.25f), new Vector3(w + 0.5f, 0.5f, d + 0.5f), Quaternion.identity, pavement); // roof edge
    }

    static float Rand(System.Random r, float a, float b) => a + (float)r.NextDouble() * (b - a);
}
