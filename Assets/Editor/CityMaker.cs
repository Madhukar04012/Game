using System.IO;
using UnityEditor;
using UnityEngine;

// Paints the building fronts: colour, shine (glass reflects the sky, walls don't), relief and lit windows at night.
// Each texture holds 8 x 8 window cells of about 3.5 x 4 m (see MeshBuilder's "windows" mapping).
public static class CityMaker
{
    const int Cells = 8, P = 128, N = Cells * P;
    const string Out = "Assets/World/City/", Res = "Assets/Resources/";

    struct Px { public Color col, glow; public float shine, metal, h; }

    public static void Make() => BuildFacades(0);
    public static void RefreshShops() => BuildFacades(4);
    static void BuildFacades(int firstStyle)
    {
        Directory.CreateDirectory(Out);
        var src = new Texture2D(2, 2); src.LoadImage(File.ReadAllBytes("Assets/World/Textures/Concrete034_4K-JPG_Color.jpg"));
        Color[] grain = src.GetPixels(); Object.DestroyImmediate(src);
        for (int style = firstStyle; style < 5; style++) One(style, grain);
        AssetDatabase.SaveAssets();
    }

    static void One(int style, Color[] grain)
    {
        var rng = new System.Random(70 + style);
        var px = new Px[N * N];
        for (int cy = 0; cy < Cells; cy++)
            for (int cx = 0; cx < Cells; cx++)
            {
                float lit = (float)rng.NextDouble(), tone = (float)rng.NextDouble(), blind = (float)rng.NextDouble(), hue = (float)rng.NextDouble();
                for (int y = 0; y < P; y++)
                    for (int x = 0; x < P; x++)
                    {
                        int gx = cx * P + x, gy = cy * P + y;
                        px[gy * N + gx] = Cell(style, (x + 0.5f) / P, (y + 0.5f) / P, cx, cy, lit, tone, blind, hue, grain[(gy * 4 * 4096 + gx * 4) % grain.Length].grayscale / 0.6f);
                    }
            }
        var c = new Color[N * N]; var g = new Color[N * N]; var s = new Color[N * N]; var b = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                var p = px[y * N + x];
                c[y * N + x] = new Color(p.col.r, p.col.g, p.col.b, 1f); g[y * N + x] = new Color(p.glow.r, p.glow.g, p.glow.b, 1f);
                s[y * N + x] = new Color(p.metal, p.metal, p.metal, p.shine);
                float dx = px[y * N + (x + 1) % N].h - px[y * N + (x + N - 1) % N].h, dy = px[(y + 1) % N * N + x].h - px[(y + N - 1) % N * N + x].h;
                Vector3 n = new Vector3(-dx * 1.6f, -dy * 1.6f, 1f).normalized;
                b[y * N + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        string path = Res + "Facade" + style + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetTexture("_BaseMap", Save(c, $"Facade{style}_Color.png", false, false));
        m.SetTexture("_EmissionMap", Save(g, $"Facade{style}_Night.png", false, false));
        m.SetTexture("_MetallicGlossMap", Save(s, $"Facade{style}_Shine.png", true, false));
        m.SetTexture("_BumpMap", Save(b, $"Facade{style}_Relief.png", true, true));
        m.EnableKeyword("_NORMALMAP"); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.EnableKeyword("_EMISSION");
        m.SetFloat("_Smoothness", 1f); m.SetColor("_EmissionColor", new Color(0.02f, 0.02f, 0.02f));
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(m);
    }

    static bool In(float u, float v, float x0, float x1, float y0, float y1) => u > x0 && u < x1 && v > y0 && v < y1;

    // One window cell; u,v = 0..1 across it, v up from the floor.
    static Px Cell(int style, float u, float v, int cx, int cy, float lit, float tone, float blind, float hue, float grain)
    {
        Color glass = Color.Lerp(new Color(0.07f, 0.12f, 0.17f), new Color(0.16f, 0.24f, 0.3f), tone * 0.6f + v * 0.4f);
        Color warm = hue < 0.75f ? new Color(1f, 0.72f, 0.38f) : new Color(0.65f, 0.82f, 1f);
        Px wall(Color c, float h = 1f) => new() { col = c * grain, shine = 0.14f, h = h };
        Px window(float strength)
        {
            bool shut = v > 1f - blind * 0.55f; // a blind pulled part-way down
            return new Px
            {
                col = shut ? Color.Lerp(glass, new Color(0.55f, 0.52f, 0.47f), 0.45f) : glass, shine = shut ? 0.75f : 0.93f, metal = 0.55f,
                glow = lit < strength ? warm * ((0.35f + tone * 0.65f) * (shut ? 0.55f : Mathf.Lerp(1f, 0.65f, v))) : Color.black,
            };
        }
        switch (style)
        {
            case 0: // glass tower: thin frames, dark band at every floor
                if (v < 0.13f) return new Px { col = new Color(0.16f, 0.2f, 0.24f), shine = 0.6f, metal = 0.5f, h = 0.5f };
                if (u < 0.025f || u > 0.975f || Mathf.Abs(u - 0.5f) < 0.02f || v > 0.985f) return new Px { col = new Color(0.5f, 0.54f, 0.58f), shine = 0.5f, metal = 0.6f, h = 1f };
                { var p = window(0.4f); p.col = Color.Lerp(p.col, new Color(0.2f, 0.36f, 0.46f), 0.6f); p.metal = 0.75f; return p; }
            case 1: // concrete office: framed windows, ledge below, column between cells
                if (In(u, v, 0.14f, 0.86f, 0.24f, 0.86f))
                {
                    if (u < 0.17f || u > 0.83f || v < 0.28f || v > 0.83f || Mathf.Abs(u - 0.5f) < 0.018f) return new Px { col = new Color(0.2f, 0.21f, 0.23f), shine = 0.45f, h = 0.4f };
                    var p = window(0.45f); if (v > 0.74f) p.col *= 0.6f; return p; // shadow under the lintel
                }
                if (In(u, v, 0.1f, 0.9f, 0.19f, 0.24f)) return wall(new Color(0.98f, 0.98f, 0.96f), 1.6f);
                if (v < 0.04f) return wall(new Color(0.62f, 0.62f, 0.62f), 0.6f);
                return wall(new Color(0.88f, 0.88f, 0.87f) * (In(u, v, 0.1f, 0.9f, 0.08f, 0.19f) ? 0.88f : 1f), 1f);
            case 2: // coastal flats: balcony doors behind a railing on most cells
            {
                bool balcony = (cx + cy / 8) % 2 == 0;
                if (balcony)
                {
                    if (v < 0.07f) return wall(new Color(1f, 1f, 1f), 1.8f);
                    if (v < 0.36f && (v > 0.325f || u % 0.07f < 0.018f)) return new Px { col = new Color(0.93f, 0.93f, 0.92f), shine = 0.5f, metal = 0.2f, h = 1.8f };
                    if (In(u, v, 0.1f, 0.9f, 0.07f, 0.84f)) { if (u < 0.13f || u > 0.87f || Mathf.Abs(u - 0.5f) < 0.02f || v > 0.81f) return wall(new Color(1f, 1f, 1f), 0.4f); var p = window(0.5f); if (v < 0.36f || v > 0.7f) p.col *= 0.65f; return p; }
                    return wall(new Color(0.72f, 0.72f, 0.72f), 0.6f);
                }
                if (In(u, v, 0.26f, 0.74f, 0.3f, 0.84f)) { if (u < 0.29f || u > 0.71f || v < 0.33f || v > 0.81f || Mathf.Abs(v - 0.62f) < 0.012f) return wall(new Color(1f, 1f, 1f), 1.4f); return window(0.5f); }
                return wall(new Color(0.94f, 0.94f, 0.93f));
            }
            case 3: // old-town brick with stone window surrounds
            {
                if (In(u, v, 0.25f, 0.75f, 0.2f, 0.84f))
                {
                    if (u < 0.31f || u > 0.69f || v < 0.25f || v > 0.77f) return wall(new Color(0.9f, 0.86f, 0.77f), 1.6f);
                    if (Mathf.Abs(u - 0.5f) < 0.016f || Mathf.Abs(v - 0.54f) < 0.012f) return wall(new Color(0.95f, 0.95f, 0.93f), 0.6f);
                    return window(0.45f);
                }
                if (v > 0.95f) return wall(new Color(0.86f, 0.82f, 0.74f), 1.5f);
                float row = v * 34f, off = (int)row % 2 * 0.5f, bx = u * 12f + off; bool mortar = row % 1f < 0.12f || bx % 1f < 0.06f;
                float k = 0.82f + 0.3f * Mathf.Abs(Mathf.Sin((int)row * 12.9f + (int)bx * 78.2f + cx * 5f));
                return mortar ? wall(new Color(0.72f, 0.67f, 0.6f), 0.8f) : wall(new Color(0.85f, 0.62f, 0.52f) * k, 1f);
            }
            default: // ground floor: shop windows, coloured sign band and awning
            {
                Color sign = Color.HSVToRGB(hue, 0.52f, 0.43f);
                if (v > 0.93f) return wall(new Color(0.85f, 0.84f, 0.82f), 1.6f);
                if (v > 0.76f)
                {
                    // Separate the cornice from the fascia with a narrow brass reveal.
                    bool trim = v < 0.782f || v > 0.91f;
                    return new Px { col = trim ? new Color(0.74f,0.62f,0.43f) : sign * grain,
                        shine = 0.4f, h = trim ? 1.8f : 1.6f, glow = trim ? warm * 0.45f : Color.black };
                }
                if (v > 0.64f && tone < 0.6f) return new Px { col = Mathf.Repeat(u * 8f, 1f) < 0.5f ? sign : new Color(0.95f, 0.94f, 0.9f), shine = 0.1f, h = 2.2f };
                if (v < 0.1f || u < 0.05f || u > 0.95f) return wall(new Color(0.4f, 0.4f, 0.42f), 1f);
                if (Mathf.Abs(u - 0.66f) < 0.012f || u < 0.065f || u > 0.935f || v < 0.12f) return new Px { col = new Color(0.12f, 0.12f, 0.13f), shine = 0.6f, metal = 0.5f, h = 0.6f };
                // Bake a display behind the glass. Each cell has its own shelves,
                // shelving stock, lamp spacing, counter and ceiling recess.
                float x = (u - 0.065f) / 0.87f;
                float y = (v - 0.12f) / 0.52f;
                float inset = Mathf.Abs(x - 0.5f);
                float luminance = 0.39f + 0.22f * y - 0.24f * inset;
                if (y > 0.83f + inset * 0.23f) luminance *= 0.4f;
                if (x < 0.12f || x > 0.87f) luminance *= 0.53f;
                if (y < 0.22f + tone * 0.11f) luminance = 0.10f;
                float shelf = Mathf.Repeat(y * 4 + tone, 1);
                if (x > 0.13f && x < 0.84f && y > 0.26f && y < 0.71f && blind < 0.78f)
                {
                    float item = Mathf.Repeat(x * (11 + cx) + cy * 0.22f, 1f);
                    if (shelf < 0.082f) luminance = 0.045f;
                    else if (shelf < 0.37f + 0.24f * Mathf.Sin(Mathf.Floor(x * (11 + cx)) * 7f) && item < 0.74f)
                        luminance *= 0.35f;
                }
                float bulb = Mathf.Abs(Mathf.Repeat(x * 3, 1f) - 0.5f);
                if (y > 0.77f && y < 0.90f && bulb < (0.91f - y) * 1.35f) luminance = 1f;
                if (y > 0.89f && bulb < 0.025f) luminance = 0.02f;
                float tint = Mathf.Clamp01(luminance * grain);
                return new Px { col = Color.Lerp(glass, warm, tint * 0.43f), shine = 0.88f,
                    metal = 0.34f, glow = warm * tint * (lit < 0.18f ? 0.23f : 1f) };
            }
        }
    }

    static Texture2D Save(Color[] px, string file, bool linear, bool normal)
    {
        var t = new Texture2D(N, N, TextureFormat.RGBA32, false, linear); t.SetPixels(px);
        File.WriteAllBytes(Out + file, t.EncodeToPNG()); Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(Out + file);
        var imp = (TextureImporter)AssetImporter.GetAtPath(Out + file);
        imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.sRGBTexture = !linear; imp.anisoLevel = 8; imp.maxTextureSize = file.Contains("Night") ? 512 : 1024; imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(Out + file);
    }
}
