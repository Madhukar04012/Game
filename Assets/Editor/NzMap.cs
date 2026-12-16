using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

// The shape of New Zealand from real elevation data (MapData/NZ), turned so the country fits a long map:
// +z runs from Northland to Southland, +x is the west coast. The whole country is shrunk (about 1:150);
// famous places are "lenses" that show the real land at a much larger scale and blend into the rest.
public static class NzMap
{
    public const int W = 2049, H = 4097;        // height samples: two square terrains, one behind the other
    public const float Step = Island.Size / (W - 1);
    public const int GW = 1024, GH = 2048;      // coast grid
    public const float Cell = Island.Size / GW;
    const string Dir = "MapData/Northland/";
    const float Cos = 0.9205049f, Sin = 0.3907311f; // +23 deg rotation so Northland runs straight up +z
    const float Scale = 20f; // 1:20 uniform scale (~170 km² Auckland & Northland)
    const double BaseLat = -36.848, BaseLon = 174.763; // Auckland CBD -> (500, 500)

    public class Lens
    {
        public string name; public double lat, lon; public Vector2 at; public float scale, drop, full, fade; // real m per game m, height divisor, radii
        public double lakeLat, lakeLon; public bool fjord;
        internal HashSet<long> lake; internal float lakeReal;
    }
    public static readonly Lens[] Lenses =
    {
        new() { name = "Auckland", lat = -36.848, lon = 174.763, at = new(500, 500), scale = 14, drop = 5, full = 900, fade = 1350 },
        new() { name = "Piha", lat = -36.953, lon = 174.469, at = PlaceBase(-36.953, 174.469), scale = 14, drop = 5, full = 650, fade = 950 },
        new() { name = "Hamilton", lat = -37.787, lon = 175.279, at = PlaceBase(-37.787, 175.279), scale = 16, drop = 5, full = 900, fade = 1350 },
        new() { name = "Whangarei", lat = -35.725, lon = 174.323, at = PlaceBase(-35.725, 174.323), scale = 16, drop = 5, full = 900, fade = 1350 },
        new() { name = "Kerikeri", lat = -35.228, lon = 173.950, at = PlaceBase(-35.228, 173.950), scale = 16, drop = 5, full = 950, fade = 1400 },
    };
    public static readonly List<Lake> Lakes = new(); // water id = index + 2 (0 land, 1 sea)
    static readonly (string name, Vector2 at, Vector2 r, float turn)[] MadeLakes = { ("Pupuke", new(520, 920), new(55, 70), 15f) };

    static readonly Vector2[] Sound = System.Array.Empty<Vector2>();

    public static float[,] Height;  // natural land, metres [z, x]
    public static byte[,] Water;    // coast grid [z, x]
    static byte[,] nearest;         // water body closest to each land cell
    static float[,] shore;          // metres to the waterline, + on land
    static float[,] toSea, toLake; static byte[,] lakeBy; // the same, sea and lakes apart
    static int bx, by, bw, bh; static float[] e7, soft, wide; static readonly Dictionary<long, float[]> tiles = new();

    // ---- real data ----
    static (double x, double y) Pixel(double lat, double lon, int zoom)
    {
        double n = 256.0 * (1 << zoom), r = lat * System.Math.PI / 180.0;
        return ((lon + 180.0) / 360.0 * n, (1.0 - System.Math.Log(System.Math.Tan(r) + 1.0 / System.Math.Cos(r)) / System.Math.PI) / 2.0 * n);
    }
    static long Key(int x, int y) => ((long)x << 32) | (uint)y;

    static void Load()
    {
        tiles.Clear(); bx = by = int.MaxValue; int mx = 0, my = 0; var low = new List<(int x, int y, float[] d)>();
        foreach (var f in Directory.GetFiles(Dir, "*.png"))
        {
            var p = Path.GetFileNameWithoutExtension(f).Split('_'); int z = int.Parse(p[0]), x = int.Parse(p[1]), y = int.Parse(p[2]);
            var t = new Texture2D(2, 2, TextureFormat.RGB24, false); t.LoadImage(File.ReadAllBytes(f)); var c = t.GetPixels32(); Object.DestroyImmediate(t);
            var d = new float[65536];
            for (int i = 0; i < 65536; i++) { var k = c[(255 - i / 256) * 256 + i % 256]; d[i] = k.r * 256f + k.g + k.b / 256f - 32768f; }
            if (z == 11) tiles[Key(x, y)] = d;
            else { low.Add((x, y, d)); bx = Mathf.Min(bx, x); by = Mathf.Min(by, y); mx = Mathf.Max(mx, x); my = Mathf.Max(my, y); }
        }
        bw = (mx - bx + 1) * 256; bh = (my - by + 1) * 256; e7 = new float[bw * bh];
        foreach (var (x, y, d) in low) for (int r = 0; r < 256; r++) System.Array.Copy(d, r * 256, e7, ((y - by) * 256 + r) * bw + (x - bx) * 256, 256);
        var land = new float[e7.Length]; for (int i = 0; i < land.Length; i++) land[i] = Mathf.Max(0f, e7[i]);
        soft = Blur(land, 2); wide = Blur(land, 7);
    }

    static float[] Blur(float[] a, int r) // three box blurs, close to a Gaussian
    {
        for (int pass = 0; pass < 6; pass++)
        {
            var o = new float[a.Length]; bool across = pass % 2 == 0; int lines = across ? bh : bw, n = across ? bw : bh, s = across ? 1 : bw; var src = a;
            Parallel.For(0, lines, l =>
            {
                int b = across ? l * bw : l; float sum = 0f;
                for (int i = -r; i <= r; i++) sum += src[b + Mathf.Clamp(i, 0, n - 1) * s];
                for (int i = 0; i < n; i++) { o[b + i * s] = sum / (2 * r + 1); sum += src[b + Mathf.Min(i + r + 1, n - 1) * s] - src[b + Mathf.Max(i - r, 0) * s]; }
            });
            a = o;
        }
        return a;
    }

    static float Low(float[] a, double lat, double lon, float cap = 1e9f)
    {
        var (x, y) = Pixel(lat, lon, 9); x -= bx * 256 + 0.5; y -= by * 256 + 0.5;
        if (x < 0 || y < 0 || x >= bw - 1 || y >= bh - 1) return -cap < -1e8f ? -100f : -cap;
        int ix = (int)x, iy = (int)y; float fx = (float)(x - ix), fy = (float)(y - iy); int i = iy * bw + ix;
        float C(float v) => Mathf.Clamp(v, -cap, cap);
        return Mathf.Lerp(Mathf.Lerp(C(a[i]), C(a[i + 1]), fx), Mathf.Lerp(C(a[i + bw]), C(a[i + bw + 1]), fx), fy);
    }

    static bool Raw(int px, int py, out float v)
    {
        v = 0f; if (!tiles.TryGetValue(Key(px >> 8, py >> 8), out var t)) return false;
        v = t[(py & 255) * 256 + (px & 255)]; return true;
    }

    static float Fine(double lat, double lon, float cap = 1e9f)
    {
        var (x, y) = Pixel(lat, lon, 11); x -= 0.5; y -= 0.5; int ix = (int)x, iy = (int)y; float fx = (float)(x - ix), fy = (float)(y - iy);
        if (!Raw(ix, iy, out var a) || !Raw(ix + 1, iy, out var b) || !Raw(ix, iy + 1, out var c) || !Raw(ix + 1, iy + 1, out var d)) return Low(e7, lat, lon, cap);
        float C(float v) => Mathf.Clamp(v, -cap, cap);
        return Mathf.Lerp(Mathf.Lerp(C(a), C(b), fx), Mathf.Lerp(C(c), C(d), fx), fy);
    }

    // ---- map <-> game (Part 1: Auckland & Northland, +z = North, +x = East) ----
    static Vector2 PlaceBase(double lat, double lon)
    {
        double dN = (lat - BaseLat) * 111200.0;
        double dE = (lon - BaseLon) * 111320.0 * System.Math.Cos(BaseLat * System.Math.PI / 180.0);
        return new Vector2(500f + (float)(dE * Cos + dN * Sin) / Scale, 500f + (float)(dN * Cos - dE * Sin) / Scale);
    }
    static void Real(float gx, float gz, out double lat, out double lon)
    {
        double u = (gx - 500.0) * Scale, v = (gz - 500.0) * Scale;
        double dE = u * Cos - v * Sin, dN = v * Cos + u * Sin;
        lat = BaseLat + dN / 111200.0;
        lon = BaseLon + dE / (111320.0 * System.Math.Cos(BaseLat * System.Math.PI / 180.0));
    }
    static void Real(Lens l, float gx, float gz, out double lat, out double lon)
    {
        double u = (gx - l.at.x) * l.scale, v = (gz - l.at.y) * l.scale;
        double dE = u * Cos - v * Sin, dN = v * Cos + u * Sin;
        lat = l.lat + dN / 111200.0;
        lon = l.lon + dE / (111320.0 * System.Math.Cos(l.lat * System.Math.PI / 180.0));
    }
    // Where a real place ends up in the game (inside a lens if one shows it)
    public static Vector2 Place(double lat, double lon)
    {
        foreach (var l in Lenses)
        {
            double dN = (lat - l.lat) * 111200.0, dE = (lon - l.lon) * 111320.0 * System.Math.Cos(l.lat * System.Math.PI / 180.0);
            var o = new Vector2((float)(dE * Cos + dN * Sin), (float)(dN * Cos - dE * Sin)) / l.scale;
            if (o.magnitude < l.full * 0.97f) return l.at + o;
        }
        return PlaceBase(lat, lon);
    }
    public static float Weight(Lens l, float x, float z) => S(l.fade, l.full, Vector2.Distance(l.at, new Vector2(x, z)) + (Fbm(x, z, 300f, 3) - 0.5f) * 420f * S(0f, l.full, Vector2.Distance(l.at, new Vector2(x, z)))); // ragged edge, so places don't look cut out with a compass
    public static float S(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));
    public static float Fbm(float x, float z, float size, int oct) => Island.Fbm(x / size, z / size, oct);

    // ---- build ----
    public static void Build()
    {
        Load();
        foreach (var (n, a, b) in new[] { ("Auckland CBD", -36.848, 174.763), ("Hamilton", -37.787, 175.279), ("Whangarei", -35.725, 174.323), ("Kerikeri", -35.228, 173.950) }) Debug.Log($"[NZ] {n}: {Fine(a, b):0.0} m, at {Place(a, b)}");
        FindLakes(); Coast();
        Height = new float[H, W];
        Parallel.For(0, H, z => { for (int x = 0; x < W; x++) Height[z, x] = Final(Island.Origin.x + x * Step, Island.Origin.z + z * Step); });
    }

    static void FindLakes()
    {
        Lakes.Clear();
        foreach (var l in Lenses)
        {
            l.lake = null; if (l.lakeLat == 0) continue;
            var (dx, dy) = Pixel(l.lakeLat, l.lakeLon, 11); int sx = (int)dx, sy = (int)dy; Raw(sx, sy, out l.lakeReal);
            var todo = new Stack<(int, int)>(); todo.Push((sx, sy)); l.lake = new HashSet<long> { Key(sx, sy) };
            while (todo.Count > 0)
            {
                var (x, y) = todo.Pop();
                foreach (var (nx, ny) in new[] { (x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1) })
                    if (Raw(nx, ny, out float v) && Mathf.Abs(v - l.lakeReal) < 1.6f && l.lake.Add(Key(nx, ny))) todo.Push((nx, ny));
            }
            Lakes.Add(new Lake { name = l.name, level = l.lakeReal / l.drop });
            Debug.Log($"[NZ] lake {l.name}: {l.lake.Count} map cells at {l.lakeReal:0} m");
        }
        foreach (var m in MadeLakes) Lakes.Add(new Lake { name = m.name });
    }

    static float LakeAmount(Lens l, float gx, float gz)
    {
        Real(l, gx, gz, out double lat, out double lon); var (x, y) = Pixel(lat, lon, 11); x -= 0.5; y -= 0.5;
        int ix = (int)x, iy = (int)y; float fx = (float)(x - ix), fy = (float)(y - iy); float V(int a, int b) => l.lake.Contains(Key(a, b)) ? 1f : 0f;
        return Mathf.Lerp(Mathf.Lerp(V(ix, iy), V(ix + 1, iy), fx), Mathf.Lerp(V(ix, iy + 1), V(ix + 1, iy + 1), fx), fy);
    }

    static void Coast()
    {
        Water = new byte[GH, GW]; nearest = new byte[GH, GW]; shore = new float[GH, GW]; var wet = new bool[GH, GW];
        Parallel.For(0, GH, j =>
        {
            for (int i = 0; i < GW; i++)
            {
                float x = Island.Origin.x + (i + 0.5f) * Cell, z = Island.Origin.z + (j + 0.5f) * Cell, sum = 0f, e = 0f;
                float jx = x + (Fbm(x, z, 60f, 3) - 0.5f) * 46f, jz = z + (Fbm(x + 900f, z, 60f, 3) - 0.5f) * 46f; // ragged detail on the small-scale coast
                foreach (var l in Lenses) { float w = Weight(l, x, z); if (w <= 0f) continue; Real(l, x, z, out double a, out double b); e += w * (Fine(a, b, 30f) - 0.5f); sum += w; }
                if (sum < 1f) { Real(jx, jz, out double a, out double b); e += (1f - sum) * (Low(e7, a, b, 30f) - 0.5f); } else e /= sum;
                if (x > -40f && x < 1040f && z > -40f && z < 1040f) e = 1f; // keep Auckland CBD grid on dry land
                wet[j, i] = e < 0f;
            }
        });
        // Sea = water joined to the map edge. Inland puddles become land, specks of land become sea.
        Flood(wet, true, 0, (cells, edge) => { foreach (var (j, i) in cells) if (edge) Water[j, i] = 1; else wet[j, i] = false; });
        Flood(wet, false, 0, (cells, edge) => { if (cells.Count < 90) foreach (var (j, i) in cells) Water[j, i] = 1; });
        byte id = 2;
        foreach (var l in Lenses)
        {
            if (l.lake == null) continue; byte me = id++;
            for (int j = 0; j < GH; j++)
                for (int i = 0; i < GW; i++)
                { float x = Island.Origin.x + (i + 0.5f) * Cell, z = Island.Origin.z + (j + 0.5f) * Cell; if (Weight(l, x, z) > 0.6f && LakeAmount(l, x, z) > 0.5f) Water[j, i] = me; }
        }
        foreach (var m in MadeLakes)
        {
            byte me = id++; float ca = Mathf.Cos(m.turn * Mathf.Deg2Rad), sa = Mathf.Sin(m.turn * Mathf.Deg2Rad); var rim = new List<float>();
            for (int j = 0; j < GH; j++)
                for (int i = 0; i < GW; i++)
                {
                    float x = Island.Origin.x + (i + 0.5f) * Cell, z = Island.Origin.z + (j + 0.5f) * Cell, dx = x - m.at.x, dz = z - m.at.y;
                    float u = (dx * ca + dz * sa) / m.r.x, v = (-dx * sa + dz * ca) / m.r.y;
                    if (Mathf.Sqrt(u * u + v * v) + (Fbm(x, z, 110f, 3) - 0.5f) * 0.9f < 1f) { Water[j, i] = me; rim.Add(Natural(x, z)); }
                }
            rim.Sort(); Lakes[me - 2].level = rim[rim.Count / 4];
        }
        // Keep dry land between the lakes and the sea
        lakeBy = new byte[GH, GW]; toLake = Spread(v => v > 1, lakeBy);
        for (int j = 0; j < GH; j++) for (int i = 0; i < GW; i++) if (Water[j, i] == 1 && toLake[j, i] < 150f) Water[j, i] = 0;
        toSea = Spread(v => v == 1, new byte[GH, GW]);
        // Distance to the waterline, and which water it is (two-pass chamfer)
        var dist = new float[GH, GW];
        for (int pass = 0; pass < 2; pass++)
        {
            bool onLand = pass == 0;
            for (int j = 0; j < GH; j++) for (int i = 0; i < GW; i++) { bool land = Water[j, i] == 0; dist[j, i] = land == onLand ? 1e6f : 0f; if (!land) nearest[j, i] = Water[j, i]; }
            void Try(int j, int i, int dj, int di, float c)
            {
                int a = j + dj, b = i + di; if (a < 0 || b < 0 || a >= GH || b >= GW || dist[a, b] + c >= dist[j, i]) return;
                dist[j, i] = dist[a, b] + c; if (onLand) nearest[j, i] = nearest[a, b];
            }
            for (int j = 0; j < GH; j++) for (int i = 0; i < GW; i++) { Try(j, i, 0, -1, 1f); Try(j, i, -1, 0, 1f); Try(j, i, -1, -1, 1.414f); Try(j, i, -1, 1, 1.414f); }
            for (int j = GH - 1; j >= 0; j--) for (int i = GW - 1; i >= 0; i--) { Try(j, i, 0, 1, 1f); Try(j, i, 1, 0, 1f); Try(j, i, 1, 1, 1.414f); Try(j, i, 1, -1, 1.414f); }
            for (int j = 0; j < GH; j++) for (int i = 0; i < GW; i++) if (dist[j, i] > 0f) shore[j, i] = (dist[j, i] - 0.5f) * Cell * (onLand ? 1f : -1f);
        }
        for (int k = 0; k < Lakes.Count; k++)
        {
            int x0 = GW, x1 = 0, z0 = GH, z1 = 0;
            for (int j = 0; j < GH; j++) for (int i = 0; i < GW; i++) if (Water[j, i] == k + 2) { x0 = Mathf.Min(x0, i); x1 = Mathf.Max(x1, i); z0 = Mathf.Min(z0, j); z1 = Mathf.Max(z1, j); }
            Lakes[k].area = Rect.MinMaxRect(Island.Origin.x + (x0 - 3) * Cell, Island.Origin.z + (z0 - 3) * Cell, Island.Origin.x + (x1 + 4) * Cell, Island.Origin.z + (z1 + 4) * Cell);
            Debug.Log($"[NZ] {Lakes[k].name} water level {Lakes[k].level:0.0} m, area {Lakes[k].area}");
        }
    }

    static float[,] Spread(System.Func<byte, bool> from, byte[,] which) // metres to the nearest such water, and which one
    {
        var d = new float[GH, GW]; for (int j = 0; j < GH; j++) for (int i = 0; i < GW; i++) { bool on = from(Water[j, i]); d[j, i] = on ? 0f : 1e5f; which[j, i] = on ? Water[j, i] : (byte)0; }
        void Try(int j, int i, int dj, int di, float c)
        {
            int a = j + dj, b = i + di; if (a < 0 || b < 0 || a >= GH || b >= GW || d[a, b] + c * Cell >= d[j, i]) return;
            d[j, i] = d[a, b] + c * Cell; which[j, i] = which[a, b];
        }
        for (int j = 0; j < GH; j++) for (int i = 0; i < GW; i++) { Try(j, i, 0, -1, 1f); Try(j, i, -1, 0, 1f); Try(j, i, -1, -1, 1.414f); Try(j, i, -1, 1, 1.414f); }
        for (int j = GH - 1; j >= 0; j--) for (int i = GW - 1; i >= 0; i--) { Try(j, i, 0, 1, 1f); Try(j, i, 1, 0, 1f); Try(j, i, 1, 1, 1.414f); Try(j, i, 1, -1, 1.414f); }
        return d;
    }

    static void Flood(bool[,] wet, bool value, int _, System.Action<List<(int, int)>, bool> found)
    {
        var seen = new bool[GH, GW]; var todo = new Stack<(int, int)>();
        for (int j = 0; j < GH; j++)
            for (int i = 0; i < GW; i++)
            {
                if (seen[j, i] || wet[j, i] != value) continue;
                var cells = new List<(int, int)>(); bool edge = false; todo.Push((j, i)); seen[j, i] = true;
                while (todo.Count > 0)
                {
                    var (a, b) = todo.Pop(); cells.Add((a, b)); edge |= a == 0 || b == 0 || a == GH - 1 || b == GW - 1;
                    foreach (var (c, d) in new[] { (a + 1, b), (a - 1, b), (a, b + 1), (a, b - 1) })
                        if (c >= 0 && d >= 0 && c < GH && d < GW && !seen[c, d] && wet[c, d] == value) { seen[c, d] = true; todo.Push((c, d)); }
                }
                found(cells, edge);
            }
    }

    static float Read(float[,] g, float x, float z)
    {
        float u = Mathf.Clamp((x - Island.Origin.x) / Cell - 0.5f, 0f, GW - 1.01f), v = Mathf.Clamp((z - Island.Origin.z) / Cell - 0.5f, 0f, GH - 1.01f);
        int i = (int)u, j = (int)v; u -= i; v -= j;
        return Mathf.Lerp(Mathf.Lerp(g[j, i], g[j, i + 1], u), Mathf.Lerp(g[j + 1, i], g[j + 1, i + 1], u), v);
    }
    public static float Shore(float x, float z) => Read(shore, x, z); // metres to the waterline, + on land
    static (int j, int i) At(float x, float z) => (Mathf.Clamp((int)((z - Island.Origin.z) / Cell), 0, GH - 1), Mathf.Clamp((int)((x - Island.Origin.x) / Cell), 0, GW - 1));
    public static int WaterAt(float x, float z) { var (j, i) = At(x, z); return Water[j, i]; }
    public static int NearWater(float x, float z) { var (j, i) = At(x, z); return nearest[j, i]; }
    public static float Level(int id) => id < 2 ? Island.SeaY : Lakes[id - 2].level;

    // Land before water shapes it
    static float Natural(float x, float z)
    {
        float sum = 0f, h = 0f;
        foreach (var l in Lenses)
        {
            float w = Weight(l, x, z); if (w <= 0f) continue;
            Real(l, x, z, out double a, out double b); h += w * Mathf.Max(0f, Fine(a, b)) / l.drop; sum += w;
        }
        if (sum >= 1f) return h / sum + (Fbm(x, z, 45f, 4) - 0.5f) * 3f;
        Real(x, z, out double lat, out double lon);
        float big = Mathf.Max(0f, Low(wide, lat, lon)), mid = Mathf.Max(0f, Low(soft, lat, lon)), rough = S(150f, 1100f, big), ridge = 0f, amp = 0.5f, f = 1f / 330f;
        for (int i = 0; i < 5; i++) { float r = 1f - Mathf.Abs(2f * Mathf.PerlinNoise(x * f + 300f + i * 17f, z * f + 700f + i * 31f) - 1f); ridge += r * r * amp; amp *= 0.47f; f *= 2.1f; }
        float own = big / 11f + (mid - big) / 16f + rough * ridge * 95f + (4f + 22f * S(0f, 350f, big)) * Fbm(x, z, 170f, 4);
        return h + (1f - sum) * Mathf.Max(0f, own) + (Fbm(x, z, 45f, 4) - 0.5f) * 3f;
    }

    static float Final(float x, float z)
    {
        float d = Shore(x, z), h = Natural(x, z); int id = NearWater(x, z); float lv = Level(id), fjord = 0f;
        foreach (var l in Lenses) if (l.fjord) fjord = Weight(l, x, z);
        if (d <= 0f) h = lv - Mathf.Min(id == 1 ? 26f : 13f, -d * Mathf.Lerp(0.085f, 0.5f, fjord) + d * d * 0.0004f);
        else
        {
            float Cap(float level, float far, float cliff) => level + far * Mathf.Lerp(0.085f, 0.9f, cliff) + Mathf.Max(0f, far - 24f) * Mathf.Lerp(0.55f, 2.2f, cliff); // how fast land may rise from water
            var (j, i) = At(x, z); float lake = Read(toLake, x, z), lakeLevel = Level(lakeBy[j, i]);
            h = Mathf.Min(h, Cap(Island.SeaY, Read(toSea, x, z), Mathf.Max(fjord, S(0.52f, 0.66f, Fbm(x + 4000f, z, 260f, 2)))));
            h = Mathf.Max(h, Island.SeaY + Mathf.Min(d * 0.05f, 2.4f));
            if (lakeBy[j, i] > 1) h = Mathf.Max(Mathf.Min(h, Cap(lakeLevel, lake, 0.35f)), lakeLevel + Mathf.Min(lake * 0.05f, 2.4f) - Mathf.Max(0f, lake - 45f) * 0.42f); // banks hold the lake in
        }
        // Auckland CBD grid: flat level terrain
        float dx = Mathf.Max(-14f - x, x - 1014f, 0f), dz = Mathf.Max(-160f - z, z - 1014f, 0f);
        return Mathf.Lerp(-0.15f, h, S(0f, 170f, Mathf.Sqrt(dx * dx + dz * dz)));
    }

    // Quick look at the whole map, north up
    public static void Preview(string file)
    {
        const int w = 820, h = 1640; var px = new Color[w * h];
        float At(float x, float z) => Height[Mathf.Clamp((int)(z / Step), 0, H - 1), Mathf.Clamp((int)(x / Step), 0, W - 1)];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float gx = (x + 0.5f) / w * Island.Size, gz = (y + 0.5f) / h * Island.Size * 2f; // texture row 0 is south (bottom), +x east (right)
                float e = At(gx, gz), s = Mathf.Clamp(1f + (At(gx - 6f, gz - 6f) - At(gx + 6f, gz + 6f)) * 0.05f, 0.35f, 1.6f); int id = WaterAt(gx + Island.Origin.x, gz + Island.Origin.z);
                Color c = id == 1 ? Color.Lerp(new Color(0.35f, 0.7f, 0.75f), new Color(0.08f, 0.25f, 0.45f), -e / 20f) : id > 1 ? new Color(0.2f, 0.5f, 0.8f)
                    : Color.Lerp(Color.Lerp(new Color(0.4f, 0.6f, 0.3f), new Color(0.55f, 0.48f, 0.35f), e / 90f), Color.white, (e - 120f) / 110f) * s;
                c.a = 1f; px[y * w + x] = c;
            }
        foreach (var r in global::Level.Roads ?? new Road[0])
            for (int i = 0; i < r.path.Count; i++)
                for (int d = 0; d < 9; d++)
                {
                    int x = (int)((r.path[i].x - Island.Origin.x) / Island.Size * w) + d % 3 - 1, y = (int)((r.path[i].z - Island.Origin.z) / Island.Length * h) + d / 3 - 1;
                    if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = r.bridge[i] ? Color.magenta : r.dirt ? new Color(1f, 0.6f, 0.2f) : Color.red;
                }
        var t = new Texture2D(w, h); t.SetPixels(px); Directory.CreateDirectory("Logs"); File.WriteAllBytes(file, t.EncodeToPNG()); Object.DestroyImmediate(t);
    }
}
