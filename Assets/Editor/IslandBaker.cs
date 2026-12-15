using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Builds the island once in the editor: terrain heights with roads cut in, ground textures, trees, grass,
// water depth map, minimap and materials. Output: Resources/Island.prefab + materials. Run: ApexBuild.BakeIsland
public static class IslandBaker
{
    const string Tex = "Assets/World/Textures/", Out = "Assets/World/", Res = "Assets/Resources/";
    const int N = 2049, A = 1024;           // height samples, splat samples
    const float Shoulder = 2.5f, Feather = 42f;

    public static void Bake()
    {
        ImportTextures();
        Level.ComputePaths();

        // Heights, then cut the roads in: every sample near a road is pulled to just under the road surface
        float step = Island.Size / (N - 1);
        var h = new float[N, N]; var road = new float[N, N]; var roadY = new float[N, N]; var under = new bool[N, N]; // under = beneath a bridge
        for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++) { h[z, x] = Island.Height(Island.Origin.x + x * step, Island.Origin.z + z * step); road[z, x] = 999f; }
        foreach (var (path, width) in Level.Roads)
            for (int i = 0; i < path.Count - 1; i++)
            {
                Vector3 a = path[i], b = path[i + 1];
                bool bridge = Level.IsBridge((a + b) * 0.5f);
                float reach = width * 0.5f + (bridge ? 8f : Feather + 6f);
                int x0 = Cell(Mathf.Min(a.x, b.x) - reach - Island.Origin.x, step), x1 = Cell(Mathf.Max(a.x, b.x) + reach - Island.Origin.x, step);
                int z0 = Cell(Mathf.Min(a.z, b.z) - reach - Island.Origin.z, step), z1 = Cell(Mathf.Max(a.z, b.z) + reach - Island.Origin.z, step);
                Vector2 a2 = new(a.x, a.z), ab = new Vector2(b.x, b.z) - a2;
                for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector2 p = new(Island.Origin.x + x * step, Island.Origin.z + z * step);
                        float t = Mathf.Clamp01(Vector2.Dot(p - a2, ab) / ab.sqrMagnitude), d = Vector2.Distance(p, a2 + ab * t) - width * 0.5f;
                        if (d < road[z, x]) { road[z, x] = d; roadY[z, x] = Mathf.Lerp(a.y, b.y, t); under[z, x] = bridge; }
                    }
            }
        var heights = new float[N, N]; float top = -99f;
        for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            {
                float y = h[z, x], d = road[z, x], wx = Island.Origin.x + x * step, wz = Island.Origin.z + z * step;
                bool town = wx > -10f && wx < 1010f && wz > -155f && wz < 1010f;
                if (under[z, x]) { if (d < 5f && !town) y = Mathf.Min(y, roadY[z, x] - 1.6f); }
                else if (d < Feather && !town) y = Mathf.Lerp(roadY[z, x] - 0.35f, y, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Shoulder, Feather, d)));
                h[z, x] = y; top = Mathf.Max(top, y);
                heights[z, x] = Mathf.Clamp01((y - Island.MinY) / (Island.MaxY - Island.MinY));
            }

        var data = new TerrainData { heightmapResolution = N, alphamapResolution = A, baseMapResolution = 1024 };
        data.size = new Vector3(Island.Size, Island.MaxY - Island.MinY, Island.Size);
        data.SetHeights(0, 0, heights);
        AssetDatabase.DeleteAsset(Out + "Island.asset");
        AssetDatabase.CreateAsset(data, Out + "Island.asset");

        // Ground textures: 0 grass, 1 forest floor, 2 sand, 3 rock
        data.terrainLayers = new[] { Layer("Grass004", 6f, 0.9f, new Color(0.95f, 1.2f, 0.6f)), Layer("Ground037", 8f, 1f, new Color(0.8f, 0.85f, 0.6f)), Layer("Ground054", 7f, 0.8f, new Color(1.1f, 1.02f, 0.88f)), Layer("Rock030", 22f, 1.3f, Color.white) };
        var splat = new float[A, A, 4];
        for (int z = 0; z < A; z++)
            for (int x = 0; x < A; x++)
            {
                float u = (x + 0.5f) / A, v = (z + 0.5f) / A; var g = At(u, v, h, road);
                float wx = Island.Origin.x + u * Island.Size, wz = Island.Origin.z + v * Island.Size, n = Island.Fbm(wx / 60f, wz / 60f, 4) - 0.5f;
                float rock = Smooth(0.5f, 0.85f, g.slope + n * 0.5f) + Smooth(230f, 330f, g.y + n * 120f) * 0.8f;
                float sand = Smooth(5.5f, 2.5f, g.y + n * 6f) * Smooth(0.6f, 0.35f, g.slope);
                float forest = Smooth(0.46f, 0.58f, Forest(wx, wz) + n * 0.25f) + Smooth(6f, 1.5f, g.road) * 0.9f; // dirt verges
                rock = Mathf.Clamp01(rock) * (1f - sand); forest = Mathf.Clamp01(forest) * (1f - sand) * (1f - rock);
                splat[z, x, 3] = rock; splat[z, x, 2] = sand; splat[z, x, 1] = forest; splat[z, x, 0] = Mathf.Max(0f, 1f - rock - sand - forest);
            }
        data.SetAlphamaps(0, 0, splat);

        Plant(data, h, road);
        Debug.Log($"[Island] highest point {top:0} m, {data.treeInstanceCount} trees and rocks");

        // Prefab in Resources
        string tm = Out + "TerrainMat.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(tm);
        if (!mat) { mat = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")); AssetDatabase.CreateAsset(mat, tm); }
        mat.enableInstancing = true; EditorUtility.SetDirty(mat);
        var go = Terrain.CreateTerrainGameObject(data);
        go.name = "Island"; go.transform.position = Island.Origin;
        var t2 = go.GetComponent<Terrain>(); t2.materialTemplate = mat; t2.drawInstanced = true; t2.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        PrefabUtility.SaveAsPrefabAsset(go, Res + "Island.prefab");
        Object.DestroyImmediate(go);

        Maps(h, road);
        Materials();
        CityMaker.Make();
        AssetDatabase.SaveAssets();
    }

    static int Cell(float m, float step) => Mathf.Clamp(Mathf.RoundToInt(m / step), 0, N - 1);
    static float Smooth(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));
    static float Forest(float x, float z) => Island.Fbm(x / 340f + 11f, z / 340f + 7f, 3);

    static (float y, float slope, float road) At(float u, float v, float[,] h, float[,] road)
    {
        int x = Mathf.Clamp((int)(u * (N - 1)), 1, N - 2), z = Mathf.Clamp((int)(v * (N - 1)), 1, N - 2); float s = Island.Size / (N - 1) * 2f;
        float dx = (h[z, x + 1] - h[z, x - 1]) / s, dz = (h[z + 1, x] - h[z - 1, x]) / s;
        return (h[z, x], Mathf.Sqrt(dx * dx + dz * dz), road[z, x]);
    }

    static void Plant(TerrainData data, float[,] h, float[,] road)
    {
        var prefabs = FoliageMaker.MakeAll();
        var protos = new TreePrototype[6];
        for (int i = 0; i < 6; i++) protos[i] = new TreePrototype { prefab = prefabs[i] };
        data.treePrototypes = protos;

        var rng = new System.Random(42); float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        var trees = new List<TreeInstance>();
        const float cell = 9f;
        for (float gz = 0; gz < Island.Size; gz += cell)
            for (float gx = 0; gx < Island.Size; gx += cell)
            {
                float u = (gx + R(0f, cell)) / Island.Size, v = (gz + R(0f, cell)) / Island.Size, roll = R(0f, 1f);
                if (u > 0.999f || v > 0.999f) continue;
                var g = At(u, v, h, road);
                float wx = Island.Origin.x + u * Island.Size, wz = Island.Origin.z + v * Island.Size;
                if (g.y < 0.2f || g.road < 4f || (wx > -16f && wx < 1016f && wz > -170f && wz < 1016f)) continue;
                float wood = Smooth(0.42f, 0.54f, Forest(wx, wz)); int kind = -1; // 0 palm, 1-2 broadleaf, 3 pine, 4 bush, 5 rock
                if (g.slope > 0.65f) { if (roll < 0.05f) kind = 5; }
                else if (g.y < 7f) { if (roll < 0.14f) kind = 0; else if (roll < 0.17f) kind = 4; else if (roll < 0.18f) kind = 5; }
                else if (g.y < 110f + wood * 25f)
                {
                    if (roll < 0.07f + wood * 0.55f) kind = rng.Next(5) == 0 && g.y < 30f ? 0 : 1 + rng.Next(2);
                    else if (roll < 0.14f + wood * 0.62f) kind = 4;
                    else if (roll > 0.993f) kind = 5;
                }
                else if (g.y < 290f) { if (roll < 0.06f + wood * 0.34f) kind = 3; else if (roll > 0.985f) kind = 5; }
                else if (roll < 0.02f) kind = 5;
                if (kind < 0 || (kind != 4 && g.road < 6f)) continue;
                float s = kind switch { 5 => R(0.4f, 1f) * R(0.6f, 3f), 4 => R(0.7f, 1.6f), 3 => R(0.7f, 1.4f), _ => R(0.8f, 1.2f) * R(0.9f, 1.4f) };
                trees.Add(new TreeInstance { position = new Vector3(u, 0f, v), prototypeIndex = kind, widthScale = s, heightScale = s * R(0.9f, 1.15f), rotation = R(0f, 6.28f), color = Color.white, lightmapColor = Color.white });
            }
        // Palms along the city pavements, and trees in the three parks (see TileStreamer.CityBlock)
        void City(float x, float z, int kind, float s) => trees.Add(new TreeInstance { position = new Vector3((x - Island.Origin.x) / Island.Size, 0f, (z - Island.Origin.z) / Island.Size), prototypeIndex = kind, widthScale = s, heightScale = s, rotation = R(0f, 6.28f), color = Color.white, lightmapColor = Color.white });
        for (int bx = 0; bx < 10; bx++)
            for (int bz = 0; bz < 10; bz++)
            {
                float cx = bx * 100f + 50f, cz = bz * 100f + 50f;
                for (int k = -2; k <= 2; k++)
                {
                    City(cx + k * 14f, cz - 40.4f, 0, R(0.75f, 1f)); City(cx + k * 14f, cz + 40.4f, 0, R(0.75f, 1f));
                    if (bx % 3 == 1) { City(cx - 40.4f, cz + k * 14f, 1, R(0.6f, 0.75f)); City(cx + 40.4f, cz + k * 14f, 1, R(0.6f, 0.75f)); }
                }
                if ((bx == 4 && bz == 3) || (bx == 7 && bz == 7) || (bx == 2 && bz == 6))
                    for (int k = 0; k < 45; k++) City(cx + R(-34f, 34f), cz + R(-34f, 34f), k % 5 == 0 ? 0 : k % 5 == 1 ? 4 : 1 + k % 2, R(0.7f, 1.2f));
            }
        data.SetTreeInstances(trees.ToArray(), true);

        const int D = 2048;
        data.SetDetailResolution(D, 32);
        data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
        data.detailPrototypes = new[]
        {
            new DetailPrototype { prototype = prefabs[6], usePrototypeMesh = true, useInstancing = true, renderMode = DetailRenderMode.VertexLit,
                minWidth = 0.8f, maxWidth = 1.5f, minHeight = 0.6f, maxHeight = 1.5f, noiseSpread = 0.2f, alignToGround = 0.6f, positionJitter = 1f,
                healthyColor = Color.white, dryColor = Color.white, useDensityScaling = true },
        };
        var grass = new int[D, D];
        for (int z = 0; z < D; z++)
            for (int x = 0; x < D; x++)
            {
                float u = (x + 0.5f) / D, v = (z + 0.5f) / D; var g = At(u, v, h, road);
                float wx = Island.Origin.x + u * Island.Size, wz = Island.Origin.z + v * Island.Size;
                if (g.y < 4f || g.y > 280f || g.slope > 0.6f || g.road < 2.5f || (wx > -14f && wx < 1014f && wz > -170f && wz < 1014f)) continue;
                float k = Island.Fbm(wx / 25f, wz / 25f, 2) - Smooth(0.5f, 0.62f, Forest(wx, wz)) * 0.2f;
                grass[z, x] = Mathf.RoundToInt(Smooth(0.2f, 0.48f, k) * 9f);
            }
        data.SetDetailLayer(0, 0, 0, grass);
    }

    static TerrainLayer Layer(string id, float size, float bump, Color tint)
    {
        string path = Out + id + ".terrainlayer";
        var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (!l) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, path); }
        l.diffuseTexture = Load(id + "_1K-JPG_Color.jpg"); l.normalMapTexture = Load(id + "_1K-JPG_NormalGL.jpg");
        l.tileSize = Vector2.one * size; l.normalScale = bump; l.smoothness = 0f; l.metallic = 0f;
        l.diffuseRemapMax = new Vector4(tint.r, tint.g, tint.b, 1f);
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
            if (imp.textureType == type && imp.anisoLevel == 6) continue;
            imp.textureType = type; imp.anisoLevel = 6; imp.maxTextureSize = 1024; imp.SaveAndReimport();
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
        imp.sRGBTexture = !linear; imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat; imp.anisoLevel = 8; imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Sea depth for the water shader, and the shaded minimap picture.
    static void Maps(float[,] h, float[,] road)
    {
        const int S = 1024;
        var depth = new Color[S * S]; var map = new Color[S * S];
        for (int z = 0; z < S; z++)
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S, v = (z + 0.5f) / S; var g = At(u, v, h, road);
                float d = Mathf.Clamp01((Island.SeaY - g.y) / 20f); depth[z * S + x] = new Color(d, d, d, 1f);
                var l = At(Mathf.Max(0f, u - 0.002f), Mathf.Min(1f, v + 0.002f), h, road);
                float shade = Mathf.Clamp(1f + (g.y - l.y) * 0.02f, 0.6f, 1.35f);
                float wx = Island.Origin.x + u * Island.Size, wz = Island.Origin.z + v * Island.Size;
                Color c = g.y < Island.SeaY ? Color.Lerp(new Color(0.2f, 0.6f, 0.65f), new Color(0.06f, 0.25f, 0.42f), d * 1.5f)
                    : (g.y < 4f ? new Color(0.85f, 0.78f, 0.55f) : Color.Lerp(new Color(0.36f, 0.5f, 0.24f), new Color(0.5f, 0.47f, 0.42f), Smooth(100f, 260f, g.y))) * shade;
                if (wx > -8f && wx < 1008f && wz > -150f && wz < 1008f)
                    c = wz < 0f || Mathf.Abs(wx / 100f - Mathf.Round(wx / 100f)) < 0.09f || Mathf.Abs(wz / 100f - Mathf.Round(wz / 100f)) < 0.09f ? new Color(0.72f, 0.72f, 0.74f) : new Color(0.42f, 0.42f, 0.45f);
                c.a = 0.92f; map[z * S + x] = c;
            }
        foreach (var (path, width) in Level.Roads)
            foreach (var p in path)
                for (int dz = -3; dz <= 3; dz++)
                    for (int dx = -3; dx <= 3; dx++)
                    {
                        int x = (int)((p.x - Island.Origin.x) / Island.Size * S) + dx, z = (int)((p.z - Island.Origin.z) / Island.Size * S) + dz;
                        if (dx * dx + dz * dz <= 10 && x >= 0 && z >= 0 && x < S && z < S) map[z * S + x] = width > 12f ? Color.white : new Color(0.85f, 0.68f, 0.45f);
                    }
        SavePng(depth, S, Out + "SeaDepth.png", true, true);
        SavePng(map, S, Res + "MapTex.png", false, true);
    }

    static Material Mat(string name, string shader)
    {
        string p = Res + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, p); }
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
        const int W = 1024; var src = Pixels("Asphalt012_1K-JPG_Color.jpg"); var px = new Color[W * W];
        for (int y = 0; y < W; y++)
            for (int x = 0; x < W; x++)
            {
                Color c = Color.black;
                for (int k = 0; k < 4; k++) c += src[(y * 4 + k) % W * W + (x * 4 + k) % W] * 0.25f;
                c = Color.Lerp(c, new Color(c.grayscale, c.grayscale, c.grayscale), 0.4f) * 0.8f;
                float m = Mathf.Abs((x + 0.5f) / W - 0.5f) * 18f, v = y / (float)W * 18f;
                float wear = 0.75f + 0.25f * Mathf.PerlinNoise(x * 0.06f, y * 0.06f), track = Mathf.Exp(-Mathf.Pow((Mathf.Abs(m - 4.5f) - 0.85f) / 0.4f, 2f));
                c *= 1f - track * 0.14f; // darker wheel tracks
                if (m > 8.15f && m < 8.35f) c = Color.Lerp(c, new Color(0.88f, 0.88f, 0.85f), wear);
                if (m < 0.11f && v % 9f < 4f) c = Color.Lerp(c, new Color(0.95f, 0.72f, 0.2f), wear);
                c.a = 1f; px[y * W + x] = c;
            }
        var roadTex = SavePng(px, W, Out + "Road.png");
        Texture2D an = Load("Asphalt012_1K-JPG_NormalGL.jpg"), cc = Load("Concrete034_1K-JPG_Color.jpg"), cn = Load("Concrete034_1K-JPG_NormalGL.jpg");
        Lit("RoadMat", roadTex, null, 0.28f, Vector2.one);
        Lit("AsphaltMat", Load("Asphalt012_1K-JPG_Color.jpg"), an, 0.28f, Vector2.one * 0.2f).SetColor("_BaseColor", new Color(0.8f, 0.8f, 0.82f));
        Lit("DirtMat", Load("Ground037_1K-JPG_Color.jpg"), Load("Ground037_1K-JPG_NormalGL.jpg"), 0.1f, new Vector2(2f, 3f)).SetColor("_BaseColor", new Color(1.15f, 0.95f, 0.75f));
        Lit("ConcreteMat", cc, cn, 0.2f, new Vector2(0.25f, 0.5f));

        var w = Mat("WaterMat", "ApexCoast/Water");
        w.SetTexture("_DepthMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Out + "SeaDepth.png"));
        w.SetVector("_Area", new Vector4(Island.Origin.x, Island.Origin.z, Island.Size, 0f));
        Mat("SkyMat", "ApexCoast/Sky"); Mat("PoolMat", "ApexCoast/LightPool");
        AssetDatabase.DeleteAsset(Res + "SkyCube.hdr"); AssetDatabase.CopyAsset(Tex + "Sky.hdr", Res + "SkyCube.hdr");
    }
}
