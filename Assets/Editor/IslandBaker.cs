using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

// Builds the world once in the editor from the real map (NzMap) and the highways (RoadFinder): two terrains with the roads
// cut in, a painted colour map, plants, lakes, towns and other placed things, minimap and materials.
// Output: Resources/Island0+1.prefab, World.bytes and materials. Run: ApexBuild.BakeIsland
public static partial class IslandBaker
{
    const string Tex = "Assets/World/Textures/", Out = "Assets/World/", Res = "Assets/Resources/";
    const int W = NzMap.W, H = NzMap.H, A = 1024;   // height samples, paint samples per terrain
    const float Shoulder = 2.5f, Feather = 42f, Wide = 95f, Step = NzMap.Step;
    static float[,] h, road; static readonly List<Spot> spots = new(); static readonly List<Vector2> vents = new(); // hot pools at Rotorua

    public static void Bake()
    {
        ImportTextures();
        NzMap.Build(); Level.Roads = RoadFinder.Find(); RoadClearance.Align(Level.Roads);
        h = NzMap.Height; FindTowns(); CutRoads();
        SculptHighlands();
        RoadClearance.Clear(h,Level.Roads);
        Colors(); HotPools(); Things();

        var kinds = new byte[Island.KindW * Island.KindH];
        var prefabs = FoliageMaker.MakeAll(); float top = 0f; int plants = 0;
        foreach (float y in h) top = Mathf.Max(top, y);
        for (int part = 0; part < 2; part++)
        {
            float oz = Island.Origin.z + part * Island.Size; int row = part * (W - 1);
            var heights = new float[W, W]; for (int z = 0; z < W; z++) for (int x = 0; x < W; x++) heights[z, x] = Mathf.Clamp01((h[z + row, x] - Island.MinY) / (Island.MaxY - Island.MinY));
            var data = new TerrainData { heightmapResolution = W, alphamapResolution = A, baseMapResolution = 16 };
            data.size = new Vector3(Island.Size, Island.MaxY - Island.MinY, Island.Size);
            data.SetHeights(0, 0, heights);
            AssetDatabase.DeleteAsset(Out + $"Island{part}.asset"); AssetDatabase.CreateAsset(data, Out + $"Island{part}.asset");
            data.terrainLayers = new[] { Layer("Grass004", 5f), Layer("Ground037", 6f), Layer("Ground054", 6f), Layer("Rock030", 15f) };

            var splat = new float[A, A, 4]; var paint = new Color[A * A];
            Parallel.For(0, A, z =>
            {
                for (int x = 0; x < A; x++)
                {
                    float wx = Island.Origin.x + (x + 0.5f) / A * Island.Size, wz = oz + (z + 0.5f) / A * Island.Size;
                    var l = LookAt(wx, wz); paint[z * A + x] = l.color;
                    kinds[(z + part * A) * A + x] = (byte)(l.snow > 0.5f ? Ground.Snow : l.sand > 0.5f ? Ground.Sand : l.rock > 0.5f ? Ground.Rock : l.soil > 0.5f ? (l.wood > 0.4f ? Ground.Soil : Ground.Dirt) : Ground.Grass);
                    splat[z, x, 0] = l.grass; splat[z, x, 1] = l.soil; splat[z, x, 2] = l.sand; splat[z, x, 3] = l.rock;
                }
            });
            data.SetAlphamaps(0, 0, splat);
            var colors = SavePng(paint, A, Out + $"Colors{part}.png", false, true);
            Plant(data, oz, prefabs, part); plants += data.treeInstanceCount;

            string tm = Out + $"Ground{part}.mat"; var mat = AssetDatabase.LoadAssetAtPath<Material>(tm);
            if (!mat) { mat = new Material(Shader.Find("ApexCoast/Ground")); AssetDatabase.CreateAsset(mat, tm); }
            mat.SetTexture("_ColorMap", colors); mat.SetTexture("_SnowMap", Load("Snow015_4K-JPG_Color.jpg")); mat.SetColor("_SnowMean", Mean("Snow015")); mat.enableInstancing = true;
            string[] photos = { "Grass004", "Ground037", "Ground054", "Rock030" }; for (int i = 0; i < 4; i++) mat.SetColor("_Mean" + i, Mean(photos[i]));
            EditorUtility.SetDirty(mat);
            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Island" + part; go.transform.position = new Vector3(Island.Origin.x, Island.MinY, oz);
            var t = go.GetComponent<Terrain>(); t.materialTemplate = mat; t.drawInstanced = true; t.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; t.basemapDistance = 20000f;
            PrefabUtility.SaveAsPrefabAsset(go, Res + $"Island{part}.prefab"); Object.DestroyImmediate(go);
        }
        File.WriteAllBytes(Res + "Ground.bytes", kinds);
        Debug.Log($"[NZ] highest point {top:0} m, {plants} trees and rocks");

        WorldFile.Save(Res + "World.bytes", Level.Roads, NzMap.Lakes, spots, Trap());
        Debug.Log($"[NZ] {spots.Count} placed things, speed trap at sample {Trap()} of {Level.HighwayPath.Count}");
        Maps(); Materials(); CityMaker.Make();
        foreach (var old in new[] { Out + "Island.asset", Res + "Island.prefab", Out + "TerrainMat.mat" }) AssetDatabase.DeleteAsset(old);
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
    }

    // Every sample near a road is pulled to just under the road surface, with a soft slope back to the natural land
    static void CutRoads()
    {
        road = new float[H, W]; var roadY = new float[H, W]; var under = new bool[H, W]; // under = beneath a bridge
        for (int z = 0; z < H; z++) for (int x = 0; x < W; x++) road[z, x] = 999f;
        foreach (var r in Level.Roads)
            for (int i = 0; i < r.path.Count - 1; i++)
            {
                Vector3 a = r.path[i], b = r.path[i + 1]; bool bridge = r.bridge[i] && r.bridge[i + 1];
                float reach = r.width * 0.5f + (bridge ? 8f : Wide + 4f);
                int x0 = CellX(Mathf.Min(a.x, b.x) - reach), x1 = CellX(Mathf.Max(a.x, b.x) + reach), z0 = CellZ(Mathf.Min(a.z, b.z) - reach), z1 = CellZ(Mathf.Max(a.z, b.z) + reach);
                Vector2 a2 = new(a.x, a.z), ab = new Vector2(b.x, b.z) - a2;
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector2 p = new(Island.Origin.x + x * Step, Island.Origin.z + z * Step);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a2, ab) / ab.sqrMagnitude), d = Vector2.Distance(p, a2 + ab * t) - r.width * 0.5f, y = Mathf.Lerp(a.y, b.y, t);
                        if (d < road[z, x])
                        {
                            if (d < 3f && road[z, x] < 3f && !bridge && !under[z, x]) y = Mathf.Min(y, roadY[z, x]); // where two roads meet, stay below both
                            road[z, x] = d; roadY[z, x] = y; under[z, x] = bridge;
                        }
                        else if (d < 3f && !bridge) roadY[z, x] = Mathf.Min(roadY[z, x], y);
                    }
            }
        Parallel.For(0, H, z =>
        {
            for (int x = 0; x < W; x++)
            {
                float y = h[z, x], d = road[z, x], wx = Island.Origin.x + x * Step, wz = Island.Origin.z + z * Step;
                if (wx > -10f && wx < 1010f && wz > -155f && wz < 1010f) continue;
                if (under[z, x]) { if (d < 5f) h[z, x] = Mathf.Min(y, roadY[z, x] - 1.6f); }
                else if (d < Wide)
                {
                    float far = Mathf.Clamp(Mathf.Abs(y - roadY[z, x]) * 1.5f, Feather, Wide); // deep cuttings get wider sides
                    float flat = Shoulder; // towns get a level terrace either side of the road
                    foreach (var t in towns) { float k = S(t.radius + 60f, t.radius - 10f, Vector2.Distance(t.at, new Vector2(wx, wz))) * S(4f, 20f, NzMap.Shore(wx, wz)); flat = Mathf.Max(flat, 46f * k); far = Mathf.Lerp(far, Wide, k); }
                    h[z, x] = Mathf.Lerp(roadY[z, x] - 0.35f, y, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(flat, far, d)));
                }
            }
        });
    }

    // Add stratified ridges and erosion channels to the compressed DEM.
    // Road cuts, town terraces, lakes and sea margins keep their original heights.
    static void SculptHighlands()
    {
        Parallel.For(0, H, j =>
        {
            for (int i = 0; i < W; i++)
            {
                float altitude = h[j,i];
                if (altitude < 50f || road[j,i] < 18f) continue;
                float x = Island.Origin.x + i * Step, z = Island.Origin.z + j * Step;
                if (InTown(x,z)) continue;
                float weight = S(50,165,altitude) * S(18,72,road[j,i]) * S(12,70,NzMap.Shore(x,z));
                foreach (var town in towns)
                    weight *= S(town.radius, town.radius + 54f, Vector2.Distance(town.at, new Vector2(x,z)));
                if (weight <= 0f) continue;
                float u = x + 32f * (NzMap.Fbm(x,z,112,3) - 0.5f);
                float v = z + 29f * (NzMap.Fbm(z,x,93,3) - 0.5f);
                float spine = u * 0.83f + v * 0.56f, across = v * 0.83f - u * 0.56f;
                float relief = 0f;
                for (int octave = 0; octave < 4; octave++)
                {
                    float f = (1 << octave) / 91f;
                    float band = Mathf.Abs(2f * Mathf.PerlinNoise(311 + spine*f, 451 + across*f*0.48f) - 1f);
                    relief += (0.25f - band) * (26f / (1 << octave));
                }
                float gully = 1f - S(0f,0.14f,Mathf.Abs(NzMap.Fbm(u,v,52f,3) - 0.5f));
                h[j,i] = Mathf.Min(Island.MaxY - 1f, altitude + weight * (relief - 3.4f * gully));
            }
        });
    }

    // Refresh only the two terrain assets. Existing routes and reference GUIDs stay intact.
    public static void RefreshHighlands()
    {
        WorldFile.Load(File.ReadAllBytes(Res + "World.bytes"), out Level.Roads, out _, out var placed, out _);
        NzMap.Build();
        h = NzMap.Height; FindTowns(); CutRoads(); SculptHighlands();
        spots.Clear(); spots.AddRange(placed);
        vents.Clear();
        foreach (var s in placed)
            if (s.kind.StartsWith("pool") || s.kind == "steam") vents.Add(new Vector2(s.pos.x,s.pos.z));
        for (int part = 0; part < 2; part++)
        {
            var data = AssetDatabase.LoadAssetAtPath<TerrainData>(Out + $"Island{part}.asset");
            var trees = data.treePrototypes;
            var details = data.detailPrototypes;
            var prefabs = new GameObject[trees.Length + details.Length];
            for (int i = 0; i < trees.Length; i++) prefabs[i] = trees[i].prefab;
            for (int i = 0; i < details.Length; i++) prefabs[trees.Length + i] = details[i].prototype;
            if (trees.Length != FoliageMaker.Trees || details.Length != 6) throw new System.Exception("Unexpected foliage layout");
            var heights = new float[W,W];
            int changed = 0;
            var original = data.GetHeights(0,0,W,W);
            for (int j = 0; j < W; j++)
                for (int i = 0; i < W; i++)
                {
                    int row = part * (W - 1) + j;
                    heights[j,i] = Mathf.InverseLerp(Island.MinY, Island.MaxY, h[row,i]);
                    if (Mathf.Abs(heights[j,i] - original[j,i]) > 0.0002f) changed++;
                }
            data.SetHeights(0,0,heights);
            Plant(data, Island.Origin.z + part * Island.Size, prefabs, part);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssetIfDirty(data);
            Debug.Log($"[Highlands] Island {part}: {changed} changed heights, {data.treeInstanceCount} trees and rocks");
        }
    }

    static int CellX(float x) => Mathf.Clamp(Mathf.RoundToInt((x - Island.Origin.x) / Step), 0, W - 1);
    static int CellZ(float z) => Mathf.Clamp(Mathf.RoundToInt((z - Island.Origin.z) / Step), 0, H - 1);
    static float S(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));
    static float Y(float x, float z) => h[CellZ(z), CellX(x)];
    static float Slope(float x, float z) { int i = Mathf.Clamp(CellX(x), 1, W - 2), j = Mathf.Clamp(CellZ(z), 1, H - 2); float a = h[j, i + 1] - h[j, i - 1], b = h[j + 1, i] - h[j - 1, i]; return Mathf.Sqrt(a * a + b * b) / (2f * Step); }
    static float RoadAt(float x, float z) => road[CellZ(z), CellX(x)];
    static bool InTown(float x, float z) => x > -16f && x < 1016f && z > -170f && z < 1016f;

    // ---- how each place looks ----
    struct Look { public Color color; public float grass, soil, sand, rock, wood, farm, tussock, wet, snow, y, slope, shore, road; public int near; public bool hedge; }

    static readonly Vector2[] Divide = { new(3400, -700), new(4300, -380), new(4960, -187), new(5600, 120), new(6030, 417), new(6620, 700), new(7400, 900), new(9000, 900) }; // main divide of the Southern Alps: z -> x
    static float Alps(float z) { int i = 1; while (i < Divide.Length - 1 && z > Divide[i].x) i++; return Mathf.Lerp(Divide[i - 1].y, Divide[i].y, Mathf.InverseLerp(Divide[i - 1].x, Divide[i].x, z)); }
    static Color C(int r, int g, int b) => new(r / 255f, g / 255f, b / 255f);

    static NzMap.Lens L(string n) => System.Array.Find(NzMap.Lenses, l => l.name == n);
    static float Lw(NzMap.Lens l, float x, float z) => l != null ? NzMap.Weight(l, x, z) : 0f;
    static readonly NzMap.Lens Tong = L("Tongariro"), Tara = L("Taranaki"), Roto = L("Rotorua"), Cook = L("Aoraki"), Mil = L("Milford");

    static Look LookAt(float x, float z)
    {
        var l = new Look { y = Y(x, z), slope = Slope(x, z), shore = NzMap.Shore(x, z), road = RoadAt(x, z), near = NzMap.NearWater(x, z) };
        float n = NzMap.Fbm(x, z, 55f, 4) - 0.5f, big = NzMap.Fbm(x + 700f, z, 300f, 3), south = S(3350f, 3650f, z);
        float west = south * S(-60f, 160f, x - Alps(z) + n * 120f), dry = south * (1f - west) * S(4500f, 5400f, z);
        float volcano = Lw(Tong, x, z), tara = Lw(Tara, x, z), summit = Tara != null ? Vector2.Distance(Tara.at, new Vector2(x, z)) : 1e6f, fjord = Lw(Mil, x, z);
        l.wet = Mathf.Max(west, fjord); float treeLine = Mathf.Lerp(150f, 128f, south);

        // Native bush: hills and the wet west; a perfect circle of it around Mt Taranaki, as in real life
        float want = big + S(0.12f, 0.45f, l.slope) * 0.16f + l.wet * 0.22f - volcano * 0.3f - dry * 0.2f;
        l.wood = S(0.5f, 0.58f, want + n * 0.12f); l.wood = Mathf.Lerp(l.wood, S(395f, 380f, summit + n * 12f), tara * S(640f, 430f, summit));
        l.wood *= S(treeLine + 18f, treeLine - 12f, l.y + n * 30f) * S(1.6f + 1.4f * l.wet, 1.2f + 1f * l.wet, l.slope) * S(0.4f, 1.6f, l.y - Island.SeaY);
        l.tussock = Mathf.Max(volcano * 0.95f, dry) * (1f - l.wood); l.tussock = Mathf.Max(l.tussock, S(treeLine - 25f, treeLine + 10f, l.y) * (1f - l.wood));
        l.farm = (1f - l.wood) * S(0.2f, 0.11f, l.slope) * S(85f, 65f, l.y) * (1f - volcano) * (1f - 0.75f * dry) * (1f - fjord) * S(26f, 40f, l.shore);

        // Grass: lush in the north and west, golden in the dry south and on the volcanic plateau
        Color pasture = Color.Lerp(C(92, 116, 44), C(122, 134, 60), big * 1.4f - 0.2f), gold = Color.Lerp(C(162, 148, 112), C(136, 126, 92), n + 0.5f);
        Color ground = Color.Lerp(pasture, gold, l.tussock);
        if (l.farm > 0.4f) // paddocks with hedgerows, hay and ploughed fields
        {
            float turn = Mathf.Floor((NzMap.Fbm(x + 700f, z, 900f, 1)) * 5f) * 0.5f, u = (x * Mathf.Cos(turn) + z * Mathf.Sin(turn)) / 96f, v = (-x * Mathf.Sin(turn) + z * Mathf.Cos(turn)) / 64f; int r = Mathf.FloorToInt(v); u += r * 0.37f; int c = Mathf.FloorToInt(u);
            float pick = Hash(c, r), eu = Mathf.Min(u - c, c + 1 - u) * 96f, ev = Mathf.Min(v - r, r + 1 - v) * 64f; l.hedge = Mathf.Min(eu, ev) < 2.2f && Hash(c + 9, r) < 0.6f;
            Color field = pick < 0.3f ? C(84, 116, 38) : pick < 0.55f ? C(112, 130, 54) : pick < 0.75f ? C(134, 140, 70) : pick < 0.9f ? C(170, 154, 88) : C(112, 88, 60);
            field *= 0.97f + 0.06f * Mathf.Sign(Mathf.Sin((Hash(r, c) < 0.5f ? u * 96f : v * 64f) * 0.5f)); // mowing lines
            ground = Color.Lerp(ground, field, S(0.4f, 0.8f, l.farm) * 0.85f);
        }
        ground = Color.Lerp(ground, Color.Lerp(C(52, 66, 32), C(38, 54, 28), l.wet), l.wood * 0.85f);

        Color stone = Color.Lerp(Color.Lerp(C(124, 120, 112), C(78, 92, 70), l.wet), C(78, 68, 64), Mathf.Max(volcano, tara)); stone *= 0.9f + 0.5f * n;
        if (volcano > 0f) stone = Color.Lerp(stone, C(120, 72, 54), volcano * S(0.55f, 0.7f, NzMap.Fbm(x, z + 500f, 120f, 3)) * 0.8f); // red scoria
        float bare = Mathf.Max(S(0.8f, 1.15f, l.slope + n * 0.35f - 0.25f * l.wood), S(treeLine + 8f, treeLine + 55f, l.y + n * 50f) * 0.85f);
        bare = Mathf.Max(bare, Mathf.Max(volcano, tara * S(420f, 250f, summit)) * S(80f, 120f, l.y + n * 35f));
        if (fjord > 0f) bare *= Mathf.Lerp(1f, Mathf.Clamp01(0.75f * S(1.7f, 2.9f, l.slope + n * 1.6f) + S(120f, 175f, l.y + n * 40f)), fjord); // rainforest clings to Milford's walls
        bare = Mathf.Clamp01(bare);

        // Shores: golden sand, white in the far north, black from Taranaki's iron; grey stones at the lakes
        bool sea = l.near == 1; float beach = sea ? S(4.2f, 2.6f, l.y - Island.SeaY + n * 2.5f) : S(9f, 4f, l.shore + n * 6f); beach *= S(0.75f, 0.4f, l.slope);
        float black = S(150f, 400f, x) * S(1200f, 1500f, z) * (1f - south);
        Color sand = Color.Lerp(z < 100f ? C(232, 216, 184) : C(214, 190, 142), C(70, 66, 66), Mathf.Max(black, tara)); sand = Color.Lerp(sand, C(150, 146, 136), S(3600f, 4000f, z) * 0.7f);
        if (!sea) sand = C(136, 134, 126);
        if (l.shore <= 0f) { sand = Color.Lerp(sand, sand * 0.6f, Mathf.Clamp01(-l.shore / 60f)); beach = 1f; bare = 0f; }

        // Braided rivers on the flat valley floors below Aoraki
        float cook = Lw(Cook, x, z), river = cook * S(0.09f, 0.04f, l.slope) * S(100f, 88f, l.y) * S(0.35f, 0.5f, big + 0.12f);
        if (river > 0f && l.shore > 0f)
        {
            float thread = Mathf.Min(Mathf.Abs(NzMap.Fbm(x, z * 0.55f, 46f, 2) - 0.5f), Mathf.Abs(NzMap.Fbm(x + 333f, z * 0.6f, 60f, 2) - 0.48f));
            sand = Color.Lerp(C(112, 168, 176), C(152, 150, 142), S(0.012f, 0.03f, thread)); beach = Mathf.Max(beach, river * S(0.16f, 0.1f, thread));
        }
        foreach (var vent in vents)
        {
            float d = Vector2.Distance(vent, new Vector2(x, z)) + n * 26f; if (d > 46f) continue;
            sand = d < 14f ? C(226, 218, 196) : Color.Lerp(C(206, 160, 92), C(176, 164, 130), S(14f, 44f, d)); beach = Mathf.Max(beach, S(46f, 30f, d)); l.wood *= S(20f, 46f, d); l.farm = 0f; l.tussock = 0f;
        }
        float verge = S(5.5f, 1.2f, l.road + n * 3f);

        float line = Mathf.Lerp(Mathf.Lerp(225f, 168f, south), 215f, fjord) - cook * 22f; line = Mathf.Lerp(line, 162f, tara); // snow line
        l.snow = S(line - 8f, line + 12f, l.y + n * 80f) * S(2.5f, 1.8f, l.slope + n * 1.2f);
        l.rock = bare * (1f - beach); l.sand = beach; l.soil = Mathf.Max(l.wood, verge * 0.9f) * (1f - l.rock) * (1f - l.sand); l.grass = Mathf.Max(0f, 1f - l.rock - l.sand - l.soil);
        Color col = Color.Lerp(ground, C(128, 120, 104), verge * 0.75f); col = Color.Lerp(col, stone, l.rock); col = Color.Lerp(col, sand, l.sand); col = Color.Lerp(col, C(236, 241, 248), l.snow);
        if (l.snow > 0f) { l.rock *= 1f - l.snow; l.soil *= 1f - l.snow; l.grass *= 1f - l.snow; l.sand = Mathf.Lerp(l.sand, 1f, l.snow); }

        // Baked shade: hollows darker, ridges brighter
        float close = 0f, wide = 0f; for (int k = 0; k < 8; k++) { float a = k * 0.7854f, dx = Mathf.Cos(a), dz = Mathf.Sin(a); close += Y(x + dx * 11f, z + dz * 11f); wide += Y(x + dx * 48f, z + dz * 48f); }
        col.a = Mathf.Clamp(1f - (close / 8f - l.y) * 0.11f - (wide / 8f - l.y) * 0.016f, 0.45f, 1f) * (1f - 0.25f * l.wood);
        if (l.snow > 0.4f) col.a = Mathf.Max(col.a, 0.88f);
        l.color = col; return l;
    }
    static float Hash(int a, int b) { unchecked { uint k = (uint)a * 374761393u + (uint)b * 668265263u; k = (k ^ (k >> 13)) * 1274126177u; return ((k ^ (k >> 16)) & 0xffff) / 65535f; } }

    static void Colors()
    {
        foreach (var l in NzMap.Lakes) l.color = l.name == "Pukaki" || l.name == "Tekapo" ? C(62, 160, 178) : l.name == "Queenstown" ? C(30, 92, 132) : l.name == "Taupo" ? C(40, 118, 150) : C(72, 138, 128); // glacier milk, deep blue
    }

    // Steaming ground around the lake at Rotorua
    static void HotPools()
    {
        spots.Clear(); vents.Clear(); if (Roto == null) return;
        var rng = new System.Random(8); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        for (int tries = 0; tries < 6000 && vents.Count < 9; tries++)
        {
            var p = Roto.at + new Vector2(R(-330f, 330f), R(-330f, 330f)); float d = RoadAt(p.x, p.y);
            if (p.x > -40f || NzMap.Shore(p.x, p.y) < 22f || Slope(p.x, p.y) > 0.14f || d < 14f || (vents.Count < 6 && d > 70f) || vents.Exists(v => Vector2.Distance(v, p) < 60f)) continue;
            vents.Add(p); Put(vents.Count % 3 == 0 ? "steam" : "pool" + vents.Count % 3, p, R(0f, 360f));
        }
        Debug.Log($"[NZ] {vents.Count} hot pools");
    }

    static void Put(string kind, Vector2 p, float yaw) => spots.Add(new Spot { kind = kind, pos = new Vector3(p.x, Y(p.x, p.y), p.y), yaw = yaw });

    // Straightest place in the middle of the highway
    static int Trap()
    {
        var p = Level.HighwayPath; int best = p.Count / 2; float bs = 1e9f;
        for (int i = p.Count / 4; i < p.Count * 4 / 5; i++)
        {
            float bend = 0f; for (int k = -7; k < 5; k++) bend += Vector3.Angle(p[i + k + 1] - p[i + k], p[i + k + 2] - p[i + k + 1]);
            if (Level.Roads[0].bridge[Mathf.Min(i * 4, Level.Roads[0].bridge.Length - 1)]) bend += 50f; if (bend < bs) { bs = bend; best = i; }
        }
        return best;
    }

    static TerrainLayer Layer(string id, float size)
    {
        string path = Out + id + ".terrainlayer";
        var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (!l) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, path); }
        l.diffuseTexture = Load(id + "_4K-JPG_Color.jpg"); l.normalMapTexture = Load(id + "_4K-JPG_NormalGL.jpg");
        l.tileSize = Vector2.one * size; l.smoothness = 0f; l.metallic = 0f;
        EditorUtility.SetDirty(l);
        return l;
    }

    static Texture2D Load(string f) => AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + f);

    static void ImportTextures()
    {
        AssetDatabase.Refresh();
        foreach (var f in Directory.GetFiles(Tex, "*.jpg"))
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(f.Replace('\\', '/'));
            var type = f.Contains("Normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (imp.textureType == type && imp.anisoLevel == 8 && imp.maxTextureSize == 4096) continue;
            imp.textureType = type; imp.anisoLevel = 8; imp.maxTextureSize = 4096;
            imp.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = type == TextureImporterType.NormalMap ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6 });
            imp.SaveAndReimport();
        }
        var sky = (TextureImporter)AssetImporter.GetAtPath(Tex + "Sky.hdr");
        if (sky.textureShape != TextureImporterShape.TextureCube)
        {
            var s = new TextureImporterSettings(); sky.ReadTextureSettings(s);
            s.textureShape = TextureImporterShape.TextureCube; s.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
            s.cubemapConvolution = TextureImporterCubemapConvolution.Specular; s.seamlessCubemap = true;
            sky.SetTextureSettings(s); sky.maxTextureSize = 256; sky.SaveAndReimport();
        }
    }

    static Texture2D SavePng(Color[] px, int w, string path, bool linear = false, bool clamp = false)
    {
        var t = new Texture2D(w, px.Length / w, TextureFormat.RGBA32, false, linear); t.SetPixels(px);
        File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.sRGBTexture = !linear; imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; imp.anisoLevel = 8; imp.ignoreMipmapLimit = clamp; imp.maxTextureSize = 4096; imp.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.ASTC_6x6 }); imp.SaveAndReimport(); // painted maps stay sharp on every phone
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void Steam() // soft round puff
    {
        const int n = 64; var px = new Color[n * n];
        for (int i = 0; i < px.Length; i++) { float x = i % n / 31.5f - 1f, y = i / n / 31.5f - 1f, d = Mathf.Sqrt(x * x + y * y) + (Mathf.PerlinNoise(i % n * 0.09f, i / n * 0.09f) - 0.5f) * 0.5f; px[i] = new Color(1f, 1f, 1f, S(1f, 0.1f, d)); }
        for (int i = 0; i < n; i++) px[i].a = px[i * n].a = px[i * n + n - 1].a = px[n * n - 1 - i].a = 0f;
        var m = Mat("SteamMat", "Universal Render Pipeline/Particles/Unlit"); m.CopyPropertiesFromMaterial(AssetDatabase.LoadAssetAtPath<Material>(Res + "RainMat.mat")); m.shaderKeywords = new[] { "_SURFACE_TYPE_TRANSPARENT" };
        m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; m.SetColor("_BaseColor", Color.white); m.SetTexture("_BaseMap", SavePng(px, n, Out + "Steam.png", false, true));
    }

    static Material Mat(string name, string shader)
    {
        string p = Res + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, p); }
        if (m.shader.name != shader) m.shader = Shader.Find(shader);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Lit(string name, Texture2D col, Texture2D bump, float smooth, Vector2 tile)
    {
        var m = Mat(name, "Universal Render Pipeline/Lit");
        m.SetTexture("_BaseMap", col); m.SetTextureScale("_BaseMap", tile); m.SetFloat("_Smoothness", smooth);
        if (bump) { m.SetTexture("_BumpMap", bump); m.EnableKeyword("_NORMALMAP"); }
        return m;
    }

    static Color[] Pixels(string f) { var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(Tex + f)); var p = t.GetPixels(); Object.DestroyImmediate(t); return p; }

    static void Materials()
    {
        // Road: asphalt photo repeated 4x across 18 m, with painted lines baked in (no flicker, no extra draw)
        const int W = 4096; var src = Pixels("Asphalt012_4K-JPG_Color.jpg"); var px = new Color[W * W];
        for (int y = 0; y < W; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = Color.black;
                for (int k = 0; k < 4; k++) c += src[(y * 4 + k) % W * W + (x * 4 + k) % W] * 0.25f;
                c = Color.Lerp(c, new Color(c.grayscale, c.grayscale, c.grayscale), 0.4f) * 1.3f;
                float m = Mathf.Abs((x + 0.5f) / W - 0.5f) * 18f, v = y / (float)W * 18f;
                float wear = 0.75f + 0.25f * Mathf.PerlinNoise(x * 0.015f, y * 0.015f), track = Mathf.Exp(-Mathf.Pow((Mathf.Abs(m - 4.5f) - 0.85f) / 0.4f, 2f));
                c *= 1f - track * 0.14f; // darker wheel tracks
                if (m > 8.15f && m < 8.35f) c = Color.Lerp(c, new Color(0.88f, 0.88f, 0.85f), wear);
                if (m < 0.11f && v % 9f < 4f) c = Color.Lerp(c, new Color(0.95f, 0.72f, 0.2f), wear);
                c.a = 1f; px[y * W + x] = c;
            }
        var roadTex = SavePng(px, W, Out + "Road.png");
        void RoadLike(string name, Texture2D col, string grain, float size, Vector2 tile, Color tint, float cracks, float verge)
        {
            var m = Mat(name, "ApexCoast/Road"); m.shaderKeywords = new string[0];
            m.SetTexture("_BaseMap", col); m.SetTextureScale("_BaseMap", tile); m.SetColor("_BaseColor", tint);
            m.SetTexture("_GrainMap", Load(grain + "_4K-JPG_Color.jpg")); m.SetTexture("_BumpMap", Load(grain + "_4K-JPG_NormalGL.jpg")); m.SetColor("_GrainMean", Mean(grain)); m.SetTexture("_SideMap", Load("Gravel041_4K-JPG_Color.jpg")); m.SetColor("_SideMean", Mean("Gravel041"));
            m.SetFloat("_Grain", size); m.SetFloat("_Cracks", cracks); m.SetFloat("_Verge", verge);
        }
        RoadLike("RoadMat", roadTex, "Asphalt012", 2.2f, Vector2.one, Color.white, 1f, 1f);
        RoadLike("AsphaltMat", Load("Asphalt012_4K-JPG_Color.jpg"), "Asphalt012", 2.2f, Vector2.one * 0.2f, new Color(1.3f, 1.3f, 1.32f), 1f, 0f);
        RoadLike("DirtMat", Load("Ground037_4K-JPG_Color.jpg"), "Ground037", 2.6f, new Vector2(2f, 3f), new Color(1.15f, 0.95f, 0.75f), 0f, 0f);
        RoadLike("ConcreteMat", Load("Concrete034_4K-JPG_Color.jpg"), "Concrete034", 2.4f, new Vector2(0.25f, 0.5f), new Color(0.82f, 0.82f, 0.8f), 0f, 0f);

        var w = Mat("WaterMat", "ApexCoast/Water");
        w.SetTexture("_DepthMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Out + "SeaDepth.png"));
        w.SetVector("_Area", new Vector4(Island.Origin.x, Island.Origin.z, Island.Size, Island.Length));
        Mat("SkyMat", "ApexCoast/Sky"); Mat("PoolMat", "ApexCoast/LightPool"); Mat("SignMat", "ApexCoast/Sign"); Steam();
        AssetDatabase.DeleteAsset(Res + "SkyCube.hdr"); AssetDatabase.CopyAsset(Tex + "Sky.hdr", Res + "SkyCube.hdr");
    }
}
