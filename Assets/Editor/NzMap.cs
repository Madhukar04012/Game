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
    const string Dir = "MapData/NZ/";
    const float Cos = 0.8660254f, Sin = 0.5f;   // map turned by 30 degrees

    public class Lens
    {
        public string name; public double lat, lon; public Vector2 at; public float scale, drop, full, fade; // real m per game m, height divisor, radii
        public double lakeLat, lakeLon; public bool fjord;
        internal HashSet<long> lake; internal float lakeReal;
    }
    public static readonly Lens[] Lenses =
    {
        new() { name = "Rotorua", lat = -38.12, lon = 176.30, at = new(-820, 380), scale = 26, drop = 9, full = 420, fade = 620, lakeLat = -38.08, lakeLon = 176.27 },
        new() { name = "Taupo", lat = -38.80, lon = 175.90, at = new(-700, 1500), scale = 44, drop = 9, full = 540, fade = 700, lakeLat = -38.80, lakeLon = 175.90 },
        new() { name = "Tongariro", lat = -39.22, lon = 175.60, at = new(-800, 2600), scale = 24, drop = 8, full = 500, fade = 640 },
        new() { name = "Taranaki", lat = -39.297, lon = 174.063, at = new(330, 2150), scale = 24, drop = 11, full = 470, fade = 640 },
        new() { name = "Wellington", lat = -41.29, lon = 174.79, at = new(-1000, 3420), scale = 22, drop = 7, full = 440, fade = 590 },
        new() { name = "Aoraki", lat = -43.62, lon = 170.17, at = new(200, 5600), scale = 20, drop = 8.5f, full = 700, fade = 950 },
        new() { name = "Queenstown", lat = -45.05, lon = 168.66, at = new(60, 7150), scale = 24, drop = 8.5f, full = 520, fade = 700, lakeLat = -45.06, lakeLon = 168.63 },
        new() { name = "Milford", lat = -44.64, lon = 167.90, at = new(1150, 6650), scale = 18, drop = 8.5f, full = 560, fade = 760, fjord = true },
    };
    public static readonly List<Lake> Lakes = new(); // water id = index + 2 (0 land, 1 sea)
    static readonly (string name, Vector2 at, Vector2 r, float turn)[] MadeLakes = { ("Pukaki", new(-290, 6380), new(115, 280), 30f), ("Tekapo", new(-560, 5760), new(85, 190), 12f) };

    static readonly Vector2[] Sound = { new(985, 6735), new(1150, 6650), new(1480, 6600), new(1760, 6555), new(2200, 6500) };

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
        var (x, y) = Pixel(lat, lon, 7); x -= bx * 256 + 0.5; y -= by * 256 + 0.5;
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

    // ---- map <-> game ----
    static readonly Vector2[] Along = { new(-200, -925), new(0, 300), new(427, 3350), new(440, 3480), new(1300, 8000), new(1400, 8500) }; // km down the country -> game z
    static float Piece(float v, bool back)
    {
        for (int i = 1; ; i++)
        {
            Vector2 a = Along[i - 1], b = Along[i]; if (back) { a = new(a.y, a.x); b = new(b.y, b.x); }
            if (v <= b.x || i == Along.Length - 1) return Mathf.LerpUnclamped(a.y, b.y, (v - a.x) / (b.x - a.x));
        }
    }
    static void Real(float gx, float gz, out double lat, out double lon)
    {
        float x = (gx - 500f) / 6.4f, z = Piece(gz, true);
        lat = -36.85 - (z * Cos - x * Sin) / 111.2; lon = 174.76 - (z * Sin + x * Cos) / 83.37;
    }
    static void Real(Lens l, float gx, float gz, out double lat, out double lon)
    {
        float x = (gx - l.at.x) * l.scale / 1000f, z = (gz - l.at.y) * l.scale / 1000f;
        lat = l.lat - (z * Cos - x * Sin) / 111.2; lon = l.lon - (z * Sin + x * Cos) / (111.32 * System.Math.Cos(l.lat * System.Math.PI / 180.0));
    }
    // Where a real place ends up in the game (inside a lens if one shows it)
    public static Vector2 Place(double lat, double lon)
    {
        foreach (var l in Lenses)
        {
            double s = -(lat - l.lat) * 111.2, w = -(lon - l.lon) * 111.32 * System.Math.Cos(l.lat * System.Math.PI / 180.0);
            var o = new Vector2((float)(w * Cos - s * Sin), (float)(s * Cos + w * Sin)) * 1000f / l.scale;
            if (o.magnitude < l.full * 0.97f) return l.at + o;
        }
        double ss = -(lat + 36.85) * 111.2, ww = -(lon - 174.76) * 83.37;
        return new Vector2(500f + (float)(ww * Cos - ss * Sin) * 6.4f, Piece((float)(ss * Cos + ww * Sin), false));
    }
    public static float Weight(Lens l, float x, float z) => S(l.fade, l.full, Vector2.Distance(l.at, new Vector2(x, z)) + (Fbm(x, z, 300f, 3) - 0.5f) * 420f * S(0f, l.full, Vector2.Distance(l.at, new Vector2(x, z)))); // ragged edge, so places don't look cut out with a compass
    public static float S(float a, float b, float v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(a, b, v));
    public static float Fbm(float x, float z, float size, int oct) => Island.Fbm(x / size, z / size, oct);

    // ---- build ----
    public static void Build()
    {
        Load();
        foreach (var (n, a, b) in new[] { ("Milford Sound", -44.64, 167.90), ("Wellington harbour", -41.27, 174.85), ("Queenstown town", -45.03, 168.66) }) Debug.Log($"[NZ] {n}: {Fine(a, b):0.0} m, at {Place(a, b)}");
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
                float bay = (Fbm(x, z, 210f, 3) - 0.5f) * 260f;
                if (x > -60f && x < 1220f + bay && z > -156f && z < 1130f + bay * 0.6f) e = 1f;           // the city stands on land, with a ragged coast and the surf beaches west of it
                else if (x > -230f + bay * 0.4f && x < 1290f + bay && z <= -156f && z > -700f + bay) e = -1f; // its harbour is open water
                for (int k = 1; k < Sound.Length; k++) // Milford Sound, from the village out to the Tasman Sea
                {
                    Vector2 a = Sound[k - 1], ab = Sound[k] - a, p = new(x, z); float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    if (Vector2.Distance(p, a + ab * t) < 62f + 12f * k + bay * 0.22f) e = -1f;
                }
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
        // The city and its quay: flat, with a wall into the harbour
        if (x > -230f && x < 1230f && z < -156f) h = Mathf.Lerp(h, Mathf.Min(h, -13f), S(-230f, -60f, x) * S(1230f, 1060f, x) * S(-156f, -162f, z));
        float dx = Mathf.Max(-14f - x, x - 1014f, 0f), dn = Mathf.Max(0f, z - 1014f), ds = Mathf.Max(0f, -156f - z) * 25f;
        return Mathf.Lerp(-0.15f, h, S(0f, 170f, Mathf.Sqrt(dx * dx + dn * dn + ds * ds)));
    }

    // Quick look at the whole map, north up
    public static void Preview(string file)
    {
        const int w = 820, h = 1640; var px = new Color[w * h];
        float At(float x, float z) => Height[Mathf.Clamp((int)(z / Step), 0, H - 1), Mathf.Clamp((int)(x / Step), 0, W - 1)];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float gx = (1f - (x + 0.5f) / w) * Island.Size, gz = (1f - (y + 0.5f) / h) * Island.Size * 2f; // texture row 0 is the bottom = far south
                gz = (h - 1 - y + 0.5f) / h * Island.Size * 2f;
                float e = At(gx, gz), s = Mathf.Clamp(1f + (At(gx - 6f, gz - 6f) - At(gx + 6f, gz + 6f)) * 0.05f, 0.35f, 1.6f); int id = WaterAt(gx + Island.Origin.x, gz + Island.Origin.z);
                Color c = id == 1 ? Color.Lerp(new Color(0.35f, 0.7f, 0.75f), new Color(0.08f, 0.25f, 0.45f), -e / 20f) : id > 1 ? new Color(0.2f, 0.5f, 0.8f)
                    : Color.Lerp(Color.Lerp(new Color(0.4f, 0.6f, 0.3f), new Color(0.55f, 0.48f, 0.35f), e / 90f), Color.white, (e - 120f) / 110f) * s;
                c.a = 1f; px[y * w + x] = c;
            }
        foreach (var r in global::Level.Roads ?? new Road[0])
            for (int i = 0; i < r.path.Count; i++)
                for (int d = 0; d < 9; d++)
                {
                    int x = (int)((1f - (r.path[i].x - Island.Origin.x) / Island.Size) * w) + d % 3 - 1, y = h - 1 - (int)((r.path[i].z - Island.Origin.z) / Island.Length * h) + d / 3 - 1;
                    if (x >= 0 && y >= 0 && x < w && y < h) px[y * w + x] = r.bridge[i] ? Color.magenta : r.dirt ? new Color(1f, 0.6f, 0.2f) : Color.red;
                }
        var t = new Texture2D(w, h); t.SetPixels(px); Directory.CreateDirectory("Logs"); File.WriteAllBytes(file, t.EncodeToPNG()); Object.DestroyImmediate(t);
    }
}
