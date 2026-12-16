using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

// Second half of the baker: what stands and grows on the land.
public static partial class IslandBaker
{
    static (string name, Vector2 at, float radius, string kind)[] towns;
    static void FindTowns()
    {
        var list = new List<(string name, Vector2 at, float radius, string kind)>
        {
            ("Hamilton", NzMap.Place(-37.787, 175.279), 300f, "office"),
            ("Whangārei", NzMap.Place(-35.725, 174.323), 250f, "office"),
            ("Kerikeri", NzMap.Place(-35.228, 173.950), 200f, "house"),
        };
        const string osmPlaces = "MapData/Northland/osm_places.txt";
        if (System.IO.File.Exists(osmPlaces))
        {
            foreach (var line in System.IO.File.ReadAllLines(osmPlaces))
            {
                var c = line.Split('|');
                if (c.Length < 4) continue;
                string name = c[0], kind = c[1];
                if (kind == "beach" || name == "Auckland" || name == "Hamilton" || name == "Whangarei" || name == "Whangārei" || name == "Kerikeri") continue;
                double lat = double.Parse(c[2], System.Globalization.CultureInfo.InvariantCulture);
                double lon = double.Parse(c[3], System.Globalization.CultureInfo.InvariantCulture);
                Vector2 at = NzMap.Place(lat, lon);
                if (at.x < Island.Origin.x + 120f || at.x > Island.Origin.x + Island.Size - 120f || at.y < Island.Origin.z + 120f || at.y > Island.Origin.z + Island.Length - 120f) continue;
                if (InTown(at.x, at.y) || NzMap.Shore(at.x, at.y) < 30f) continue;
                float r = kind == "city" ? 260f : kind == "town" ? 170f : 120f;
                string bkind = kind == "city" ? "office" : "house";
                list.Add((name, at, r, bkind));
            }
        }
        towns = list.ToArray();
        for (int i = 0; i < towns.Length; i++) // centre each town on its nearest road
        {
            Vector2 best = towns[i].at; float bd = 1e9f;
            foreach (var r in Level.Roads) for (int k = 4; k < r.path.Count - 4; k++) { if (r.bridge[k]) continue; var q = new Vector2(r.path[k].x, r.path[k].z); float d = (q - towns[i].at).sqrMagnitude; if (d < bd) { bd = d; best = q; } }
            if (bd < 450f * 450f) towns[i].at = best;
        }
    }

    // ---- placed things: towns, sheep, boats, signs (drawn at runtime by Places) ----
    static void Things()
    {
        var rng = new System.Random(77); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var used = new List<Vector2>();
        bool Free(Vector2 p, float gap, float roadGap, float maxSlope)
        {
            if (p.x < Island.Origin.x + 30f || p.x > Island.Origin.x + Island.Size - 30f || InTown(p.x, p.y) || NzMap.Shore(p.x, p.y) < 16f || RoadAt(p.x, p.y) < roadGap || Slope(p.x, p.y) > maxSlope) return false;
            if (gap < 30f) for (int k = 0; k < 8; k++) if (Mathf.Abs(Y(p.x + 8f * Mathf.Cos(k * 0.785f), p.y + 8f * Mathf.Sin(k * 0.785f)) - Y(p.x, p.y)) > 2.6f) return false; // no buildings over a drop
            foreach (var u in used) if ((u - p).sqrMagnitude < gap * gap) return false;
            return true;
        }
        foreach (var (name, at, radius, kind) in towns)
        {
            int built = 0, signs = 0; bool city = kind == "office";
            foreach (var r in Level.Roads)
            {
                if (r.dirt) continue;
                for (int i = 4; i < r.path.Count - 4; i++)
                {
                    Vector2 p = new(r.path[i].x, r.path[i].z); float d = Vector2.Distance(p, at), before = Vector2.Distance(new(r.path[i - 1].x, r.path[i - 1].z), at), edge = radius + 25f;
                    Vector3 dir = (r.path[i + 1] - r.path[i - 1]).normalized; Vector2 side = new(dir.z, -dir.x);
                    if (signs < 4 && !r.bridge[i] && (before - edge) * (d - edge) < 0f) // town name where the road comes in, facing the driver
                    { bool inwards = d < edge; Put("sign" + name, p + side * (inwards ? 12.5f : -12.5f), Quaternion.LookRotation(inwards ? dir : -dir).eulerAngles.y); signs++; }
                    if (d > radius || i % 5 != 0) continue;
                    for (int row = 0; row < (city ? 4 : 3); row++)
                        foreach (float s in new[] { -1f, 1f })
                        {
                            var q = p + side * (s * (city ? 27f + row * 30f : 23f + row * 25f)); if (!Free(q, city ? 27f : 20f, city ? 14f : 11f, 0.45f)) continue;
                            used.Add(q); Put(city && Vector2.Distance(q, at) > radius * 0.62f ? "house" : kind, q, Mathf.Atan2(-side.x * s, -side.y * s) * Mathf.Rad2Deg); built++;
                        }
                }
            }
            Debug.Log($"[NZ] town {name}: {built} buildings, {signs} signs, at {at}");
        }

        // Countryside along the roads: sheep, farms, hay bales
        for (int tries = 0, sheep = 0, farms = 0, hay = 0; tries < 60000 && (sheep < 130 || farms < 60 || hay < 60); tries++)
        {
            var r = Level.Roads[rng.Next(Level.Roads.Length)]; var c = r.path[rng.Next(r.path.Count)]; var p = new Vector2(c.x + R(-120f, 120f), c.z + R(-120f, 120f)); var l = LookAt(p.x, p.y);
            if (l.farm < 0.6f && !(l.tussock > 0.6f && l.y < 110f && l.slope < 0.2f)) continue;
            if (sheep < 130 && Free(p, 34f, 12f, 0.25f)) { used.Add(p); Put("sheep", p, R(0f, 360f)); sheep++; }
            else if (farms < 60 && l.farm > 0.6f && Free(p, 70f, 25f, 0.12f)) { used.Add(p); Put(farms % 3 == 0 ? "barn" : "house", p, R(0f, 360f)); farms++; }
            else if (hay < 60 && l.farm > 0.7f && Free(p, 40f, 14f, 0.12f)) { used.Add(p); Put("hay", p, R(0f, 360f)); hay++; }
        }

        // Shoreline: umbrellas on the sunny northern beaches, boats off every coast, a lighthouse on the far cape
        int boats = 0, shades = 0; Vector2 cape = new(0f, 1e9f);
        for (int tries = 0; tries < 400000 && (boats < 70 || shades < 260 || tries < 100000); tries++)
        {
            var p = new Vector2(R(Island.Origin.x + 60f, Island.Origin.x + Island.Size - 60f), R(Island.Origin.z + 60f, Island.Origin.z + Island.Length - 60f)); float d = NzMap.Shore(p.x, p.y); int at = NzMap.WaterAt(p.x, p.y);
            if (d < -40f && d > -240f && boats < 70 && !(p.x > -260f && p.x < 1260f && p.y < -100f && p.y > -700f)) { spots.Add(new Spot { kind = "boat", pos = new Vector3(p.x, NzMap.Level(at), p.y), yaw = R(0f, 360f) }); boats++; }
            if (at != 0 || NzMap.NearWater(p.x, p.y) != 1) continue;
            if (d > 7f && d < 19f && shades < 260 && p.y < 3200f && Y(p.x, p.y) < 1.6f && Mathf.PerlinNoise(p.x * 0.012f + 50f, p.y * 0.012f + 50f) > 0.5f && RoadAt(p.x, p.y) > 10f && !InTown(p.x, p.y))
            { const float e = 6f; Put("umbrella", p, Mathf.Atan2(NzMap.Shore(p.x - e, p.y) - NzMap.Shore(p.x + e, p.y), NzMap.Shore(p.x, p.y - e) - NzMap.Shore(p.x, p.y + e)) * Mathf.Rad2Deg); shades++; }
            if (d > 12f && d < 24f && p.y - p.x * 0.4f < cape.y - cape.x * 0.4f) cape = p; // furthest north-west
        }
        Put("lighthouse", cape, 0f);
    }

    // ---- plants ----
    // Trees: 0 tree fern, 1-2 native broadleaf, 3 beech/pine, 4 bush, 5 rock, 6 pohutukawa (red flowers), 7 golden poplar, 8 cabbage tree. Ground cover: grass, tussock, lupin, fern
    // Keep spacing and random seeds stable. Only shrink crowns so existing
    // road clearances remain valid. Scale rocks according to terrain slope.
    internal static void ShapeGrove(TerrainData data, float oz, TreeInstance[] trees)
    {
        for (int i = 0; i < trees.Length; i++)
        {
            Vector3 pos = trees[i].position;
            float x = Island.Origin.x + pos.x * Island.Size, z = oz + pos.z * Island.Size;
            if (InTown(x, z)) continue;
            float scale = trees[i].prototypeIndex == 5
                ? Mathf.Lerp(0.8f, 1.08f, data.GetSteepness(pos.x, pos.z) / 45f)
                : Mathf.Lerp(0.72f, 1f, Mathf.PerlinNoise((x + 6140f) / 95f, (z + 7290f) / 95f));
            trees[i].widthScale *= scale;
            trees[i].heightScale *= scale;
        }
    }

    static void Plant(TerrainData data, float oz, GameObject[] prefabs, int part)
    {
        const int kinds = FoliageMaker.Trees; var protos = new TreePrototype[kinds];
        for (int i = 0; i < kinds; i++) protos[i] = new TreePrototype { prefab = prefabs[i] };
        data.treePrototypes = protos;
        var rng = new System.Random(42 + part); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var trees = new List<TreeInstance>();
        void Add(float x, float z, int kind, float wide, float tall) => trees.Add(new TreeInstance { position = new Vector3((x - Island.Origin.x) / Island.Size, 0f, (z - oz) / Island.Size), prototypeIndex = kind, widthScale = wide, heightScale = tall, rotation = R(0f, 6.28f), color = Color.white, lightmapColor = Color.white });
        const float cell = 6.6f;
        for (float gz = 2f; gz < Island.Size - cell; gz += cell)
            for (float gx = 2f; gx < Island.Size - cell; gx += cell)
            {
                float x = Island.Origin.x + gx + R(0f, cell), z = oz + gz + R(0f, cell), roll = R(0f, 1f); int dice = rng.Next(10);
                if (NzMap.Shore(x, z) < 5f || InTown(x, z) || RoadAt(x, z) < 4f) continue;
                var l = LookAt(x, z); if (l.snow > 0.3f) continue;
                bool south = z > 3500f, coast = l.near == 1 && l.shore < 70f && !south; float close = S(160f, 60f, l.road); int kind = -1; // close: plant thicker where people drive
                if (l.rock > 0.6f) { if (roll < 0.035f) kind = 5; }
                else if (l.sand > 0.6f) { if (roll < 0.012f) kind = 5; else if (coast && roll < 0.03f) kind = 8; }
                else if (l.hedge && l.farm > 0.5f) { if (roll < 0.85f) kind = south ? 3 : dice < 3 ? 3 : 4; }
                else if (l.wood > 0.5f)
                {
                    if (roll < 0.5f + 0.2f * close) kind = l.wet > 0.5f || !south ? (dice < 3 ? 0 : dice < 9 ? 1 + dice % 2 : 8) : dice < 3 ? 1 : 3;
                    else if (roll < 0.5f + 0.35f * close) kind = 4;
                }
                else if (coast && roll < 0.13f) kind = dice < 3 ? 8 : 6;
                else if (l.tussock > 0.5f) { if (roll < 0.012f) kind = 5; else if (roll < 0.03f) kind = 4; else if (south && l.y < 80f && roll < 0.045f) kind = 7; }
                else if (roll < 0.035f) kind = south ? (dice < 5 ? 7 : 3) : new[] { 1, 2, 8, 6 }[dice % 4];
                else if (roll < 0.055f) kind = 4;
                // Fill gaps with secondary growth, retaining open meadows.
                if (kind < 0 && l.wood > 0.42f && l.slope < 0.85f && l.road > 6f &&
                    Hash((int)gx, (int)gz) < 0.37f) kind = dice < 5 ? 4 : south ? 3 : 0;
                if (l.slope > 1.55f || (kind == 5 && l.slope > 1.05f)) continue;
                if (kind < 0 || (kind != 4 && l.road < 7f) || vents.Exists(v => (v - new Vector2(x, z)).sqrMagnitude < 24f * 24f)) continue;
                if (spots.Exists(s => (s.pos.x - x) * (s.pos.x - x) + (s.pos.z - z) * (s.pos.z - z) < 13f * 13f)) continue;
                float size = kind switch { 5 => R(0.4f, 1f) * R(0.6f, 3f), 4 => R(0.7f, 1.6f), 3 => R(0.7f, 1.35f), 0 => R(0.75f, 1.25f), 7 => R(0.9f, 1.2f), _ => R(0.8f, 1.2f) * R(0.85f, 1.35f) };
                if (kind != 5 && kind != 4 && l.wood > 0.42f && l.road > 10f && dice < 4)
                {
                    float sx = x + 2.6f, sz = z - 2.1f;
                    if (Slope(sx,sz) < 0.68f && NzMap.Shore(sx,sz) > 6f && RoadAt(sx,sz) > 6f)
                        Add(sx,sz,4,1.18f,0.8f);
                }
                Add(x, z, kind, kind == 7 ? size * 0.5f : size, kind == 7 ? size * 1.5f : size * R(0.9f, 1.15f));
            }
        if (part == 0) // cabbage trees and pohutukawa along the city pavements, and trees in the three parks (see TileStreamer.CityBlock)
            for (int bx = 0; bx < 10; bx++)
                for (int bz = 0; bz < 10; bz++)
                {
                    float cx = bx * 100f + 50f, cz = bz * 100f + 50f; void City(float x, float z, int kind, float s) => Add(x, z, kind, s, s);
                    for (int k = -2; k <= 2; k++)
                    {
                        City(cx + k * 14f, cz - 40.4f, 8, R(0.8f, 1.05f)); City(cx + k * 14f, cz + 40.4f, 8, R(0.8f, 1.05f));
                        if (bx % 3 == 1) { City(cx - 40.4f, cz + k * 14f, 6, R(0.55f, 0.7f)); City(cx + 40.4f, cz + k * 14f, 6, R(0.55f, 0.7f)); }
                    }
                    if ((bx == 4 && bz == 3) || (bx == 7 && bz == 7) || (bx == 2 && bz == 6))
                        for (int k = 0; k < 45; k++) City(cx + R(-34f, 34f), cz + R(-34f, 34f), k % 5 == 0 ? 0 : k % 5 == 1 ? 4 : k % 5 == 2 ? 6 : 1 + k % 2, R(0.7f, 1.2f));
                }
        var instances = trees.ToArray();
        ShapeGrove(data, oz, instances);
        data.SetTreeInstances(instances, true);

        const int D = 2048; data.SetDetailResolution(D, 32); data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
        DetailPrototype Cover(int i, float w0, float w1, float t0, float t1) => new() { prototype = prefabs[kinds + i], usePrototypeMesh = true, useInstancing = true, renderMode = DetailRenderMode.VertexLit, minWidth = w0, maxWidth = w1, minHeight = t0, maxHeight = t1, noiseSpread = 0.2f, alignToGround = 0.6f, positionJitter = 1f, healthyColor = Color.white, dryColor = Color.white, useDensityScaling = true };
        data.detailPrototypes = new[] { Cover(0, 0.8f, 1.5f, 0.45f, 1.2f), Cover(1, 0.9f, 1.7f, 0.8f, 1.5f), Cover(2, 0.8f, 1.3f, 0.8f, 1.4f), Cover(3, 0.9f, 1.8f, 0.8f, 1.5f), Cover(4, 0.6f, 1.7f, 0.6f, 1.7f), Cover(5, 0.8f, 1.2f, 0.5f, 0.95f) };
        var cover = new int[6][,]; for (int i = 0; i < 6; i++) cover[i] = new int[D, D];
        Parallel.For(0, D, j =>
        {
            for (int i = 0; i < D; i++)
            {
                float x = Island.Origin.x + (i + 0.5f) / D * Island.Size, z = oz + (j + 0.5f) / D * Island.Size, far = RoadAt(x, z);
                if (far < 1.2f || NzMap.Shore(x, z) < 1.5f || InTown(x, z)) continue;
                var l = LookAt(x, z); float chance = Hash(i + part * D, j), clump = NzMap.Fbm(x + 41f, z, 14f, 2);
                // Loose stones: road edges, lake shores, river beds, the foot of cliffs. Dune grass behind the beaches.
                if (l.snow < 0.3f && l.slope < 1.1f && (far < 4.5f ? chance < 0.45f : l.rock > 0.35f ? clump > 0.42f : l.sand > 0.5f && (l.near != 1 ? clump > 0.4f : chance < 0.06f))) cover[4][j, i] = l.rock > 0.35f || l.near != 1 && l.sand > 0.5f ? 2 : 1;
                if (l.near == 1 && l.sand > 0.2f && l.y > 0.9f && l.shore > 9f && clump > 0.47f && far > 2.3f) cover[1][j, i] = 4;
                if (far < 2.3f || l.shore < 7f) continue;
                if (l.rock > 0.5f || l.sand > 0.5f || l.snow > 0.2f || l.slope > 0.9f) continue;
                float k = NzMap.Fbm(x, z, 22f, 2);
                if (z > 4700f && l.wet < 0.3f && l.tussock > 0.4f && l.y < 90f && NzMap.Fbm(x + 99f, z, 75f, 2) > 0.5f && (l.shore < 60f || far < 34f)) cover[2][j, i] = k > 0.4f ? 4 : 1; // lupins by the lakes and roads of the Mackenzie country
                if (l.wood > 0.5f) cover[3][j, i] = k > 0.46f ? 2 : 0;
                else if (l.tussock > 0.45f) cover[1][j, i] = Mathf.RoundToInt(S(0.2f, 0.5f, k) * 5f);
                else
                {
                    cover[0][j, i] = Mathf.RoundToInt(S(0.25f, 0.5f, k) * (l.farm > 0.6f ? 4f : 8f) * (far < 30f ? 1.4f : 1f));
                    if (clump > 0.54f && (far < 40f || chance < 0.3f)) cover[5][j, i] = 2;
                }
            }
        });
        for (int i = 0; i < 6; i++) data.SetDetailLayer(0, 0, i, cover[i]);
    }

    static Color Mean(string id) // average colour of a photo, for the ground shader
    {
        var p = Pixels(id + "_4K-JPG_Color.jpg"); Vector3 m = Vector3.zero; int n = 0; for (int i = 0; i < p.Length; i += 7, n++) { var c = p[i].linear; m += new Vector3(c.r, c.g, c.b); }
        m /= n; return new Color(m.x, m.y, m.z, 1f).gamma; // stored like any colour; Unity turns it back to linear
    }

    // Water depth for the water shader (red = sea, green = lakes), and the shaded minimap picture. Both 1024 x 2048 for the whole country.
    static void Maps()
    {
        const int SX = 1024, SZ = 2048; const float cell = Island.Size / SX;
        var depth = new Color[SX * SZ]; var map = new Color[SX * SZ];
        Parallel.For(0, SZ, z =>
        {
            for (int x = 0; x < SX; x++)
            {
                float wx = Island.Origin.x + (x + 0.5f) * cell, wz = Island.Origin.z + (z + 0.5f) * cell, y = Y(wx, wz), d = Mathf.Clamp01((Island.SeaY - y) / 20f), lake = 0f;
                int id = NzMap.NearWater(wx, wz), at = NzMap.WaterAt(wx, wz); if (id > 1 && NzMap.Shore(wx, wz) < 12f) lake = Mathf.Clamp01((NzMap.Level(id) - y) / 20f);
                depth[z * SX + x] = new Color(d, lake, 0f, 1f);
                Color c = at == 1 ? Color.Lerp(new Color(0.2f, 0.6f, 0.65f), new Color(0.06f, 0.25f, 0.42f), d * 1.5f) : at > 1 ? NzMap.Lakes[at - 2].color
                    : LookAt(wx, wz).color * (1.15f * Mathf.Clamp(1f + (y - Y(wx + 9f, wz + 9f)) * 0.04f, 0.55f, 1.4f));
                if (wx > -8f && wx < 1008f && wz > -150f && wz < 1008f)
                    c = wz < 0f || Mathf.Abs(wx / 100f - Mathf.Round(wx / 100f)) < 0.09f || Mathf.Abs(wz / 100f - Mathf.Round(wz / 100f)) < 0.09f ? new Color(0.72f, 0.72f, 0.74f) : new Color(0.42f, 0.42f, 0.45f);
                c.a = 1f; map[z * SX + x] = c;
            }
        });
        foreach (var r in Level.Roads)
            foreach (var p in r.path)
                for (int dz = -2; dz <= 2; dz++)
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        int x = (int)((p.x - Island.Origin.x) / cell) + dx, z = (int)((p.z - Island.Origin.z) / cell) + dz;
                        if (dx * dx + dz * dz <= 5 && x >= 0 && z >= 0 && x < SX && z < SZ) map[z * SX + x] = r.dirt ? new Color(0.85f, 0.68f, 0.45f) : Color.white;
                    }
        SavePng(depth, SX, Out + "SeaDepth.png", true, true);
        SavePng(map, SX, Res + "MapTex.png", false, true);
    }
}
