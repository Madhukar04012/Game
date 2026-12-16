using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Draws the leaf/grass textures and builds the tree, bush, rock and grass prefabs used by IslandBaker.
public static class FoliageMaker
{
    const int Px = 1024; // plant pictures
    const string Dir = "Assets/World/Foliage/", Tex = "Assets/World/Textures/";
    static System.Random rng;
    static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    // ---- drawing ----
    class Canvas
    {
        public readonly int n; public readonly Color[] px;
        public Canvas(int n, Color bg) { this.n = n; px = new Color[n * n]; bg.a = 0f; System.Array.Fill(px, bg); }
        public void Put(int x, int y, Color c) { if (x >= 0 && y >= 0 && x < n && y < n) { c.a = 1f; px[y * n + x] = c; } }
        // Tapered curved stroke in 0..1 space, lighter along its middle
        public void Blade(Vector2 a, Vector2 b, Vector2 bend, float width, Color c)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(a, b) * n * 1.5f) + 2;
            for (int s = 0; s <= steps; s++)
            {
                float t = s / (float)steps;
                Vector2 p = Vector2.Lerp(a, b, t) + bend * (4f * t * (1f - t)), d = (b - a + bend * (4f - 8f * t)).normalized, side = new(-d.y, d.x);
                float w = width * Mathf.Sqrt(Mathf.Clamp01((1f - t) * 1.4f)) * Mathf.Clamp01(0.5f + t * 4f);
                for (float k = -1f; k <= 1f; k += 0.7f / Mathf.Max(1f, w * n))
                {
                    Vector2 q = (p + side * (k * w)) * n;
                    Put((int)q.x, (int)q.y, c * (0.82f + 0.3f * t + (Mathf.Abs(k) < 0.15f ? 0.12f : 0f) - 0.12f * Mathf.Max(0f, k)));
                }
            }
        }
        public Texture2D Save(string file)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
            t.SetPixels(px);
            File.WriteAllBytes(Dir + file, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(Dir + file);
            var imp = (TextureImporter)AssetImporter.GetAtPath(Dir + file);
            imp.alphaIsTransparency = true; imp.mipMapsPreserveCoverage = true; imp.alphaTestReferenceValue = 0.4f;
            imp.wrapMode = TextureWrapMode.Clamp; imp.anisoLevel = 2; imp.maxTextureSize = 1024;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + file);
        }
    }

    static Color Vary(Color c) { float k = R(0.8f, 1.2f); return new Color(c.r * k * R(0.9f, 1.15f), c.g * k, c.b * k * R(0.85f, 1.1f)); }

    static Texture2D Read(string path)
    {
        var t = new Texture2D(2, 2);
        t.LoadImage(File.ReadAllBytes(path));
        return t;
    }

    static Texture2D Frond()
    {
        Color green = new(0.25f, 0.42f, 0.13f);
        var c = new Canvas(Px, green);
        for (int i = 0; i < 62; i++)
            for (int s = -1; s <= 1; s += 2)
            {
                float t = i / 62f, len = 0.47f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.16f, 0.96f, t)), 0.6f);
                var a = new Vector2(0.5f, 0.03f + t * 0.88f);
                c.Blade(a, a + new Vector2(s * len, len * R(0.32f, 0.5f)), new Vector2(0f, R(-0.02f, 0.03f)), R(0.008f, 0.012f), Vary(green));
            }
        c.Blade(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.99f), Vector2.zero, 0.013f, new Color(0.5f, 0.5f, 0.24f));
        return c.Save("Frond.png");
    }

    static Texture2D Needles()
    {
        Color green = new(0.13f, 0.28f, 0.12f);
        var c = new Canvas(Px, green);
        void Twig(Vector2 a, Vector2 b)
        {
            c.Blade(a, b, Vector2.zero, 0.007f, new Color(0.3f, 0.22f, 0.14f));
            Vector2 d = (b - a).normalized, side = new(-d.y, d.x);
            int count = (int)(Vector2.Distance(a, b) * 230f);
            for (int i = 0; i < count; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, i / (float)count);
                float l = R(0.045f, 0.075f);
                c.Blade(p, p + (side * (i % 2 * 2 - 1) + d * R(0.5f, 1.1f)).normalized * l, Vector2.zero, 0.0035f, Vary(green));
            }
        }
        for (int i = 0; i < 9; i++)
            for (int s = -1; s <= 1; s += 2)
            {
                float t = i / 9f; var a = new Vector2(0.5f, 0.06f + t * 0.8f); float l = 0.42f * (1f - t * 0.75f);
                Twig(a, a + new Vector2(s * l, l * 0.6f));
            }
        Twig(new Vector2(0.5f, 0f), new Vector2(0.5f, 0.97f));
        return c.Save("Needles.png");
    }

    static Texture2D Grass()
    {
        Color green = new(0.33f, 0.46f, 0.15f);
        var c = new Canvas(Px, green);
        for (int i = 0; i < 95; i++)
        {
            float x = R(0.06f, 0.94f), h = R(0.35f, 0.96f) * (1f - Mathf.Abs(x - 0.5f) * 0.7f);
            Color col = R(0f, 1f) < 0.15f ? new Color(0.62f, 0.56f, 0.28f) : green;
            c.Blade(new Vector2(x, 0f), new Vector2(x + R(-0.16f, 0.16f), h), new Vector2(R(-0.03f, 0.03f), 0f), R(0.007f, 0.013f), Vary(col));
        }
        return c.Save("Grass.png");
    }

    // Cuts the single leaves out of the photo scan and scatters them over a branch card.
    static Texture2D LeafCluster()
    {
        var col = Read(Tex + "LeafSet024_1K-JPG_Color.jpg"); var op = Read(Tex + "LeafSet024_1K-JPG_Opacity.jpg");
        int n = col.width; Color[] cp = col.GetPixels(), ap = op.GetPixels();
        var seen = new bool[n * n]; var leaves = new List<RectInt>(); var avg = Vector3.zero; int cnt = 0;
        var stack = new Stack<int>();
        for (int i = 0; i < n * n; i++)
        {
            if (seen[i] || ap[i].r < 0.5f) continue;
            int x0 = n, x1 = 0, y0 = n, y1 = 0, size = 0;
            stack.Push(i); seen[i] = true;
            while (stack.Count > 0)
            {
                int k = stack.Pop(), x = k % n, y = k / n; size++;
                avg += new Vector3(cp[k].r, cp[k].g, cp[k].b); cnt++;
                x0 = Mathf.Min(x0, x); x1 = Mathf.Max(x1, x); y0 = Mathf.Min(y0, y); y1 = Mathf.Max(y1, y);
                if (x > 0 && !seen[k - 1] && ap[k - 1].r >= 0.5f) { seen[k - 1] = true; stack.Push(k - 1); }
                if (x < n - 1 && !seen[k + 1] && ap[k + 1].r >= 0.5f) { seen[k + 1] = true; stack.Push(k + 1); }
                if (y > 0 && !seen[k - n] && ap[k - n].r >= 0.5f) { seen[k - n] = true; stack.Push(k - n); }
                if (y < n - 1 && !seen[k + n] && ap[k + n].r >= 0.5f) { seen[k + n] = true; stack.Push(k + n); }
            }
            if (size > 2000) leaves.Add(new RectInt(x0, y0, x1 - x0 + 1, y1 - y0 + 1));
        }
        avg /= Mathf.Max(1, cnt);
        Debug.Log($"[Foliage] {leaves.Count} leaves found, average colour {avg}");
        var c = new Canvas(Px, new Color(avg.x, avg.y, avg.z));
        for (int i = 0; i < 9; i++) { float a = R(0f, 6.28f); c.Blade(new Vector2(0.5f, 0.5f), new Vector2(0.5f + Mathf.Cos(a) * 0.36f, 0.5f + Mathf.Sin(a) * 0.36f), Vector2.zero, 0.006f, new Color(0.28f, 0.2f, 0.12f)); }
        for (int i = 0; i < 150; i++)
        {
            var lf = leaves[rng.Next(leaves.Count)];
            float ang = R(0f, 6.28f), rad = Mathf.Sqrt(R(0f, 1f)) * 0.41f * (1f - i / 150f * 0.25f), rot = ang + R(-0.9f, 0.9f) - 1.57f;
            float size = R(0.09f, 0.14f) * (float)Px / Mathf.Max(lf.width, lf.height), shade = R(0.65f, 1.15f) * Mathf.Lerp(0.6f, 1f, i / 150f);
            Vector2 at = new Vector2(0.5f + Mathf.Cos(ang) * rad, 0.5f + Mathf.Sin(ang) * rad) * (float)Px;
            float cs = Mathf.Cos(rot), sn = Mathf.Sin(rot); int ext = (int)(Mathf.Max(lf.width, lf.height) * size * 0.75f) + 1;
            for (int dy = -ext; dy <= ext; dy++)
                for (int dx = -ext; dx <= ext; dx++)
                {
                    int sx = (int)(lf.center.x + (dx * cs + dy * sn) / size), sy = (int)(lf.center.y + (-dx * sn + dy * cs) / size);
                    if (sx < lf.xMin || sy < lf.yMin || sx >= lf.xMax || sy >= lf.yMax || ap[sy * n + sx].r < 0.5f) continue;
                    c.Put((int)at.x + dx, (int)at.y + dy, cp[sy * n + sx] * shade);
                }
        }
        Object.DestroyImmediate(col); Object.DestroyImmediate(op);
        return c.Save("Leaves.png");
    }

    // ---- meshes: sub-mesh 0 = bark, 1 = leaves; vertex colour r = sway, g = shade ----
    class M
    {
        readonly List<Vector3> v = new(), n = new(); readonly List<Vector2> uv = new(); readonly List<Color> c = new();
        readonly List<int>[] t = { new(), new() };
        public void Vert(Vector3 p, Vector3 nn, Vector2 u, float sway, float shade) { v.Add(p); n.Add(nn.normalized); uv.Add(u); c.Add(new Color(sway, shade, 0f)); }
        public void Quad(int sub, int a, int b, int d, int e) => t[sub].AddRange(new[] { a, b, d, a, d, e });
        public int Count => v.Count;

        public void Tube(Vector3[] p, float r0, float r1, int sides, float sway)
        {
            int b = v.Count;
            for (int i = 0; i < p.Length; i++)
            {
                float k = i / (p.Length - 1f), r = Mathf.Lerp(r0, r1, k);
                Vector3 d = (p[Mathf.Min(i + 1, p.Length - 1)] - p[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 x = Vector3.Cross(d, Mathf.Abs(d.z) > 0.9f ? Vector3.right : Vector3.forward).normalized, y = Vector3.Cross(x, d);
                for (int s = 0; s <= sides; s++)
                {
                    float a = s * Mathf.PI * 2f / sides; Vector3 o = x * Mathf.Cos(a) + y * Mathf.Sin(a);
                    Vert(p[i] + o * r, o, new Vector2(s / (float)sides, p[i].magnitude * 0.4f), sway * k * k, 1f);
                }
            }
            for (int i = 0; i < p.Length - 1; i++)
                for (int s = 0; s < sides; s++) { int a = b + i * (sides + 1) + s; Quad(0, a, a + 1, a + sides + 2, a + sides + 1); }
        }
        public void Card(Vector3 at, Vector3 right, Vector3 up, Vector3 normal, float sway, float shade)
        {
            int b = v.Count;
            Vert(at - right - up, normal, new Vector2(0, 0), sway, shade); Vert(at + right - up, normal, new Vector2(1, 0), sway, shade);
            Vert(at + right + up, normal, new Vector2(1, 1), sway, shade); Vert(at - right + up, normal, new Vector2(0, 1), sway, shade);
            Quad(1, b, b + 1, b + 2, b + 3);
        }
        public Mesh Save(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetColors(c);
            bool bark = t[0].Count > 0;
            m.subMeshCount = bark && t[1].Count > 0 ? 2 : 1;
            if (bark) m.SetTriangles(t[0], 0);
            if (t[1].Count > 0) m.SetTriangles(t[1], bark ? 1 : 0);
            m.RecalculateBounds(); m.RecalculateTangents();
            string path = Dir + name + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing)
            {
                EditorUtility.CopySerialized(m, existing);
                Object.DestroyImmediate(m);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }

    static Mesh Broadleaf(int lod, int variant)
    {
        rng = new System.Random(100 + variant);
        var m = new M(); float h = variant == 0 ? 4.2f : 5.5f;
        m.Tube(new[] { Vector3.zero, new Vector3(0.15f, h * 0.5f, 0.1f), new Vector3(-0.1f, h, 0f), new Vector3(0f, h + 2f, 0f) }, 0.38f, 0.14f, lod == 0 ? 7 : 4, 0.1f);
        Vector3 mid = new(0f, h + 1.8f, 0f);
        int blobs = variant == 0 ? 6 : 8, cards = new[] { 26, 10, 4 }[lod]; float size = new[] { 1.25f, 1.9f, 2.7f }[lod];
        for (int b = 0; b < blobs; b++)
        {
            float a = b * 6.283f / (blobs - 1);
            Vector3 bc = b == 0 ? mid + Vector3.up * 1.5f : mid + new Vector3(Mathf.Cos(a) * 2.2f, R(-0.9f, 0.8f), Mathf.Sin(a) * 2.2f);
            if (lod == 0 && b % 2 == 1) m.Tube(new[] { new Vector3(0f, h * 0.75f, 0f), bc }, 0.13f, 0.05f, 4, 0.1f);
            for (int i = 0; i < cards; i++)
            {
                Vector3 o = Dir3(); Vector3 p = bc + Vector3.Scale(o, new Vector3(1.7f, 1.35f, 1.7f)) * R(0.65f, 1f);
                Vector3 face = (o + Dir3() * 0.7f).normalized, r = Vector3.Cross(face, Dir3()).normalized, u = Vector3.Cross(r, face);
                float shade = Mathf.Lerp(0.72f, 1.25f, Mathf.InverseLerp(h - 0.5f, h + 4.8f, p.y));
                m.Card(p, r * size, u * size, p - mid + Vector3.up * 1.2f, 0.45f, shade);
            }
        }
        return m.Save($"Broadleaf{variant}_{lod}");
    }

    static Vector3 Dir3() { Vector3 d; do d = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)); while (d.sqrMagnitude > 1f || d.sqrMagnitude < 0.01f); return d.normalized; }

    static Mesh TreeFern(int lod) // ponga: short straight trunk, wide flat crown of arching fronds
    {
        rng = new System.Random(7);
        var m = new M(); int segs = new[] { 7, 4, 3 }[lod]; var pts = new Vector3[segs]; const float h = 4.6f;
        for (int i = 0; i < segs; i++) { float t = i / (segs - 1f); pts[i] = new Vector3(0.3f * t * t, h * t, 0f); }
        m.Tube(pts, 0.24f, 0.17f, new[] { 8, 5, 3 }[lod], 0.6f);
        int fronds = new[] { 20, 12, 8 }[lod], s = new[] { 6, 3, 2 }[lod]; Vector3 top = pts[^1];
        for (int f = 0; f < fronds; f++)
        {
            float a = f * 2.4f, lift = Mathf.Lerp(0.95f, 0.25f, f / (float)fronds), len = R(3.3f, 4f), w = lod == 0 ? 0.62f : 0.85f;
            Vector3 o = new(Mathf.Cos(a), 0f, Mathf.Sin(a)), side = new(-o.z, 0f, o.x); int b = m.Count;
            for (int i = 0; i <= s; i++)
            {
                float t = i / (float)s; Vector3 p = top + o * (len * t * (1f - 0.18f * t)) + Vector3.up * (len * (lift * t - (0.55f + lift * 0.35f) * t * t));
                float sway = 0.6f + t * 0.8f, shade = Mathf.Lerp(0.6f, 1.1f, t);
                m.Vert(p - side * w - Vector3.up * 0.22f, Vector3.up - side * 0.5f + o * 0.3f, new Vector2(0f, t), sway, shade);
                m.Vert(p, Vector3.up + o * 0.3f, new Vector2(0.5f, t), sway, shade);
                m.Vert(p + side * w - Vector3.up * 0.22f, Vector3.up + side * 0.5f + o * 0.3f, new Vector2(1f, t), sway, shade);
            }
            for (int i = 0; i < s; i++) { int k = b + i * 3; m.Quad(1, k, k + 1, k + 4, k + 3); m.Quad(1, k + 1, k + 2, k + 5, k + 4); }
        }
        return m.Save("TreeFern_" + lod);
    }

    public static void RefreshPines()
    {
        for (int lod = 0; lod < 3; lod++)
            AssetDatabase.SaveAssetIfDirty(Pine(lod));
    }

    static Mesh Pine(int lod)
    {
        rng = new System.Random(21);
        var m = new M(); const float h = 13f;
        m.Tube(new[] { Vector3.zero, Vector3.up * h * 0.5f, Vector3.up * h * 0.96f }, 0.3f, 0.04f, lod == 0 ? 7 : 3, 0.15f);
        int tiers = new[] { 17, 12, 8 }[lod], per = new[] { 8, 6, 4 }[lod];
        float width = new[] { 0.49f, 0.65f, 0.84f }[lod];
        for (int i = 0; i < tiers; i++)
        {
            float t = i / (float)tiers, y = Mathf.Lerp(1.8f, h * 0.97f, t), len = Mathf.Lerp(3.3f, 0.7f, Mathf.Pow(t, 0.85f)) * (lod == 0 ? 1f : 1.1f);
            for (int k = 0; k < per; k++)
            {
                float a = (k + i * 0.37f) * 6.283f / per + R(-0.2f, 0.2f); Vector3 o = new(Mathf.Cos(a), 0f, Mathf.Sin(a)), side = new(-o.z, 0f, o.x);
                float reach = len * R(0.80f, 1.18f);
                Vector3 branch = (o + Vector3.down * (Mathf.Lerp(0.68f, -0.5f, t) + R(-0.18f, 0.21f))).normalized;
                Vector3 centre = Vector3.up * (y + R(-0.29f, 0.29f)) + branch * reach * 0.48f;
                Vector3 cross = (side + Vector3.up * R(-0.63f, 0.63f)).normalized;
                float sway = 0.25f * (t + 0.3f), shade = Mathf.Lerp(0.82f, 1.26f, t);
                m.Card(centre, cross * reach * width, branch * reach * 0.55f, o + Vector3.up * 0.7f, sway, shade);
                // Cross the drooping bough with an upright spray so the canopy
                // retains volume when the camera is level with the branches.
                if (lod < 2 || k % 2 == 0)
                    m.Card(centre, side * reach * width, Vector3.up * (reach * 0.37f + 0.32f),
                        o + Vector3.up * 0.36f, sway, shade * 0.95f);
            }
        }
        m.Card(Vector3.up * h, Vector3.right * 0.5f, Vector3.up * 0.9f, Vector3.up, 0.4f, 1.1f);
        return m.Save("Pine_" + lod);
    }

    static Mesh Bush(int lod)
    {
        rng = new System.Random(5);
        var m = new M(); int n = lod == 0 ? 16 : 5; float s = lod == 0 ? 0.6f : 0.95f;
        for (int i = 0; i < n; i++)
        {
            Vector3 o = Dir3(); o.y = Mathf.Abs(o.y); Vector3 p = Vector3.Scale(o, new Vector3(0.9f, 0.8f, 0.9f)) + Vector3.up * 0.15f;
            Vector3 f = (o + Dir3() * 0.5f).normalized, r = Vector3.Cross(f, Dir3()).normalized;
            m.Card(p, r * s, Vector3.Cross(r, f) * s, o + Vector3.up * 0.6f, 0.2f, Mathf.Lerp(0.55f, 1.05f, p.y));
        }
        return m.Save("Bush_" + lod);
    }

    static Mesh Cabbage(int lod) // ti kouka: thin trunk that forks, a ball of sword leaves on every branch
    {
        rng = new System.Random(31);
        var m = new M(); int heads = 4, cards = new[] { 12, 6, 3 }[lod]; float s = new[] { 1.1f, 1.25f, 1.45f }[lod]; Vector3 fork = Vector3.up * 3.6f;
        m.Tube(new[] { Vector3.zero, new Vector3(0.1f, 1.8f, 0f), fork }, 0.22f, 0.15f, new[] { 7, 5, 3 }[lod], 0.1f);
        for (int b = 0; b < heads; b++)
        {
            float a = b * 1.9f, up = R(1.2f, 2.4f); Vector3 top = fork + new Vector3(Mathf.Cos(a) * (b == 0 ? 0.2f : 1.2f), b == 0 ? 2.8f : up, Mathf.Sin(a) * (b == 0 ? 0.2f : 1.2f));
            if (lod < 2) m.Tube(new[] { fork - Vector3.up * 0.1f, (fork + top) * 0.5f, top }, 0.12f, 0.08f, 4, 0.2f);
            for (int i = 0; i < cards; i++) { Vector3 o = Dir3(); if (o.y < -0.5f) o.y *= -1f; Vector3 side = Vector3.Cross(o, Dir3()).normalized; m.Card(top + o * s * 0.72f, side * s * 0.8f, o * s * 0.78f, o + Vector3.up * 0.4f, 0.5f, Mathf.Lerp(0.7f, 1.2f, o.y * 0.5f + 0.5f)); }
        }
        return m.Save("Cabbage_" + lod);
    }

    static Texture2D Lupins() // spikes of purple, pink and white flowers over green leaves
    {
        Color green = new(0.28f, 0.42f, 0.2f); var c = new Canvas(Px, green);
        for (int i = 0; i < 46; i++) { float x = R(0.05f, 0.95f); c.Blade(new Vector2(x, 0f), new Vector2(x + R(-0.12f, 0.12f), R(0.2f, 0.45f)), Vector2.zero, R(0.01f, 0.018f), Vary(green)); }
        Color[] petals = { new(0.42f, 0.26f, 0.72f), new(0.85f, 0.36f, 0.6f), new(0.35f, 0.4f, 0.85f), new(0.93f, 0.8f, 0.9f), new(0.6f, 0.25f, 0.65f) };
        for (int i = 0; i < 11; i++)
        {
            float x = 0.07f + i * 0.086f, h = R(0.62f, 0.96f); Color p = petals[rng.Next(petals.Length)]; c.Blade(new Vector2(x, 0f), new Vector2(x, h), Vector2.zero, 0.007f, green);
            for (float y = h * 0.42f; y < h; y += 0.016f) { float w = 0.036f * Mathf.Clamp01((h - y) * 6f + 0.15f); for (int s = -1; s <= 1; s++) c.Blade(new Vector2(x, y), new Vector2(x + s * w, y + 0.018f), Vector2.zero, 0.0095f, Vary(p) * Mathf.Lerp(0.8f, 1.15f, (y - h * 0.4f) * 2f)); }
        }
        return c.Save("Lupins.png");
    }

    static Texture2D Flowers(string leaves) // the leaf picture with red pohutukawa brushes over it
    {
        var src = Read(Dir + leaves); var c = new Canvas(Px, new Color(0.3f, 0.2f, 0.12f)); System.Array.Copy(src.GetPixels(), c.px, c.px.Length); Object.DestroyImmediate(src);
        for (int i = 0; i < 46; i++)
        {
            float a = R(0f, 6.28f), r = Mathf.Sqrt(R(0f, 1f)) * 0.4f; var at = new Vector2(0.5f + Mathf.Cos(a) * r, 0.5f + Mathf.Sin(a) * r); Color red = Color.Lerp(new Color(0.75f, 0.06f, 0.07f), new Color(0.93f, 0.16f, 0.12f), R(0f, 1f));
            for (int k = 0; k < 26; k++) { float b = k * 0.2417f; c.Blade(at, at + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * R(0.028f, 0.05f), Vector2.zero, 0.0045f, red * R(0.75f, 1.15f)); }
        }
        return c.Save("Pohutukawa.png");
    }

    static Mesh Fern() // low ring of fronds for the forest floor
    {
        rng = new System.Random(15); var m = new M();
        for (int f = 0; f < 6; f++)
        {
            float a = f * 1.047f + R(-0.2f, 0.2f), len = R(0.8f, 1.15f); Vector3 o = new(Mathf.Cos(a), 0f, Mathf.Sin(a)), side = new Vector3(-o.z, 0f, o.x) * 0.26f; int b = m.Count;
            for (int i = 0; i < 3; i++) { float t = i / 2f; Vector3 p = o * (len * t) + Vector3.up * (len * (0.95f * t - 0.6f * t * t)); m.Vert(p - side, Vector3.up, new Vector2(0f, t), t * 0.4f, 0.5f + 0.5f * t); m.Vert(p + side, Vector3.up, new Vector2(1f, t), t * 0.4f, 0.5f + 0.5f * t); }
            m.Quad(1, b, b + 1, b + 3, b + 2); m.Quad(1, b + 2, b + 3, b + 5, b + 4);
        }
        return m.Save("FernClump");
    }

    static Mesh GrassClump()
    {
        rng = new System.Random(9);
        var m = new M();
        for (int i = 0; i < 3; i++)
        {
            float a = i * 1.047f; Vector3 r = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.6f; int b = m.Count;
            m.Vert(-r, Vector3.up, new Vector2(0, 0), 0f, 0.6f); m.Vert(r, Vector3.up, new Vector2(1, 0), 0f, 0.6f);
            m.Vert(r + Vector3.up * 0.6f, Vector3.up, new Vector2(1, 1), 0.5f, 1.1f); m.Vert(-r + Vector3.up * 0.6f, Vector3.up, new Vector2(0, 1), 0.5f, 1.1f);
            m.Quad(1, b, b + 1, b + 2, b + 3);
        }
        return m.Save("GrassClump");
    }

    static Mesh Pebbles() // a handful of small flat-faced stones, 5 x 8 triangles
    {
        rng = new System.Random(3); var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
        for (int s = 0; s < 5; s++)
        {
            Vector3 at = new(R(-0.6f, 0.6f), 0.02f, R(-0.6f, 0.6f)); float r = R(0.07f, 0.2f), turn = R(0f, 6.28f); var ring = new Vector3[4];
            for (int k = 0; k < 4; k++) { float a = turn + k * 1.571f + R(-0.3f, 0.3f); ring[k] = at + new Vector3(Mathf.Cos(a), R(-0.1f, 0.25f), Mathf.Sin(a)) * r * R(0.8f, 1.25f); }
            Vector3 top = at + new Vector3(R(-0.3f, 0.3f), R(0.5f, 0.75f), R(-0.3f, 0.3f)) * r, low = at - Vector3.up * r * 0.5f;
            for (int k = 0; k < 4; k++)
                foreach (var f in new[] { new[] { ring[(k + 1) % 4], ring[k], top }, new[] { ring[k], ring[(k + 1) % 4], low } })
                    foreach (var p in f) { t.Add(v.Count); v.Add(p); uv.Add(new Vector2(p.x + p.y, p.z + p.y) * 0.8f); }
        }
        var m = new Mesh { name = "Pebbles" }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        AssetDatabase.DeleteAsset(Dir + "Pebbles.asset"); AssetDatabase.CreateAsset(m, Dir + "Pebbles.asset"); return m;
    }

    static Texture2D Daisies() // white, yellow and a few blue flowers on thin stalks between short grass
    {
        Color green = new(0.3f, 0.43f, 0.16f); var c = new Canvas(Px, green);
        for (int i = 0; i < 55; i++) { float x = R(0.04f, 0.96f); c.Blade(new Vector2(x, 0f), new Vector2(x + R(-0.1f, 0.1f), R(0.2f, 0.5f)), Vector2.zero, R(0.006f, 0.011f), Vary(green)); }
        for (int i = 0; i < 15; i++)
        {
            float x = R(0.08f, 0.92f), h = R(0.45f, 0.9f); var at = new Vector2(x + R(-0.05f, 0.05f), h); int kind = rng.Next(6); Color petal = kind < 3 ? new Color(0.95f, 0.95f, 0.92f) : kind < 5 ? new Color(0.96f, 0.8f, 0.16f) : new Color(0.45f, 0.5f, 0.9f);
            c.Blade(new Vector2(x, 0f), at, Vector2.zero, 0.005f, green);
            for (int k = 0; k < 11; k++) { float a = k * 0.571f; c.Blade(at, at + new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.7f) * 0.036f, Vector2.zero, 0.009f, petal * R(0.9f, 1.05f)); }
            c.Blade(at - Vector2.right * 0.009f, at + Vector2.right * 0.009f, Vector2.zero, 0.011f, new Color(0.8f, 0.55f, 0.1f));
        }
        return c.Save("Daisies.png");
    }

    static Mesh Rock()
    {
        var src = Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
        var v = src.vertices; var uv = new Vector2[v.Length];
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 d = v[i].normalized;
            float k = 0.75f + 0.75f * (Mathf.PerlinNoise(d.x * 1.4f + 5f, d.y * 1.4f + d.z + 9f) - 0.3f) + 0.22f * Mathf.PerlinNoise(d.z * 4f + 20f, d.x * 4f + d.y * 3f + 30f);
            // Flat facets: cut the ball with a few planes
            foreach (var pl in new[] { new Vector3(0.8f, 0.5f, 0.2f), new Vector3(-0.6f, 0.4f, 0.7f), new Vector3(0.1f, 0.5f, -0.9f), new Vector3(-0.8f, 0.2f, -0.5f), new Vector3(0.1f, 1f, 0.1f) })
            { float dd = Vector3.Dot(d, pl.normalized); if (dd > 0.01f) k = Mathf.Min(k, 0.78f / dd); }
            v[i] = Vector3.Scale(d * k, new Vector3(1.3f, 0.9f, 1f)); uv[i] = new Vector2(src.uv[i].x * 2f, src.uv[i].y);
        }
        var m = new Mesh { name = "Rock", vertices = v, uv = uv, triangles = src.triangles };
        m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
        AssetDatabase.DeleteAsset(Dir + "Rock.asset"); AssetDatabase.CreateAsset(m, Dir + "Rock.asset");
        return m;
    }

    // ---- prefabs ----
    static Material Mat(string name, Texture2D tex, Color tint, float through, float vary, float cut = 0.4f)
    {
        string path = Dir + name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("ApexCoast/Foliage")); AssetDatabase.CreateAsset(m, path); }
        m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", tint); m.SetFloat("_Through", through); m.SetFloat("_Vary", vary); m.SetFloat("_Cutoff", cut);
        m.enableInstancing = true; EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Prefab(string name, Mesh[] lods, Material[] mats, float[] heights, float trunk)
    {
        var root = new GameObject(name); var group = new LOD[lods.Length];
        for (int i = 0; i < lods.Length; i++)
        {
            var go = new GameObject("LOD" + i); go.transform.SetParent(root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = lods[i];
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mats;
            if (i == lods.Length - 1 && i > 0) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            group[i] = new LOD(heights[i], new Renderer[] { r });
        }
        var lg = root.AddComponent<LODGroup>(); lg.SetLODs(group); lg.RecalculateBounds();
        if (trunk > 0f) { var c = root.AddComponent<CapsuleCollider>(); c.radius = trunk; c.height = 6f; c.center = Vector3.up * 2.5f; }
        var p = PrefabUtility.SaveAsPrefabAsset(root, Dir + name + ".prefab");
        Object.DestroyImmediate(root);
        return p;
    }

    public const int Trees = 9; // then six kinds of ground cover
    // Order matters: IslandBaker refers to plants by index.
    public static GameObject[] MakeAll()
    {
        Directory.CreateDirectory(Dir); rng = new System.Random(1);
        Texture2D bark = AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "Bark012_4K-JPG_Color.jpg");
        Material barkM = Mat("Bark", bark, new Color(0.85f, 0.8f, 0.75f), 0f, 0.1f, 0f), palmBark = Mat("PalmBark", bark, new Color(1.15f, 1.05f, 0.9f), 0f, 0.1f, 0f);
        Texture2D leafT = LeafCluster();
        Material leaf = Mat("Leaf", leafT, Color.white, 0.7f, 0.6f), bushM = Mat("BushLeaf", leafT, new Color(0.85f, 0.95f, 0.75f), 0.5f, 0.6f);
        Material frond = Mat("FrondMat", Frond(), new Color(1.15f, 1.15f, 1f), 0.8f, 0.35f), needle = Mat("Needle", Needles(), new Color(1.1f, 1.15f, 1.05f), 0.3f, 0.35f);
        Material grass = Mat("GrassMat", Grass(), new Color(0.72f, 0.74f, 0.62f), 0.5f, 0.35f, 0.35f);
        string rp = Dir + "RockMat.mat"; var rock = AssetDatabase.LoadAssetAtPath<Material>(rp);
        if (!rock) { rock = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(rock, rp); }
        rock.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "Rock030_4K-JPG_Color.jpg"));
        rock.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + "Rock030_4K-JPG_NormalGL.jpg"));
        rock.EnableKeyword("_NORMALMAP"); rock.SetFloat("_Smoothness", 0.1f); rock.enableInstancing = true; EditorUtility.SetDirty(rock);

        string pp = Dir + "PebbleMat.mat"; var pebble = AssetDatabase.LoadAssetAtPath<Material>(pp);
        if (!pebble) { pebble = new Material(rock); AssetDatabase.CreateAsset(pebble, pp); }
        pebble.CopyPropertiesFromMaterial(rock); pebble.SetColor("_BaseColor", new Color(1.6f, 1.55f, 1.45f)); EditorUtility.SetDirty(pebble);

        float[] h3 = { 0.22f, 0.09f, 0.012f };
        Material native = Mat("NativeLeaf", leafT, new Color(0.62f, 0.74f, 0.58f), 0.5f, 0.55f), red = Mat("PohutukawaLeaf", Flowers("Leaves.png"), new Color(1.05f, 0.6f, 0.6f), 0.5f, 0.3f), gold = Mat("PoplarLeaf", leafT, new Color(1.7f, 1.25f, 0.45f), 0.9f, 0.3f);
        Material sword = Mat("CabbageLeaf", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "Grass.png"), new Color(0.75f, 0.95f, 0.65f), 0.5f, 0.3f, 0.35f), tussock = Mat("TussockMat", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "Grass.png"), new Color(1.4f, 1.1f, 1.5f), 0.7f, 0.25f, 0.35f);
        Material lupin = Mat("LupinMat", Lupins(), Color.white, 0.6f, 0.15f, 0.35f), fern = Mat("FernMat", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "Frond.png"), new Color(0.75f, 0.95f, 0.6f), 0.6f, 0.4f);
        Mesh tuft = GrassClump();
        GameObject Cover(string name, Mesh mesh, Material m)
        {
            var go = new GameObject(name); go.AddComponent<MeshFilter>().sharedMesh = mesh; var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var p = PrefabUtility.SaveAsPrefabAsset(go, Dir + name + ".prefab"); Object.DestroyImmediate(go); return p;
        }
        Mesh[] round = { Broadleaf(0, 0), Broadleaf(1, 0), Broadleaf(2, 0) }, tall = { Broadleaf(0, 1), Broadleaf(1, 1), Broadleaf(2, 1) };
        return new[]
        {
            Prefab("TreeFern", new[] { TreeFern(0), TreeFern(1), TreeFern(2) }, new[] { palmBark, frond }, h3, 0.3f),
            Prefab("Broadleaf0", round, new[] { barkM, native }, h3, 0.4f),
            Prefab("Broadleaf1", tall, new[] { barkM, native }, h3, 0.4f),
            Prefab("Pine", new[] { Pine(0), Pine(1), Pine(2) }, new[] { barkM, needle }, h3, 0.35f),
            Prefab("Bush", new[] { Bush(0), Bush(1) }, new[] { bushM }, new[] { 0.06f, 0.015f }, 0f),
            Prefab("Rock", new[] { Rock() }, new[] { rock }, new[] { 0.015f }, 0f),
            Prefab("Pohutukawa", round, new[] { barkM, red }, h3, 0.4f),
            Prefab("Poplar", tall, new[] { barkM, gold }, h3, 0.4f),
            Prefab("CabbageTree", new[] { Cabbage(0), Cabbage(1), Cabbage(2) }, new[] { palmBark, sword }, h3, 0.25f),
            Cover("GrassClump", tuft, grass), Cover("Tussock", tuft, tussock), Cover("Lupin", tuft, lupin), Cover("Fern", Fern(), fern), Cover("Pebbles", Pebbles(), pebble), Cover("Daisies", tuft, Mat("DaisyMat", Daisies(), Color.white, 0.5f, 0.1f, 0.35f)),
        };
    }
}
